using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Services;

namespace FIASCO.ViewModels;

public enum AppPage
{
    Dashboard,
    Scan,
    Backup,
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
        Settings = new SettingsViewModel(store, state, QuickScan);
        UserFirstName = UserNameProvider.GetFirstName();

        NavItems = new ObservableCollection<NavItemViewModel>
        {
            new(AppPage.Dashboard, "Home", ""),          // Home
            new(AppPage.Scan, "Scan", ""),               // Search
            new(AppPage.Backup, "Backup & Sync", "", "Soon"), // Sync
            new(AppPage.Settings, "Settings", ""),       // Settings
        };

        UpdateActiveNavItem();
    }

    public ScanViewModel Scan { get; }

    /// <summary>The home page's quick scan button, its first-time setup, and its settings.</summary>
    public QuickScanViewModel QuickScan { get; }

    public SettingsViewModel Settings { get; }

    /// <summary>The sidebar entries, top to bottom.</summary>
    public ObservableCollection<NavItemViewModel> NavItems { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDashboardPage))]
    [NotifyPropertyChangedFor(nameof(IsScanPage))]
    [NotifyPropertyChangedFor(nameof(IsBackupPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    [NotifyPropertyChangedFor(nameof(CurrentPageTitle))]
    private AppPage _currentPage = AppPage.Dashboard;

    public bool IsDashboardPage => CurrentPage == AppPage.Dashboard;

    public bool IsScanPage => CurrentPage == AppPage.Scan;

    public bool IsBackupPage => CurrentPage == AppPage.Backup;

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
