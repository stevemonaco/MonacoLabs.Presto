using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A sheet with a place for each of six stickers: tapping a place earns its sticker, tapping an earned one replays it.</summary>
public partial class StickersPage : ShowcasePage
{
    private Button? _earning;
    private Sticker? _playing;

    public StickersPage()
    {
        InitializeComponent();
        foreach (var kind in StickerKind.All)
        {
            // The rays of an earned sticker reach over its neighbors even while hidden, so only the button itself takes a tap.
            var place = new Button { Classes = { "bare" }, Tag = kind, Content = new Panel { IsHitTestVisible = false, Children = { Sticker.Place(kind) } } };
            place.Click += (_, _) => Tap(place);
            Places.Children.Add(place);
        }
        NamePlaces();
        StickerCode.CSharp = $"{Snippets.StickersTimeline}\n\n{Snippets.StickersFlight}\n\n{Snippets.StickersRays}";
    }

    protected override void OnAttached() => Scope.Add(_ => Finish);

    #region snippet StickersFlight
    private void Tap(Button place)
    {
        Finish();
        if (Earned(place) is null && !Presto.Defaults.ReducedMotion)
        {
            _earning = place;
            var flyer = new Sticker((StickerKind)place.Tag!);
            Flights.Children.Add(flyer);
            flyer.Play(Sheet).Call(_ => Fly(flyer, place));
            return;
        }

        var sticker = _playing = Earned(place) ?? Land(place);
        // Over the neighbors it slams down between.
        place.ZIndex = Places.Children.Max(other => other.ZIndex) + 1;
        sticker.Play(Sheet).Call(_ => sticker.Morph());
    }

    private void Fly(Sticker flyer, Button place)
    {
        var (large, seat) = (flyer.Bounds, place.Bounds);
        // Laid out on its place from here on and only drawn away from it, so a resize moves the end of the flight along.
        (flyer.HorizontalAlignment, flyer.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        Seat();
        flyer.LayoutUpdated += (_, _) => Seat();

        var away = large.Center - seat.Center;
        var path = PrestoAvalonia.CreateMotionPath([away, (away / 2) + new Point(-away.Y, away.X) * .3, default]);
        // Reverts itself when the flyer leaves the sheet.
        PrestoAvalonia.CreateScope(flyer).Execute(_ => Presto.CreateTimeline()
            .Add(flyer, b => b.X(path.X).Y(path.Y).Scale(from: large.Width / seat.Width, to: 1).Duration(700).Ease(Eases.InOutCubic))
            .Call(_ =>
            {
                _playing = Land(place);
                _playing.Morph();
                Scope.Execute(_ => ((Panel)place.Content!).Animate(Recipes.Pulse(intensity: -1.5)));
            })
            // Its new layout shows in this frame, and the timeline first ticks in the next.
            .Seek(0));

        void Seat() => (flyer.Margin, flyer.Width, flyer.Height) = (new(place.Bounds.X, place.Bounds.Y, 0, 0), place.Bounds.Width, place.Bounds.Height);
    }

    private Sticker Land(Button place)
    {
        var sticker = new Sticker((StickerKind)place.Tag!);
        ((Panel)place.Content!).Children.Add(sticker);
        Flights.Children.Clear();
        _earning = null;
        NamePlaces();
        return sticker;
    }
    #endregion

    private void Finish()
    {
        if (_earning != null)
            _playing = Land(_earning);
        // A grand sticker rests with its icon changed, as if it had played out.
        _playing?.Morph();
        _playing?.Finish();
        _playing = null;
    }

    private void StartOver(object? sender, RoutedEventArgs e)
    {
        Finish();
        foreach (var place in Places.Children.Cast<Button>())
        {
            if (Earned(place) is { } sticker)
                ((Panel)place.Content!).Children.Remove(sticker);
        }
        NamePlaces();
    }

    private void NamePlaces()
    {
        foreach (var place in Places.Children.Cast<Button>())
            AutomationProperties.SetName(place, $"{((StickerKind)place.Tag!).Name} sticker, {(Earned(place) is null ? "not earned" : "earned")}");
    }

    private static Sticker? Earned(Button place) => ((Panel)place.Content!).Children.OfType<Sticker>().SingleOrDefault();
}
