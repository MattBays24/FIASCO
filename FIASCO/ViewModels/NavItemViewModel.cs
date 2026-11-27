using CommunityToolkit.Mvvm.ComponentModel;

namespace FIASCO.ViewModels;

/// <summary>One entry in the sidebar. IsActive lights it up for the page that's showing.</summary>
public partial class NavItemViewModel : ObservableObject
{
    public NavItemViewModel(AppPage page, string title, string icon, string? badge = null)
    {
        Page = page;
        Title = title;
        Icon = icon;
        Badge = badge;
    }

    public AppPage Page { get; }

    public string Title { get; }

    /// <summary>A Segoe MDL2 Assets glyph.</summary>
    public string Icon { get; }

    /// <summary>A small label after the title, like "Soon". Null for none.</summary>
    public string? Badge { get; }

    public bool HasBadge => Badge != null;

    [ObservableProperty]
    private bool _isActive;
}
