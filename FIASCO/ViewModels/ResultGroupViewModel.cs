using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Core.Modules;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// One result group from any module. The totals come from the Core
/// <see cref="ResultGroup"/>, so the screen shows exactly what the action layer will do.
/// </summary>
public class ResultGroupViewModel : ObservableObject
{
    public ResultGroupViewModel(ResultGroup group, string moduleName, int groupNumber)
    {
        Group = group;
        ModuleName = moduleName;
        GroupNumber = groupNumber;

        Files = new ObservableCollection<ResultItemViewModel>();

        foreach (var item in group.Items)
        {
            var file = new ResultItemViewModel(item, group.Action);

            file.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName != nameof(ResultItemViewModel.IsKept))
                    return;

                // Select all / Deselect all update the totals once, at the end.
                if (_settingAll)
                    return;

                RaiseTotalsChanged();

                // The last tick was just taken off: every file in this group will now be removed.
                if (!file.IsKept && !IsSkipped && Files.All(other => !other.IsKept))
                    AllFilesUnticked?.Invoke(this);
            };

            Files.Add(file);
        }

        SelectAllCommand = new RelayCommand(() => SetAllKept(true));
        DeselectAllCommand = new RelayCommand(() => SetAllKept(false));
    }

    /// <summary>True while Select all / Deselect all is ticking files, so it reacts once, not per file.</summary>
    private bool _settingAll;

    /// <summary>"Select all" in the group: tick every file, so the whole group is kept.</summary>
    public IRelayCommand SelectAllCommand { get; }

    /// <summary>"Deselect all" in the group: untick every file, so the whole group is removed (with the usual warning).</summary>
    public IRelayCommand DeselectAllCommand { get; }

    private void SetAllKept(bool keep)
    {
        if (IsSkipped || Files.All(file => file.IsKept == keep))
            return;

        _settingAll = true;
        try
        {
            foreach (var file in Files)
                file.IsKept = keep;
        }
        finally
        {
            _settingAll = false;
        }

        RaiseTotalsChanged();

        if (!keep)
            AllFilesUnticked?.Invoke(this);
    }

    public ResultGroup Group { get; }

    /// <summary>Raised when the user unticks the last kept file, so the page can warn them once.</summary>
    public event Action<ResultGroupViewModel>? AllFilesUnticked;

    /// <summary>The "Skip group" button. A skipped group is left alone, whatever is ticked.</summary>
    public bool IsSkipped
    {
        get => Group.IsSkipped;
        set
        {
            if (SetProperty(Group.IsSkipped, value, Group, (group, skip) => group.IsSkipped = skip))
            {
                OnPropertyChanged(nameof(IsNotSkipped));
                RaiseTotalsChanged();
            }
        }
    }

    public bool IsNotSkipped => !IsSkipped;

    /// <summary>True when nothing is ticked, so every file in the group will be removed.</summary>
    public bool RemovesEverything => !IsSkipped && Files.Count > 0 && Files.All(file => !file.IsKept);

    /// <summary>Used by ResultGroupTemplateSelector to find a module's own template.</summary>
    public string ModuleId => Group.ModuleId;

    public string ModuleName { get; }

    public int GroupNumber { get; }

    public ObservableCollection<ResultItemViewModel> Files { get; }

    public string GroupTitle => Group.Title;

    public int FileCount => Files.Count;

    public long TotalBytes => Group.TotalBytes;

    public string TotalSizeText => FileSizeFormatter.Format(TotalBytes);

    /// <summary>Zero when a group needs a keeper and nothing is ticked.</summary>
    public long RecoverableBytes => Group.RecoverableBytes;

    public string RecoverableSizeText => FileSizeFormatter.Format(RecoverableBytes);

    public int SelectedCount => Group.ItemsToProcess.Count;

    public bool IsReviewOnly => Group.Action == SuggestedAction.Review;

    /// <summary>A short line saying what happens to the unticked files in this group.</summary>
    public string ActionText => Group.Action switch
    {
        SuggestedAction.Review => "Review only",
        _ when IsSkipped => "Skipped, so nothing here will be removed",
        _ when RemovesEverything => $"Nothing kept: all {FileCount:N0} files will be removed ({RecoverableSizeText})",
        _ when SelectedCount == 0 => "Everything kept",
        _ => $"{SelectedCount:N0} to remove, {RecoverableSizeText} to recover"
    };

    /// <summary>Drops files that were removed. Returns false when the group no longer has anything to show.</summary>
    public bool RemovePaths(ISet<string> removedPaths)
    {
        foreach (var file in Files.Where(file => removedPaths.Contains(file.FullName)).ToList())
        {
            Files.Remove(file);
            Group.Items.Remove(file.Item);
        }

        OnPropertyChanged(nameof(FileCount));
        OnPropertyChanged(nameof(TotalBytes));
        OnPropertyChanged(nameof(TotalSizeText));
        RaiseTotalsChanged();

        // A duplicate group with one file left is no longer a duplicate.
        int minimum = Group.VerifyContentMatchesKeeper ? 2 : 1;
        return Files.Count >= minimum;
    }

    private void RaiseTotalsChanged()
    {
        OnPropertyChanged(nameof(RecoverableBytes));
        OnPropertyChanged(nameof(RecoverableSizeText));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(ActionText));
        OnPropertyChanged(nameof(RemovesEverything));
    }
}
