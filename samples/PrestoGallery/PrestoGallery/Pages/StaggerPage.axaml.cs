using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using static PrestoGallery.Showcase.Snippet;

namespace PrestoGallery.Pages;

public partial class StaggerPage : ShowcasePage
{
    private const int StripDots = 12;
    private const int GridTiles = 7 * 4;

    private Animation? _explicitGrid;
    private Animation? _autoGrid;
    private int _named;
    private Point? _clicked;

    public StaggerPage()
    {
        InitializeComponent();

        foreach (var strip in new[] { ValueStrip, TimeStrip, RangeStrip, EaseStrip, StartStrip, TotalStrip, JitterStrip, ModifierStrip, TimelineStrip })
        {
            for (var i = 0; i < StripDots; i++)
                strip.Children.Add(new Border { Classes = { "dot" } });
        }
        for (var i = 0; i < GridTiles; i++)
        {
            ExplicitTiles.Children.Add(new Border { Classes = { "tile" } });
            AutoTiles.Children.Add(new Border { Classes = { "tile" } });
        }
    }

    private (StaggerFrom Value, string Code) NamedFrom => _named switch
    {
        1 => Snippet.Of<StaggerFrom>(StaggerFrom.Center),
        2 => Snippet.Of<StaggerFrom>(StaggerFrom.Last),
        3 => Snippet.Of<StaggerFrom>(10),
        4 => Snippet.Of<StaggerFrom>(StaggerFrom.Random),
        5 => Snippet.Of<StaggerFrom>(StaggerFrom.At(1, 0)),
        _ => Snippet.Of<StaggerFrom>(StaggerFrom.First),
    };

    private (StaggerAxis? Value, string Code) SelectedAxis => AxisBox.SelectedIndex switch
    {
        1 => Snippet.Of<StaggerAxis?>(StaggerAxis.X),
        2 => Snippet.Of<StaggerAxis?>(StaggerAxis.Y),
        _ => Snippet.Of<StaggerAxis?>(null),
    };

    protected override void OnAttached()
    {
        Print(ValueCode, ValueValues, Snippet.Of(Presto.Animate(ValueStrip.Children, new()
        {
            ["X"] = Presto.Stagger(6),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(TimeCode, TimeValues, Snippet.Of(Presto.Animate(TimeStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(60),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(RangeCode, RangeValues, Snippet.Of(Presto.Animate(RangeStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(new double[] { 0, 700 }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(EaseCode, EaseValues, Snippet.Of(Presto.Animate(EaseStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(new double[] { 0, 700 }, new() { Ease = "inOutQuad" }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(StartCode, StartValues, Snippet.Of(Presto.Animate(StartStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(50, new() { Start = 400 }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(TotalCode, TotalValues, Snippet.Of(Presto.Animate(TotalStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(50, new() { From = StaggerFrom.Center, Total = 24 }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(JitterCode, JitterValues, Snippet.Of(Presto.Animate(JitterStrip.Children, new()
        {
            ["Y"] = -14,
            Delay = Presto.Stagger(50, new() { Jitter = [70], Seed = 7 }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        Print(ModifierCode, ModifierValues, Snippet.Of(Presto.Animate(ModifierStrip.Children, new()
        {
            ["X"] = Presto.Stagger(1.6, new() { Modifier = x => x * x }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        })).Code);
        TimelineCode.Code = Snippet.Of(Presto.CreateTimeline(new() { Loop = true })
            .Add(TimelineStrip.Children, new()
            {
                ["Scale"] = 1.9,
                Duration = 350,
                Ease = Eases.OutQuad,
                Alternate = true,
                Loop = 1,
            }, Presto.Stagger(60))).Code;
    }

    // AutoGrid measures where the tiles were laid out, and OnAttached runs before the first layout pass.
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Scope.Execute(_ => RebuildGrids());
    }

    private void GridOptionChanged(object? sender, RoutedEventArgs e)
    {
        if (IsLoaded)
            Scope.Execute(_ => RebuildGrids());
    }

    private void FromChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || FromBox.SelectedIndex < 0)
            return;
        _named = FromBox.SelectedIndex;
        _clicked = null;
        GridOptionChanged(sender, e);
    }

    private void AutoTilesTapped(object? sender, TappedEventArgs e)
    {
        _clicked = e.GetPosition(AutoTiles);
        // With no name selected, picking any of them, the last one included, goes back to the named origins.
        FromBox.SelectedIndex = -1;
        GridOptionChanged(sender, e);
    }

    private void RebuildGrids()
    {
        _explicitGrid?.Revert();
        _autoGrid?.Revert();

        var (from, fromCode) = NamedFrom;
        var (axis, axisCode) = SelectedAxis;
        var reversed = ReversedCheck.IsChecked == true;
        string Locals(string origin) => $"StaggerFrom from = {origin};\nStaggerAxis? axis = {axisCode};\nbool reversed = {(reversed ? "true" : "false")};\n\n";

        (_explicitGrid, var explicitCode) = Snippet.Of(Presto.Animate(ExplicitTiles.Children, new()
        {
            ["Scale"] = 1.35,
            ["Background"] = "#ff6b6b",
            Delay = Presto.Stagger(40, new()
            {
                Grid = [7, 4],
                From = from,
                Axis = axis,
                Reversed = reversed,
            }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        }));
        ExplicitCode.Code = Locals(fromCode) + explicitCode;

        // Translated at each replay, as the page may have scrolled since the click.
        if (_clicked is { } clicked && AutoTiles.TranslatePoint(clicked, TopLevel.GetTopLevel(this)!) is { } point)
        {
            var (x, y) = (Math.Round(point.X), Math.Round(point.Y));
            (from, fromCode) = (StaggerFrom.Point(x, y), $"StaggerFrom.Point({x}, {y})");
        }
        (_autoGrid, var autoCode) = Snippet.Of(Presto.Animate(AutoTiles.Children, new()
        {
            ["Scale"] = 1.35,
            ["Background"] = "#ff6b6b",
            Delay = PrestoAvalonia.Stagger(40, new()
            {
                From = from,
                Axis = axis,
                Reversed = reversed,
            }),
            Duration = 450,
            Ease = Eases.OutQuad,
            Loop = true,
            Alternate = true,
        }));
        AutoCode.Code = Locals(fromCode) + autoCode;
    }
}
