using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of the 'Computes auto grid from DOM element positions' case of tests/suites/stagger.test.js.</summary>
public sealed class StaggerLayoutTests : BridgeTestBase
{
    private static Border[] LayOutGrid(int columns, int rows, double size)
    {
        var grid = new Grid();
        for (var column = 0; column < columns; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(size, GridUnitType.Pixel));
        for (var row = 0; row < rows; row++)
            grid.RowDefinitions.Add(new RowDefinition(size, GridUnitType.Pixel));

        var cells = new Border[columns * rows];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = new Border();
            Grid.SetColumn(cells[i], i % columns);
            Grid.SetRow(cells[i], i / columns);
            grid.Children.Add(cells[i]);
        }

        new Window { Content = grid, Width = columns * size, Height = rows * size }.Show();
        return cells;
    }

    private static double Delay(Timer animation, int index) => TestHelpers.GetTweenAtIndex(animation, index)!._delay;

    [AvaloniaFact]
    public void ComputesAutoGridFromLaidOutControlPositions()
    {
        var cells = LayOutGrid(5, 3, 20);

        var animation = Presto.Animate(cells, new AvaloniaAnimationParams
        {
            ["Opacity"] = 0,
            Delay = PrestoAvalonia.Stagger(10, new() { From = StaggerFrom.Center }),
            Autoplay = false,
        });

        Assert.Equal(0, Delay(animation, 7));

        Assert.Equal(Delay(animation, 6), Delay(animation, 8));
        Assert.Equal(Delay(animation, 5), Delay(animation, 9));
        Assert.Equal(Delay(animation, 2), Delay(animation, 12));

        var corner = Delay(animation, 0);
        Assert.Equal(corner, Delay(animation, 4));
        Assert.Equal(corner, Delay(animation, 10));
        Assert.Equal(corner, Delay(animation, 14));

        Assert.True(corner > Delay(animation, 6));
        Assert.True(corner > Delay(animation, 2));
    }

    [AvaloniaFact]
    public void ControlsWithoutALayoutShareTheOrigin()
    {
        var cells = new[] { new Border(), new Border(), new Border() };

        var animation = Presto.Animate(cells, new AvaloniaAnimationParams
        {
            ["Opacity"] = 0,
            Delay = PrestoAvalonia.Stagger(10, new() { From = StaggerFrom.Center }),
            Autoplay = false,
        });

        for (var i = 0; i < cells.Length; i++)
            Assert.Equal(0, Delay(animation, i));
    }

    private static double[] Delays(StaggerFrom from, params Border[] targets) =>
        StaggerValues(PrestoAvalonia.Stagger(10, new() { From = from }), targets);

    [AvaloniaFact]
    public void StaggersFromAnElementOutsideTheTargetsOrFromItsPointInTheWindow()
    {
        Border[] targets = [new() { Width = 20, Height = 20 }, new() { Width = 20, Height = 20 }, new() { Width = 20, Height = 20 }];
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.AddRange(targets);
        var origin = new Border { Width = 20, Height = 20 };
        var branch = new Border { Margin = new Thickness(60, 0, 20, 0), Child = origin };
        var window = Show(new StackPanel { Orientation = Orientation.Horizontal, Children = { branch, row } });
        // Moves the window inside its root, as the inset of drawn decorations does.
        window.RenderTransform = new TranslateTransform(30, 40);
        var center = Center(origin, window);

        Assert.Equal([20, 30, 40], Delays(StaggerFrom.Target(origin), targets));
        Assert.Equal([20, 30, 40], Delays(StaggerFrom.Point(center.X, center.Y), targets));
    }

    [AvaloniaFact]
    public void AnOriginOutsideTheVisualTreeThrows()
    {
        var cell = LayOutGrid(1, 1, 20)[0];
        var detached = new Border();

        Assert.Throws<ArgumentException>(() => Delays(StaggerFrom.Target(new SolidColorBrush()), cell));
        Assert.Throws<ArgumentException>(() => Delays(StaggerFrom.Target(detached), cell));
        Assert.Throws<ArgumentException>(() => Delays(StaggerFrom.Target(detached), detached));
    }
}
