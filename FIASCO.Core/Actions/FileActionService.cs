using FIASCO.Core.Hashing;
using FIASCO.Core.Modules;
using FIASCO.Core.Safety;
using Microsoft.VisualBasic.FileIO;

namespace FIASCO.Core.Actions;

public enum RemoveMode
{
    RecycleBin,
    Permanent
}

/// <summary>
/// The action layer: removes the unticked items of any module's result groups.
/// It works the same for every module, and applies the group's safety rules
/// (skipped groups, re-check contents, protected folders) right before touching each file.
/// </summary>
public class FileActionService
{
    private readonly FileHasher _hasher;

    public FileActionService(FileHasher hasher)
    {
        _hasher = hasher;
    }

    /// <summary>Overridable so tests can run without a Recycle Bin.</summary>
    public Action<string, RemoveMode> RemoveFile { get; init; } = DefaultRemove;

    /// <summary>
    /// Removes an empty folder (items whose <see cref="Scanning.FileEntry.IsDirectory"/> is true).
    /// Only ever called after the folder was checked to hold no files. Overridable for tests.
    /// </summary>
    public Action<string, RemoveMode> RemoveFolder { get; init; } = DefaultRemoveFolder;

    /// <summary>Checked before removing files from groups with SkipProtectedLocations.</summary>
    public ProtectedLocations ProtectedLocations { get; init; } = ProtectedLocations.Default;

    public ActionResult RemoveUnkeptItems(
        IEnumerable<ResultGroup> groups,
        RemoveMode mode,
        IProgress<(int Processed, int Total)>? progress = null,
        CancellationToken ct = default)
    {
        var result = new ActionResult();
        var groupList = groups.Where(group => group.Action == SuggestedAction.Recycle).ToList();
        int total = groupList.Sum(group => group.ItemsToProcess.Count);
        int done = 0;

        foreach (var group in groupList)
        {
            ct.ThrowIfCancellationRequested();

            var toProcess = group.ItemsToProcess;

            // A group the user skipped is left alone entirely.
            if (group.IsSkipped)
            {
                result.SkippedCount += group.Items.Count;
                continue;
            }

            // Hash each existing keeper once, not once per file checked.
            List<string>? keeperHashes = null;

            // With nothing kept there's nothing to compare against: the user chose
            // to remove every file in the group, so they're removed without the check.
            if (group.VerifyContentMatchesKeeper && group.KeptItems.Count > 0)
            {
                keeperHashes = new List<string>();

                foreach (var keeper in group.KeptItems)
                {
                    if (File.Exists(keeper.File.FullPath) &&
                        _hasher.TryCalculateHash(keeper.File.FullPath, out string hash, ct))
                    {
                        keeperHashes.Add(hash);
                    }
                }

                if (keeperHashes.Count == 0)
                {
                    result.FailedCount += toProcess.Count;
                    result.Errors.Add($"No kept copy could be read for \"{group.Title}\", so nothing in it was removed.");
                    done += toProcess.Count;
                    progress?.Report((done, total));
                    continue;
                }
            }

            foreach (var item in toProcess)
            {
                ct.ThrowIfCancellationRequested();
                string path = item.File.FullPath;

                try
                {
                    if (item.File.IsDirectory)
                    {
                        RemoveEmptyFolder(group, path, mode, result);
                        continue;
                    }

                    if (!File.Exists(path))
                    {
                        result.FailedCount++;
                        result.Errors.Add($"File no longer exists: {path}");
                        continue;
                    }

                    // Safety: the last check before anything is touched.
                    if (group.SkipProtectedLocations && ProtectedLocations.IsProtected(path, out string reason))
                    {
                        result.SkippedCount++;
                        result.Errors.Add($"Not removed, protected folder: {path} ({reason})");
                        continue;
                    }

                    if (keeperHashes != null)
                    {
                        bool verified = _hasher.TryCalculateHash(path, out string hash, ct) &&
                                        keeperHashes.Contains(hash);

                        if (!verified)
                        {
                            result.FailedCount++;
                            result.Errors.Add($"Could not verify a matching kept copy for: {path}");
                            continue;
                        }
                    }

                    long size = new FileInfo(path).Length;

                    RemoveFile(path, mode);

                    if (!File.Exists(path))
                    {
                        result.ProcessedCount++;
                        result.BytesRecovered += size;
                        result.RemovedPaths.Add(path);
                    }
                    else
                    {
                        result.FailedCount++;
                        result.Errors.Add($"File still exists after removal: {path}");
                    }
                }
                catch (Exception ex) when (Scanning.FileScanner.IsAccessError(ex))
                {
                    result.FailedCount++;
                    result.Errors.Add($"{path}: {ex.Message}");
                }
                finally
                {
                    done++;
                    progress?.Report((done, total));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Removes one folder found by the Empty folders module, after checking again
    /// that it still holds no files and isn't protected. Frees no space.
    /// </summary>
    private void RemoveEmptyFolder(ResultGroup group, string path, RemoveMode mode, ActionResult result)
    {
        if (!Directory.Exists(path))
        {
            result.FailedCount++;
            result.Errors.Add($"Folder no longer exists: {path}");
            return;
        }

        if (group.SkipProtectedLocations && ProtectedLocations.IsProtectedFolder(path, out string reason))
        {
            result.SkippedCount++;
            result.Errors.Add($"Not removed, protected folder: {path} ({reason})");
            return;
        }

        // Something may have been saved into it since the scan.
        if (!Scanning.FolderContents.IsEmpty(path))
        {
            result.SkippedCount++;
            result.Errors.Add($"Not removed, the folder isn't empty any more: {path}");
            return;
        }

        RemoveFolder(path, mode);

        if (!Directory.Exists(path))
        {
            result.ProcessedCount++;
            result.RemovedPaths.Add(path);
        }
        else
        {
            result.FailedCount++;
            result.Errors.Add($"Folder still exists after removal: {path}");
        }
    }

    private static void DefaultRemoveFolder(string path, RemoveMode mode)
    {
        if (mode == RemoveMode.Permanent)
        {
            // Recursive only to take the empty folders inside with it: it was just checked to hold no files.
            Directory.Delete(path, recursive: true);
        }
        else
        {
            FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
    }

    private static void DefaultRemove(string path, RemoveMode mode)
    {
        if (mode == RemoveMode.Permanent)
        {
            File.Delete(path);
        }
        else
        {
            SendToRecycleBin(path);
        }
    }

    /// <summary>
    /// Moves one file to the Recycle Bin. Windows only. Callers check
    /// <see cref="Safety.ProtectedLocations"/> first. Also used by the file locker
    /// to offer moving originals away after they've been encrypted.
    /// </summary>
    public static void SendToRecycleBin(string path) =>
        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
}
