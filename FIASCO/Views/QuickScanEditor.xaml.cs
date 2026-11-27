using System.Windows.Controls;

namespace FIASCO.Views;

/// <summary>
/// The quick scan choices (modules and default folder). Its DataContext is the
/// <see cref="ViewModels.QuickScanViewModel"/>. Everything is in the XAML, so this file stays empty.
/// </summary>
public partial class QuickScanEditor : UserControl
{
    public QuickScanEditor()
    {
        InitializeComponent();
    }
}
