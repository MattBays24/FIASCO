using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Services;

namespace FIASCO.ViewModels;

public enum AppPage
{
    Dashboard,
    Scan,
    Space,
    Backup,
    Locker,
    Settings
}

/// <summary>The window's view model: which page is showing, the sidebar, and the page view models.</summary>
public partial class MainViewModel : ObservableObject
{
    public MainViewModel(IDialogService dialogs)
        : this(dialogs, new JsonAppStateStore())
    {
    }

    public MainViewModel(IDialogService dialogs, IAppStateStore store)
    {
        // One copy of what's remembered, shared by every page.
        AppState state = store.Load();

        Scan = new ScanViewModel(dialogs, store, state);
        QuickScan = new QuickScanViewModel(store, state, dialogs, Scan, showScanPage: () => CurrentPage = AppPage.Scan);
        Locker = new LockerViewModel(dialogs, store, state);
        Settings = new SettingsViewModel(store, state, QuickScan) { Locker = Locker };
        Backup = new BackupViewModel(dialogs);
        Space = new SpaceExplorerViewModel(dialogs,
            findDuplicates: FindDuplicatesIn,
            cleanUp: CleanUpIn,
            isScanBusy: () => Scan.IsBusy);
        Scan.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ScanViewModel.IsBusy))
                Space.NotifyScanBusyChanged();
        };
        UserFirstName = UserNameProvider.GetFirstName();

        NavItems = new ObservableCollection<NavItemViewModel>
        {
            new(AppPage.Dashboard, "Home", ""),          // Home
            new(AppPage.Scan, "Scan", ""),               // Search
            new(AppPage.Space, "Space explorer", ""),  // Hard drive
            new(AppPage.Backup, "Backup & Sync", ""),    // Sync
            new(AppPage.Locker, "Locker", ""),     // Lock
            new(AppPage.Settings, "Settings", ""),       // Settings
        };

        UpdateActiveNavItem();
    }

    public ScanViewModel Scan { get; }

    /// <summary>The home page's quick scan button, its first-time setup, and its settings.</summary>
    public QuickScanViewModel QuickScan { get; }

    public SettingsViewModel Settings { get; }

    /// <summary>The Locker page: folders of encrypted files that only a password opens.</summary>
    public LockerViewModel Locker { get; }

    /// <summary>The Backup &amp; Sync page: backup jobs, their preview and copying. Jobs are saved in backup-jobs.json.</summary>
    public BackupViewModel Backup { get; }

    /// <summary>The Space explorer page: a map of what's using disk space, with links into Scan.</summary>
    public SpaceExplorerViewModel Space { get; }

    /// <summary>The sidebar entries, top to bottom.</summary>
    public ObservableCollection<NavItemViewModel> NavItems { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDashboardPage))]
    [NotifyPropertyChangedFor(nameof(IsScanPage))]
    [NotifyPropertyChangedFor(nameof(IsSpacePage))]
    [NotifyPropertyChangedFor(nameof(IsBackupPage))]
    [NotifyPropertyChangedFor(nameof(IsLockerPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    [NotifyPropertyChangedFor(nameof(CurrentPageTitle))]
    private AppPage _currentPage = AppPage.Dashboard;

    public bool IsDashboardPage => CurrentPage == AppPage.Dashboard;

    public bool IsScanPage => CurrentPage == AppPage.Scan;

    public bool IsSpacePage => CurrentPage == AppPage.Space;

    public bool IsBackupPage => CurrentPage == AppPage.Backup;

    public bool IsLockerPage => CurrentPage == AppPage.Locker;

    public bool IsSettingsPage => CurrentPage == AppPage.Settings;

    /// <summary>The page's name, shown faintly in the top bar.</summary>
    public string CurrentPageTitle => NavItems.FirstOrDefault(item => item.Page == CurrentPage)?.Title ?? "";

    /// <summary>The first name of whoever is signed in to Windows, or "" if it can't be found.</summary>
    public string UserFirstName { get; }

    /// <summary>"Good evening, Matt" and so on, for the home page.</summary>
    public string Greeting
    {
        get
        {
            string greeting = DateTime.Now.Hour switch
            {
                < 12 => "Good morning",
                < 18 => "Good afternoon",
                _ => "Good evening"
            };

            return string.IsNullOrEmpty(UserFirstName) ? greeting : $"{greeting}, {UserFirstName}";
        }
    }

    // The toolkit calls this after CurrentPage changes.
    partial void OnCurrentPageChanged(AppPage value) => UpdateActiveNavItem();

    private void UpdateActiveNavItem()
    {
        foreach (var item in NavItems)
            item.IsActive = item.Page == CurrentPage;
    }

    /// <summary>Used by the sidebar: the button passes its page.</summary>
    [RelayCommand]
    private void Navigate(AppPage page) => CurrentPage = page;

    [RelayCommand]
    private void ShowDashboard() => CurrentPage = AppPage.Dashboard;

    [RelayCommand]
    private void ShowScan() => CurrentPage = AppPage.Scan;

    [RelayCommand]
    private void ShowBackup() => CurrentPage = AppPage.Backup;

    [RelayCommand]
    private void ShowSpace() => CurrentPage = AppPage.Space;

    /// <summary>Space explorer's "Duplicates" button: scans that folder for duplicates and shows the results.</summary>
    private async void FindDuplicatesIn(string folder)
    {
        if (Scan.IsBusy)
            return;

        CurrentPage = AppPage.Scan;
        await Scan.RunFocusedScanAsync(folder, new[] { FIASCO.Core.Modules.Duplicates.DuplicatesModule.ModuleId }, "From Space explorer");
    }

    /// <summary>Space explorer's "Clean up" button: the scan setup page with that folder already chosen.</summary>
    private void CleanUpIn(string folder)
    {
        if (Scan.IsBusy)
            return;

        Scan.UseFolder(folder);
        StartNewScan();
    }

    [RelayCommand]
    private void ShowSettings() => CurrentPage = AppPage.Settings;

    /// <summary>"Start a scan" on the home page: opens module selection, not old results.</summary>
    [RelayCommand]
    private void StartNewScan()
    {
        Scan.ReturnToSetup();
        CurrentPage = AppPage.Scan;
    }

    /// <summary>A module card on the home page: opens the scan page with just that module picked.</summary>
    [RelayCommand]
    private void OpenModule(ModuleOptionViewModel? module)
    {
        if (module is { IsAvailable: true } && !Scan.IsBusy)
        {
            foreach (var option in Scan.Modules)
                option.IsSelected = option == module;
        }

        StartNewScan();
    }
}
