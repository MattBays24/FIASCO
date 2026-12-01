using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Core.Theming;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// The Settings page: the colour scheme (built-in or one you made) and the mode (default,
/// light, ultra dark), applied at once and remembered (any scheme works with any mode),
/// and the quick scan settings.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IAppStateStore _store;
    private readonly AppState _state;

    private ThemeChoiceViewModel _scheme;
    private ColorMode _mode;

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

        // The user's own themes go after the built-in ones, oldest first.
        _state.CustomThemes ??= new();
        foreach (var custom in _state.CustomThemes)
            Schemes.Add(new ThemeChoiceViewModel(custom));

        _scheme = FindSavedScheme(_state.ColorScheme);
        _mode = ThemeService.ParseMode(_state.Theme);
        Apply();

        // Text fonts that come with Windows. Only installed ones are offered (Segoe UI Variable is Windows 11 only).
        Fonts = new ObservableCollection<FontChoiceViewModel>(
            new[]
            {
                new FontChoiceViewModel(ThemeService.DefaultFont, "Segoe UI", "The Windows standard. The default."),
                new FontChoiceViewModel("Segoe UI Variable Text", "Segoe UI Variable", "The rounder Windows 11 version."),
                new FontChoiceViewModel("Bahnschrift", "Bahnschrift", "Narrow and technical, like road signs."),
                new FontChoiceViewModel("Calibri", "Calibri", "Soft and friendly, from Office."),
                new FontChoiceViewModel("Candara", "Candara", "Light and a little playful."),
                new FontChoiceViewModel("Verdana", "Verdana", "Wide and very easy to read."),
                new FontChoiceViewModel("Georgia", "Georgia", "A classic serif, like a book."),
                new FontChoiceViewModel("Cascadia Code", "Cascadia Code", "A coder's font, every letter the same width."),
            }.Where(f => ThemeService.IsFontInstalled(f.Family)));

        string savedFont = Fonts.Any(f => f.Family == _state.FontFamily) ? _state.FontFamily! : ThemeService.DefaultFont;
        ApplyFont(savedFont);
    }

    /// <summary>The text fonts to choose from.</summary>
    public ObservableCollection<FontChoiceViewModel> Fonts { get; }

    /// <summary>A font card was clicked: use it everywhere and remember it.</summary>
    [RelayCommand]
    private void SelectFont(FontChoiceViewModel? choice)
    {
        if (choice is null || choice.IsSelected)
            return;

        ApplyFont(choice.Family);
        _state.FontFamily = choice.Family == ThemeService.DefaultFont ? null : choice.Family;
        _store.Save(_state);
    }

    private void ApplyFont(string family)
    {
        ThemeService.ApplyFont(family);
        foreach (var font in Fonts)
            font.IsSelected = font.Family == family;
    }

    /// <summary>The quick scan section: which modules, and an optional folder to always scan.</summary>
    public QuickScanViewModel QuickScan { get; }

    /// <summary>The Locker section: how long an unlocked locker waits before locking itself.</summary>
    public LockerViewModel? Locker { get; init; }

    /// <summary>Default, light and ultra dark, previewed in the current scheme.</summary>
    public ObservableCollection<ThemeChoiceViewModel> Modes { get; }

    /// <summary>The built-in colour schemes then the user's own, previewed in the current mode.</summary>
    public ObservableCollection<ThemeChoiceViewModel> Schemes { get; }

    /// <summary>
    /// The editor for the custom theme in use. Null (hidden) until you press Create your own
    /// or Edit theme, and closed again by Done or by picking another scheme.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditCurrent))]
    private CustomThemeEditorViewModel? _editor;

    /// <summary>Shows the Edit theme button: a custom theme is in use and its editor is closed.</summary>
    public bool CanEditCurrent => _scheme.IsCustom && Editor is null;

    /// <summary>Whether the box for pasting a theme code is showing.</summary>
    [ObservableProperty]
    private bool _isImportOpen;

    /// <summary>What's pasted in the import box.</summary>
    [ObservableProperty]
    private string _importCode = "";

    /// <summary>Why the pasted code didn't work, or null.</summary>
    [ObservableProperty]
    private string? _importError;

    partial void OnImportCodeChanged(string value) => ImportError = null;

    /// <summary>Opens the editor on the custom theme in use.</summary>
    [RelayCommand]
    private void EditCustomTheme()
    {
        if (_scheme.Custom is { } theme)
            Editor = new CustomThemeEditorViewModel(theme, OnCustomThemeChanged, OnCustomThemeDeleted);
    }

    /// <summary>The editor's Done button. Everything is already saved, so this only hides it.</summary>
    [RelayCommand]
    private void CloseEditor() => Editor = null;

    [RelayCommand]
    private void ShowImport()
    {
        ImportCode = "";
        ImportError = null;
        IsImportOpen = true;
    }

    [RelayCommand]
    private void CancelImport() => IsImportOpen = false;

    /// <summary>Adds the theme from a pasted code as a new card and switches to it.</summary>
    [RelayCommand]
    private void ImportTheme()
    {
        if (!ThemeCode.TryDecode(ImportCode, out var data))
        {
            ImportError = "That isn't a Fiasco theme code. Codes start with FIASCO- and come from the Copy code button.";
            return;
        }

        var theme = new CustomTheme { Name = UniqueName(data.Name), Accent = data.Accent, Background = data.Background };
        _state.CustomThemes.Add(theme);
        var card = new ThemeChoiceViewModel(theme);
        Schemes.Add(card);

        IsImportOpen = false;
        _scheme = card;
        ApplyAndSave();
    }

    /// <summary>A mode card was clicked: switch to it and remember it.</summary>
    [RelayCommand]
    private void SelectMode(ThemeChoiceViewModel? choice)
    {
        if (choice?.Mode is ColorMode mode && mode != _mode)
        {
            _mode = mode;
            ApplyAndSave();
        }
    }

    /// <summary>A scheme card was clicked: switch to it and remember it.</summary>
    [RelayCommand]
    private void SelectScheme(ThemeChoiceViewModel? choice)
    {
        if (choice is not null && choice != _scheme)
        {
            _scheme = choice;
            ApplyAndSave();
        }
    }

    /// <summary>
    /// Makes a new custom theme, starting from the colours in use now so it's a small
    /// step from what you're looking at, and opens it in the editor.
    /// </summary>
    [RelayCommand]
    private void NewCustomTheme()
    {
        var theme = new CustomTheme
        {
            Name = UniqueName("My theme"),
            Accent = _scheme.Custom?.Accent ?? ThemeService.GetPreview(_scheme.Scheme!.Value, ColorMode.Default).Accent,
            Background = _scheme.Custom?.Background,
        };

        _state.CustomThemes.Add(theme);
        var card = new ThemeChoiceViewModel(theme);
        Schemes.Add(card);

        _scheme = card;
        ApplyAndSave();
        EditCustomTheme();
    }

    /// <summary>The editor changed the theme in use: update its card, repaint if the colours changed, and save.</summary>
    private void OnCustomThemeChanged(bool coloursChanged)
    {
        _scheme.RefreshName();
        if (coloursChanged)
        {
            ApplyAndSave();
        }
        else
        {
            _store.Save(_state);
        }
    }

    /// <summary>The editor's Delete button: forget the theme and go back to Meadow.</summary>
    private void OnCustomThemeDeleted()
    {
        if (_scheme.Custom is not { } theme)
            return;

        _state.CustomThemes.Remove(theme);
        Schemes.Remove(_scheme);
        _scheme = Schemes[0];
        ApplyAndSave();
    }

    private ThemeChoiceViewModel FindSavedScheme(string? saved)
    {
        if (saved?.StartsWith(ThemeService.CustomPrefix, StringComparison.OrdinalIgnoreCase) == true)
        {
            string id = saved.Substring(ThemeService.CustomPrefix.Length);
            var custom = Schemes.FirstOrDefault(s => s.Custom?.Id == id);
            if (custom is not null)
                return custom;
        }

        var scheme = ThemeService.ParseScheme(saved);
        return Schemes.First(s => s.Scheme == scheme);
    }

    private string UniqueName(string baseName)
    {
        var taken = new HashSet<string>(_state.CustomThemes.Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(baseName))
            return baseName;

        int n = 2;
        while (taken.Contains($"{baseName} {n}"))
            n++;
        return $"{baseName} {n}";
    }

    private void ApplyAndSave()
    {
        Apply();

        _state.ColorScheme = _scheme.Custom is { } custom
            ? ThemeService.CustomPrefix + custom.Id
            : _scheme.Scheme!.Value.ToString();
        _state.Theme = _mode.ToString();
        _store.Save(_state);
    }

    private void Apply()
    {
        if (_scheme.Custom is { } custom)
            ThemeService.Apply(custom, _mode);
        else
            ThemeService.Apply(_scheme.Scheme!.Value, _mode);

        // Tick the chosen cards, and redraw the previews: mode cards show the
        // current scheme, scheme cards show the current mode.
        foreach (var choice in Modes)
        {
            choice.IsSelected = choice.Mode == _mode;
            choice.Preview = PreviewOf(_scheme, choice.Mode!.Value);
        }

        foreach (var choice in Schemes)
        {
            choice.IsSelected = choice == _scheme;
            choice.Preview = PreviewOf(choice, _mode);
        }

        // Picking any other scheme closes the editor. It stays open (with what's typed in it)
        // while its own theme changes.
        if (Editor is not null && Editor.Theme != _scheme.Custom)
            Editor = null;
        OnPropertyChanged(nameof(CanEditCurrent));
    }

    private static ThemePreview PreviewOf(ThemeChoiceViewModel scheme, ColorMode mode) =>
        scheme.Custom is { } custom
            ? ThemeService.GetPreview(custom, mode)
            : ThemeService.GetPreview(scheme.Scheme!.Value, mode);
}

/// <summary>
/// One card in Settings: a mode, a built-in colour scheme, or a custom theme. The preview
/// colours are what you'd get by clicking it, so the card shows them whatever is on now.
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

    public ThemeChoiceViewModel(CustomTheme custom)
        : this(custom.Name, "Your own colours. Edit theme changes them.")
    {
        Custom = custom;
    }

    private ThemeChoiceViewModel(string name, string description)
    {
        _name = name;
        Description = description;
    }

    /// <summary>Set on mode cards.</summary>
    public ColorMode? Mode { get; }

    /// <summary>Set on built-in scheme cards.</summary>
    public ColorScheme? Scheme { get; }

    /// <summary>Set on the cards of themes the user made.</summary>
    public CustomTheme? Custom { get; }

    public bool IsCustom => Custom is not null;

    [ObservableProperty]
    private string _name;

    public string Description { get; }

    [ObservableProperty]
    private ThemePreview? _preview;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>A custom theme was renamed in the editor.</summary>
    public void RefreshName()
    {
        if (Custom is not null)
            Name = Custom.Name;
    }
}

/// <summary>One font card in Settings: its name written in that font, and a short description.</summary>
public partial class FontChoiceViewModel : ObservableObject
{
    public FontChoiceViewModel(string family, string name, string description)
    {
        Family = family;
        Name = name;
        Description = description;
    }

    /// <summary>The font's Windows name, used to draw the card and saved in AppState.FontFamily.</summary>
    public string Family { get; }

    public string Name { get; }

    public string Description { get; }

    [ObservableProperty]
    private bool _isSelected;
}
