using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

public partial class BloomNavPage : ShowcasePage
{
    public static readonly AnimationBuilder TabGlide = Presto.Build().Duration(420).Ease(Eases.OutExpo);

    private static readonly string[] Names = ["Inbox", "Photos", "Music", "Stats"];
    private static readonly ImmutableSolidColorBrush[] Hues = [Palette.Accent, Palette.Aqua, Palette.Violet, Palette.Rose];
    private static readonly Datasets.Mail[] Mails = [.. Datasets.CreateMail(new(2026, 3, 14, 9, 30, 0)).Take(7)];

    private readonly TextBlock[] _labels;
    private int _selected;

    public BloomNavPage()
    {
        InitializeComponent();
        _labels = [.. Names.Select((name, i) => new TextBlock { Text = name, Foreground = i == 0 ? Palette.Ink : Palette.InkDim })];
        foreach (var label in _labels)
            Tabs.Items.Add(new TabStripItem { Content = label });
        Tabs.SelectedIndex = 0;
        Tabs.SelectionChanged += (_, _) => Select(Tabs.SelectedIndex);
        Header.Background = Tint(Hues[0].Color);
        Stage.Content = Build(0);
    }

    private void Select(int tab)
    {
        var old = _selected;
        _selected = tab;
        Stage.Content = Build(tab);

        Scope.Execute(_ =>
        {
            _labels[old].Animate(new() { ["Foreground"] = TweenValue.Of(Palette.InkDim), Duration = 300 });
            _labels[tab].Animate(new() { ["Foreground"] = TweenValue.Of(Palette.Ink), Duration = 300 });
            Header.Animate(new() { ["Background"] = TweenValue.Of(Tint(Hues[tab].Color)), Duration = Recipes.Tokens.Long, Ease = Eases.OutQuad });
        });
    }

    /// <summary>The fill of a tab's page: its hue, deep enough to sit behind dark tiles and far enough from its neighbors for the bloom's edge to read.</summary>
    public static ImmutableSolidColorBrush Fill(int tab) => Mix(Palette.Background.Color, Hues[tab].Color, .45);

    // PageBloom raises the children of the page's first Panel, so the tiles are that panel's own children.
    private static Border Build(int tab)
    {
        Panel tiles = tab switch
        {
            0 => new StackPanel(),
            1 => new UniformGrid { Columns = 4 },
            2 => new UniformGrid { Columns = 3 },
            _ => new UniformGrid { Columns = 2 },
        };
        tiles.VerticalAlignment = VerticalAlignment.Top;
        tiles.Children.AddRange(tab switch
        {
            0 => Mails.Select(Message),
            1 => Datasets.Places.Take(8).Select(Photo),
            2 => Datasets.Albums.Take(6).Select(Record),
            _ => Datasets.Metrics.Select(Reading),
        });
        return new Border { Background = Fill(tab), Padding = new(12), Child = tiles };
    }

    private static Border Message(Datasets.Mail mail) => Tile(new Grid
    {
        ColumnDefinitions = new("Auto,*,Auto"),
        ColumnSpacing = 12,
        Children =
        {
            new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new(17),
                Background = Palette.Categorical[mail.Accent],
                Child = new TextBlock
                {
                    Text = mail.Sender[..1],
                    FontWeight = FontWeight.Bold,
                    Foreground = Palette.Background,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
            Lines(mail.Sender, mail.Subject, 1),
            new TextBlock
            {
                [Grid.ColumnProperty] = 2,
                Classes = { "caption" },
                Text = mail.Received.ToString("HH:mm", CultureInfo.InvariantCulture),
                VerticalAlignment = VerticalAlignment.Center,
            },
        },
    });

    private static Border Photo(Datasets.Place place, int index)
    {
        var tile = Tile(new StackPanel
        {
            Children =
            {
                new Image { Source = Scenery.Picture(place.Hue, index), Stretch = Stretch.UniformToFill, Height = 110 },
                new Border { Padding = new(12, 8), Child = Lines(place.City, place.Country, 0) },
            },
        });
        tile.Padding = default;
        tile.ClipToBounds = true;
        return tile;
    }

    private static Border Record(Datasets.Album album) => Tile(new Grid
    {
        ColumnDefinitions = new("Auto,*"),
        ColumnSpacing = 12,
        Children =
        {
            new Border { Width = 46, Height = 46, CornerRadius = new(8), Background = Palette.HueGradient(album.Hue) },
            Lines(album.Title, album.Artist, 1),
        },
    });

    private static Border Reading(Datasets.Metric metric) => Tile(new StackPanel
    {
        Spacing = 2,
        Children =
        {
            new TextBlock { Classes = { "caption" }, Text = $"{metric.Label} · {metric.Unit}" },
            new TextBlock
            {
                Text = metric.Readings[0].ToString($"N{metric.Decimals}", CultureInfo.InvariantCulture),
                FontSize = 26,
                FontWeight = FontWeight.Bold,
                Foreground = Palette.Ink,
            },
        },
    });

    private static Border Tile(Control content) => new() { Classes = { "tile" }, Background = Palette.Surface, Child = content };

    private static StackPanel Lines(string heading, string caption, int column) => new()
    {
        [Grid.ColumnProperty] = column,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new TextBlock { Classes = { "heading" }, Text = heading },
            new TextBlock { Classes = { "caption" }, Text = caption },
        },
    };

    private static ImmutableSolidColorBrush Tint(Color hue) => Mix(Palette.SurfaceHigh.Color, hue, .3);

    private static ImmutableSolidColorBrush Mix(Color from, Color to, double share)
    {
        byte Channel(byte a, byte b) => (byte)(a + ((b - a) * share));
        return new(Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B)));
    }
}
