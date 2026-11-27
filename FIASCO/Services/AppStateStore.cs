using System.IO;
using System.Text.Json;

namespace FIASCO.Services;

/// <summary>
/// Everything Fiasco remembers between sessions. Add a property here to remember
/// something new; old saved files simply leave it at its default.
/// </summary>
public sealed class AppState
{
    public DateTime? LastScanTime { get; set; }

    public string? LastScanFolder { get; set; }

    public List<string> LastScanModules { get; set; } = new();

    public int LastScanFilesChecked { get; set; }

    /// <summary>The folder picked last time, so it's ready for the next scan.</summary>
    public string? LastFolder { get; set; }

    /// <summary>The modules ticked last time. Null means "never saved": use the defaults.</summary>
    public List<string>? SelectedModuleIds { get; set; }

    public long TotalBytesFreed { get; set; }

    public int TotalFilesRemoved { get; set; }

    public int ScanCount { get; set; }

    /// <summary>The colour mode picked in Settings: "Default", "Light" or "UltraDark" ("Standard" means Default).</summary>
    public string? Theme { get; set; }

    /// <summary>The colour scheme picked in Settings, such as "Meadow" or "Sunset".</summary>
    public string? ColorScheme { get; set; }

    /// <summary>The modules the home page's quick scan uses. Null until quick scan is set up.</summary>
    public List<string>? QuickScanModuleIds { get; set; }

    /// <summary>The folder quick scan always uses. Null means "ask each time".</summary>
    public string? QuickScanFolder { get; set; }
}

/// <summary>Loads and saves <see cref="AppState"/>. Swappable so view models can be tested without disk.</summary>
public interface IAppStateStore
{
    AppState Load();

    void Save(AppState state);
}

/// <summary>
/// Saves to %LOCALAPPDATA%\FIASCO\state.json (C:\Users\you\AppData\Local\FIASCO).
/// A missing or damaged file just means starting fresh; saving never crashes the app.
/// </summary>
public sealed class JsonAppStateStore : IAppStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public JsonAppStateStore(string? path = null)
    {
        Path = path ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FIASCO",
            "state.json");
    }

    public string Path { get; }

    public AppState Load()
    {
        try
        {
            if (File.Exists(Path))
                return JsonSerializer.Deserialize<AppState>(File.ReadAllText(Path), JsonOptions) ?? new AppState();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Damaged or locked: start fresh rather than fail to open.
        }

        return new AppState();
    }

    public void Save(AppState state)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);

            // Write to a temporary file first, then swap it in, so a crash mid-save
            // can never leave a half-written file behind.
            string temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(state, JsonOptions));
            File.Move(temp, Path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to save history isn't worth interrupting the user for.
        }
    }
}
