using System.Windows;
using System.Windows.Media;
using FIASCO.Core.Theming;

namespace FIASCO.Services;

/// <summary>The built-in colour families: each changes the accent and tints every background to match.</summary>
public enum ColorScheme
{
    Meadow,
    Lagoon,
    Twilight,
    Sunset,
    Blossom
}

/// <summary>
/// How light or dark the app is. Every colour scheme, built-in or custom, comes in all three.
/// (Not called ThemeMode because newer WPF versions have their own type with that name.)
/// </summary>
public enum ColorMode
{
    Default,
    Light,
    UltraDark
}

/// <summary>A few colours from one scheme and mode, for the little previews in Settings.</summary>
public sealed record ThemePreview(string Window, string Sidebar, string Panel, string Text, string Faint, string Accent);

/// <summary>
/// Switches the app's colours while it runs. Every colour in the app is a
/// {DynamicResource Brush.*}, so swapping the one colour dictionary repaints everything at once.
///
/// Built-in schemes each have a hand-tuned file per mode, Themes/Colors.{Scheme}.{Mode}.xaml.
/// Custom themes have no file: their colours are worked out by ThemePalette and built into a
/// dictionary here, with the same keys.
/// To add a built-in scheme: add its three Colors files, its name above, and its previews below.
/// </summary>
public static class ThemeService
{
    /// <summary>What <see cref="AppState.ColorScheme"/> starts with when the scheme is a custom one.</summary>
    public const string CustomPrefix = "Custom:";

    public static ColorMode CurrentMode { get; private set; } = ColorMode.Default;

    /// <summary>Reads a saved scheme name, falling back to Meadow (the original green) for anything unknown.</summary>
    public static ColorScheme ParseScheme(string? name) =>
        Enum.TryParse(name, ignoreCase: true, out ColorScheme scheme) && Enum.IsDefined(scheme) ? scheme : ColorScheme.Meadow;

    /// <summary>Reads a saved mode name. "Standard" is what the first version saved for Default.</summary>
    public static ColorMode ParseMode(string? name) =>
        Enum.TryParse(name, ignoreCase: true, out ColorMode mode) && Enum.IsDefined(mode) ? mode : ColorMode.Default;

    /// <summary>Switches to a built-in scheme.</summary>
    public static void Apply(ColorScheme scheme, ColorMode mode)
    {
        Install(new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/FIASCO;component/Themes/Colors.{scheme}.{mode}.xaml", UriKind.Absolute)
        }, mode);
    }

    /// <summary>Switches to a custom theme, building its colours from its accent and background.</summary>
    public static void Apply(CustomTheme theme, ColorMode mode)
    {
        var palette = CreatePalette(theme, mode);
        var colours = new ResourceDictionary();

        foreach (var (key, hex) in palette.Solids)
            colours[key] = Frozen(new SolidColorBrush(ToColor(hex)));

        // Same directions as the XAML files: the banner and logo run corner to corner,
        // the progress sweep left to right.
        foreach (var (key, stops) in palette.Gradients)
        {
            var brush = key == "Brush.ProgressSweep"
                ? new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }
                : new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            foreach (var (hex, offset) in stops)
                brush.GradientStops.Add(new GradientStop(ToColor(hex), offset));
            colours[key] = Frozen(brush);
        }

        Install(colours, mode);
    }

    /// <summary>The font used when none has been picked, or the picked one isn't installed.</summary>
    public const string DefaultFont = "Segoe UI";

    /// <summary>
    /// Changes the app's text font by replacing the Font.Body resource (Styles.xaml has the default).
    /// Set at the top level of the app's resources, so it wins over the merged default.
    /// </summary>
    public static void ApplyFont(string? family)
    {
        if (Application.Current is not { } app)
            return;

        string name = family is not null && IsFontInstalled(family) ? family : DefaultFont;
        app.Resources["Font.Body"] = new FontFamily(name);
    }

    /// <summary>Whether Windows has this font, so the font list only offers ones that will work.</summary>
    public static bool IsFontInstalled(string family) =>
        Fonts.SystemFontFamilies.Any(f => string.Equals(f.Source, family, StringComparison.OrdinalIgnoreCase));

    /// <summary>Raised after the colours change, for anything that draws itself in code.</summary>
    public static event EventHandler? ThemeChanged;

    public static ThemePreview GetPreview(ColorScheme scheme, ColorMode mode) => Previews[(scheme, mode)];

    public static ThemePreview GetPreview(CustomTheme theme, ColorMode mode)
    {
        var c = CreatePalette(theme, mode).Solids;
        return new(c["Brush.Window"], c["Brush.Sidebar"], c["Brush.Panel"], c["Brush.Text"], c["Brush.Border.Strong"], c["Brush.Accent"]);
    }

    private static ThemePalette CreatePalette(CustomTheme theme, ColorMode mode) =>
        ThemePalette.Create(
            ThemePalette.NormalizeHex(theme.Accent) ?? "#25B879",
            ThemePalette.NormalizeHex(theme.Background),
            (PaletteMode)(int)mode);

    private static void Install(ResourceDictionary colours, ColorMode mode)
    {
        if (Application.Current is not { } app)
            return;

        // Replace the colour dictionary (App.xaml loads it first), keeping its place,
        // so the styles merged after it still find their brushes. It's recognised by
        // holding Brush.Window, since a custom theme's dictionary has no file name.
        var dictionaries = app.Resources.MergedDictionaries;
        int index = -1;
        for (int i = 0; i < dictionaries.Count; i++)
        {
            if (dictionaries[i].Contains("Brush.Window"))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
            dictionaries[index] = colours;
        else
            dictionaries.Insert(0, colours);

        CurrentMode = mode;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    private static Color ToColor(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static T Frozen<T>(T brush) where T : Freezable
    {
        brush.Freeze();
        return brush;
    }

    // Window, sidebar, panel, text, faint lines, accent: copied from each Colors file.
    private static readonly Dictionary<(ColorScheme, ColorMode), ThemePreview> Previews = new()
    {
        [(ColorScheme.Meadow, ColorMode.Default)] = new("#171923", "#1C1F2B", "#202331", "#FFFFFF", "#596174", "#25B879"),
        [(ColorScheme.Meadow, ColorMode.Light)] = new("#F2F4F8", "#FFFFFF", "#FFFFFF", "#1B1F2A", "#A9B1BF", "#1FA56B"),
        [(ColorScheme.Meadow, ColorMode.UltraDark)] = new("#000000", "#07080A", "#0D0E12", "#F2F4F8", "#3A3E49", "#25B879"),
        [(ColorScheme.Lagoon, ColorMode.Default)] = new("#161D24", "#1B232C", "#1F2832", "#FFFFFF", "#576576", "#288AC5"),
        [(ColorScheme.Lagoon, ColorMode.Light)] = new("#F2F5F8", "#FFFFFF", "#FFFFFF", "#1A222B", "#A7B3C1", "#217DB2"),
        [(ColorScheme.Lagoon, ColorMode.UltraDark)] = new("#000000", "#07080A", "#0D0F12", "#F2F5F8", "#39414A", "#288AC5"),
        [(ColorScheme.Twilight, ColorMode.Default)] = new("#191624", "#1F1A2D", "#231E33", "#FFFFFF", "#5E5677", "#7D3DC9"),
        [(ColorScheme.Twilight, ColorMode.Light)] = new("#F3F1F9", "#FFFFFF", "#FFFFFF", "#1E192C", "#ADA7C1", "#7032BB"),
        [(ColorScheme.Twilight, ColorMode.UltraDark)] = new("#000000", "#08070A", "#0E0C12", "#F3F1F9", "#3D384A", "#7D3DC9"),
        [(ColorScheme.Sunset, ColorMode.Default)] = new("#221B19", "#29211E", "#2F2622", "#FFFFFF", "#71625C", "#C95C28"),
        [(ColorScheme.Sunset, ColorMode.Light)] = new("#F7F4F3", "#FFFFFF", "#FFFFFF", "#28201D", "#BCB1AC", "#B65122"),
        [(ColorScheme.Sunset, ColorMode.UltraDark)] = new("#000000", "#0A0807", "#110F0E", "#F7F4F3", "#473F3C", "#C95C28"),
        [(ColorScheme.Blossom, ColorMode.Default)] = new("#22181D", "#2A1E24", "#2F2228", "#FFFFFF", "#715C66", "#C5376D"),
        [(ColorScheme.Blossom, ColorMode.Light)] = new("#F7F3F5", "#FFFFFF", "#FFFFFF", "#281C22", "#BDABB4", "#B32F62"),
        [(ColorScheme.Blossom, ColorMode.UltraDark)] = new("#000000", "#0A0708", "#110E10", "#F7F3F5", "#473C42", "#C5376D"),
    };
}
