using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Effects;

/// <summary>
/// The black overlay the <c>Scrim</c> shorthand animates, one per <see cref="Visual"/>: a composition visual in the visual's
/// child-visual slot, above its content and the size of its bounds, there only while the scrim is above 0 or a compositor
/// animation plays on it.
/// </summary>
/// <remarks>
/// The opacity kept here is the UI thread's. A compositor animation plays on the same overlay and keeps its own value in its
/// mirror, so a run taken over on the other thread never draws a second overlay.
/// </remarks>
internal sealed class ScrimComposer : IDisposable
{
    private static readonly ConditionalWeakTable<Visual, ScrimComposer> s_composers = new();

    private static readonly AttachedProperty<bool> WarnedProperty =
        AvaloniaProperty.RegisterAttached<Visual, bool>("Warned", typeof(ScrimComposer));

    private readonly Visual _visual;
    private CompositionSolidColorVisual? _overlay;
    private double _opacity;
    private bool _played;
    private bool _kept;

    private ScrimComposer(Visual visual)
    {
        _visual = visual;
        visual.AttachedToVisualTree += HandleAttached;
        visual.PropertyChanged += HandlePropertyChanged;
    }

    public static double Get(Visual visual) => s_composers.TryGetValue(visual, out var composer) ? composer._opacity : 0;

    public static void Set(Visual visual, double opacity)
    {
        opacity = Math.Clamp(opacity, 0, 1);
        if (!s_composers.TryGetValue(visual, out var composer))
        {
            if (opacity == 0)
                return;
            s_composers.Add(visual, composer = new ScrimComposer(visual));
        }
        composer._opacity = opacity;
        composer.Show();
    }

    public static void Revert(Visual visual) => Set(visual, 0);

    /// <summary>Starts <paramref name="track"/> on the overlay's opacity, or writes its first value while paused, making the overlay when the visual has none.</summary>
    public static void Play(Visual visual, CompiledTrack track, bool playing)
    {
        var composer = s_composers.GetValue(visual, static visual => new ScrimComposer(visual));
        if (composer.Overlay() is not { } overlay)
            return;
        composer._played = true;
        overlay.StopAnimation(nameof(CompositionVisual.Opacity));
        if (playing)
            overlay.StartAnimation(nameof(CompositionVisual.Opacity), CompositorTracks.Build(overlay, track));
        else
            CompositorTracks.Write(overlay, CompositorTrackKind.Opacity, track.Values[0]);
    }

    /// <summary>Stops the animation on the overlay, leaving it where it stands.</summary>
    public static void Stop(Visual visual)
    {
        if (s_composers.TryGetValue(visual, out var composer))
            composer._overlay?.StopAnimation(nameof(CompositionVisual.Opacity));
    }

    /// <summary>Takes the overlay away, for a compositor animation that rests at 0.</summary>
    public static void Hide(Visual visual)
    {
        if (s_composers.TryGetValue(visual, out var composer))
            composer.Hide();
    }

    /// <summary>Stands the overlay where the UI thread has it, gone at 0, once the compositor animation that played on it has let go.</summary>
    public static void Restore(Visual visual)
    {
        if (s_composers.TryGetValue(visual, out var composer))
            composer.Show();
    }

    /// <summary>
    /// Keeps the overlay <paramref name="visual"/> carries on it, at 0 too, until what this returns is disposed, so that a run
    /// reverted before the one that takes over starts leaves its overlay to it.
    /// </summary>
    public static IDisposable? Keep(Visual visual)
    {
        if (s_composers.TryGetValue(visual, out var composer))
            composer._kept = true;
        return composer;
    }

    public void Dispose()
    {
        _kept = false;
        Show();
    }

    private void Show()
    {
        if (_opacity > 0)
        {
            if (Overlay() is not { } overlay)
                return;
            // The client value is where the UI thread left it, so a write over a compositor animation has to get past the equality guard.
            if (_played)
                CompositorTracks.Write(overlay, CompositorTrackKind.Opacity, [_opacity]);
            else
                overlay.Opacity = (float)_opacity;
            _played = false;
        }
        // A compositor animation keeps the overlay it plays on when the UI thread's own run is reverted under it.
        else if (!_kept && CompositorRegistry.Holder(_visual, CompositorTrackKind.Scrim) == null)
        {
            Hide();
        }
    }

    private void Hide()
    {
        if (_overlay != null && ElementComposition.GetElementChildVisual(_visual) == _overlay)
            ElementComposition.SetElementChildVisual(_visual, null);
        _overlay = null;
        if (_opacity > 0)
            return;
        _visual.AttachedToVisualTree -= HandleAttached;
        _visual.PropertyChanged -= HandlePropertyChanged;
        s_composers.Remove(_visual);
    }

    // Null outside the visual tree, where the value waits for the attach, and on a visual whose slot something else holds.
    private CompositionSolidColorVisual? Overlay()
    {
        var child = ElementComposition.GetElementChildVisual(_visual);
        if (child != null && child != _overlay)
            return Taken();
        var element = ElementComposition.GetElementVisual(_visual);
        // Avalonia puts the child back when the visual attaches again, unless it attaches under another compositor.
        if (child != null && (element == null || element.Compositor == child.Compositor))
            return _overlay;
        if (element == null)
            return null;
        _overlay = element.Compositor.CreateSolidColorVisual();
        _overlay.Color = Colors.Black;
        _overlay.Size = new Vector(_visual.Bounds.Width, _visual.Bounds.Height);
        _overlay.Opacity = (float)_opacity;
        _played = false;
        ElementComposition.SetElementChildVisual(_visual, _overlay);
        return _overlay;
    }

    private CompositionSolidColorVisual? Taken()
    {
        _overlay = null;
        _opacity = 0;
        if (_visual.GetValue(WarnedProperty))
            return null;
        _visual.SetValue(WarnedProperty, true);
        Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
            _visual,
            "Presto draws no Scrim on this {Type}: its composition child visual is taken (by a CompositorCanvas, an AnimatedText, a Ripple or the app). Animate the Scrim of an element around it.",
            _visual.GetType().Name);
        return null;
    }

    private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e) => Show();

    private void HandlePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.BoundsProperty && _overlay != null)
            _overlay.Size = new Vector(_visual.Bounds.Width, _visual.Bounds.Height);
    }
}
