using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Gestures;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A wall of 500 cards behind one <see cref="Transformable"/>, which is both the hand and the camera.</summary>
public partial class CanvasPage : ShowcasePage
{
    // Around a cluster or the whole board, which need the width of a phone more than a card does.
    private const double WideMargin = 12;

    private Transformable? _camera;
    private Timeline? _tour;

    public CanvasPage()
    {
        InitializeComponent();
        HowCode.Code = $"{Snippets.CanvasCamera}\n\n{Snippets.CanvasFlights}\n\n{Snippets.CanvasTour}\n\n{Snippets.CanvasLevels}\n\n{Snippets.CanvasCull}";
    }

    #region snippet CanvasCamera
    protected override void OnAttached()
    {
        Board.Current = null;
        var camera = _camera = Board.CreateTransformable(new()
        {
            Trigger = Stage,
            PanAtRest = true,
            WheelZoom = WheelZoom.Always,
            DoubleTapScale = null,
            MinScale = .04,
            MaxScale = 2,
            OnGrab = _ => EndTour(),
            OnUpdate = _ => Board.Cull(Minimap.View = View),
        });
        Scope.Add(_ => EndTour);
        PrestoAvalonia.AfterArrange(Stage, () =>
        {
            camera.FitTo(WideMargin).Complete();
            Board.FollowZoom(camera.Zoom);
        });
    }

    // What the stage shows, in board coordinates.
    private Rect View => new Rect(Stage.Bounds.Size).TransformToAABB(Stage.TransformToVisual(Board)!.Value);
    #endregion

    #region snippet CanvasFlights
    private void FlyTo(CanvasCard card)
    {
        Board.Current = card;
        _camera!.FlyTo(card.Bounds);
    }

    // The stage captures the pointer to pan, so a tap is its own and what it hit is found by position.
    private void StageTapped(object? sender, TappedEventArgs e)
    {
        var at = e.GetPosition(Board);
        if (_camera!.Zoom.Value >= CanvasBoard.CardsFrom && CanvasLayout.CardAt(at) is { } card)
            FlyTo(card);
        else if (CanvasLayout.ClusterAt(at) is { } cluster)
            _camera.FlyTo(cluster.Bounds, WideMargin);
    }

    private void StageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Escape))
            return;
        EndTour();
        switch (e.Key)
        {
            case Key.Left:
                Step(-1, 0);
                break;
            case Key.Right:
                Step(1, 0);
                break;
            case Key.Up:
                Step(0, -1);
                break;
            case Key.Down:
                Step(0, 1);
                break;
            case Key.Escape:
                _camera!.FitTo(WideMargin);
                break;
        }
        e.Handled = true;
    }

    // Without a current card the arrows start at the one nearest the middle of the view.
    private void Step(int across, int down)
    {
        var next = Board.Current is { } current
            ? CanvasLayout.Neighbor(current, across, down)
            : CanvasLayout.Cards.MinBy(card => Point.Distance(card.Bounds.Center, View.Center));
        if (next != null)
            FlyTo(next);
    }
    #endregion

    #region snippet CanvasTour
    // In the scope, so leaving the page reverts the tour.
    private void PlayTour() => Scope.Execute(_ =>
    {
        Board.Current = null;
        var tour = _tour = Presto.CreateTimeline(new() { OnComplete = _ => EndTour() });
        // The first flight starts where the view stands, and each other one at the stop before, after a hold there.
        tour.Sync(_camera!.FlyTo(CanvasLayout.Tour[0]));
        foreach (var (from, to) in CanvasLayout.Tour.Zip(CanvasLayout.Tour.Skip(1)))
            tour.Sync(_camera.FlyTo(to, from: from), "+=1200");
        TourButton.Content = "Stop the tour";
    });

    // A takeover cancels only the flight in motion, and the timeline would play the next one.
    private void EndTour()
    {
        if (_tour is not { } tour)
            return;
        _tour = null;
        tour.Cancel();
        _camera!.Stop();
        TourButton.Content = "Play the tour";
    }
    #endregion

    private void TourClicked(object? sender, RoutedEventArgs e)
    {
        if (_tour == null)
            PlayTour();
        else
            EndTour();
    }

    // The wheel and a trackpad pinch zoom without a grab.
    private void StageZoomed(object? sender, RoutedEventArgs e) => EndTour();

    private void MinimapDragged(Point center)
    {
        EndTour();
        var by = (View.Center - center) * _camera!.Zoom.Value;
        _camera.PanTo(_camera.X + by.X, _camera.Y + by.Y, animate: false);
    }

    private void StageSizeChanged(object? sender, SizeChangedEventArgs e) => _camera?.Refresh();
}
