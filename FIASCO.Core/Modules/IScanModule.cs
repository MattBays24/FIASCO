using FIASCO.Core.Scanning;

namespace FIASCO.Core.Modules;

/// <summary>
/// The contract every scan module implements.
///
/// The scan engine walks the folder once and calls <see cref="OnFile"/> for
/// every file. When the walk finishes it calls <see cref="CompleteAsync"/>,
/// where the module does any slow work (such as hashing) and returns its results.
///
/// A module instance is used for one scan only: the registry creates a fresh
/// one each time.
/// </summary>
public interface IScanModule
{
    /// <summary>Stable id used in settings and results, e.g. "duplicates".</summary>
    string Id { get; }

    string Name { get; }

    string Description { get; }

    /// <summary>Called once per file, on the walk's thread. Keep it fast.</summary>
    void OnFile(FileEntry file);

    /// <summary>
    /// Called once per folder under the scan folder (not the scan folder itself),
    /// on the walk's thread, before any of that folder's contents. Most modules
    /// only need files, so by default this does nothing.
    /// </summary>
    void OnDirectory(FileEntry folder) { }

    Task<ModuleResult> CompleteAsync(
        IProgress<ScanProgress>? progress,
        CancellationToken ct);
}
