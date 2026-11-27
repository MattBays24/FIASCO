namespace FIASCO.Core.Scanning;

/// <summary>
/// One file found by the walk. Every module receives the same entries,
/// so the drive is only listed once however many modules are enabled.
/// </summary>
public sealed record FileEntry(
    string FullPath,
    string Name,
    string Extension,
    long Length,
    DateTime CreationTimeUtc,
    DateTime LastWriteTimeUtc,
    FileAttributes Attributes)
{
    public static FileEntry FromFileInfo(FileInfo info) => new(
        info.FullName,
        info.Name,
        info.Extension,
        info.Length,
        info.CreationTimeUtc,
        info.LastWriteTimeUtc,
        info.Attributes);
}
