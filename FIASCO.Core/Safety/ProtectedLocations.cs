namespace FIASCO.Core.Safety;

/// <summary>
/// Folders whose files Fiasco must never suggest removing, because Windows or
/// installed programs depend on them. A module asks <see cref="IsProtected"/>
/// before it lists a file, and the action layer asks again just before removal.
///
/// There are two kinds of rule:
/// 1. Known folders on this PC, read from Windows (the Windows folder, Program Files,
///    ProgramData and your AppData). See <see cref="Roots"/>.
/// 2. Folder names that are protected on any drive, so a second drive or another
///    user's profile is covered too. See the lists below.
/// </summary>
public sealed class ProtectedLocations
{
    /// <summary>
    /// Folders protected when they sit directly on a drive, like C:\Windows or D:\Program Files.
    /// </summary>
    public static readonly IReadOnlyList<string> ProtectedTopLevelFolders = new[]
    {
        "Windows",                    // Includes Windows\Installer: Windows needs those .msi files to repair and uninstall programs
        "Windows.old",                // A previous Windows install
        "Program Files",
        "Program Files (x86)",
        "ProgramData",                // Includes ProgramData\Package Cache
        "Recovery",
        "$Recycle.Bin",
        "System Volume Information",
    };

    /// <summary>
    /// Folders protected wherever they appear in a path.
    /// </summary>
    public static readonly IReadOnlyList<string> ProtectedFolderNamesAnywhere = new[]
    {
        "Package Cache",              // Installer caches (Visual Studio, WiX). Needed to uninstall or repair
        "WindowsApps",                // Store apps
        "$Recycle.Bin",
        "System Volume Information",
        "steamapps",                  // Steam libraries: games ship their own redistributable installers
    };

    /// <summary>Protected on this PC, from Windows' known folders.</summary>
    public static ProtectedLocations Default { get; } = FromEnvironment();

    private readonly List<string> _roots;

    /// <summary>Build a list from your own folders. Tests use this; the app uses <see cref="Default"/>.</summary>
    public ProtectedLocations(IEnumerable<string> roots)
    {
        _roots = roots
            .Where(root => !string.IsNullOrWhiteSpace(root))
            .Select(Normalise)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The known folders this instance protects, tidied up (backslashes, no trailing slash).</summary>
    public IReadOnlyList<string> Roots => _roots;

    /// <summary>
    /// True when the path is inside a protected folder. The reason says which rule matched,
    /// in plain words, so it can be shown to the user.
    /// </summary>
    public bool IsProtected(string path, out string reason)
    {
        string normalised = Normalise(path);

        // Rule 1: known folders on this PC.
        foreach (string root in _roots)
        {
            if (normalised.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                normalised.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
            {
                reason = $"Inside {root}, which Windows or your programs need.";
                return true;
            }
        }

        // Rule 2: folder names, on any drive.
        var (_, folders) = SplitPath(normalised);

        if (folders.Count > 0 && ContainsName(ProtectedTopLevelFolders, folders[0]))
        {
            reason = $"Inside the {folders[0]} folder, which Windows or your programs need.";
            return true;
        }

        // Any user's AppData: C:\Users\<name>\AppData\...
        if (folders.Count > 2 &&
            folders[0].Equals("Users", StringComparison.OrdinalIgnoreCase) &&
            folders[2].Equals("AppData", StringComparison.OrdinalIgnoreCase))
        {
            reason = "Inside AppData, where programs keep their own files.";
            return true;
        }

        foreach (string folder in folders)
        {
            if (ContainsName(ProtectedFolderNamesAnywhere, folder))
            {
                reason = $"Inside a \"{folder}\" folder, which programs need.";
                return true;
            }
        }

        reason = "";
        return false;
    }

    public bool IsProtected(string path) => IsProtected(path, out _);

    /// <summary>
    /// True when the folder itself is protected or sits inside a protected folder.
    /// <see cref="IsProtected(string, out string)"/> only looks at a path's parents,
    /// so a folder such as D:\Program Files needs this check instead.
    /// </summary>
    public bool IsProtectedFolder(string folderPath, out string reason) =>
        IsProtected(Normalise(folderPath) + "\\_", out reason);

    public bool IsProtectedFolder(string folderPath) => IsProtectedFolder(folderPath, out _);

    private static ProtectedLocations FromEnvironment()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return new ProtectedLocations(new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), // ProgramData
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),       // AppData\Roaming
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),  // AppData\Local
            string.IsNullOrEmpty(profile) ? "" : Path.Combine(profile, "AppData", "LocalLow"),
        });
    }

    private static bool ContainsName(IEnumerable<string> names, string folder) =>
        names.Any(name => name.Equals(folder, StringComparison.OrdinalIgnoreCase));

    /// <summary>Backslashes only, no trailing slash. Works the same on any OS, so it can be tested anywhere.</summary>
    internal static string Normalise(string path) =>
        path.Trim().Replace('/', '\\').TrimEnd('\\');

    /// <summary>
    /// Splits "C:\Users\M\Downloads\a.exe" into the root "C:" and the folders
    /// ["Users", "M", "Downloads"]. The file name itself is left out.
    /// Handles drive letters and network paths (\\server\share).
    /// </summary>
    internal static (string Root, List<string> Folders) SplitPath(string normalisedPath)
    {
        string rest = normalisedPath;
        string root = "";

        if (rest.StartsWith("\\\\"))
        {
            // \\server\share\...
            var unc = rest[2..].Split('\\', 3);
            root = unc.Length >= 2 ? $"\\\\{unc[0]}\\{unc[1]}" : rest;
            rest = unc.Length == 3 ? unc[2] : "";
        }
        else if (rest.Length >= 2 && rest[1] == ':')
        {
            root = rest[..2];
            rest = rest[2..];
        }

        var parts = rest.Split('\\', StringSplitOptions.RemoveEmptyEntries).ToList();

        // The last part is the file (or the folder itself); only its parents count.
        if (parts.Count > 0)
            parts.RemoveAt(parts.Count - 1);

        return (root, parts);
    }
}
