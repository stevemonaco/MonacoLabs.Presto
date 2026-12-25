using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Draggables;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

public partial class DraggablePage : ShowcasePage
{
    private const int LogLines = 6;

    private readonly List<string> _log = [];
    private int _drags;
    private int _updates;
    private Draggable? _spring;

    public DraggablePage()
    {
        InitializeComponent();
        ToPack.ItemsSource = new ObservableCollection<string>(["Passport", "Charger", "Toothbrush", "Rain jacket", "Socks", "Camera", "Sunscreen", "Notebook"]);
        Suitcase.ItemsSource = new ObservableCollection<string>(["Shirts", "Jeans", "Sneakers", "Swimwear", "Umbrella", "Headphones"]);
    }

    protected override void OnAttached()
    {
        SnapCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(SnapCard, new() { Container = Stage, Snap = Utils.Snap(40) })).Code;
        RailCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(Rail, new()
        {
            Container = Stage,
            Trigger = Handle,
            Y = new DraggableAxisParams { Enabled = false },
        })).Code;
        foreach (var track in Tracks.Children.Cast<Border>())
        {
            TouchRailCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(track.Child!, new()
            {
                Container = track,
                Y = new DraggableAxisParams { Enabled = false },
            })).Code;
        }
        HoldCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(HoldCard, new()
        {
            Container = HoldStage,
            TouchHold = 350,
            OnGrab = _ => HoldCard.Animate(new() { ["Scale"] = 1.1, Duration = 150 }),
            OnRelease = _ => HoldCard.Animate(new() { ["Scale"] = 1, Duration = 150 }),
        })).Code;
        LockCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(LockCard, new()
        {
            Container = LockStage,
            DirectionLock = true,
            OnGrab = _ => LockText.Text = "Not locked",
            OnDrag = drag => LockText.Text = $"Locked {drag.LockedAxis}",
        })).Code;
        foreach (var (list, other) in new[] { (ToPack, Suitcase), (Suitcase, ToPack) })
        {
            CarryCode.Code = Snippet.Of(PrestoAvalonia.CreateDraggable(list, new()
            {
                Carry = new()
                {
                    Source = pressed => pressed.FindAncestorOfType<ListBoxItem>(includeSelf: true),
                    ContentTemplate = new FuncDataTemplate<string>((item, _) => Badge(Picked(list, item).Count)),
                    SourceOpacity = .35,
                },
                TouchHold = 350,
                DropGroup = "packing",
                DropHit = DropHit.Pointer,
                DropMiss = DropMiss.ReturnHome,
                CanDrop = (_, zone) => zone == other,
                OnDrop = drag => Move(list, other, (string)drag.Item!),
            })).Code + $";\n\n{Snippets.DraggableCarryMove}";
        }
        CreateSpring();
    }

    #region snippet DraggableCarryMove
    private static List<string> Picked(ListBox list, string pressed) =>
        list.SelectedItems!.Contains(pressed) ? [.. list.SelectedItems.Cast<string>()] : [pressed];

    private static void Move(ListBox from, ListBox to, string pressed)
    {
        foreach (var item in Picked(from, pressed))
        {
            ((ObservableCollection<string>)from.ItemsSource!).Remove(item);
            ((ObservableCollection<string>)to.ItemsSource!).Add(item);
        }
        to.ScrollIntoView(pressed);
    }

    private static Border Badge(int count) => new()
    {
        Background = Palette.Accent,
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(12, 4),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = count == 1 ? "1 item" : $"{count} items", Foreground = Palette.Background },
    };
    #endregion

    private void ReleaseChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_spring is null)
            return;
        Scope.Execute(_ =>
        {
            _spring.Revert();
            CreateSpring();
        });
    }

    private void CreateSpring()
    {
        var (release, releaseCode) = ReleaseBox.SelectedIndex == 1
            ? Snippet.Of(new DraggableParams { ReleaseInertia = new Inertia() { ModifyTarget = Utils.Snap(40) } })
            : Snippet.Of(new DraggableParams { ReleaseStiffness = 40, ReleaseDamping = 8 });
        (_spring, var code) = Snippet.Of(PrestoAvalonia.CreateDraggable(SpringCard, release with
        {
            Container = Stage,
            OnGrab = Record("OnGrab"),
            OnSnap = Record("OnSnap"),
            OnRelease = Record("OnRelease"),
            OnSettle = Record("OnSettle"),
            OnDrag = _ => _drags++,
            OnUpdate = draggable =>
            {
                _updates++;
                ShowState(draggable);
            },
            // The progress readouts are a ratio of the container bounds, which are only real once it has been measured.
            OnAfterResize = ShowState,
        }));
        SpringCode.Code = $"var release = {releaseCode};\n\n{code}";
        ShowState(_spring);
    }

    private Action<Draggable> Record(string callback) => _ =>
    {
        _log.Insert(0, callback);
        if (_log.Count > LogLines)
            _log.RemoveAt(LogLines);
        LogText.Text = string.Join(Environment.NewLine, _log);
    };

    private void ShowState(Draggable draggable)
    {
        XText.Text = Utils.RoundPad(draggable.X, 0);
        YText.Text = Utils.RoundPad(draggable.Y, 0);
        ProgressXText.Text = Utils.RoundPad(draggable.ProgressX, 2);
        ProgressYText.Text = Utils.RoundPad(draggable.ProgressY, 2);
        CountsText.Text = $"OnDrag {_drags} · OnUpdate {_updates}";
    }
}
