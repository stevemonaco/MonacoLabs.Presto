using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>What <see cref="CompositorCanvas"/> and <see cref="ShaderCanvas"/> report to <see cref="RenderThreadWork"/>; the list is shared, so each test looks for its own hosts.</summary>
public sealed class RenderThreadWorkTests : CompositorTestBase
{
    [AvaloniaFact]
    public void ACanvasIsListedOnceWhileItIsAttachedWithAScene()
    {
        var canvas = new CompositorCanvas { Scene = new ProbeScene() };
        Assert.Empty(WorkOf(canvas));

        var (panel, _) = Show(canvas);
        Assert.Equal(["Scene ProbeScene"], WorkOf(canvas));

        panel.Children.Remove(canvas);
        Assert.Empty(WorkOf(canvas));

        panel.Children.Add(canvas);
        Assert.Equal(["Scene ProbeScene"], WorkOf(canvas));
    }

    [AvaloniaFact]
    public void ALiveCanvasIsListedWithTheSceneItWasLastGiven()
    {
        var (_, canvas) = Show(new CompositorCanvas());
        Assert.Empty(WorkOf(canvas));

        canvas.Scene = new ProbeScene();
        Assert.Equal(["Scene ProbeScene"], WorkOf(canvas));

        canvas.Scene = new OtherScene();
        Assert.Equal(["Scene OtherScene"], WorkOf(canvas));

        canvas.Scene = null;
        Assert.Empty(WorkOf(canvas));
    }

    [AvaloniaFact]
    public void ARejectedSceneIsNotListed()
    {
        var taken = new ProbeScene();
        var (panel, holder) = ShowScene(taken);
        var canvas = new CompositorCanvas { Scene = new OtherScene() };
        panel.Children.Add(canvas);
        var rejected = new CompositorCanvas { Scene = taken };

        Assert.Throws<InvalidOperationException>(() => canvas.Scene = taken);
        Assert.Throws<InvalidOperationException>(() => panel.Children.Add(rejected));

        Assert.Equal(["Scene ProbeScene"], WorkOf(holder));
        Assert.Equal(["Scene OtherScene"], WorkOf(canvas));
        Assert.Empty(WorkOf(rejected));

        panel.Children.Remove(canvas);
        Assert.Empty(WorkOf(canvas));
    }

    [AvaloniaFact]
    public void AShaderCanvasIsListedAsTheHostOfItsScene()
    {
        var canvas = new ShaderCanvas();
        var window = Show(canvas);

        Assert.Equal(["Scene ShaderCanvasScene"], WorkOf(canvas));
        Assert.Empty(WorkOf(canvas.Canvas));

        window.Content = null;
        Assert.Empty(WorkOf(canvas));
    }

    [AvaloniaFact]
    public void TheVersionMovesOnlyWhenTheListChanges()
    {
        var (panel, canvas) = Show(new CompositorCanvas());
        // Hosts other tests dropped would move the version if they were collected midway.
        GC.Collect();
        var version = RenderThreadWork.Version;

        panel.Children.Remove(canvas);
        Assert.Equal(version, RenderThreadWork.Version);

        canvas.Scene = new ProbeScene();
        panel.Children.Add(canvas);
        var attached = RenderThreadWork.Version;
        Assert.NotEqual(version, attached);

        canvas.Scene = new OtherScene();
        Assert.NotEqual(attached, RenderThreadWork.Version);
    }

    [AvaloniaFact]
    public void ARemovedCanvasIsCollected()
    {
        var window = Show(new Panel());

        var canvas = AttachAndDetach(window);
        FlushAndCollect(window);

        Assert.False(canvas.IsAlive);
    }

    [AvaloniaFact]
    public void AListedHostIsNotKeptAliveAndItsEntryGoesWithIt()
    {
        var name = Guid.NewGuid().ToString();
        ReportAndDrop(name);
        var version = RenderThreadWork.Version;

        GC.Collect();

        Assert.NotEqual(version, RenderThreadWork.Version);
        Assert.DoesNotContain(RenderThreadWork.Entries, entry => entry.Name == name);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AttachAndDetach(Window window)
    {
        var canvas = new CompositorCanvas { Scene = new ProbeScene() };
        window.Content = canvas;
        Tick();
        Assert.Single(WorkOf(canvas));
        window.Content = null;
        Tick();
        return new WeakReference(canvas);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReportAndDrop(string name) => RenderThreadWork.Report(new Border(), RenderThreadWork.Kind.Scene, name);

    private sealed class OtherScene : CompositorScene
    {
        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
        }
    }
}
