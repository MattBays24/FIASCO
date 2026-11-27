namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// Layer 5: where a file came from. When you download a file, Windows adds a small
/// hidden note to it (the "Mark of the Web", stored as Zone.Identifier) saying it came
/// from the internet, and often the site it came from.
/// </summary>
public static class MarkOfTheWeb
{
    /// <summary>Windows' zone numbers: 3 is the internet, 4 is a blocked site.</summary>
    private const int InternetZone = 3;

    /// <summary>
    /// True when the file was downloaded from the internet. Host is the site, such as
    /// "code.visualstudio.com", when Windows recorded it.
    /// </summary>
    public static bool TryRead(string path, out string? host)
    {
        host = null;

        string[] lines;
        try
        {
            // The note is a hidden "stream" attached to the file: "file.exe:Zone.Identifier".
            lines = File.ReadAllLines(path + ":Zone.Identifier");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return false;
        }

        int zone = -1;
        string? hostUrl = null;
        string? referrerUrl = null;

        foreach (string line in lines)
        {
            int equals = line.IndexOf('=');
            if (equals < 0)
                continue;

            string key = line[..equals].Trim();
            string value = line[(equals + 1)..].Trim();

            if (key.Equals("ZoneId", StringComparison.OrdinalIgnoreCase))
                int.TryParse(value, out zone);
            else if (key.Equals("HostUrl", StringComparison.OrdinalIgnoreCase))
                hostUrl = value;
            else if (key.Equals("ReferrerUrl", StringComparison.OrdinalIgnoreCase))
                referrerUrl = value;
        }

        if (zone < InternetZone)
            return false;

        host = HostOf(referrerUrl) ?? HostOf(hostUrl);
        return true;
    }

    private static string? HostOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.Host
            : null;
}
