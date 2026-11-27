using System.Windows.Controls;

namespace FIASCO.Views;

/// <summary>
/// The scan page. Its DataContext is a <see cref="ViewModels.ScanViewModel"/>,
/// set by MainWindow, so this file stays empty.
/// </summary>
public partial class ScanView : UserControl
{
    public ScanView()
    {
        InitializeComponent();
    }
}
