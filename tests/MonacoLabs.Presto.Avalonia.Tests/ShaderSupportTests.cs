using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

public sealed class ShaderSupportTests : BridgeTestBase
{
    [AvaloniaFact]
    public void ShadersAreAvailableOnTheSkiaPlatformButNotWithoutTheNativeLibrary()
    {
        var available = ShaderSupport.IsAvailable;
        SkiaShaderCompiler.SimulateMissingLibrary = true;
        try
        {
            Assert.True(available);
            Assert.False(ShaderSupport.IsAvailable);
        }
        finally
        {
            SkiaShaderCompiler.SimulateMissingLibrary = false;
        }
    }

    [AvaloniaFact]
    public void CanDrawAnswersForTheProgramAndThePlatform()
    {
        var compiled = ShaderProgram.Shader(ShaderProgramTests.Gradient);
        var uncompiled = ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(ShaderProgramTests.Gradient));

        Assert.True(ShaderSupport.CanDraw(compiled));
        Assert.True(ShaderSupport.IsAvailable);
        Assert.False(ShaderSupport.CanDraw(uncompiled));

        SkiaShaderCompiler.SimulateMissingLibrary = true;
        try
        {
            Assert.False(ShaderSupport.CanDraw(compiled));
        }
        finally
        {
            SkiaShaderCompiler.SimulateMissingLibrary = false;
        }
    }

    [AvaloniaFact]
    public void WhereAvaloniaDrawsWithOtherBindingsNoProgramDrawsButABadOneStillThrows()
    {
        using var other = OtherSkiaBindings.Enter();
        var program = ShaderProgram.Shader(ShaderProgramTests.Gradient);

        Assert.False(ShaderSupport.IsAvailable);
        Assert.False(ShaderSupport.CanDraw(program));
        Assert.Throws<FormatException>(() => ShaderProgram.Shader("half4 main(float2 p) { return nothing; }"));
        Assert.Equal(ShaderRenderer.None, Run(ShaderSupport.ProbeAsync(Show(new Border()))));
    }

    [AvaloniaFact]
    public void ARendererThatOnlyBorrowsSkiasGeometriesDrawsNoProgram()
    {
        var program = ShaderProgram.Shader(ShaderProgramTests.Gradient);
        using var foreign = RenderBackendTests.ForeignRenderer.Enter(borrowsGeometries: true);

        Assert.False(ShaderSupport.IsAvailable);
        Assert.False(ShaderSupport.CanDraw(program));
    }

    [AvaloniaFact]
    public void AWindowDrawnIntoACpuRasterProbesAsSoftwareAndTheProbeVisualIsGoneAfter()
    {
        var window = Show(new Border { Background = Brushes.Gray });

        var renderer = Run(ShaderSupport.ProbeAsync(window));

        Assert.Equal(ShaderRenderer.Software, renderer);
        Assert.Null(ElementComposition.GetElementChildVisual(window));
    }

    [AvaloniaFact]
    public void WithoutTheNativeLibraryAWindowProbesAsNone()
    {
        var window = Show(new Border());
        var probe = ShaderSupport.ProbeAsync(window);
        SkiaShaderCompiler.SimulateMissingLibrary = true;
        try
        {
            Assert.Equal(ShaderRenderer.None, Run(probe));
        }
        finally
        {
            SkiaShaderCompiler.SimulateMissingLibrary = false;
        }
    }

    [AvaloniaFact]
    public void ProbesOfOneWindowShareATaskAndATakenChildVisualProbesThroughTheAdornerLayer()
    {
        var window = Show(new Border());
        var taken = ElementComposition.GetElementVisual(window)!.Compositor.CreateContainerVisual();
        ElementComposition.SetElementChildVisual(window, taken);
        var layer = AdornerLayer.GetAdornerLayer(window)!;
        var hosts = layer.Children.Count;

        var first = ShaderSupport.ProbeAsync(window);
        var second = ShaderSupport.ProbeAsync(window);
        var probing = layer.Children.Count;

        Assert.Equal(ShaderRenderer.Software, Run(first));
        Assert.Equal(ShaderRenderer.Software, Run(second));
        Assert.Equal(hosts + 1, probing);
        Assert.Equal(hosts, layer.Children.Count);
        Assert.Same(taken, ElementComposition.GetElementChildVisual(window));
    }

    [AvaloniaFact]
    public void CancelingAProbeEndsOnlyItsOwnWait()
    {
        var window = Show(new Border());
        using var cancel = new CancellationTokenSource();

        var canceled = ShaderSupport.ProbeAsync(window, cancel.Token);
        var kept = ShaderSupport.ProbeAsync(window);
        cancel.Cancel();

        Assert.True(canceled.IsCanceled);
        Assert.Equal(ShaderRenderer.Software, Run(kept));
    }

    // The first tick commits the probe visual, a later one renders it.
    private static ShaderRenderer Run(Task<ShaderRenderer> probe)
    {
        for (var frames = 0; !probe.IsCompleted && frames < 4; frames++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
        Assert.True(probe.IsCompleted);
        return probe.Result;
    }
}
