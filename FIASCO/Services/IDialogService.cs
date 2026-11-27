namespace FIASCO.Services;

public enum DialogKind
{
    Information,
    Question,
    Warning,
    Error
}

/// <summary>
/// The pop-ups a view model needs, without it knowing about windows.
/// The app uses <see cref="WpfDialogService"/>; a test can pass a fake.
/// </summary>
public interface IDialogService
{
    /// <summary>Returns the chosen folder, or null if the user cancelled.</summary>
    string? PickFolder(string title);

    /// <summary>
    /// Asks a yes/no question. Returns true if the user picks <paramref name="confirmText"/>.
    /// Set <paramref name="destructive"/> to show the confirm button in red, for things that can't be undone.
    /// </summary>
    bool Confirm(string message, string title, DialogKind kind,
        string confirmText = "Yes", string cancelText = "No", bool destructive = false);

    void ShowMessage(string message, string title, DialogKind kind);
}
