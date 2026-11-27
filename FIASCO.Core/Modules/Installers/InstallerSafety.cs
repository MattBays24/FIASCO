using System.Text.RegularExpressions;
using FIASCO.Core.Safety;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// The safety rules for the Installers module. They run before any detection,
/// so a file that fails one of them is never inspected or listed.
///
/// 1. Protected folders: anything <see cref="ProtectedLocations"/> protects
///    (Windows, including Windows\Installer, Program Files, ProgramData, AppData, Package Cache...).
/// 2. System files: files Windows has marked as System are left alone.
/// 3. Uninstallers: files like unins000.exe or uninstall.exe are never listed.
/// 4. Installed-program folders: a folder that holds an uninstaller is a program's
///    install folder, so nothing in it, or in any folder inside it, is listed.
///
/// The action layer repeats rule 1 just before removing a file, in case files moved.
/// </summary>
public sealed class InstallerSafety
{
    // unins000.exe (Inno Setup), uninstall.exe, uninst.exe (NSIS), uninstaller.exe,
    // "Uninstall Foo.exe", "foo-uninstall.exe", "foo_uninstaller.exe".
    private static readonly Regex UninstallerName = new(
        @"^(unins\d{3}|uninst|uninstall.*|.*[-_ .]uninstall(er)?)\.exe$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly ProtectedLocations _protected;

    // Folders found to hold an uninstaller during this scan.
    private readonly HashSet<string> _programFolders = new(StringComparer.OrdinalIgnoreCase);

    public InstallerSafety(ProtectedLocations protectedLocations)
    {
        _protected = protectedLocations;
    }

    /// <summary>How many files the rules kept out of the results, for the summary line.</summary>
    public int SkippedCount { get; private set; }

    public static bool IsUninstaller(string fileName) => UninstallerName.IsMatch(fileName);

    /// <summary>
    /// Call for every file the walk finds, before deciding whether it's a candidate.
    /// Uninstallers are remembered here, so their folders can be protected later.
    /// </summary>
    public void Observe(FileEntry file)
    {
        if (IsUninstaller(file.Name))
        {
            string? folder = Path.GetDirectoryName(file.FullPath);
            if (folder != null)
                _programFolders.Add(ProtectedLocations.Normalise(folder));
        }
    }

    /// <summary>
    /// Rules 1 to 3. Checked as files are found. Returns false (and counts the
    /// file as skipped) when the file must not be looked at any further.
    /// </summary>
    public bool PassesQuickChecks(FileEntry file)
    {
        if (IsUninstaller(file.Name))
            return false; // Not counted: it was never an installer

        if (_protected.IsProtected(file.FullPath))
        {
            SkippedCount++;
            return false;
        }

        if ((file.Attributes & FileAttributes.System) != 0)
        {
            SkippedCount++;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Rule 4. Checked after the walk, once every uninstaller has been seen.
    /// Looks at the file's folder and every folder above it.
    /// </summary>
    public bool IsInProgramFolder(FileEntry file)
    {
        string? folder = Path.GetDirectoryName(file.FullPath);

        while (!string.IsNullOrEmpty(folder))
        {
            if (_programFolders.Contains(ProtectedLocations.Normalise(folder)))
            {
                SkippedCount++;
                return true;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return false;
    }
}
