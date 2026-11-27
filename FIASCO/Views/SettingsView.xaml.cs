using System.Windows.Controls;

namespace FIASCO.Views;

/// <summary>
/// The Settings page. Its DataContext is the <see cref="ViewModels.SettingsViewModel"/>.
/// Everything is in the XAML and the view model, so this file stays empty.
/// </summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }
}
