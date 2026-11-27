using FIASCO.Core.Hashing;
using FIASCO.Core.Modules.Duplicates;
using FIASCO.Core.Modules.Installers;

namespace FIASCO.Core.Modules;

/// <summary>How much work a module makes your computer do, shown on its card.</summary>
public enum ModuleIntensity
{
    /// <summary>Only looks at names, sizes and dates.</summary>
    VeryLow = 1,

    /// <summary>Reads a little from a few files.</summary>
    Low = 2,

    /// <summary>Reads the start of many files.</summary>
    Moderate = 3,

    /// <summary>Reads whole files, possibly a lot of them.</summary>
    High = 4,

    /// <summary>Reads and compares everything in depth.</summary>
    VeryHigh = 5
}

/// <summary>
/// Describes a module the user can pick, and creates a fresh instance per scan.
/// IntensityReason explains the intensity rating in plain words (shown when you
/// hover the "?" next to the rating), so give every module its own.
/// A planned module has no factory yet: it is listed so the user can see
/// what's coming, but it can't be selected.
/// </summary>
public sealed record ModuleDescriptor(
    string Id,
    string Name,
    string Description,
    ModuleIntensity Intensity,
    string IntensityReason,
    Func<IScanModule>? Create)
{
    public bool IsAvailable => Create != null;

    public static ModuleDescriptor Planned(
        string id, string name, string description, ModuleIntensity intensity, string intensityReason) =>
        new(id, name, description, intensity, intensityReason, Create: null);
}

/// <summary>
/// A simple hard-coded list of modules. Loading plug-in DLLs can come later,
/// once the interface has settled. To make a planned module real, replace its
/// Planned(...) entry with one that has a factory.
/// </summary>
public static class ModuleRegistry
{
    public static IReadOnlyList<ModuleDescriptor> All { get; } = new[]
    {
        // Hashes every file that shares its size with another, end to end.
        new ModuleDescriptor(
            DuplicatesModule.ModuleId,
            "Duplicates",
            "Identical files anywhere in the folder. Keeps one copy of each.",
            ModuleIntensity.High,
            "High, because it has to read files to compare them. Files with a size no other file has are never opened. " +
            "Files that share a size are read at both ends, and if those match, read in full and checksummed. " +
            "Big matching files, like copies of videos, take the longest.",
            () => new DuplicatesModule(new FileHasher())),

        // Reads the details and the first few MB of each program it finds.
        new ModuleDescriptor(
            InstallersModule.ModuleId,
            "Installers",
            "Setup files (.exe, .msi, .msix, .iso) you may not need any more. Keeps the newest version.",
            ModuleIntensity.Moderate,
            "Moderate, because it opens programs to check them. For each .exe it reads the built-in details " +
            "and searches the first 4 MB for marks left by installer tools, never the whole file. " +
            ".msi and other installer types are recognised from their name alone, and protected folders are never opened.",
            () => new InstallersModule()),

        ModuleDescriptor.Planned(
            "large-files",
            "Large files",
            "Files above a size you choose, biggest first.",
            ModuleIntensity.VeryLow,
            "Very low, because it only needs each file's size, which comes with the folder listing. No file is opened."),

        ModuleDescriptor.Planned(
            "temp-files",
            "Temp and junk",
            "Temporary files, Office lock files and Thumbs.db.",
            ModuleIntensity.VeryLow,
            "Very low, because it goes by file names and where they are. No file is opened."),

        ModuleDescriptor.Planned(
            "empty-folders",
            "Empty folders",
            "Folders with nothing left in them.",
            ModuleIntensity.VeryLow,
            "Very low, because it only checks which folders the listing shows as empty. No file is opened."),

        ModuleDescriptor.Planned(
            "old-files",
            "Old files",
            "Files that haven't changed in months.",
            ModuleIntensity.VeryLow,
            "Very low, because it only compares each file's last-changed date, which comes with the folder listing."),
    };

    public static IEnumerable<ModuleDescriptor> Available => All.Where(module => module.IsAvailable);
}
