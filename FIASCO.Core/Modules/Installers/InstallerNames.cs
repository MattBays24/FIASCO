using System.Text.RegularExpressions;

namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// Layer 3 (the file name), plus the helpers that work out which program
/// an installer is for, and its version, so versions can be grouped.
/// </summary>
public static class InstallerNames
{
    // "setup", "install", "installer" as a word or inside a name like "VSCodeUserSetup".
    // Uninstallers are excluded earlier by InstallerSafety.
    private static readonly Regex InstallerWord = new(
        @"setup|install",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex VersionInName = new(
        @"\d+(\.\d+){1,3}",
        RegexOptions.CultureInvariant);

    // Bits of a file name that differ between versions of the same program.
    private static readonly Regex NameNoise = new(
        @"\d+(\.\d+)*|x64|x86|amd64|arm64|win64|win32|64bit|32bit|setup|installer|install|full|offline|online|web|user|system|\(\d+\)|[-_.\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool LooksLikeInstaller(string text) =>
        !string.IsNullOrWhiteSpace(text) &&
        InstallerWord.IsMatch(text) &&
        !text.Contains("uninstall", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A key that is the same for every version of one program's installer,
    /// e.g. "VSCodeUserSetup-x64-1.85.0.exe" and "VSCodeUserSetup-x64-1.90.2.exe" both give "vscode".
    /// </summary>
    public static string ProductKey(string? productName, string fileName)
    {
        // Use the program's own name, unless it's something generic like "Setup".
        if (!string.IsNullOrWhiteSpace(productName) && NameNoise.Replace(productName, "").Length >= 2)
            return productName.Trim().ToLowerInvariant();

        string stem = Path.GetFileNameWithoutExtension(fileName);
        string key = NameNoise.Replace(stem, "").ToLowerInvariant();

        // If everything was noise ("setup.exe"), fall back to the whole name so unrelated
        // setup.exe files are never treated as versions of each other.
        return key.Length >= 2 ? key : stem.ToLowerInvariant() + "|" + fileName.ToLowerInvariant();
    }

    /// <summary>The first version number found: from the program's details, then from its name.</summary>
    public static Version? FindVersion(ExeDetails? details, string fileName)
    {
        return Parse(details?.ProductVersion)
               ?? Parse(details?.FileVersion)
               ?? Parse(Path.GetFileNameWithoutExtension(fileName));
    }

    private static Version? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var match = VersionInName.Match(text);
        return match.Success && Version.TryParse(match.Value, out var version) ? version : null;
    }
}
