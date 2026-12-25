using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Draggables;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A mail client over a virtualized list whose rows swipe, fold away, close up and come back on Undo, and whose avatars drag
/// messages to the folders. The view model holds no animation and no Avalonia type. A page at least 640 DIP wide shows the list
/// beside the reader, a narrower one puts the reader in its place; the avatar and subject fly between the two.
/// </summary>
public partial class InboxPage : ShowcasePage
{
    private Timer? _stalls;

    public InboxPage()
    {
        InitializeComponent();
        HowCode.Xaml = string.Join("\n\n", Snippets.InboxList, Snippets.InboxTools, Snippets.InboxMenu, Snippets.InboxTint,
            Snippets.InboxReader, Snippets.InboxFlight, Snippets.InboxReply);
        HowCode.CSharp = Snippets.InboxCarry;
    }

    private InboxViewModel Inbox => (InboxViewModel)DataContext!;

    protected override void OnAttached()
    {
        CarryAvatars();
        Busy.IsChecked = false;
        _stalls = Presto.CreateTimer(new TimerParams
        {
            Autoplay = false,
            Duration = 400,
            Loop = true,
            OnLoop = _ => UiThread.Freeze(TimeSpan.FromMilliseconds(250)),
        });
    }

    private void BusyChanged(object? sender, RoutedEventArgs e)
    {
        if (Busy.IsChecked == true)
            _stalls?.Restart();
        else
            _stalls?.Pause();
    }

    #region snippet InboxCarry
    // One for the whole list, so a recycled row needs none of its own.
    private void CarryAvatars() => PrestoAvalonia.CreateDraggable(Messages, new DraggableParams
    {
        Carry = new() { Source = pressed => pressed.FindAncestorOfType<Button>(includeSelf: true) is { Name: "Avatar" } avatar ? avatar : null },
        TouchHold = 350,
        DropGroup = "folders",
        CanDrop = (_, zone) => Folder(zone) != Inbox.Folder,
        OnDrop = drag => Inbox.Move(Folder(drag.Zone!), (MailMessageViewModel)drag.Item!),
    });

    private static MailFolder Folder(Control zone) => (MailFolder)zone.DataContext!;
    #endregion
}
