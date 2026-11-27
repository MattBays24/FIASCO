using CommunityToolkit.Mvvm.ComponentModel;
using FIASCO.Core.Modules;

namespace FIASCO.ViewModels;

/// <summary>One card in the module picker on the scan page.</summary>
public partial class ModuleOptionViewModel : ObservableObject
{
    public ModuleOptionViewModel(ModuleDescriptor descriptor, bool isSelected)
    {
        Descriptor = descriptor;
        _isSelected = isSelected && descriptor.IsAvailable;
    }

    public ModuleDescriptor Descriptor { get; }

    public string Name => Descriptor.Name;

    public string Description => Descriptor.Description;

    /// <summary>False for planned modules: their card is shown but can't be picked.</summary>
    public bool IsAvailable => Descriptor.IsAvailable;

    /// <summary>A Segoe MDL2 Assets glyph for the card.</summary>
    public string Icon => ModuleIcons.For(Descriptor.Id);

    /// <summary>How hard the module works the computer, 1 (very low) to 5 (very high).</summary>
    public int IntensityLevel => (int)Descriptor.Intensity;

    public string IntensityText => Descriptor.Intensity switch
    {
        ModuleIntensity.VeryLow => "Very low",
        ModuleIntensity.Low => "Low",
        ModuleIntensity.Moderate => "Moderate",
        ModuleIntensity.High => "High",
        _ => "Very high"
    };

    /// <summary>Why the module has its rating, in plain words. Shown by the "?" next to the meter.</summary>
    public string IntensityReason => Descriptor.IntensityReason;

    public string IntensityToolTip => $"Processing power needed: {IntensityText.ToLowerInvariant()}";

    /// <summary>
    /// "Light", "Medium" or "Heavy". The theme turns this into green, amber or red,
    /// so the meter matches whichever theme is on.
    /// </summary>
    public string IntensityTone => IntensityLevel switch
    {
        <= 2 => "Light",
        3 => "Medium",
        _ => "Heavy"
    };

    /// <summary>Five bars of rising height, lit up to the module's level, like a signal meter.</summary>
    public IReadOnlyList<IntensityBar> IntensityBars =>
        Enumerable.Range(1, 5)
            .Select(level => new IntensityBar(4 + level * 2, level <= IntensityLevel ? IntensityTone : "Off"))
            .ToList();

    public string BadgeText => IsAvailable ? (IsSelected ? "Selected" : "Click to add") : "Coming soon";

    // The toolkit generates a public IsSelected property that raises PropertyChanged.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BadgeText))]
    private bool _isSelected;
}

/// <summary>One bar of the intensity meter on a module card. Tone is "Off" for unlit bars.</summary>
public sealed record IntensityBar(double Height, string Tone);
