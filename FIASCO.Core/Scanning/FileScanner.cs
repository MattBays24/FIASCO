using System.Security;

namespace FIASCO.Core.Scanning;

/// <summary>
/// Walks a folder tree and streams every file it finds.
/// Symbolic links and junctions are not followed.
/// </summary>
public class FileScanner
{
    // Attributes that mean the file's data is not on this disk
    // (OneDrive and other cloud placeholders). Reading them would download them.
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes CloudOnlyMask =
        FileAttributes.Offline | RecallOnDataAccess | RecallOnOpen;

    public int FailedDirectories { get; private set; }

    public int SkippedCloudFiles { get; private set; }

    public bool SkipCloudOnlyFiles { get; init; } = true;

    /// <summary>Every file under the root. Folders are not included.</summary>
    public IEnumerable<FileEntry> Walk(string root, CancellationToken ct = default) =>
        WalkEntries(root, ct).Where(entry => !entry.IsDirectory);

    /// <summary>
    /// Every file and folder under the root (the root itself is not included).
    /// A folder is returned when it is found, before any of its contents.
    /// Folders that are symbolic links or junctions are skipped entirely.
    /// </summary>
    public IEnumerable<FileEntry> WalkEntries(string root, CancellationToken ct = default)
    {
        FailedDirectories = 0;
        SkippedCloudFiles = 0;

        var directories = new Stack<DirectoryInfo>();
        directories.Push(new DirectoryInfo(root));

        while (directories.Count > 0)
        {
            ct.ThrowIfCancellationRequested();

            var current = directories.Pop();
            List<FileSystemInfo> children;

            try
            {
                children = current.EnumerateFileSystemInfos().ToList();
            }
            catch (Exception ex) when (IsAccessError(ex))
            {
                FailedDirectories++;
                continue;
            }

            foreach (var child in children)
            {
                FileEntry? entry = null;

                try
                {
                    if (child is DirectoryInfo dir)
                    {
                        // Avoid following symbolic links and junctions.
                        if ((dir.Attributes & FileAttributes.ReparsePoint) == 0)
                        {
                            directories.Push(dir);
                            entry = FileEntry.FromDirectoryInfo(dir);
                        }
                    }
                    else if (child is FileInfo file)
                    {
                        if (SkipCloudOnlyFiles && (file.Attributes & CloudOnlyMask) != 0)
                        {
                            SkippedCloudFiles++;
                            continue;
                        }

                        entry = FileEntry.FromFileInfo(file);
                    }
                }
                catch (Exception ex) when (IsAccessError(ex))
                {
                    FailedDirectories++;
                }

                if (entry != null)
                    yield return entry;
            }
        }
    }

    internal static bool IsAccessError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException;
}
