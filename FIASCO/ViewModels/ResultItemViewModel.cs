using CommunityToolkit.Mvvm.ComponentModel;
using FIASCO.Core.Modules;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>One file in a result group. Ticked means keep.</summary>
public class ResultItemViewModel : ObservableObject
{
    private readonly SuggestedAction _action;

    public ResultItemViewModel(ResultItem item, SuggestedAction action)
    {
        Item = item;
        _action = action;
    }

    public ResultItem Item { get; }

    public string Name => Item.File.Name;

    public string FullName => Item.File.FullPath;

    public string? Folder => System.IO.Path.GetDirectoryName(Item.File.FullPath);

    public long Length => Item.File.Length;

    /// <summary>The file's size, or "Folder" for a folder (which has no size of its own).</summary>
    public string SizeText => Item.File.IsDirectory ? "Folder" : FileSizeFormatter.Format(Item.File.Length);

    /// <summary>Why the module listed this file, e.g. "Newest  •  Version 1.90.2  •  Built with Inno Setup".</summary>
    public string? Note => Item.Note;

    public bool HasNote => !string.IsNullOrEmpty(Item.Note);

    public string ModifiedText => Item.File.LastWriteTimeUtc.ToLocalTime().ToString("d MMM yyyy, HH:mm");

    /// <summary>Writes straight onto the Core item, so there's one copy of the keep state.</summary>
    public bool IsKept
    {
        get => Item.IsKept;
        set
        {
            if (SetProperty(Item.IsKept, value, Item, (item, keep) => item.IsKept = keep))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusShortText));
            }
        }
    }

    /// <summary>What will happen to this file, in words, for the line under its name.</summary>
    public string StatusText => IsKept
        ? "Selected to keep"
        : _action == SuggestedAction.Review
            ? "Not kept (this module only lists files, it won't remove them)"
            : "Will be removed";

    /// <summary>One word for the pill at the end of the row: Keep, Remove or Review.</summary>
    public string StatusShortText => IsKept
        ? "Keep"
        : _action == SuggestedAction.Review ? "Review" : "Remove";
}
