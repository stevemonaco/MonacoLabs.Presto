using Avalonia;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Prebuilt;

namespace MonacoLabs.Presto;

/// <summary>An active <see cref="Skeleton"/> container: the one animation over its bones, rebuilt at its phase when they or their places change.</summary>
internal sealed class SkeletonSpan
{
    private static readonly AttachedProperty<bool> WarnedProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Warned", typeof(SkeletonSpan));

    private readonly Control _control;
    private readonly List<(Control Bone, Matrix? Place)> _bones = [];
    private CompositorAnimation? _animation;
    private Engine? _engine;
    private Size _size;
    private double _phase;
    private bool _reduced;
    private bool _stale;
    private bool _built;

    public SkeletonSpan(Control control)
    {
        _control = control;
        control.AttachedToVisualTree += HandleAttached;
        control.DetachedFromVisualTree += HandleDetached;
        if (control.IsAttachedToVisualTree())
            HandleAttached(null, null);
    }

    public void Release()
    {
        _control.AttachedToVisualTree -= HandleAttached;
        _control.DetachedFromVisualTree -= HandleDetached;
        HandleDetached(null, null);
    }

    /// <summary>Has the next layout pass rebuild the sweep, when every bone has its place and the frame is yet to be drawn.</summary>
    public void Schedule()
    {
        _stale = true;
        _control.InvalidateArrange();
    }

    /// <summary>Gives <paramref name="bone"/> its own brush back, leaving the others sweeping.</summary>
    public void Drop(Control bone)
    {
        bone.ClearValue(Skeleton.OwnerProperty);
        // Without its last bone the animation has no clock to read the position from.
        if (_bones.Count == 1)
            _phase = _animation!.CurrentTime;
        _bones.RemoveAll(held => held.Bone == bone);
        _animation!.Drop(bone);
    }

    private void Rebuild()
    {
        _stale = false;
        using var current = _engine!.MakeCurrent();
        using var origin = PrestoDiagnostics.Origin("Skeleton");
        var reduced = _engine.Defaults.ReducedMotion;
        if (_bones.Count > 0)
            _phase = _animation!.CurrentTime;
        if (reduced != _reduced)
            _phase = 0;
        Clear();
        _reduced = reduced;
        _size = _control.Bounds.Size;
        foreach (var bone in Skeleton.BonesBelow(_control))
        {
            if (SheenGradient.BaseOf(bone) == null)
                Warn(bone);
            if (SheenGradient.FillOf(bone) == null)
                continue;
            bone.GetValue(Skeleton.OwnerProperty)?.Drop(bone);
            bone.SetValue(Skeleton.OwnerProperty, this);
            _bones.Add((bone, _control.TransformToVisual(bone)));
        }
        if (_bones.Count == 0)
            return;
        var sheen = Loading.SheenAcross(_control, Skeleton.GetHighlight(_control)).Autoplay(false);
        _animation = PrestoAvalonia.AnimateOnCompositor(_bones.Select(held => held.Bone), sheen).Seek(_phase).Play();
    }

    private void Clear()
    {
        _animation?.Revert();
        _animation = null;
        foreach (var (bone, _) in _bones)
            bone.ClearValue(Skeleton.OwnerProperty);
        _bones.Clear();
    }

    private static void Warn(Control bone)
    {
        if (bone.GetValue(WarnedProperty))
            return;
        bone.SetValue(WarnedProperty, true);
        Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
            bone,
            "Skeleton.IsBone is set on this {Type}, which has no solid Background (a shape's Fill) to sweep. It sweeps from gray, or stays still if it has no such property.",
            bone.GetType().Name);
    }

    private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs? e)
    {
        if (_engine != null)
            return;
        _engine = ReducedMotionFollowers.Add(Schedule);
        _control.LayoutUpdated += HandleLayoutUpdated;
        Schedule();
    }

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs? e)
    {
        if (_engine == null)
            return;
        ReducedMotionFollowers.Remove(_engine, Schedule);
        _engine = null;
        _control.LayoutUpdated -= HandleLayoutUpdated;
        Clear();
        _phase = 0;
    }

    private void HandleLayoutUpdated(object? sender, EventArgs e)
    {
        // Not the bones' Bounds, which stay the same when only an element between moves.
        _stale |= _size != _control.Bounds.Size || _bones.Exists(held => _control.TransformToVisual(held.Bone) != held.Place);
        if (!_stale || _built)
            return;
        _built = true;
        ElementComposition.GetElementVisual(_control)!.Compositor.RequestCompositionUpdate(HandleCommit);
        // A scope running code that lays out would take the animation, and revert it with its own.
        if (_engine!.CurrentScope == null)
            Rebuild();
    }

    private void HandleCommit()
    {
        _built = false;
        if (_stale && _engine != null)
            Schedule();
    }
}
