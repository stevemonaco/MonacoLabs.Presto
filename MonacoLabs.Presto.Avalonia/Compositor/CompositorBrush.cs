using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;
using AvaloniaCompositor = Avalonia.Rendering.Composition.Compositor;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// The composition brush a compositor animation draws one brush property of its target with, of the kind the mirror
/// draws and with one gradient stop per reconciled stop, held on the property at <see cref="Avalonia.Data.BindingPriority.Animation"/> priority.
/// </summary>
internal sealed class CompositorBrush
{
    private readonly CompositorScratch.BrushSlot _slot;
    private readonly Tween _end;
    private readonly AnimatedValue<IBrush?> _hold;
    private readonly List<TrackAddress> _started = [];
    private CompositionBrush? _brush;
    private CompositionGradientStop[] _stops = [];

    public CompositorBrush(Visual visual, Animation mirror, AvaloniaProperty property)
    {
        _slot = ((CompositorScratch)mirror._headTween!.Target).Brush(property);
        Tween? end = null;
        for (var tween = mirror._headTween; tween != null; tween = tween._next)
        {
            if (tween.Accessor == _slot)
                end = tween;
        }
        _end = end!;
        _hold = new AnimatedValue<IBrush?>(visual, property);
    }

    public AvaloniaProperty Property => _slot.Property;

    /// <summary>Starts <paramref name="track"/> on the brush, or writes its first value while paused, and draws the brush.</summary>
    public void Play(AvaloniaCompositor compositor, CompiledTrack track, bool playing)
    {
        // A brush drawn under another compositor throws, so a target that moved there gets a brush of its own.
        if (_brush?.Compositor != compositor)
            Create(compositor);
        var address = track.Address;
        var target = Target(address);
        target.StopAnimation(address.Member!);
        if (playing)
        {
            target.StartAnimation(address.Member!, CompositorTracks.Build(target, track));
            if (!_started.Contains(address))
                _started.Add(address);
        }
        else
        {
            CompositorTracks.Write(target, address.Member!, track.Values[0]);
        }
        _hold.Push(_brush);
    }

    /// <summary>Stops every animation started on the brush and its stops, leaving it where it stands.</summary>
    public void Stop()
    {
        foreach (var address in _started)
            Target(address).StopAnimation(address.Member!);
        _started.Clear();
    }

    /// <summary>Holds the mirror's brush, encoded by the brush codec, in place of the composition brush, which stops.</summary>
    public void Settle()
    {
        _hold.Push(_slot.Value);
        Stop();
    }

    /// <summary>Stops the brush and lets go of the property, so the control's own brush is drawn again.</summary>
    public void Release()
    {
        Stop();
        _hold.Dispose();
    }

    private void Create(AvaloniaCompositor compositor)
    {
        Stop();
        _stops = new CompositionGradientStop[BrushCodec.StopCount(_end)];
        for (var i = 0; i < _stops.Length; i++)
            _stops[i] = compositor.CreateGradientStop();
        _brush = BrushCodec.DrawnKind(_end) switch
        {
            BrushCodec.Solid => compositor.CreateSolidColorBrush(),
            BrushCodec.Linear => compositor.CreateLinearGradientBrush(),
            BrushCodec.Radial => compositor.CreateRadialGradientBrush(),
            _ => compositor.CreateConicGradientBrush(),
        };
        if (_brush is CompositionGradientBrush gradient)
            gradient.GradientStops = [.. _stops];
        BrushCodec.ApplyDiscrete(_end, _brush);
    }

    private CompositionObject Target(TrackAddress address) => address.Stop < 0 ? _brush! : _stops[address.Stop];
}
