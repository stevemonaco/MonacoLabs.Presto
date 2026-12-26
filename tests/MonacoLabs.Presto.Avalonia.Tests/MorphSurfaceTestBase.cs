using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

public abstract class MorphSurfaceTestBase : CompositorTestBase
{
    /// <summary>Shows a black surface without corners in a 400x300 window.</summary>
    protected static MorphSurface ShowSurface(object? content, HorizontalAlignment alignment = HorizontalAlignment.Center, IDataTemplate? template = null)
    {
        var surface = new MorphSurface
        {
            Content = content,
            ContentTemplate = template,
            Background = Brushes.Black,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false,
        };
        new Window { Content = new Panel { Children = { surface } }, Background = Brushes.White, Width = 400, Height = 300 }.Show();
        Tick();
        return surface;
    }

    protected static Border Shape(MorphSurface surface) => (Border)surface.GetVisualChildren().Single();

    /// <summary>The presenters of the contents shown, without the images of gliding pieces.</summary>
    protected static List<ContentPresenter> Slots(MorphSurface surface) =>
        Shape(surface).Child!.GetVisualChildren().Where(child => child is not Image).Cast<ContentPresenter>().ToList();

    /// <summary>Runs a morph to its end.</summary>
    protected virtual void Land(MorphSurface surface)
    {
        Tick();
        Run(120);
        Assert.Single(Slots(surface));
    }
}
