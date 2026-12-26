using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using static MonacoLabs.Presto.PrestoKeys;

namespace PrestoGallery.Showcase.Pages;

public partial class CarouselPage : ShowcasePage
{
    private const double DotPitch = 16;
    private const double MarkDuration = 420;

    private static readonly (string Title, string Blurb, string Icon, ImmutableSolidColorBrush Tint)[] Slides =
    [
        ("Throw it", "The Pager's x-only drag coasts on inertia and lands on a slide: flick hard to skip a few, or past the end to loop.", "PlayIcon", Palette.Accent),
        ("Parallax", "Every slide is a Parallax scene shifted by its OffsetOf, and each layer's Depth sets its rate.", "StarIcon", Palette.Aqua),
        ("Indicators", "The PagerIndicator widens the active dot while the ring draws the autoplay's progress.", "HeartIcon", Palette.Coral),
        ("Autoplay", "The pager advances every four seconds and holds while hovered or focused from the keyboard.", "GearIcon", Palette.AccentBright),
        ("Keyboard", "Left, Right, Home and End, or the arrows, spring the pager to a slide.", "StarIcon", Palette.AccentDim),
    ];

    public CarouselPage()
    {
        InitializeComponent();
        for (var i = 0; i < Slides.Length; i++)
            Pager.Slides.Add(BuildSlide(i));
        Pager.PropertyChanged += (_, e) =>
        {
            if (e.Property != Pager.SelectedIndexProperty)
                return;
            Scope.Execute(_ => Ring.Animate(new() { [X] = Pager.SelectedIndex * DotPitch, Duration = MarkDuration, Ease = Eases.OutQuint }));
        };
    }

    protected override void OnAttached() => Follow.SetDraw(Ring, Pager.AutoplayProgress);

    private Panel BuildSlide(int index)
    {
        var (title, blurb, icon, tint) = Slides[index];
        var background = new Panel
        {
            Background = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft,
                EndPoint = RelativePoint.BottomRight,
                GradientStops = { new GradientStop(Color.FromArgb(0x55, tint.Color.R, tint.Color.G, tint.Color.B), 0), new GradientStop(Palette.Surface.Color, .75) },
            },
            Children =
            {
                new Ellipse { Width = 420, Height = 420, Margin = new Thickness(0, -140, -120, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Fill = tint, Opacity = .12 },
                new Ellipse { Width = 160, Height = 160, Margin = new Thickness(-40, 0, 0, -60), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Fill = tint, Opacity = .18 },
            },
        };
        var text = new StackPanel
        {
            Classes = { "copy" },
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Classes = { "eyebrow", "showcase" }, Text = $"0{index + 1} / 0{Slides.Length}" },
                new TextBlock { Classes = { "headline" }, Text = title, FontWeight = FontWeight.SemiBold, Foreground = Palette.Ink },
                new TextBlock { Text = blurb, FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = Palette.InkDim },
            },
        };
        var art = new Border
        {
            Classes = { "art" },
            [Grid.ColumnProperty] = 1,
            Width = 220,
            Height = 160,
            CornerRadius = new CornerRadius(16),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft,
                EndPoint = RelativePoint.BottomRight,
                GradientStops = { new GradientStop(tint.Color, 0), new GradientStop(Palette.AccentDeep.Color, 1) },
            },
            Child = new PathIcon
            {
                Width = 56,
                Height = 56,
                Foreground = Palette.Ink,
                Data = (Geometry)Application.Current!.FindResource(icon)!,
            },
        };
        var slide = new Panel
        {
            ClipToBounds = true,
            Children =
            {
                background,
                new Grid { Classes = { "slide" }, ColumnDefinitions = new ColumnDefinitions("*,*"), Children = { text, art } },
            },
        };
        #region snippet CarouselParallax
        // A depth is a share of the slide's distance from center: negative lags behind the strip, positive leads it.
        Parallax.SetDepth(background, -.5);
        Parallax.SetDepth(art, -.2);
        Parallax.SetDepth(text, .35);
        Parallax.SetShiftX(slide, Pager.OffsetOf(index));
        Pager.SizeChanged += (_, e) => Parallax.SetScene(slide, new ParallaxScene { Shift = e.NewSize.Width });
        #endregion
        return slide;
    }

    private void PreviousClicked(object? sender, RoutedEventArgs e) => Pager.GoTo(Pager.SelectedIndex - 1);

    private void NextClicked(object? sender, RoutedEventArgs e) => Pager.GoTo(Pager.SelectedIndex + 1);
}
