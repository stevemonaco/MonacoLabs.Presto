using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
    private readonly Dictionary<Border, Draggable> _drags = [];
    private Timer? _stalls;

    public InboxPage()
    {
        InitializeComponent();
        HowCode.Xaml = string.Join("\n\n", Snippets.InboxList, Snippets.InboxTools, Snippets.InboxMenu, Snippets.InboxDrag,
            Snippets.InboxReader, Snippets.InboxFlight, Snippets.InboxReply);
        HowCode.CSharp = Snippets.InboxCarry;
    }

    private InboxViewModel Inbox => (InboxViewModel)DataContext!;

    protected override void OnAttached()
    {
        // The scope reverted the draggables of the page's last visit.
        _drags.Clear();
        Carried.Children.Clear();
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
        if (Busy.IsChecked == true) _stalls?.Restart();
        else _stalls?.Pause();
    }

    #region snippet InboxCarry
    // The grip belongs to the container's template, so its draggable outlives every message the container shows.
    private void GripAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var grip = (Border)sender!;
        if (_drags.ContainsKey(grip)) return;

        // Dragged in place of the grip, which the list would clip and scroll back into view as it lands.
        var carried = new ContentControl { IsVisible = false };
        Carried.Children.Add(carried);
        Animation? fade = null;
        Scope.Execute(_ => _drags[grip] = PrestoAvalonia.CreateDraggable(carried, new DraggableParams
        {
            Trigger = grip,
            TouchHold = 350,
            MaxVelocity = 0,
            DropGroup = "folders",
            CanDrop = (_, zone) => Folder(zone) != Inbox.Folder,
            OnGrab = _ =>
            {
                fade?.Revert();
                fade = null;
            },
            OnDrag = _ => Lift(grip, carried),
            OnSettle = drag => carried.IsVisible = (drag.X, drag.Y) != (0, 0),
            OnDrop = drag =>
            {
                var folder = Folder(drag.Zone!);
                PutBack(drag, carried);
                Inbox.Move(folder, (MailMessageViewModel)carried.Content!);
            },
            // Faded where it was let go: a spring home would aim at a row the list may have scrolled or recycled.
            OnDropMiss = drag => Scope.Execute(_ => fade = carried.Animate(new()
            {
                ["Opacity"] = 0,
                Duration = Recipes.Tokens.Short,
                OnComplete = faded =>
                {
                    fade = null;
                    PutBack(drag, carried);
                    faded.Revert();
                },
            })),
        }));
        // A recycled container detaches on its way to its next message.
        grip.DetachedFromVisualTree += (_, _) => PutBack(_drags[grip], carried);
    }

    private void GripTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source == sender) Inbox.PickCommand.Execute(((Border)sender!).DataContext);
    }

    private void Lift(Border grip, ContentControl carried)
    {
        if (carried.IsVisible) return;
        var at = grip.TranslatePoint(default, Carried)!.Value;
        Canvas.SetLeft(carried, at.X);
        Canvas.SetTop(carried, at.Y);
        carried.Content = grip.DataContext;
        carried.IsVisible = true;
    }

    private static void PutBack(Draggable drag, ContentControl carried)
    {
        drag.Reset();
        carried.IsVisible = false;
    }

    private static MailFolder Folder(Control zone) => (MailFolder)zone.DataContext!;
    #endregion
}
