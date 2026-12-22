using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;

namespace MonacoLabs.Presto.Compositor;

/// <summary>Takes the path a compositor animation takes, on a control and composition objects that are never drawn.</summary>
internal static class CompositorWarmUp
{
    public static void Run(Visual visual)
    {
        if (ElementComposition.GetElementVisual(visual) is not { } element)
        {
            visual.AttachedToVisualTree += RunOnAttach;
            return;
        }

        // An overshooting ease samples the opacity and scale tracks, and the lone rotation compiles exactly.
        var parameters = new AvaloniaAnimationParams
        {
            ["X"] = 1,
            ["Y"] = 1,
            ["ScaleX"] = 2,
            ["Rotate"] = 1,
            ["Opacity"] = .5,
            [Border.BackgroundProperty] = TweenValue.Of(Brushes.Black),
            Duration = 1,
            ImmediateRender = true,
            Ease = Eases.OutBack(),
        };
        var target = new Border { Background = Brushes.White };
        var animation = PrestoAvalonia.RunOnCompositor(target, parameters);
        animation.Revert();

        var compositor = element.Compositor;
        var undrawn = compositor.CreateContainerVisual();
        var brush = compositor.CreateSolidColorBrush();
        foreach (var track in CompositorCompiler.Compile(0, [target], PrestoAvalonia.ForCompositor(parameters)).Tracks)
        {
            CompositionObject driven = track.Kind == CompositorTrackKind.Brush ? brush : undrawn;
            var property = track.Address.Member ?? track.Kind.ToString();
            driven.StartAnimation(property, CompositorTracks.Build(driven, track));
            driven.StopAnimation(property);
        }
        undrawn.StartAnimation("CenterPoint", compositor.CreateExpressionAnimation("Vector3(this.Target.Size.X * 0.5, this.Target.Size.Y * 0.5, 0)"));
        undrawn.StopAnimation("CenterPoint");
    }

    private static void RunOnAttach(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var visual = (Visual)sender!;
        visual.AttachedToVisualTree -= RunOnAttach;
        Run(visual);
    }
}
