using System.Windows.Controls;

namespace FIASCO.Views;

/// <summary>
/// The scan results page. Its DataContext is a <see cref="ViewModels.ScanViewModel"/>.
/// Everything is in the XAML and the view model, so this file stays empty.
/// </summary>
public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent();
    }
}
