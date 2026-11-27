using System.Windows.Controls;

namespace FIASCO.Views;

/// <summary>
/// The home page. Its DataContext is the <see cref="ViewModels.MainViewModel"/>.
/// Everything is in the XAML and the view model, so this file stays empty.
/// </summary>
public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
    }
}
