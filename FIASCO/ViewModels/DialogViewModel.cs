using System.Collections.ObjectModel;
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

    /// <summary>
    /// The answers of a choice question (<see cref="OpenChoice"/>), shown instead of the
    /// confirm and cancel buttons. Empty for a plain message or yes/no question.
    /// </summary>
    public ObservableCollection<DialogOption> Options { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoOptions))]
    private bool _hasOptions;

    public bool HasNoOptions => !HasOptions;

    /// <summary>The safe answer of a choice question: focused, and picked by Escape.</summary>
    public int DefaultIndex { get; private set; }

    /// <summary>The index of the answer picked in a choice question. Read after <see cref="Closed"/>.</summary>
    public int ChosenIndex { get; private set; }

    /// <summary>Raised when the user answers, so the dialog service can stop waiting.</summary>
    public event EventHandler? Closed;

    public void Open(string title, string message, DialogKind kind, string confirmText, string? cancelText, bool destructive)
    {
        Options.Clear();
        HasOptions = false;
        Title = title;
        Message = message;
        Kind = kind;
        ConfirmText = confirmText;
        CancelText = cancelText;
        IsDestructive = destructive;
        Result = false;
        IsOpen = true;
    }

    /// <summary>Opens a question with one button per answer (see <see cref="IDialogService.Choose"/>).</summary>
    public void OpenChoice(string title, string message, DialogKind kind, IReadOnlyList<string> options,
        int defaultIndex, int destructiveIndex)
    {
        Options.Clear();
        for (int i = 0; i < options.Count; i++)
            Options.Add(new DialogOption(i, options[i], isDefault: i == defaultIndex, isDestructive: i == destructiveIndex));

        HasOptions = true;
        DefaultIndex = defaultIndex;
        ChosenIndex = defaultIndex;
        Title = title;
        Message = message;
        Kind = kind;
        ConfirmText = "";
        CancelText = null;
        IsDestructive = false;
        Result = false;
        IsOpen = true;
    }

    [RelayCommand]
    private void Confirm() => Close(true);

    /// <summary>The cancel button, and Escape. With only an OK button, Escape just closes it.
    /// In a choice question, Escape picks the safe default answer.</summary>
    [RelayCommand]
    private void Cancel()
    {
        if (HasOptions)
            ChosenIndex = DefaultIndex;
        Close(false);
    }

    [RelayCommand]
    private void Choose(DialogOption? option)
    {
        if (!IsOpen || option is null)
            return;

        ChosenIndex = option.Index;
        Close(true);
    }

    private void Close(bool result)
    {
        if (!IsOpen)
            return;

        Result = result;
        IsOpen = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>One answer button in a choice question. Only one of the three looks applies.</summary>
public sealed class DialogOption
{
    public DialogOption(int index, string text, bool isDefault, bool isDestructive)
    {
        Index = index;
        Text = text;
        IsDestructive = isDestructive;
        IsDefault = isDefault && !isDestructive;
    }

    public int Index { get; }

    public string Text { get; }

    /// <summary>Green main button, focused when the pop-up opens.</summary>
    public bool IsDefault { get; }

    /// <summary>Red button, for answers that can't be undone.</summary>
    public bool IsDestructive { get; }

    /// <summary>Plain outlined button.</summary>
    public bool IsPlain => !IsDefault && !IsDestructive;
}
