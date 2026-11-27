using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// The pop-up drawn inside the Fiasco window, in place of the Windows message box.
/// <see cref="WpfDialogService"/> fills it in, opens it and waits for an answer.
/// </summary>
public partial class DialogViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _message = "";

    /// <summary>"Information", "Question", "Warning" or "Error": picks the icon and its colour.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Icon))]
    private DialogKind _kind;

    [ObservableProperty]
    private string _confirmText = "OK";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCancel))]
    private string? _cancelText;

    /// <summary>Red confirm button, for removals that can't be undone.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotDestructive))]
    private bool _isDestructive;

    public bool IsNotDestructive => !IsDestructive;

    public bool HasCancel => CancelText != null;

    /// <summary>A Segoe MDL2 Assets glyph for the kind of message.</summary>
    public string Icon => Kind switch
    {
        DialogKind.Question => "\uE9CE",  // Question mark
        DialogKind.Warning => "\uE7BA",   // Warning triangle
        DialogKind.Error => "\uEA39",     // Error badge
        _ => "\uE946"                     // Info
    };

    /// <summary>True if the user confirmed. Read after <see cref="Closed"/>.</summary>
    public bool Result { get; private set; }

    /// <summary>Raised when the user answers, so the dialog service can stop waiting.</summary>
    public event EventHandler? Closed;

    public void Open(string title, string message, DialogKind kind, string confirmText, string? cancelText, bool destructive)
    {
        Title = title;
        Message = message;
        Kind = kind;
        ConfirmText = confirmText;
        CancelText = cancelText;
        IsDestructive = destructive;
        Result = false;
        IsOpen = true;
    }

    [RelayCommand]
    private void Confirm() => Close(true);

    /// <summary>The cancel button, and Escape. With only an OK button, Escape just closes it.</summary>
    [RelayCommand]
    private void Cancel() => Close(false);

    private void Close(bool result)
    {
        if (!IsOpen)
            return;

        Result = result;
        IsOpen = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
