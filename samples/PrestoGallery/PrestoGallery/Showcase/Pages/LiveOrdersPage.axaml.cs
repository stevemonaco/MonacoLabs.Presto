using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

public partial class LiveOrdersPage : ShowcasePage
{
    internal const int FeedRows = 6;

    private const int Seed = 11;
    private const double SampleInterval = 500;
    private const double CardGap = 16;
    private const double CardMargin = 8;
    private const double CardRoom = 130;

    private readonly ObservableCollection<Order> _rows = [];
    private OrderStream _stream = new(Seed);
    private Order? _latest;
    private City? _place;
    private Point? _grabbed;
    private bool _keyboardInFeed;

    public LiveOrdersPage()
    {
        InitializeComponent();
        ShowRate();
        Feed.ItemsSource = _rows;
        CityBox.ItemsSource = City.All.OrderBy(city => city.Name, StringComparer.InvariantCulture).ToList();
        HowCode.Code = string.Join("\n\n", Snippets.LiveOrdersFeed, Snippets.GlobeOrders, Snippets.GlobeArc, Snippets.GlobeOpening,
            Snippets.GlobeDrag, Snippets.GlobeTurn, Snippets.GlobeFlight, Snippets.LiveOrdersCard);
    }

    // The slider is logarithmic: its value is the power of ten.
    private double Rate => Math.Round(Math.Pow(10, RateSlider.Value));

    /// <summary>The scene of the current attach; its state belongs to the render thread.</summary>
    internal GlobeScene? Scene => Stage.Scene as GlobeScene;

    internal OrderStream Stream => _stream;

    #region snippet LiveOrdersFeed
    protected override void OnAttached()
    {
        Close();
        _rows.Clear();
        _latest = null;
        QualityText.IsVisible = false;
        var stream = _stream = new OrderStream(Seed) { Rate = Rate, ShowsShipments = ShipmentsToggle.IsChecked == true };
        Stage.Scene = new GlobeScene(Presto.Defaults.ReducedMotion)
        {
            DotsHalved = () => ShowQuality("Frames ran long: half the dots"),
            ArcsHalved = () =>
            {
                stream.Budget /= 2;
                ShowQuality("Frames ran long: half the dots and arcs");
            },
            FpsChanged = fps => Meter.SceneFps = fps,
            PlaceMoved = PinCard,
        };
        Presto.CreateTimer(new TimerParams { OnUpdate = Step });
        Presto.CreateTimer(new TimerParams { Duration = SampleInterval, Loop = true, OnLoop = _ => Sample() });
    }

    private void Step(Timer timer)
    {
        // Copied, since the render thread reads the batch while the stream writes the next one over its buffer.
        var orders = _stream.Step(timer.DeltaTime).ToArray();
        if (orders.Length > 0)
            Stage.Post(orders);
        var last = Array.FindLastIndex(orders, order => order.Kind == OrderKind.Order);
        if (last >= 0)
            _latest = orders[last];
        Counter.Text = Number(_stream.Count);
    }

    private void Sample()
    {
        DrawRate();
        // The rows hold still while someone is choosing one or has one open.
        if (_latest is not { } order || Feed.IsPointerOver || _keyboardInFeed || Feed.SelectedItem is not null)
            return;
        _latest = null;
        _rows.Insert(0, order);
        if (_rows.Count > FeedRows)
            _rows.RemoveAt(FeedRows);
    }
    #endregion

    // The second under way is left out, as it would always read as a dip.
    private void DrawRate()
    {
        const int seconds = OrderStream.HistorySeconds - 1;
        var counts = Enumerable.Range(1, seconds).Select(_stream.OrdersInSecond).Reverse().ToArray();
        var peak = counts.Max();
        var (width, height) = (RateLine.Bounds.Width, RateLine.Height - RateLine.StrokeThickness);
        RateLine.Points = [.. counts.Select((count, i) => new Point(i * width / (seconds - 1), 1 + (height * (1 - (count / (double)Math.Max(1, peak))))))];
        PeakText.Text = $"Peak {Number(peak)} in the last minute";
    }

    private void ShowQuality(string text)
    {
        QualityText.Text = text;
        QualityText.IsVisible = true;
    }

    private static string Number(double value) => value.ToString("N0", CultureInfo.InvariantCulture);

    #region snippet LiveOrdersCard
    private void OrderChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (Feed.SelectedItem is not Order order)
            return;
        CityBox.SelectedItem = null;
        Open(order.To, $"Order #{Number(order.Sequence)}", $"{order.From.Name} to {order.To.Name}\n{order.Price}");
    }

    private void CityChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (CityBox.SelectedItem is not City city)
            return;
        Feed.SelectedItem = null;
        var (latitude, longitude) = (city.Latitude, city.Longitude);
        var position = string.Create(CultureInfo.InvariantCulture,
            $"{Math.Abs(latitude):0.0}° {(latitude < 0 ? "S" : "N")}, {Math.Abs(longitude):0.0}° {(longitude < 0 ? "W" : "E")}");
        Open(city, city.Name, city.IsFulfillmentCenter ? $"{position}\nFulfillment center" : position);
    }

    private void Open(City place, string title, string details)
    {
        _place = place;
        Card.IsVisible = false;
        (CardTitle.Text, CardDetails.Text) = (title, details);
        Stage.Invoke<GlobeScene>(scene => scene.FlyTo(place));
    }

    // The scene sends this from the end of the flight on, whenever the place has moved on screen.
    private void PinCard(City place, Point? position)
    {
        // A report sent before another place was chosen can arrive after it.
        if (!ReferenceEquals(place, _place))
            return;
        if (position is not { } spot)
        {
            Close();
            return;
        }
        Card.IsVisible = true;
        var above = spot.Y >= CardRoom;
        Canvas.SetLeft(Card, Math.Clamp(spot.X - (Card.Width / 2), CardMargin, Stage.Bounds.Width - Card.Width - CardMargin));
        Canvas.SetTop(Card, above ? double.NaN : spot.Y + CardGap);
        Canvas.SetBottom(Card, above ? Stage.Bounds.Height - spot.Y + CardGap : double.NaN);
    }

    private void Close()
    {
        if (_place is null)
            return;
        // Hiding the focused button would drop the focus, and Escape would no longer reach the page.
        if (Card.IsKeyboardFocusWithin)
            Pad.Focus();
        _place = null;
        Card.IsVisible = false;
        Feed.SelectedItem = null;
        CityBox.SelectedItem = null;
        Stage.Invoke<GlobeScene>(scene => scene.Leave());
    }
    #endregion

    private void CloseClicked(object? sender, RoutedEventArgs e) => Close();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Escape || _place is null)
            return;
        Close();
        e.Handled = true;
    }

    private void FeedGotFocus(object? sender, FocusChangedEventArgs e) => _keyboardInFeed = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;

    private void FeedLostFocus(object? sender, FocusChangedEventArgs e) => _keyboardInFeed = false;

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Pad).Properties.IsLeftButtonPressed)
            return;
        e.PreventGestureRecognition(); // the page must not scroll under the drag
        _grabbed = e.GetPosition(Pad);
        e.Pointer.Capture(Pad);
        Stage.Invoke<GlobeScene>(scene => scene.Grab());
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_grabbed is not { } last)
            return;
        e.PreventGestureRecognition();
        var at = e.GetPosition(Pad);
        _grabbed = at;
        Stage.Invoke<GlobeScene>(scene => scene.Drag(last, at));
    }

    private void Released(object? sender, PointerReleasedEventArgs e) => Drop();

    private void CaptureLost(object? sender, PointerCaptureLostEventArgs e) => Drop();

    private void Drop()
    {
        if (_grabbed is null)
            return;
        _grabbed = null;
        Stage.Invoke<GlobeScene>(scene => scene.Release());
    }

    private void RateChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (RateText is null)
            return;
        _stream.Rate = Rate;
        ShowRate();
    }

    private void ShowRate() => RateText.Text = $"{Number(Rate)} / s";

    private void ShipmentsChanged(object? sender, RoutedEventArgs e) => _stream.ShowsShipments = ShipmentsToggle.IsChecked == true;

    private void StartSale(object? sender, RoutedEventArgs e) => _stream.FlashSale();
}
