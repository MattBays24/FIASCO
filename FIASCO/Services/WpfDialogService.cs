using System.Windows;
using System.Windows.Threading;
using FIASCO.ViewModels;
using Microsoft.Win32;

namespace FIASCO.Services;

/// <summary>
/// Shows pop-ups inside the Fiasco window (the <see cref="DialogViewModel"/> panel in
/// MainWindow), styled with the current theme, instead of the Windows message box.
/// The folder picker stays the standard Windows one, which people already know.
/// </summary>
public class WpfDialogService : IDialogService
{
    private readonly Window _owner;
    private readonly DialogViewModel _dialog;

    public WpfDialogService(Window owner, DialogViewModel dialog)
    {
        _owner = owner;
        _dialog = dialog;
    }

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false
        };

        return dialog.ShowDialog(_owner) == true ? dialog.FolderName : null;
    }

    public IReadOnlyList<string> PickFiles(string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Multiselect = true,
            CheckFileExists = true
        };

        return dialog.ShowDialog(_owner) == true ? dialog.FileNames : Array.Empty<string>();
    }

    public bool Confirm(string message, string title, DialogKind kind,
        string confirmText = "Yes", string cancelText = "No", bool destructive = false) =>
        Show(title, message, kind, confirmText, cancelText, destructive);

    public void ShowMessage(string message, string title, DialogKind kind) =>
        Show(title, message, kind, "OK", cancelText: null, destructive: false);

    public int Choose(string message, string title, DialogKind kind, IReadOnlyList<string> options,
        int defaultIndex, int destructiveIndex = -1)
    {
        if (options.Count == 0 || defaultIndex < 0 || defaultIndex >= options.Count)
            throw new ArgumentOutOfRangeException(nameof(defaultIndex));

        // The Windows message box can't label more than two answers, so if the in-app
        // pop-up can't be used, take the safe default rather than guess.
        if (_dialog.IsOpen || !_owner.IsLoaded)
            return defaultIndex;

        WaitFor(() => _dialog.OpenChoice(title, message, kind, options, defaultIndex, destructiveIndex));
        return _dialog.ChosenIndex;
    }

    /// <summary>
    /// Opens the in-app pop-up and waits for an answer, like MessageBox.Show does.
    /// The window keeps drawing and animating meanwhile: a DispatcherFrame runs the
    /// app's message loop until the pop-up closes, then this method returns.
    /// </summary>
    private bool Show(string title, string message, DialogKind kind, string confirmText, string? cancelText, bool destructive)
    {
        // Only one at a time. If one is somehow already open, fall back to Windows' own.
        if (_dialog.IsOpen || !_owner.IsLoaded)
            return ShowWindowsMessageBox(title, message, kind, cancelText != null);

        WaitFor(() => _dialog.Open(title, message, kind, confirmText, cancelText, destructive));
        return _dialog.Result;
    }

    /// <summary>Opens the pop-up with <paramref name="open"/> and runs the message loop until it closes.</summary>
    private void WaitFor(Action open)
    {
        var frame = new DispatcherFrame();

        void OnClosed(object? sender, EventArgs e) => frame.Continue = false;

        _dialog.Closed += OnClosed;
        _owner.Closed += OnClosed;

        try
        {
            open();
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            _dialog.Closed -= OnClosed;
            _owner.Closed -= OnClosed;
        }
    }

    private bool ShowWindowsMessageBox(string title, string message, DialogKind kind, bool askYesNo)
    {
        var image = kind switch
        {
            DialogKind.Question => MessageBoxImage.Question,
            DialogKind.Warning => MessageBoxImage.Warning,
            DialogKind.Error => MessageBoxImage.Error,
            _ => MessageBoxImage.Information
        };

        var result = MessageBox.Show(_owner, message, title, askYesNo ? MessageBoxButton.YesNo : MessageBoxButton.OK, image);
        return result is MessageBoxResult.Yes or MessageBoxResult.OK;
    }
}
