using System.Security.Cryptography;

namespace FIASCO.Core.Hashing;

public class FileHasher
{
    /// <summary>Bytes read from each end of a file for the quick partial hash.</summary>
    public const int PartialChunkSize = 64 * 1024;

    /// <summary>SHA-256 of the whole file.</summary>
    public bool TryCalculateHash(string filePath, out string hash, CancellationToken ct = default)
    {
        hash = string.Empty;

        try
        {
            using var stream = OpenRead(filePath);
            using var sha = SHA256.Create();

            byte[] buffer = new byte[81920];
            int read;

            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                sha.TransformBlock(buffer, 0, read, null, 0);
            }

            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            hash = Convert.ToHexString(sha.Hash!);
            return true;
        }
        catch (Exception ex) when (Scanning.FileScanner.IsAccessError(ex))
        {
            return false;
        }
    }

    /// <summary>
    /// SHA-256 of the first and last 64 KB. Files that differ here can't be
    /// duplicates, so most same-size files are ruled out without reading them fully.
    /// For files of 128 KB or less this covers the whole file.
    /// </summary>
    public bool TryCalculatePartialHash(string filePath, out string hash)
    {
        hash = string.Empty;

        try
        {
            using var stream = OpenRead(filePath);
            long length = stream.Length;

            byte[] buffer;

            if (length <= PartialChunkSize * 2)
            {
                buffer = new byte[length];
                stream.ReadExactly(buffer);
            }
            else
            {
                buffer = new byte[PartialChunkSize * 2];
                stream.ReadExactly(buffer, 0, PartialChunkSize);
                stream.Seek(-PartialChunkSize, SeekOrigin.End);
                stream.ReadExactly(buffer, PartialChunkSize, PartialChunkSize);
            }

            hash = Convert.ToHexString(SHA256.HashData(buffer));
            return true;
        }
        catch (Exception ex) when (Scanning.FileScanner.IsAccessError(ex))
        {
            return false;
        }
    }

    private static FileStream OpenRead(string filePath) => new(
        filePath,
        FileMode.Open,
        FileAccess.Read,
        FileShare.Read,
        bufferSize: 81920,
        options: FileOptions.SequentialScan);
}
