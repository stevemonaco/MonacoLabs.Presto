using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// The mail client's state. A message sits in one folder and the list shows the folder that is open, so filing a message, or
/// undoing it, only changes its <see cref="MailMessageViewModel.Folder"/> and <see cref="Messages"/> follows row by row.
/// </summary>
public sealed partial class InboxViewModel : ObservableObject
{
    private (MailMessageViewModel Message, MailFolder From)[] _lastMove = [];

    public InboxViewModel()
    {
        var now = DateTime.Now;
        // Every twentieth message starts in one of the other folders, so none opens empty.
        var mail = Datasets.CreateMail(now).Select((mail, i) =>
            new MailMessageViewModel(i, mail, now) { Folder = i % 20 == 19 ? Folders[1 + (i / 20 % (Folders.Count - 1))] : MailFolder.Inbox });
        Messages = new FilteredView<MailMessageViewModel>(
            new ObservableCollection<MailMessageViewModel>(mail), message => message.Folder == Folder, [nameof(MailMessageViewModel.Folder)]);
    }

    public static IReadOnlyList<MailFolder> Folders { get; } = Enum.GetValues<MailFolder>();

    /// <summary>The messages in <see cref="Folder"/>, newest first.</summary>
    public FilteredView<MailMessageViewModel> Messages { get; }

    /// <summary>Raised with the newest message of the folder that opens, so the list can start there.</summary>
    public Cue<MailMessageViewModel> FolderOpened { get; } = new();

    /// <summary>Raised when messages are filed, which <see cref="UndoCommand"/> takes back, or a reply is sent.</summary>
    public Cue<Notice> Noticed { get; } = new();

    /// <summary>The messages picked by their avatars, the last one picked at the end; while there are any, opening a message picks it instead.</summary>
    public ObservableCollection<MailMessageViewModel> Picked { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveLabel), nameof(SnoozeLabel))]
    public partial MailFolder Folder { get; set; }

    public string ArchiveLabel => Folder == MailFolder.Archive ? "To inbox" : "Archive";

    public string SnoozeLabel => Folder == MailFolder.Snoozed ? "To inbox" : "Snooze";

    /// <summary>The message in the reader, or null while only the list is open.</summary>
    [ObservableProperty]
    public partial MailMessageViewModel? Opened { get; private set; }

    /// <summary>Whether the reply to <see cref="Opened"/> is being written.</summary>
    [ObservableProperty]
    public partial bool IsReplying { get; set; }

    [ObservableProperty]
    public partial string Draft { get; set; } = "";

    partial void OnFolderChanged(MailFolder value)
    {
        Opened = null;
        Unpick();
        Messages.Refresh();
        if (Messages.Count > 0)
            FolderOpened.Raise(Messages[0]);
    }

    [RelayCommand]
    private void Open(MailMessageViewModel? message)
    {
        if (Picked.Count > 0)
            Pick(message);
        else
            Opened = message;
    }

    [RelayCommand]
    private void Close() => Opened = null;

    [RelayCommand]
    private void Reply()
    {
        Draft = "";
        IsReplying = true;
    }

    [RelayCommand]
    private void Discard() => IsReplying = false;

    [RelayCommand]
    private void Send()
    {
        IsReplying = false;
        Noticed.Raise(new Notice($"Reply sent to {Opened?.Mail.Sender}", CanUndo: false));
    }

    /// <summary>Opens <paramref name="folder"/>, or files the picked messages there.</summary>
    [RelayCommand]
    private void GoTo(MailFolder folder)
    {
        if (Picked.Count == 0)
            Folder = folder;
        else if (folder != Folder)
            Move(folder, [.. Picked]);
    }

    [RelayCommand]
    private void Pick(MailMessageViewModel? message)
    {
        if (message is null)
            return;
        MarkLastPicked(false);
        message.IsPicked = !message.IsPicked;
        if (message.IsPicked)
            Picked.Add(message);
        else
            Picked.Remove(message);
        MarkLastPicked(true);
    }

    [RelayCommand]
    private void Unpick()
    {
        MarkLastPicked(false);
        foreach (var message in Picked)
            message.IsPicked = false;
        Picked.Clear();
    }

    private void MarkLastPicked(bool value)
    {
        if (Picked is [.., var last])
            last.IsLastPicked = value;
    }

    [RelayCommand]
    private void ArchivePicked() => FileOrReturn(MailFolder.Archive, [.. Picked]);

    [RelayCommand]
    private void Archive(MailMessageViewModel message) => FileOrReturn(MailFolder.Archive, message);

    [RelayCommand]
    private void Snooze(MailMessageViewModel message) => FileOrReturn(MailFolder.Snoozed, message);

    // By the messages' own folder, as a swipe's command can run after another folder has opened.
    private void FileOrReturn(MailFolder folder, params MailMessageViewModel[] messages) =>
        Move(messages[0].Folder == folder ? MailFolder.Inbox : folder, messages);

    [RelayCommand]
    private void Undo()
    {
        foreach (var (message, from) in _lastMove)
            message.Folder = from;
        _lastMove = [];
    }

    /// <summary>Files <paramref name="messages"/> in <paramref name="to"/>, which <see cref="UndoCommand"/> takes back together.</summary>
    public void Move(MailFolder to, params MailMessageViewModel[] messages)
    {
        _lastMove = [.. messages.Select(message => (message, message.Folder))];
        if (messages.Contains(Opened))
            Opened = null;
        foreach (var message in messages)
        {
            message.Folder = to;
            if (message.IsPicked)
                Pick(message);
        }
        Noticed.Raise(new Notice($"{to}: {(messages is [var only] ? only.Mail.Subject : $"{messages.Length} messages")}", CanUndo: true));
    }

    /// <summary>One line for the toast, with an Undo when <paramref name="CanUndo"/>.</summary>
    public sealed record Notice(string Text, bool CanUndo);
}
