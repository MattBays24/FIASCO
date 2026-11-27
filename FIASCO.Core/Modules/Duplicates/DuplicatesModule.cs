using FIASCO.Core.Hashing;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Modules.Duplicates;

/// <summary>
/// Finds identical files: same size, then a partial hash of both ends,
/// then a full SHA-256. This is the original duplicate finder, ported to
/// the module contract.
/// </summary>
public sealed class DuplicatesModule : IScanModule
{
    public const string ModuleId = "duplicates";

    private readonly FileHasher _hasher;
    private readonly Dictionary<long, List<FileEntry>> _bySize = new();

    public DuplicatesModule(FileHasher hasher, DuplicatesOptions? options = null)
    {
        _hasher = hasher;
        Options = options ?? new DuplicatesOptions();
    }

    public string Id => ModuleId;

    public string Name => "Duplicates";

    public string Description => "Identical files, wherever they are.";

    public DuplicatesOptions Options { get; }

    public void OnFile(FileEntry file)
    {
        // Empty files would all match each other, so they are never duplicates.
        if (file.Length == 0 || file.Length < Options.MinimumSizeBytes)
            return;

        if (!_bySize.TryGetValue(file.Length, out var list))
        {
            list = new List<FileEntry>(1);
            _bySize[file.Length] = list;
        }

        list.Add(file);
    }

    public Task<ModuleResult> CompleteAsync(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        return Task.Run(() => Complete(progress, ct), ct);
    }

    private ModuleResult Complete(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        int failedFiles = 0;

        // Files with a unique size can't be duplicates.
        var sizeGroups = _bySize.Values.Where(list => list.Count > 1).ToList();
        int total = sizeGroups.Sum(list => list.Count);
        int processed = 0;

        void Report(string message) =>
            progress?.Report(new ScanProgress(ScanStage.RunningModule, message, processed, total, Id));

        var groups = new List<List<FileEntry>>();

        foreach (var sameSize in sizeGroups)
        {
            ct.ThrowIfCancellationRequested();

            var candidates = RemoveHardLinks(sameSize);

            if (candidates.Count < 2)
            {
                processed += sameSize.Count;
                Report($"Checking files: {processed:N0}/{total:N0}");
                continue;
            }

            // Stage 1: quick hash of the start and end of each file.
            var byPartial = new Dictionary<string, List<FileEntry>>();

            foreach (var file in candidates)
            {
                ct.ThrowIfCancellationRequested();

                if (_hasher.TryCalculatePartialHash(file.FullPath, out string partial))
                    Add(byPartial, partial, file);
                else
                    failedFiles++;
            }

            // Stage 2: full hash only where the partial hashes match.
            // Files up to 128 KB were fully covered by the partial hash already.
            bool partialIsFull = sameSize[0].Length <= FileHasher.PartialChunkSize * 2;

            foreach (var partialGroup in byPartial.Values.Where(list => list.Count > 1))
            {
                if (partialIsFull)
                {
                    groups.Add(partialGroup);
                    continue;
                }

                var byFull = new Dictionary<string, List<FileEntry>>();

                foreach (var file in partialGroup)
                {
                    if (_hasher.TryCalculateHash(file.FullPath, out string full, ct))
                        Add(byFull, full, file);
                    else
                        failedFiles++;
                }

                groups.AddRange(byFull.Values.Where(list => list.Count > 1));
            }

            processed += sameSize.Count;
            Report($"Checking files: {processed:N0}/{total:N0}");
        }

        var resultGroups = groups
            .OrderByDescending(list => (long)(list.Count - 1) * list[0].Length)
            .Select(list => new ResultGroup(
                Id,
                list[0].Name,
                // By default keep the first copy and mark the rest for the Recycle Bin.
                list.Select((file, index) => new ResultItem(file, isKept: index == 0)),
                SuggestedAction.Recycle,
                verifyContentMatchesKeeper: true))
            .ToList();

        return new ModuleResult(Id, Name, resultGroups, failedFiles);
    }

    /// <summary>
    /// Keeps one path per physical file. Hard links share their data, so
    /// deleting one of them frees no space.
    /// </summary>
    private static List<FileEntry> RemoveHardLinks(List<FileEntry> files)
    {
        var seen = new HashSet<string>();
        var result = new List<FileEntry>(files.Count);

        foreach (var file in files)
        {
            string? id = FileIdentity.TryGet(file.FullPath);

            if (id == null || seen.Add(id))
                result.Add(file);
        }

        return result;
    }

    private static void Add(Dictionary<string, List<FileEntry>> map, string key, FileEntry file)
    {
        if (!map.TryGetValue(key, out var list))
        {
            list = new List<FileEntry>();
            map[key] = list;
        }

        list.Add(file);
    }
}

public sealed class DuplicatesOptions
{
    /// <summary>Files smaller than this are ignored. Empty files are always ignored.</summary>
    public long MinimumSizeBytes { get; set; } = 1;
}
