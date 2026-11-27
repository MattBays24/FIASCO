using System.Text;

namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// Layer 4: the marks that installer-making tools leave inside the programs they build.
/// Only the start of the file is read (see <see cref="BytesToRead"/>), never the whole thing.
/// </summary>
public static class InstallerFingerprints
{
    /// <summary>How much of each program is searched. The marks sit near the start.</summary>
    public const int BytesToRead = 4 * 1024 * 1024;

    // Text each tool writes into its installers, and the tool's name.
    private static readonly (byte[] Marker, string Tool)[] Markers =
    {
        (Encoding.ASCII.GetBytes("NullsoftInst"), "NSIS"),
        (Encoding.ASCII.GetBytes("Inno Setup"), "Inno Setup"),
        (Encoding.ASCII.GetBytes("InstallShield"), "InstallShield"),
        (Encoding.ASCII.GetBytes("Advanced Installer"), "Advanced Installer"),
        (Encoding.ASCII.GetBytes("Setup Factory"), "Setup Factory"),
        (Encoding.ASCII.GetBytes("WixBundle"), "WiX"),
    };

    private const int ChunkSize = 64 * 1024;

    /// <summary>
    /// The name of the tool that built this installer, or null if no mark was found
    /// or the file isn't a Windows program.
    /// </summary>
    public static string? Detect(string path, CancellationToken ct = default)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                bufferSize: 1, FileOptions.SequentialScan);

            // Every Windows program starts with "MZ".
            var header = new byte[4096];
            int headerLength = ReadFully(stream, header);

            if (headerLength < 64 || header[0] != 'M' || header[1] != 'Z')
                return null;

            // WiX bundles add a section called ".wixburn" to the program.
            if (HasSection(header, headerLength, ".wixburn"))
                return "WiX";

            return SearchMarkers(stream, header, headerLength, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? SearchMarkers(Stream stream, byte[] header, int headerLength, CancellationToken ct)
    {
        int longest = Markers.Max(marker => marker.Marker.Length);
        var buffer = new byte[ChunkSize + longest];

        // Start with the header already read.
        Array.Copy(header, buffer, headerLength);
        int filled = headerLength;
        long totalRead = headerLength;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var span = buffer.AsSpan(0, filled);
            foreach (var (marker, tool) in Markers)
            {
                if (span.IndexOf(marker) >= 0)
                    return tool;
            }

            if (totalRead >= BytesToRead)
                return null;

            // Keep the last few bytes, so a marker split across two reads is still found.
            int keep = Math.Min(longest - 1, filled);
            Array.Copy(buffer, filled - keep, buffer, 0, keep);

            int toRead = (int)Math.Min(ChunkSize, BytesToRead - totalRead);
            int read = ReadFully(stream, buffer.AsSpan(keep, toRead));

            if (read == 0)
                return null;

            filled = keep + read;
            totalRead += read;
        }
    }

    /// <summary>Looks through the program's section table for a section with this name.</summary>
    internal static bool HasSection(byte[] header, int length, string sectionName)
    {
        int peOffset = BitConverter.ToInt32(header, 0x3C);

        if (peOffset <= 0 || peOffset + 24 > length ||
            header[peOffset] != 'P' || header[peOffset + 1] != 'E' ||
            header[peOffset + 2] != 0 || header[peOffset + 3] != 0)
        {
            return false;
        }

        int sectionCount = BitConverter.ToUInt16(header, peOffset + 6);
        int optionalHeaderSize = BitConverter.ToUInt16(header, peOffset + 20);
        int table = peOffset + 24 + optionalHeaderSize;

        for (int index = 0; index < sectionCount; index++)
        {
            int entry = table + index * 40;
            if (entry + 8 > length)
                return false;

            string name = Encoding.ASCII.GetString(header, entry, 8).TrimEnd('\0');
            if (name == sectionName)
                return true;
        }

        return false;
    }

    private static int ReadFully(Stream stream, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer[total..]);
            if (read == 0)
                break;
            total += read;
        }
        return total;
    }

    private static int ReadFully(Stream stream, byte[] buffer) => ReadFully(stream, buffer.AsSpan());
}
