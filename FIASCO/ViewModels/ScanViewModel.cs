using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Core.Actions;
using FIASCO.Core.Hashing;
using FIASCO.Core.Modules;
using FIASCO.Core.Scanning;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// Everything the scan pages show and do. There are two pages:
/// setup (pick a folder, tick modules, start) and results (progress, then
/// what was found and the remove buttons). IsShowingResults says which one is up.
/// It has no WPF types in it, so the logic can be read (and later tested)
/// without a window.
/// </summary>
public partial class ScanViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IAppStateStore _store;

    /// <summary>What's remembered between sessions: last scan, totals, folder and modules.</summary>
    private readonly AppState _state;

    /// <summary>The "every file in this group will be removed" warning shows once per scan.</summary>
    private bool _warnedAboutUntickedGroup;

    /// <summary>
    /// Set while a quick scan (or a scan started from another page, like Space explorer) runs:
    /// the words shown before the folder on the results page. Such a scan doesn't overwrite
    /// the scan page's own folder and ticked modules. Null for an ordinary scan.
    /// </summary>
    private string? _focusedScanLabel;

    /// <param name="state">
    /// The state already loaded by the window, so every page shares one copy and
    /// a save from one page never undoes another's. Loaded from the store if left out.
    /// </param>
    public ScanViewModel(IDialogService dialogs, IAppStateStore? store = null, AppState? state = null)
    {
        _dialogs = dialogs;
        _store = store ?? new JsonAppStateStore();
        _state = state ?? _store.Load();

        // Every module is shown. Planned ones can't be picked yet. Available ones start
        // as you left them last time, or all selected the first time Fiasco runs.
        Modules = new ObservableCollection<ModuleOptionViewModel>(
            ModuleRegistry.All.Select(module => new ModuleOptionViewModel(
                module,
                isSelected: _state.SelectedModuleIds?.Contains(module.Id) ?? true)));

        // The folder from last time, if it's still there.
        if (_state.LastFolder != null && Directory.Exists(_state.LastFolder))
        {
            _selectedFolder = _state.LastFolder;
            _statusText = "Ready to scan.";
        }

        foreach (var module in Modules)
        {
            module.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName != nameof(ModuleOptionViewModel.IsSelected))
                    return;

                OnPropertyChanged(nameof(SelectedModulesText));
                OnPropertyChanged(nameof(ScanHintText));
                ScanCommand.NotifyCanExecuteChanged();
                SelectAllModulesCommand.NotifyCanExecuteChanged();
                ClearModulesCommand.NotifyCanExecuteChanged();
            };
        }
    }

    public ObservableCollection<ModuleOptionViewModel> Modules { get; }

    /// <summary>Every group from every module, in one list. The totals are worked out from this.</summary>
    public ObservableCollection<ResultGroupViewModel> ResultGroups { get; } = new();

    /// <summary>The same groups, split into one section per module. The results list shows these.</summary>
    public ObservableCollection<ModuleResultViewModel> ModuleResults { get; } = new();

    public bool HasResults => ModuleResults.Count > 0;

    /// <summary>True when the last scan found at least one group that's still on screen.</summary>
    public bool HasGroups => ResultGroups.Count > 0;

    // ---- Which page, and what the results page shows -------------------

    /// <summary>False: the setup page. True: the results page.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectingModules))]
    private bool _isShowingResults;

    public bool IsSelectingModules => !IsShowingResults;

    /// <summary>True while the folder is being scanned (not while files are being removed).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowScanStopped))]
    private bool _isScanning;

    /// <summary>True once a scan has finished without being cancelled or failing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowScanStopped))]
    [NotifyPropertyChangedFor(nameof(ShowResultList))]
    [NotifyPropertyChangedFor(nameof(ShowNothingFound))]
    private bool _isScanFinished;

    /// <summary>The scan was cancelled or failed. The results page says so and offers Scan again.</summary>
    public bool ShowScanStopped => !IsScanning && !IsScanFinished;

    public bool ShowResultList => IsScanFinished && HasGroups;

    public bool ShowNothingFound => IsScanFinished && !HasGroups;

    /// <summary>The folder and modules of the last scan, shown under the results title.</summary>
    [ObservableProperty]
    private string _resultsSubtitle = "";

    /// <summary>How many files the last scan looked at, like "12,345".</summary>
    [ObservableProperty]
    private string _filesCheckedText = "";

    /// <summary>How long the last scan took, like "Took 4.2 s".</summary>
    [ObservableProperty]
    private string _scanStatsText = "";

    // ---- Sorting the results (the dropdown on the results page) --------

    public IReadOnlyList<string> SortOptions { get; } = new[]
    {
        "Most space to recover",
        "Largest groups",
        "Most files",
        "Order found",
    };

    [ObservableProperty]
    private string _selectedSort = "Most space to recover";

    partial void OnSelectedSortChanged(string value) => ApplySort();

    // ---- Shown on the home page ------------------------------------------

    private long _sessionBytesFreed;
    private int _sessionFilesRemoved;

    /// <summary>Like "1 of 6": modules you can use now, out of all that are listed.</summary>
    public string ModulesReadyText =>
        $"{Modules.Count(module => module.IsAvailable)} of {Modules.Count}";

    // These read from the saved state, so they survive closing the app.

    public string LastScanText => _state.LastScanTime is DateTime time
        ? time.Date == DateTime.Today ? $"Today at {time:HH:mm}"
        : time.Date == DateTime.Today.AddDays(-1) ? $"Yesterday at {time:HH:mm}"
        : $"{time:d MMM} at {time:HH:mm}"
        : "No scans yet";

    public string LastScanDetailText => _state.LastScanTime == null
        ? "Your scans will show up here"
        : $"{_state.LastScanFolder}  •  {_state.LastScanFilesChecked:N0} files";

    /// <summary>Space freed in every session so far.</summary>
    public string TotalFreedText => FileSizeFormatter.Format(_state.TotalBytesFreed);

    public string TotalFreedDetailText => _state.TotalFilesRemoved == 0
        ? "Nothing removed yet"
        : _sessionBytesFreed > 0
            ? $"{_state.TotalFilesRemoved:N0} files in total  •  {FileSizeFormatter.Format(_sessionBytesFreed)} this session"
            : $"{_state.TotalFilesRemoved:N0} files in total, across {_state.ScanCount:N0} scan(s)";

    public string SessionFreedText => FileSizeFormatter.Format(_sessionBytesFreed);

    public string SessionFilesRemovedText => _sessionFilesRemoved == 0
        ? "Nothing removed yet"
        : $"{_sessionFilesRemoved:N0} file(s) removed this session";

    private void RaiseHistoryChanged()
    {
        OnPropertyChanged(nameof(LastScanText));
        OnPropertyChanged(nameof(LastScanDetailText));
        OnPropertyChanged(nameof(TotalFreedText));
        OnPropertyChanged(nameof(TotalFreedDetailText));
        OnPropertyChanged(nameof(SessionFreedText));
        OnPropertyChanged(nameof(SessionFilesRemovedText));
    }

    // ---- State shown on the page ----------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedFolderText))]
    [NotifyPropertyChangedFor(nameof(HasFolder))]
    [NotifyPropertyChangedFor(nameof(ScanHintText))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    private string? _selectedFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(RecycleCommand))]
    [NotifyCanExecuteChangedFor(nameof(PermanentDeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectAllModulesCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearModulesCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanAgainCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = "Select a folder to begin.";

    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    private bool _isProgressIndeterminate;

    [ObservableProperty]
    private string _failedText = "Unreadable files: 0";

    public bool IsNotBusy => !IsBusy;

    public bool HasFolder => !string.IsNullOrWhiteSpace(SelectedFolder);

    private IEnumerable<ModuleOptionViewModel> SelectedModules =>
        Modules.Where(module => module.IsAvailable && module.IsSelected);

    /// <summary>Says what's missing before a scan can start, or nothing once it can.</summary>
    public string ScanHintText =>
        !HasFolder ? "Choose a folder to scan first."
        : !SelectedModules.Any() ? "Select at least one module."
        : "";

    public string SelectedModulesText
    {
        get
        {
            int selected = SelectedModules.Count();
            int available = Modules.Count(module => module.IsAvailable);
            return $"{selected} of {available} available module(s) selected";
        }
    }

    public string SelectedFolderText => SelectedFolder ?? "No folder chosen yet";

    // ---- Summary, worked out from the result groups ---------------------

    private long TotalBytes => ResultGroups.Sum(group => group.TotalBytes);

    private long RecoverableBytes => ResultGroups.Sum(group => group.RecoverableBytes);

    private int CandidateCount => ResultGroups.Sum(group => group.SelectedCount);

    public string TotalSizeText => FileSizeFormatter.Format(TotalBytes);

    public string RecoverableSizeText => FileSizeFormatter.Format(RecoverableBytes);

    public string RetainedSizeText => $"Space retained: {FileSizeFormatter.Format(TotalBytes - RecoverableBytes)}";

    public double RecoveryPercent => TotalBytes > 0 ? RecoverableBytes * 100.0 / TotalBytes : 0;

    public string RecoveryPercentText => $"{RecoveryPercent:N1}% recoverable";

    public string GroupCountText => $"Result groups: {ResultGroups.Count:N0}";

    public string CandidateCountText => $"{CandidateCount:N0} file(s) selected for removal";

    private void RefreshSummary()
    {
        OnPropertyChanged(nameof(TotalSizeText));
        OnPropertyChanged(nameof(RecoverableSizeText));
        OnPropertyChanged(nameof(RetainedSizeText));
        OnPropertyChanged(nameof(RecoveryPercent));
        OnPropertyChanged(nameof(RecoveryPercentText));
        OnPropertyChanged(nameof(GroupCountText));
        OnPropertyChanged(nameof(CandidateCountText));

        RecycleCommand.NotifyCanExecuteChanged();
        PermanentDeleteCommand.NotifyCanExecuteChanged();
    }

    // ---- Commands ---------------------------------------------------------

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private void SelectFolder()
    {
        string? folder = _dialogs.PickFolder("Select a folder to scan");

        if (folder == null)
            return;

        SelectedFolder = folder;
        StatusText = "Ready to scan.";
        ProgressValue = 0;
    }

    /// <summary>
    /// Chooses <paramref name="folder"/> as the folder to scan, as if picked with the folder
    /// button. Used by Space explorer's "Clean up". Does nothing while busy.
    /// </summary>
    public void UseFolder(string folder)
    {
        if (IsBusy)
            return;

        SelectedFolder = folder;
        StatusText = "Ready to scan.";
        ProgressValue = 0;
    }

    /// <summary>"Scan again" on the results page: back to the folder and module picker.</summary>
    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private void ScanAgain() => ReturnToSetup();

    /// <summary>Shows the setup page. Does nothing while a scan or removal is running.</summary>
    public void ReturnToSetup()
    {
        if (IsBusy)
            return;

        IsShowingResults = false;
    }

    /// <summary>
    /// The quick scan button: scans <paramref name="folder"/> with just these modules, showing
    /// the results page as usual. The scan page's own folder and ticked modules are put back
    /// afterwards, so a quick scan never changes them.
    /// </summary>
    public Task RunQuickScanAsync(string folder, IReadOnlyCollection<string> moduleIds) =>
        RunFocusedScanAsync(folder, moduleIds, "Quick scan");

    /// <summary>
    /// Scans <paramref name="folder"/> with just these modules, like a quick scan, with
    /// <paramref name="label"/> shown before the folder on the results page. Used by the quick
    /// scan button and by Space explorer's "Duplicates". The scan page's own folder and ticked
    /// modules are put back afterwards.
    /// </summary>
    public async Task RunFocusedScanAsync(string folder, IReadOnlyCollection<string> moduleIds, string label)
    {
        if (IsBusy)
            return;

        var previousModules = SelectedModules.Select(option => option.Descriptor.Id).ToList();
        string? previousFolder = SelectedFolder;

        foreach (var module in Modules)
            module.IsSelected = module.IsAvailable && moduleIds.Contains(module.Descriptor.Id);

        SelectedFolder = folder;
        _focusedScanLabel = label;

        try
        {
            if (ScanCommand.CanExecute(null))
                await ScanCommand.ExecuteAsync(null);
        }
        finally
        {
            _focusedScanLabel = null;

            foreach (var module in Modules)
                module.IsSelected = module.IsAvailable && previousModules.Contains(module.Descriptor.Id);

            SelectedFolder = previousFolder;
        }
    }

    private bool CanScan() => !IsBusy && HasFolder && SelectedModules.Any();

    private bool CanSelectAll() => !IsBusy && Modules.Any(module => module.IsAvailable && !module.IsSelected);

    private bool CanClear() => !IsBusy && SelectedModules.Any();

    [RelayCommand(CanExecute = nameof(CanSelectAll))]
    private void SelectAllModules()
    {
        foreach (var module in Modules.Where(module => module.IsAvailable))
            module.IsSelected = true;
    }

    [RelayCommand(CanExecute = nameof(CanClear))]
    private void ClearModules()
    {
        foreach (var module in Modules)
            module.IsSelected = false;
    }

    /// <summary>
    /// The toolkit makes ScanCommand from this method, plus ScanCancelCommand
    /// for the Cancel button, which cancels the token passed in here.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanScan), IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken ct)
    {
        // Only the selected modules take part in the scan.
        var modules = SelectedModules
            .Select(option => option.Descriptor.Create!())
            .ToList();

        // Remember the folder and modules for next time (a quick scan has its own).
        if (_focusedScanLabel == null)
        {
            _state.LastFolder = SelectedFolder;
            _state.SelectedModuleIds = SelectedModules.Select(option => option.Descriptor.Id).ToList();
            _store.Save(_state);
        }

        // Old results go, and the results page takes over straight away to show progress.
        ClearResults();
        _warnedAboutUntickedGroup = false;
        ResultsSubtitle = (_focusedScanLabel != null ? $"{_focusedScanLabel}  •  " : "")
            + $"{SelectedFolder}  •  {string.Join(", ", SelectedModules.Select(option => option.Name))}";
        ScanStatsText = "";
        FilesCheckedText = "";
        IsScanFinished = false;
        IsScanning = true;
        IsShowingResults = true;

        IsBusy = true;
        StatusText = "Listing files...";
        ProgressValue = 0;
        // The total isn't known until the folder has been listed, so the bar sweeps
        // from the start instead of sitting empty until the first update arrives.
        IsProgressIndeterminate = true;
        var stopwatch = Stopwatch.StartNew();

        // Progress<T> is created on the UI thread, so its callback runs there too.
        // The engine already limits how often it reports.
        var progress = new Progress<ScanProgress>(update =>
        {
            StatusText = update.Message;

            if (update.Percent is double percent)
            {
                IsProgressIndeterminate = false;
                ProgressValue = percent;
            }
            else
            {
                IsProgressIndeterminate = update.Stage != ScanStage.Complete;
            }
        });

        try
        {
            var report = await new ScanEngine().RunAsync(SelectedFolder!, modules, progress, ct);

            ShowResults(report);

            ProgressValue = 100;
            StatusText = $"Scan complete. Checked {report.FilesScanned:N0} files.";
            FilesCheckedText = $"{report.FilesScanned:N0}";
            ScanStatsText = $"Took {stopwatch.Elapsed.TotalSeconds:N1} s";
            _state.LastScanTime = DateTime.Now;
            _state.LastScanFolder = SelectedFolder;
            _state.LastScanModules = modules.Select(module => module.Name).ToList();
            _state.LastScanFilesChecked = report.FilesScanned;
            _state.ScanCount++;
            _store.Save(_state);
            RaiseHistoryChanged();
            IsScanFinished = true;
        }
        catch (OperationCanceledException)
        {
            ProgressValue = 0;
            StatusText = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            StatusText = $"Scan failed: {ex.Message}";
            _dialogs.ShowMessage($"The scan could not be completed.\n\n{ex.Message}", "Scan Failed", DialogKind.Error);
        }
        finally
        {
            IsProgressIndeterminate = false;
            IsScanning = false;
            IsBusy = false;
        }
    }

    private bool CanRemove() => !IsBusy && CandidateCount > 0;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private Task RecycleAsync() => RemoveSelectedAsync(RemoveMode.RecycleBin);

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private Task PermanentDeleteAsync() => RemoveSelectedAsync(RemoveMode.Permanent);

    // ---- Helpers ----------------------------------------------------------

    private void ClearResults()
    {
        ResultGroups.Clear();
        ModuleResults.Clear();
        RaiseResultsStateChanged();
        RefreshSummary();
    }

    private void RaiseResultsStateChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasGroups));
        OnPropertyChanged(nameof(ShowResultList));
        OnPropertyChanged(nameof(ShowNothingFound));
    }

    /// <summary>Puts each module's groups in the order picked in the sort dropdown.</summary>
    private void ApplySort()
    {
        Func<ResultGroupViewModel, IComparable> key = SelectedSort switch
        {
            "Largest groups" => group => -group.TotalBytes,
            "Most files" => group => -group.FileCount,
            "Order found" => group => group.GroupNumber,
            _ => group => -group.RecoverableBytes,
        };

        foreach (var module in ModuleResults)
        {
            var sorted = module.Groups.OrderBy(key).ThenBy(group => group.GroupNumber).ToList();

            // Move instead of clear-and-add, so the list doesn't flash.
            for (int index = 0; index < sorted.Count; index++)
            {
                int current = module.Groups.IndexOf(sorted[index]);
                if (current != index)
                    module.Groups.Move(current, index);
            }
        }
    }

    private void ShowResults(ScanReport report)
    {
        ResultGroups.Clear();
        ModuleResults.Clear();

        foreach (var result in report.Results)
        {
            // Group numbers start again at 1 in each module's section.
            int groupNumber = 0;
            var moduleGroups = new List<ResultGroupViewModel>();

            foreach (var group in result.Groups)
            {
                var groupViewModel = new ResultGroupViewModel(group, result.ModuleName, ++groupNumber);

                groupViewModel.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(ResultGroupViewModel.RecoverableBytes))
                        RefreshSummary();
                };

                groupViewModel.AllFilesUnticked += WarnAboutUntickedGroup;

                ResultGroups.Add(groupViewModel);
                moduleGroups.Add(groupViewModel);
            }

            ModuleResults.Add(new ModuleResultViewModel(result, moduleGroups));
        }

        ApplySort();
        RaiseResultsStateChanged();

        FailedText =
            $"Unreadable files: {report.FailedFiles:N0}  •  " +
            $"Unreadable folders: {report.FailedDirectories:N0}  •  " +
            $"Cloud-only files skipped: {report.SkippedCloudFiles:N0}";

        RefreshSummary();
    }

    /// <summary>
    /// Shown the first time in a scan that every file in a group is unticked,
    /// because that group will then be removed completely.
    /// </summary>
    private void WarnAboutUntickedGroup(ResultGroupViewModel group)
    {
        if (_warnedAboutUntickedGroup)
            return;

        _warnedAboutUntickedGroup = true;

        _dialogs.ShowMessage(
            $"You've unticked every file in \"{group.GroupTitle}\".\n\n" +
            "When you remove files, ALL of the files in this group will be removed, and no copy will be kept.\n\n" +
            "To leave a group alone instead, use its \"Skip group\" button.\n\n" +
            "This message won't show again until your next scan.",
            "Every file in this group will be removed",
            DialogKind.Warning);
    }

    private async Task RemoveSelectedAsync(RemoveMode mode)
    {
        int candidateCount = CandidateCount;
        bool permanent = mode == RemoveMode.Permanent;

        string method = permanent ? "permanently delete" : "move to the Windows Recycle Bin";

        string warning = permanent
            ? "\n\nWARNING: These files will not be sent to the Recycle Bin and may not be recoverable."
            : "\n\nYou can usually restore these files from the Windows Recycle Bin.";

        // Say so again when some groups will lose every file.
        int emptiedGroups = ResultGroups.Count(group => group.RemovesEverything);
        if (emptiedGroups > 0)
            warning += $"\n\nIn {emptiedGroups:N0} group(s) nothing is ticked, so every file in them will be removed.";

        bool confirmed = _dialogs.Confirm(
            $"Are you sure you want to {method} {candidateCount:N0} file(s)?\n\n" +
            $"Estimated space: {FileSizeFormatter.Format(RecoverableBytes)}" +
            warning,
            permanent ? "Confirm Permanent Deletion" : "Confirm Removal",
            permanent ? DialogKind.Warning : DialogKind.Question,
            confirmText: permanent ? "Delete permanently" : "Move to Recycle Bin",
            cancelText: "Cancel",
            destructive: permanent);

        if (!confirmed)
            return;

        var groups = ResultGroups.Select(group => group.Group).ToList();

        IsBusy = true;
        ProgressValue = 0;
        StatusText = permanent
            ? "Permanently deleting selected files..."
            : "Moving selected files to the Recycle Bin...";

        var progress = new Progress<(int Processed, int Total)>(update =>
        {
            if (update.Total > 0)
                ProgressValue = update.Processed * 100.0 / update.Total;
        });

        ActionResult result;

        try
        {
            result = await Task.Run(() =>
                new FileActionService(new FileHasher()).RemoveUnkeptItems(groups, mode, progress));
        }
        catch (Exception ex)
        {
            IsBusy = false;
            _dialogs.ShowMessage($"An unexpected error occurred during removal.\n\n{ex.Message}", "Removal Error", DialogKind.Error);
            return;
        }

        // Take removed files out of the list instead of rescanning the whole folder.
        var removed = new HashSet<string>(result.RemovedPaths, StringComparer.OrdinalIgnoreCase);

        foreach (var group in ResultGroups.ToList())
        {
            if (group.RemovePaths(removed))
                continue;

            ResultGroups.Remove(group);

            foreach (var module in ModuleResults)
                module.Groups.Remove(group);
        }

        StatusText = $"Removed {result.ProcessedCount:N0} file(s), freed {FileSizeFormatter.Format(result.BytesRecovered)}.";
        IsBusy = false;
        RefreshSummary();
        RaiseResultsStateChanged();

        _sessionBytesFreed += result.BytesRecovered;
        _sessionFilesRemoved += result.ProcessedCount;
        _state.TotalBytesFreed += result.BytesRecovered;
        _state.TotalFilesRemoved += result.ProcessedCount;
        _store.Save(_state);
        RaiseHistoryChanged();

        string message =
            $"Successfully removed: {result.ProcessedCount:N0}\n" +
            $"Failed: {result.FailedCount:N0}\n" +
            $"Skipped: {result.SkippedCount:N0}\n\n" +
            $"Space recovered: {FileSizeFormatter.Format(result.BytesRecovered)}";

        if (result.Errors.Count > 0)
        {
            message += "\n\nSome errors occurred:\n" + string.Join("\n", result.Errors.Take(5));

            if (result.Errors.Count > 5)
                message += $"\n...and {result.Errors.Count - 5} more.";
        }

        _dialogs.ShowMessage(
            message,
            "Removal Results",
            result.FailedCount > 0 ? DialogKind.Warning : DialogKind.Information);
    }
}
