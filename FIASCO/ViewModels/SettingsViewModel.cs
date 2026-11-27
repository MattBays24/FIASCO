using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// The Settings page: the colour scheme and the mode (default, light, ultra dark), applied
/// at once and remembered (any scheme works with any mode), and the quick scan settings.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IAppStateStore _store;
    private readonly AppState _state;

    public SettingsViewModel(IAppStateStore store, AppState state, QuickScanViewModel quickScan)
    {
        _store = store;
        _state = state;
        QuickScan = quickScan;

        Modes = new ObservableCollection<ThemeChoiceViewModel>
        {
            new(ColorMode.Default, "Default", "The classic Fiasco look: deep, tinted darks."),
            new(ColorMode.Light, "Light", "Bright and clean, for well-lit rooms and daytime work."),
            new(ColorMode.UltraDark, "Ultra dark", "True black. Easy on the eyes at night and great on OLED screens."),
        };

        Schemes = new ObservableCollection<ThemeChoiceViewModel>
        {
            new(ColorScheme.Meadow, "Meadow", "Fresh spring green on blue-grey. The original."),
            new(ColorScheme.Lagoon, "Lagoon", "Cool, clear blues like still water."),
            new(ColorScheme.Twilight, "Twilight", "Dusky violet, the sky just after sundown."),
            new(ColorScheme.Sunset, "Sunset", "Glowing orange over warm charcoal."),
            new(ColorScheme.Blossom, "Blossom", "Soft cherry-blossom pink on plum."),
        };

        Apply(ThemeService.ParseScheme(_state.ColorScheme), ThemeService.ParseMode(_state.Theme));
    }

    /// <summary>The quick scan section: which modules, and an optional folder to always scan.</summary>
    public QuickScanViewModel QuickScan { get; }

    /// <summary>Default, light and ultra dark, previewed in the current scheme.</summary>
    public ObservableCollection<ThemeChoiceViewModel> Modes { get; }

    /// <summary>The colour schemes, previewed in the current mode.</summary>
    public ObservableCollection<ThemeChoiceViewModel> Schemes { get; }

    /// <summary>A mode card was clicked: switch to it and remember it.</summary>
    [RelayCommand]
    private void SelectMode(ThemeChoiceViewModel? choice)
    {
        if (choice?.Mode is ColorMode mode && mode != ThemeService.CurrentMode)
            ApplyAndSave(ThemeService.CurrentScheme, mode);
    }

    /// <summary>A scheme card was clicked: switch to it and remember it.</summary>
    [RelayCommand]
    private void SelectScheme(ThemeChoiceViewModel? choice)
    {
        if (choice?.Scheme is ColorScheme scheme && scheme != ThemeService.CurrentScheme)
            ApplyAndSave(scheme, ThemeService.CurrentMode);
    }

    private void ApplyAndSave(ColorScheme scheme, ColorMode mode)
    {
        Apply(scheme, mode);

        _state.ColorScheme = scheme.ToString();
        _state.Theme = mode.ToString();
        _store.Save(_state);
    }

    private void Apply(ColorScheme scheme, ColorMode mode)
    {
        ThemeService.Apply(scheme, mode);

        // Tick the chosen cards, and redraw the previews: mode cards show the
        // current scheme, scheme cards show the current mode.
        foreach (var choice in Modes)
        {
            choice.IsSelected = choice.Mode == mode;
            choice.Preview = ThemeService.GetPreview(scheme, choice.Mode!.Value);
        }

        foreach (var choice in Schemes)
        {
            choice.IsSelected = choice.Scheme == scheme;
            choice.Preview = ThemeService.GetPreview(choice.Scheme!.Value, mode);
        }
    }
}

/// <summary>
/// One card in Settings: either a mode or a colour scheme. The preview colours are
/// what you'd get by clicking it, so the card shows them whatever is on now.
/// </summary>
public partial class ThemeChoiceViewModel : ObservableObject
{
    public ThemeChoiceViewModel(ColorMode mode, string name, string description)
        : this(name, description)
    {
        Mode = mode;
    }

    public ThemeChoiceViewModel(ColorScheme scheme, string name, string description)
        : this(name, description)
    {
        Scheme = scheme;
    }

    private ThemeChoiceViewModel(string name, string description)
    {
        Name = name;
        Description = description;
    }

    /// <summary>Set on mode cards.</summary>
    public ColorMode? Mode { get; }

    /// <summary>Set on scheme cards.</summary>
    public ColorScheme? Scheme { get; }

    public string Name { get; }

    public string Description { get; }

    [ObservableProperty]
    private ThemePreview? _preview;

    [ObservableProperty]
    private bool _isSelected;
}
