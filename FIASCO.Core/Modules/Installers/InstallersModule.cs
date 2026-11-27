using FIASCO.Core.Safety;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// Finds installers and setup files you may not need any more.
///
/// Every file goes through the safety rules first (<see cref="InstallerSafety"/>).
/// Only files that pass are checked, in layers from quickest to slowest:
/// 1. File type (.msi, .msix, ...; .exe goes on to the next layers; .iso/.img are disk images)
/// 2. The program's own details (its description, product name and comments)
/// 3. The file name ("setup", "installer", ...)
/// 4. Marks left inside by installer-making tools (NSIS, Inno Setup, WiX, ...)
/// 5. Where it came from (downloaded from the internet, sitting in Downloads)
///
/// Results: several versions of one program are grouped with the newest kept and
/// the older ones marked for the Recycle Bin. Everything else is listed with every
/// file kept, so nothing is removed unless you untick it.
/// Identical copies are left to the Duplicates module.
/// </summary>
public sealed class InstallersModule : IScanModule
{
    public const string ModuleId = "installers";

    private static readonly Dictionary<string, string> PackageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".msi"] = "Windows Installer package (.msi)",
        [".msp"] = "Windows Installer update (.msp)",
        [".msix"] = "Windows app package (.msix)",
        [".msixbundle"] = "Windows app bundle (.msixbundle)",
        [".appx"] = "Windows app package (.appx)",
        [".appxbundle"] = "Windows app bundle (.appxbundle)",
    };

    private static readonly HashSet<string> DiskImageTypes = new(StringComparer.OrdinalIgnoreCase) { ".iso", ".img" };

    private readonly IExeDetailsReader _details;
    private readonly InstallerSafety _safety;
    private readonly List<FileEntry> _candidates = new();

    public InstallersModule(
        IExeDetailsReader? detailsReader = null,
        ProtectedLocations? protectedLocations = null,
        InstallersOptions? options = null)
    {
        _details = detailsReader ?? new FileVersionInfoReader();
        _safety = new InstallerSafety(protectedLocations ?? ProtectedLocations.Default);
        Options = options ?? new InstallersOptions();
    }

    public string Id => ModuleId;

    public string Name => "Installers";

    public string Description => "Setup files and installers you may not need any more.";

    public InstallersOptions Options { get; }

    public void OnFile(FileEntry file)
    {
        // Safety first: remember uninstallers so their program folders are protected.
        _safety.Observe(file);

        // Layer 1: only installer-type files go any further.
        bool isCandidateType =
            PackageTypes.ContainsKey(file.Extension) ||
            file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            (Options.IncludeDiskImages && DiskImageTypes.Contains(file.Extension));

        if (!isCandidateType || file.Length == 0)
            return;

        // Safety rules 1 to 3: protected folders, system files, uninstallers.
        if (!_safety.PassesQuickChecks(file))
            return;

        _candidates.Add(file);
    }

    public Task<ModuleResult> CompleteAsync(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        return Task.Run(() => Complete(progress, ct), ct);
    }

    private ModuleResult Complete(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        var found = new List<(FileEntry File, InstallerEvidence Evidence)>();
        int processed = 0;

        foreach (var file in _candidates)
        {
            ct.ThrowIfCancellationRequested();

            processed++;
            progress?.Report(new ScanProgress(ScanStage.RunningModule,
                $"Checking possible installers: {processed:N0}/{_candidates.Count:N0}",
                processed, _candidates.Count, Id));

            // Safety rule 4, now that every uninstaller has been seen.
            if (_safety.IsInProgramFolder(file))
                continue;

            var evidence = Inspect(file, ct);
            if (evidence.IsInstaller)
                found.Add((file, evidence));
        }

        var groups = BuildGroups(found);

        string? note = _safety.SkippedCount > 0
            ? $"{_safety.SkippedCount:N0} file(s) were left out because they're in protected or program folders."
            : null;

        return new ModuleResult(Id, Name, groups, Note: note);
    }

    /// <summary>Runs layers 1 to 5 on one file.</summary>
    private InstallerEvidence Inspect(FileEntry file, CancellationToken ct)
    {
        // Layer 1: file type.
        if (PackageTypes.TryGetValue(file.Extension, out string? packageType))
        {
            var package = new InstallerEvidence(InstallerKind.WindowsPackage);
            package.Add(InstallerConfidence.Certain, packageType);
            package.Version = InstallerNames.FindVersion(null, file.Name);
            AddOrigin(file, package);
            return package;
        }

        if (DiskImageTypes.Contains(file.Extension))
        {
            var image = new InstallerEvidence(InstallerKind.DiskImage);
            image.Add(InstallerConfidence.Possible, "Disk image. Often holds an installer");
            AddOrigin(file, image);
            return image;
        }

        var evidence = new InstallerEvidence(InstallerKind.SetupProgram);

        // Layer 2: the program's own details.
        var details = _details.Read(file.FullPath);
        if (details != null)
        {
            evidence.ProductName = string.IsNullOrWhiteSpace(details.ProductName) ? null : details.ProductName.Trim();

            if (ContainsText(details.Comments, "Inno Setup") || ContainsText(details.FileDescription, "Inno Setup"))
            {
                evidence.Add(InstallerConfidence.Certain, "Built with Inno Setup");
            }
            else if (InstallerNames.LooksLikeInstaller(details.FileDescription ?? "") ||
                     InstallerNames.LooksLikeInstaller(details.OriginalFilename ?? "") ||
                     InstallerNames.LooksLikeInstaller(details.InternalName ?? ""))
            {
                evidence.Add(InstallerConfidence.Likely, "Describes itself as a setup program");
            }
        }

        // Layer 3: the file name.
        if (InstallerNames.LooksLikeInstaller(file.Name))
            evidence.Add(InstallerConfidence.Possible, "Name looks like an installer");

        // Layer 4: installer-tool marks. Skipped when we're already certain.
        if (Options.CheckFingerprints && evidence.Confidence != InstallerConfidence.Certain)
        {
            string? tool = InstallerFingerprints.Detect(file.FullPath, ct);
            if (tool != null)
                evidence.Add(InstallerConfidence.Certain, $"Built with {tool}");
        }

        // A program with no sign of being an installer is just a program: leave it out.
        if (!evidence.IsInstaller)
            return evidence;

        evidence.Version = InstallerNames.FindVersion(details, file.Name);

        // Layer 5: where it came from.
        AddOrigin(file, evidence);

        return evidence;
    }

    private static void AddOrigin(FileEntry file, InstallerEvidence evidence)
    {
        if (MarkOfTheWeb.TryRead(file.FullPath, out string? host))
        {
            evidence.Boost(host != null ? $"Downloaded from {host}" : "Downloaded from the internet");
        }
        else if (IsInDownloads(file.FullPath))
        {
            evidence.Boost("In your Downloads folder");
        }
    }

    private static bool IsInDownloads(string path) =>
        ProtectedLocations.SplitPath(ProtectedLocations.Normalise(path)).Folders
            .Any(folder => folder.Equals("Downloads", StringComparison.OrdinalIgnoreCase));

    private static bool ContainsText(string? text, string value) =>
        text != null && text.Contains(value, StringComparison.OrdinalIgnoreCase);

    private List<ResultGroup> BuildGroups(List<(FileEntry File, InstallerEvidence Evidence)> found)
    {
        var groups = new List<ResultGroup>();

        var images = found.Where(entry => entry.Evidence.Kind == InstallerKind.DiskImage).ToList();
        var possible = found.Where(entry => entry.Evidence.Kind != InstallerKind.DiskImage &&
                                            entry.Evidence.Confidence == InstallerConfidence.Possible).ToList();
        var confident = found.Where(entry => entry.Evidence.Kind != InstallerKind.DiskImage &&
                                             entry.Evidence.Confidence >= InstallerConfidence.Likely).ToList();

        var singles = new List<(FileEntry File, InstallerEvidence Evidence)>();

        // Several versions of one program: keep the newest, mark the older ones for removal.
        foreach (var product in confident.GroupBy(entry => InstallerNames.ProductKey(entry.Evidence.ProductName, entry.File.Name)))
        {
            var newestFirst = product
                .OrderByDescending(entry => entry.Evidence.Version ?? new Version(0, 0))
                .ThenByDescending(entry => entry.File.LastWriteTimeUtc)
                .ToList();

            if (newestFirst.Count < 2)
            {
                singles.AddRange(newestFirst);
                continue;
            }

            var newest = newestFirst[0];
            string title = $"{newest.Evidence.ProductName ?? Path.GetFileNameWithoutExtension(newest.File.Name)}  ({newestFirst.Count} versions)";

            groups.Add(new ResultGroup(
                Id,
                title,
                newestFirst.Select((entry, index) => Item(entry, isKept: index == 0, index == 0 ? "Newest" : "Older version")),
                SuggestedAction.Recycle,
                skipProtectedLocations: true)); // Safety: checked again just before removal
        }

        // Everything else is listed with every file kept. You untick what you don't need.
        AddKeptGroup(groups, "Installers (one of each)", singles);
        AddKeptGroup(groups, "Might be installers (name only)", possible);
        AddKeptGroup(groups, "Disk images (.iso, .img)", images);

        return groups;
    }

    private void AddKeptGroup(List<ResultGroup> groups, string title, List<(FileEntry File, InstallerEvidence Evidence)> entries)
    {
        if (entries.Count == 0)
            return;

        groups.Add(new ResultGroup(
            Id,
            title,
            entries.OrderByDescending(entry => entry.File.Length).Select(entry => Item(entry, isKept: true, null)),
            SuggestedAction.Recycle,
            skipProtectedLocations: true));
    }

    private static ResultItem Item((FileEntry File, InstallerEvidence Evidence) entry, bool isKept, string? label)
    {
        var parts = new List<string>();

        if (label != null)
            parts.Add(label);

        if (entry.Evidence.Version != null)
            parts.Add($"Version {entry.Evidence.Version}");

        parts.AddRange(entry.Evidence.Reasons);

        return new ResultItem(entry.File, isKept) { Note = string.Join("  •  ", parts) };
    }
}
