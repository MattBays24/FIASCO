using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using FIASCO.Services;
using FIASCO.ViewModels;

namespace FIASCO;

/// <summary>
/// The window wires up its view model and runs its own top bar (Fiasco draws the
/// title bar itself so it matches the theme). Everything the pages do lives in
/// <see cref="MainViewModel"/> and the page view models, reached through bindings.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Pop-ups are drawn inside the window (the DialogLayer panel), not by Windows.
        var dialog = new DialogViewModel();
        DialogLayer.DataContext = dialog;
        dialog.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DialogViewModel.IsOpen) && dialog.IsOpen)
                FocusDialogButton(dialog);
        };

        DataContext = new MainViewModel(new WpfDialogService(this, dialog));

        SourceInitialized += (_, _) => UseRoundedCorners();
        StateChanged += (_, _) => UpdateForWindowState();
        UpdateForWindowState();
    }

    /// <summary>
    /// Puts keyboard focus on the pop-up's main button, so Enter answers it and Escape cancels.
    /// For a red "delete" question the safe Cancel button gets focus instead.
    /// </summary>
    private void FocusDialogButton(DialogViewModel dialog)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (dialog.HasOptions)
            {
                // A choice question: focus the safe default answer (the green button).
                if (FindDefaultOption(DialogOptionsList) is { } button)
                    button.Focus();
                else
                    DialogLayer.Focus();
            }
            else if (dialog.IsDestructive)
                DialogLayer.Focus();
            else
                DialogConfirmButton.Focus();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>The visible button tagged "Default" in a choice question's answers.</summary>
    private static System.Windows.Controls.Button? FindDefaultOption(DependencyObject parent)
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is System.Windows.Controls.Button { Tag: "Default", IsVisible: true } button)
                return button;
            if (FindDefaultOption(child) is { } found)
                return found;
        }
        return null;
    }

    // ---- Top bar buttons ---------------------------------------------------

    private void OnMinimiseClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximiseClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    /// <summary>
    /// A maximised window hangs a few pixels off every edge of the screen, which would
    /// cut off the top bar, so pad it back in. Also swaps the maximise/restore icon.
    /// </summary>
    private void UpdateForWindowState()
    {
        bool maximised = WindowState == WindowState.Maximized;

        WindowFrame.Margin = maximised ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
        WindowFrame.BorderThickness = maximised ? new Thickness(0) : new Thickness(1);

        MaximiseButton.Content = maximised ? "\uE923" : "\uE922";
        MaximiseButton.ToolTip = maximised ? "Restore" : "Maximise";
    }

    // ---- Windows 11 rounded corners ----------------------------------------

    private const int DwmWindowCornerPreference = 33;
    private const int DwmCornerRound = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Asks Windows 11 to round the window's corners. Older Windows ignores it.</summary>
    private void UseRoundedCorners()
    {
        try
        {
            int preference = DwmCornerRound;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, DwmWindowCornerPreference, ref preference, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Not available on this version of Windows: square corners are fine.
        }
    }
}
