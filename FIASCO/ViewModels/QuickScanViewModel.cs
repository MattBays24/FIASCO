using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Core.Modules;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// The "Quick scan" button on the home page: one click scans with the user's favourite modules.
///
/// The first click opens a short setup (which modules, and optionally a folder to always scan).
/// After that each click asks for a folder, or goes straight to the default folder if one is set.
/// The same settings can be changed later on the Settings page, which saves as you go.
/// </summary>
public partial class QuickScanViewModel : ObservableObject
{
    private readonly IAppStateStore _store;
    private readonly AppState _state;
    private readonly IDialogService _dialogs;
    private readonly ScanViewModel _scan;
    private readonly Action _showScanPage;

    public QuickScanViewModel(IAppStateStore store, AppState state, IDialogService dialogs, ScanViewModel scan, Action showScanPage)
    {
        _store = store;
        _state = state;
        _dialogs = dialogs;
        _scan = scan;
        _showScanPage = showScanPage;

        // Only modules that exist can be picked. Planned ones join this list once they're built.
        Modules = new ObservableCollection<QuickScanModuleOption>(
            ModuleRegistry.All
                .Where(module => module.IsAvailable)
                .Select(module => new QuickScanModuleOption(module)));

        foreach (var module in Modules)
            module.PropertyChanged += (_, _) => OnModulesChanged();

        LoadFromState();
    }

    public ObservableCollection<QuickScanModuleOption> Modules { get; }

    /// <summary>True once quick scan has been set up (on first use or in Settings).</summary>
    public bool IsConfigured => _state.QuickScanModuleIds != null;

    /// <summary>The first-time setup panel is showing over the window.</summary>
    [ObservableProperty]
    private bool _isSetupOpen;

    /// <summary>The folder quick scan always uses, or null to ask each time.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultFolder))]
    [NotifyPropertyChangedFor(nameof(DefaultFolderText))]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private string? _defaultFolder;

    public bool HasDefaultFolder => !string.IsNullOrEmpty(DefaultFolder);

    public string DefaultFolderText => DefaultFolder ?? "None: you'll pick a folder each time";

    public bool HasNoModules => !Modules.Any(module => module.IsSelected);

    /// <summary>Under the home page button: what a click will do.</summary>
    public string Summary
    {
        get
        {
            if (!IsConfigured)
                return "Set it up on first click";

            string modules = string.Join(", ", Modules.Where(module => module.IsSelected).Select(module => module.Name));
            return HasDefaultFolder ? $"{modules} in {FolderName(DefaultFolder!)}" : modules;
        }
    }

    /// <summary>"Downloads" for C:\\Users\\you\\Downloads; the whole path for a drive like D:\\.</summary>
    private static string FolderName(string path)
    {
        string name = Path.GetFileName(path.TrimEnd('\\', '/'));
        return name.Length > 0 ? name : path;
    }

    // ---- The home page button ------------------------------------------------

    [RelayCommand]
    private async Task QuickScanAsync()
    {
        if (_scan.IsBusy)
        {
            _dialogs.ShowMessage("A scan is already running. Wait for it to finish, then try again.",
                "Quick scan", DialogKind.Information);
            return;
        }

        if (!IsConfigured)
        {
            OpenSetup();
            return;
        }

        await RunAsync();
    }

    private async Task RunAsync()
    {
        string? folder = DefaultFolder;

        if (folder != null && !Directory.Exists(folder))
        {
            _dialogs.ShowMessage($"Your quick scan folder can't be found any more:\n\n{folder}\n\nPick a folder for this scan. You can change the default in Settings.",
                "Quick scan", DialogKind.Warning);
            folder = null;
        }

        folder ??= _dialogs.PickFolder("Choose a folder to quick scan");
        if (folder == null)
            return;

        // The saved list, so a half-finished edit in Settings (nothing ticked) can't break it.
        var moduleIds = _state.QuickScanModuleIds ?? new List<string>();

        _showScanPage();
        await _scan.RunQuickScanAsync(folder, moduleIds);
    }

    // ---- First-time setup ------------------------------------------------------

    private void OpenSetup()
    {
        LoadFromState();
        IsSetupOpen = true;
    }

    /// <summary>"Save and scan" on the setup panel.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveSetup))]
    private async Task SaveSetupAsync()
    {
        if (HasNoModules)
            return;

        IsSetupOpen = false;
        Save();
        await RunAsync();
    }

    private bool CanSaveSetup() => !HasNoModules;

    [RelayCommand]
    private void CancelSetup()
    {
        IsSetupOpen = false;
        LoadFromState();
    }

    // ---- Default folder (setup panel and Settings) ------------------------------

    [RelayCommand]
    private void ChooseDefaultFolder()
    {
        string? folder = _dialogs.PickFolder("Choose a folder for quick scan to always use");
        if (folder == null)
            return;

        DefaultFolder = folder;
        SaveIfEditingInSettings();
    }

    [RelayCommand]
    private void ClearDefaultFolder()
    {
        DefaultFolder = null;
        SaveIfEditingInSettings();
    }

    // ---- Keeping the saved settings in step -----------------------------------

    private bool _loading;

    private void OnModulesChanged()
    {
        OnPropertyChanged(nameof(HasNoModules));
        OnPropertyChanged(nameof(Summary));
        SaveSetupCommand.NotifyCanExecuteChanged();
        SaveIfEditingInSettings();
    }

    /// <summary>
    /// Settings saves straight away. The setup panel waits for "Save and scan".
    /// Nothing is saved with no modules ticked, so quick scan always has something to run.
    /// </summary>
    private void SaveIfEditingInSettings()
    {
        if (_loading || IsSetupOpen || HasNoModules)
            return;

        Save();
    }

    private void Save()
    {
        _state.QuickScanModuleIds = Modules.Where(module => module.IsSelected).Select(module => module.Descriptor.Id).ToList();
        _state.QuickScanFolder = DefaultFolder;
        _store.Save(_state);

        OnPropertyChanged(nameof(IsConfigured));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>
    /// Shows the saved settings. Before quick scan is set up, the modules start as
    /// whatever is ticked on the scan page, as a sensible first guess.
    /// </summary>
    private void LoadFromState()
    {
        _loading = true;

        var ids = _state.QuickScanModuleIds
                  ?? _scan.Modules.Where(module => module.IsSelected).Select(module => module.Descriptor.Id).ToList();

        foreach (var module in Modules)
            module.IsSelected = ids.Contains(module.Descriptor.Id);

        DefaultFolder = _state.QuickScanFolder;

        _loading = false;
        OnPropertyChanged(nameof(HasNoModules));
        OnPropertyChanged(nameof(Summary));
    }
}

/// <summary>One tick box in the quick scan module list.</summary>
public partial class QuickScanModuleOption : ObservableObject
{
    public QuickScanModuleOption(ModuleDescriptor descriptor)
    {
        Descriptor = descriptor;
    }

    public ModuleDescriptor Descriptor { get; }

    public string Name => Descriptor.Name;

    public string Icon => ModuleIcons.For(Descriptor.Id);

    [ObservableProperty]
    private bool _isSelected;
}
