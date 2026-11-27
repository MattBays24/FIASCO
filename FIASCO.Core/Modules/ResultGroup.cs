using FIASCO.Core.Scanning;

namespace FIASCO.Core.Modules;

/// <summary>What the action layer should do with the items that are not kept.</summary>
public enum SuggestedAction
{
    Recycle,
    Review
}

/// <summary>One file inside a result group. Unticked items get the group's action.</summary>
public sealed class ResultItem
{
    public ResultItem(FileEntry file, bool isKept)
    {
        File = file;
        IsKept = isKept;
    }

    public FileEntry File { get; }

    public bool IsKept { get; set; }

    /// <summary>An optional line about this file, such as why a module listed it.</summary>
    public string? Note { get; init; }
}

/// <summary>
/// The one result shape every module returns, so the results screen and the
/// action layer only need writing once.
/// </summary>
public sealed class ResultGroup
{
    public ResultGroup(
        string moduleId,
        string title,
        IEnumerable<ResultItem> items,
        SuggestedAction action = SuggestedAction.Recycle,
        bool verifyContentMatchesKeeper = false,
        bool skipProtectedLocations = false)
    {
        ModuleId = moduleId;
        Title = title;
        Items = items.ToList();
        Action = action;
        VerifyContentMatchesKeeper = verifyContentMatchesKeeper;
        SkipProtectedLocations = skipProtectedLocations;
    }

    public string ModuleId { get; }

    public string Title { get; }

    public List<ResultItem> Items { get; }

    public SuggestedAction Action { get; }

    /// <summary>
    /// Set by the "Skip group" button. A skipped group is left alone completely,
    /// whatever is ticked in it.
    /// </summary>
    public bool IsSkipped { get; set; }

    /// <summary>
    /// When true (duplicates), each item is re-checked against a kept item's
    /// contents right before it is removed. When nothing in the group is kept,
    /// there's nothing to compare with, so every item is removed without this check.
    /// </summary>
    public bool VerifyContentMatchesKeeper { get; }

    /// <summary>
    /// When true (installers), the action layer checks each file against
    /// <see cref="Safety.ProtectedLocations"/> again right before removing it,
    /// and refuses if it's in a protected folder.
    /// </summary>
    public bool SkipProtectedLocations { get; }

    public IReadOnlyList<ResultItem> KeptItems =>
        Items.Where(item => item.IsKept).ToList();

    /// <summary>
    /// The items the action layer will actually process: every unticked item,
    /// or nothing when the group is skipped. Unticking every item means every
    /// item is removed.
    /// </summary>
    public IReadOnlyList<ResultItem> ItemsToProcess =>
        IsSkipped
            ? Array.Empty<ResultItem>()
            : Items.Where(item => !item.IsKept).ToList();

    public long TotalBytes => Items.Sum(item => item.File.Length);

    public long RecoverableBytes => ItemsToProcess.Sum(item => item.File.Length);
}
