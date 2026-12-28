using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Platform;

/// <summary>Runs the warm-ups of <see cref="PrestoOptions"/> when the first <see cref="TopLevel"/> after <see cref="Arm"/> is loaded.</summary>
internal static class RenderWarmUp
{
    private static readonly FilterElement[] s_builtIns =
    [
        new FilterElement.Matrix(ColorMatrix.Grayscale(1)),
        new FilterElement.Displace(4, 16, 0, 0),
        new FilterElement.Pixelate(4),
        new FilterElement.Dissolve(.5, 8, .1, 0),
        new FilterElement.Wipe(.5, 0, .1),
        new FilterElement.Blur(4),
        new FilterElement.BandShift([(0, .5f, 2)]),
        new FilterElement.ChannelOffset(2),
    ];

    private static PrestoOptions? s_pending;
    private static IDisposable? s_handler;

    /// <summary>The layers the last warm-up visual drew, for tests.</summary>
    internal static int LayersDrawn { get; set; }

    public static void Arm(PrestoOptions options)
    {
        if (options.NamesNothing)
            return;
        s_pending = options;
        s_handler ??= Control.LoadedEvent.AddClassHandler<TopLevel>(static (top, _) => Run(top));
    }

    private static void Run(TopLevel top)
    {
        var options = s_pending!;
        s_pending = null;
        s_handler!.Dispose();
        s_handler = null;
        if (options.Compositor)
            CompositorWarmUp.Run(top);

        var chains = options.Shaders.Where(static program => program.Kind != ShaderProgramKind.Blender && ShaderSupport.CanDraw(program))
            .Select(static program => new FilterChain([FilterElement.Program.Of(new ShaderEffect(program))]))
            .Concat(options.Filters ? s_builtIns.Select(static element => new FilterChain([element])) : [])
            .ToArray();
        if (chains.Length == 0 || ElementComposition.GetElementChildVisual(top) is not null)
            return;

        var visual = ElementComposition.GetElementVisual(top)!.Compositor.CreateCustomVisual(new Drawer(chains));
        visual.Size = new(1, 1);
        ElementComposition.SetElementChildVisual(top, visual);
        RemoveAfterRender(top, visual);
    }

    private static async void RemoveAfterRender(TopLevel top, CompositionCustomVisual visual)
    {
        await visual.Compositor.RequestCompositionBatchCommitAsync().Rendered;
        if (ElementComposition.GetElementChildVisual(top) == visual)
            ElementComposition.SetElementChildVisual(top, null);
    }

    // Avalonia skips a visual at opacity 0 before calling its handler, so this one stays opaque and draws nothing into the window.
    private sealed class Drawer(FilterChain[] chains) : CompositionCustomVisualHandler
    {
        private bool _drawn;

        public override void OnRender(ImmediateDrawingContext context)
        {
            if (_drawn)
                return;
            _drawn = true;
            var backend = RenderBackends.For(context);
            if (!backend.Supports(RenderFeature.FilterLayers))
                return;
            backend.WarmUp(chains);
            LayersDrawn = chains.Length;
        }
    }
}
