using Avalonia;
using Avalonia.Input;
using Avalonia.Layout;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Draggables;

public sealed partial class Draggable
{
    private static double Snapped(double value, Func<double, double>? snap, double min, double max) =>
        Utils.Clamp(Utils.Round(snap?.Invoke(value) ?? value, 5), min, max);

    private void HandleRender(Animatable _)
    {
        var hasReleased = _phase == DragPhase.Released;
        var x = X;
        var y = Y;
        var dx = x - _prevX;
        var dy = y - _prevY;
        _prevX = x;
        _prevY = y;
        if (_updated && (dx != 0 || dy != 0))
            _parameters.OnUpdate?.Invoke(this);
        if (!hasReleased)
        {
            _updated = false;
        }
        else
        {
            ComputeVelocity(dx, dy);
            Angle = Math.Atan2(dy, dx);
        }
        if (!IsGrabbed && _parameters.DropHit != DropHit.Pointer)
            HoverZones();
    }

    private void HandleSettle(Animatable _)
    {
        // Cleared before the callback so a drag started from inside it is not taken for the tail of this one.
        if (_phase == DragPhase.Released)
            _phase = _pending is null ? DragPhase.Idle : DragPhase.Pending;
        if (_manual)
            return;
        // A grab pauses the release into a settle here; its drop waits for the next release.
        var dropping = _hovering && !IsGrabbed;
        // Taken before OnSettle, so a Reset there does not swallow the drop.
        var zone = Zone;
        if (dropping)
            _hovering = false;
        // Before the callbacks, so a drop measures and animates the target at rest.
        if (!IsGrabbed)
            Lower();
        ClearVelocity();
        _parameters.OnSettle?.Invoke(this);
        if (!dropping)
        {
            if (_copy is { IsFading: false })
                RemoveCopy();
            return;
        }
        if (zone is null)
        {
            if (_parameters.DropMiss == DropMiss.ReturnHome && Home() is { } home && (X != home.X || Y != home.Y))
                ReturnTo(home);
            else
                FadeCopy();
            _parameters.OnDropMiss?.Invoke(this);
            return;
        }
        Zone = zone;
        try
        {
            _parameters.OnDrop?.Invoke(this);
        }
        finally
        {
            MoveZone(null);
            RemoveCopy();
        }
    }

    private void FadeCopy()
    {
        if (_copy?.Host.Parent is null)
            return;
        // First, so a lift of the opacity does not play under the fade.
        Lower();
        _copy.Fade(RemoveCopy);
    }

    private void RemoveCopy()
    {
        if (_copy is null || IsGrabbed)
            return;
        // Or a return cut short would play on when the next grab attaches the host.
        Halt();
        _copy.EndFade();
        if (_copy.Host.Parent is null)
            return;
        // First, as Avalonia hands the capture of an element that leaves the tree to its parent.
        ReleasePointer();
        _copy.Remove();
    }

    private void HandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
            Release();
    }

    private void HandleCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
            Release();
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !IsGrabbed)
            return;
        e.Handled = true;
        Release(cancel: true);
    }

    private void Release(bool cancel = false)
    {
        if (!IsGrabbed)
            return;
        var isLeftToOther = _phase != DragPhase.Dragging && (_shared || IsShared());
        // Cleared first: dropping the capture raises PointerCaptureLost, which lands back here.
        _phase = DragPhase.Idle;
        _shared = false;
        _updateTicker.Pause();
        ReleasePointer();
        if (_copy is null)
            TakeCursor(_hoverCursor);
        _lift?.Reverse();

        if (isLeftToOther)
        {
            HandleSettle(Animate);
            _parameters.OnRelease?.Invoke(this);
            return;
        }

        if (cancel)
        {
            var missed = _hovering;
            var home = Home();
            // Cleared before the return, which settles at once when the target is already home.
            EndDrop();
            if (home is null)
                FadeCopy();
            ReturnTo(home ?? new Point(X, Y));
            _parameters.OnRelease?.Invoke(this);
            if (missed)
                _parameters.OnDropMiss?.Invoke(this);
            return;
        }

        var toParent = WindowToParent();
        var unapplied = AlongLock(new Point(_pointerX - _appliedX, _pointerY - _appliedY) * toParent);
        var velocity = ComputeVelocity(unapplied.X, unapplied.Y);
        var angle = Angle = PointerAngle(toParent);
        var longest = _parameters.ReleaseInertia is { } inertia
            ? FlingRelease(inertia, velocity * Math.Cos(angle), velocity * Math.Sin(angle))
            : Throw(velocity, angle);

        ScrollInView(longest, _scrollThreshold, _releaseEase);

        var snapped = (LockedAxis != Orientation.Vertical && _snapX != null && _destX != _snappedX)
            || (LockedAxis != Orientation.Horizontal && _snapY != null && _destY != _snappedY);
        _snappedX = _destX;
        _snappedY = _destY;
        if (snapped)
            _parameters.OnSnap?.Invoke(this);

        _updated = true;
        _phase = DragPhase.Released;
        _parameters.OnRelease?.Invoke(this);
    }

    // The upstream release: projected along the throw, cushioned past the bounds and snapped. Returns the longest axis duration.
    private double Throw(double velocity, double angle)
    {
        var x = X;
        var y = Y;
        var offX = OffX;
        var offY = OffY;
        var thrown = velocity * ReleaseDistance;
        var friction = 1 - _releaseContainerFriction;
        var thrownX = x + Math.Cos(angle) * thrown;
        var thrownY = y + Math.Sin(angle) * thrown;
        var cushionedX = TransformMath.Cushion(thrownX, _boundsLeft, _boundsRight, friction);
        var cushionedY = TransformMath.Cushion(thrownY, _boundsTop, _boundsBottom, friction);
        // The axis a lock turned away from stays where it is, unsnapped.
        var destX = _destX = LockedAxis == Orientation.Vertical ? x : Snapped(cushionedX, _snapX, _boundsLeft, _boundsRight);
        var destY = _destY = LockedAxis == Orientation.Horizontal ? y : Snapped(cushionedY, _snapY, _boundsTop, _boundsBottom);
        var outOfBounds = (!offX && (thrownX < _boundsLeft || thrownX > _boundsRight))
            || (!offY && (thrownY < _boundsTop || thrownY > _boundsBottom));

        double durationX = 0, durationY = 0, longest = 0;
        Ease easeX = _releaseEase, easeY = _releaseEase;
        _overshoot.X = x;
        _overshoot.Y = y;

        if (!offX)
        {
            durationX = ReleaseDuration(_releaseSpringX, x, destX, _boundsLeft, _boundsRight, thrown, velocity, offY);
            if (_hasReleaseSpring)
                easeX = _releaseSpringX.Ease;
            longest = Math.Max(longest, durationX);
        }

        if (!offY)
        {
            durationY = ReleaseDuration(_releaseSpringY, y, destY, _boundsTop, _boundsBottom, thrown, velocity, offX);
            if (_hasReleaseSpring)
                easeY = _releaseSpringY.Ease;
            longest = Math.Max(longest, durationY);
        }

        if (!_hasReleaseSpring && outOfBounds && friction != 0 && (durationX != 0 || durationY != 0))
        {
            // Two additive tweens: out to where the throw would have landed, then back to the clamped destination.
            using var origin = PrestoDiagnostics.Origin("Draggable");
            _overshootOut = Presto.Animate(_overshoot, new AnimationParams
            {
                ["X"] = new TweenParams { To = cushionedX, Duration = durationX * .65 },
                ["Y"] = new TweenParams { To = cushionedY, Duration = durationY * .65 },
                Ease = _releaseEase,
                Composition = Composition.Additive,
            });
            _overshootBack = Presto.Animate(_overshoot, new AnimationParams
            {
                ["X"] = new TweenParams { To = destX, Duration = durationX },
                ["Y"] = new TweenParams { To = destY, Duration = durationY },
                Ease = _releaseEase,
                Composition = Composition.Additive,
            });
            _overshootTicker.Stretch(Math.Max(durationX, durationY)).Restart();
        }
        else
        {
            SetAxes(offX ? null : destX, durationX, easeX, offY ? null : destY, durationY, easeY);
        }
        return longest;
    }

    // Null for a copy that has no way back: its source is gone, shows another item or is out of view, or motion is reduced.
    private Point? Home()
    {
        if (_copy is null)
            return new Point(_grabValueX, _grabValueY);
        if (_engine.Defaults.ReducedMotion || _copy.Host.Parent is not Visual layer)
            return null;
        var source = Source!;
        if (!source.IsEffectivelyVisible || !Equals(source.DataContext, Item) || Drawn(source, layer) is not { } drawn)
            return null;
        if (_scroller is { } scroller && !(Drawn(source, scroller) is { } seen && new Rect(scroller.Viewport).Intersects(seen)))
            return null;
        return new Point(_grabValueX + drawn.X - _copy.Host.Margin.Left, _grabValueY + drawn.Y - _copy.Host.Margin.Top);
    }

    private void ReturnTo(Point home)
    {
        _updated = true;
        _phase = DragPhase.Released;
        _destX = _snappedX = home.X;
        _destY = _snappedY = home.Y;
        SetAxes(
            home.X, ReturnDuration(_releaseSpringX, X, home.X), _hasReleaseSpring ? _releaseSpringX.Ease : _releaseEase,
            home.Y, ReturnDuration(_releaseSpringY, Y, home.Y), _hasReleaseSpring ? _releaseSpringY.Ease : _releaseEase);
    }

    // A zero duration write completes inside Set, so a move on one axis alone would settle before the other axis is written.
    private void SetAxes(double? x, double durationX, EaseValue? easeX, double? y, double durationY, EaseValue? easeY)
    {
        var writesX = !_disabledX && x is not null;
        var writesY = !_disabledY && y is not null;
        var manual = _manual;
        _manual = true;
        if (writesX)
            Animate.Set(_xProp, x!.Value, durationX, easeX);
        if (writesY)
            Animate.Set(_yProp, y!.Value, durationY, easeY);
        _manual = manual;
        if (!manual && (writesX || writesY) && (!writesX || durationX == 0) && (!writesY || durationY == 0))
            HandleSettle(Animate);
    }

    private double ReturnDuration(Spring spring, double from, double to)
    {
        spring.Velocity = 0;
        return from == to ? 0 : SettlingDuration(spring);
    }

    private double SettlingDuration(Spring spring) =>
        _hasReleaseSpring ? spring.SettlingDuration : spring.SettlingDuration - Spring.RestDuration * Globals.TimeScale;

    // A null velocity carries on at the axis's current speed. Returns the longest axis duration.
    private double FlingRelease(Inertia template, double? velocityX, double? velocityY)
    {
        var longest = 0d;
        if (!OffX)
            _destX = Fling(_xProp, velocityX, template, _snapX, _boundsLeft, _boundsRight, ref longest);
        if (!OffY)
            _destY = Fling(_yProp, velocityY, template, _snapY, _boundsTop, _boundsBottom, ref longest);
        return longest;
    }

    // Returns where the axis comes to rest.
    private double Fling(string property, double? velocity, Inertia template, Func<double, double>? snap, double min, double max, ref double longest)
    {
        // A target larger than its container inverts its bounds, which Inertia rejects.
        var settings = template with { ModifyTarget = template.ModifyTarget ?? snap, Min = Math.Min(min, max), Max = Math.Max(min, max) };
        if (velocity is { } v)
            Animate.Fling(property, v, settings);
        else
            Animate.Fling(property, settings);
        var animation = Animate.Animations[Presto.Canonicalize(_dragging, property)];
        longest = Math.Max(longest, animation.Duration);
        var tween = animation._headTween!;
        // The ease's end rather than the to-number: a release on a bound moving outward peaks there and comes back.
        return Utils.Round(tween._fromNumber + (tween._toNumber - tween._fromNumber) * tween._ease(1), 5);
    }

    // Null when no release is in flight; the overshoot leaves Released mid-throw, so its ticker is checked first.
    private double? ReleaseRemaining()
    {
        if (!_overshootTicker.Paused)
            return _overshootTicker.Duration - _overshootTicker.CurrentTime;
        if (_phase != DragPhase.Released)
            return null;
        double? remaining = null;
        foreach (var animation in Animate.Animations.Values)
        {
            if (!animation.Paused)
                remaining = Math.Max(remaining ?? 0, animation.Duration - animation.CurrentTime);
        }
        return remaining;
    }

    private void RetargetRelease(double remaining)
    {
        if (_parameters.ReleaseInertia is { } inertia)
        {
            if (Utils.Clamp(_destX, _boundsLeft, _boundsRight) == _destX && Utils.Clamp(_destY, _boundsTop, _boundsBottom) == _destY)
                return;
            FlingRelease(inertia, null, null);
            _snappedX = _destX;
            _snappedY = _destY;
            return;
        }
        var destX = Snapped(_destX, _snapX, _boundsLeft, _boundsRight);
        var destY = Snapped(_destY, _snapY, _boundsTop, _boundsBottom);
        if (destX == _destX && destY == _destY)
            return;
        _overshootTicker.Pause();
        _overshootOut?.Cancel();
        _overshootBack?.Cancel();
        _overshootOut = _overshootBack = null;
        // The overshoot ticker leaves _manual set, which would swallow the settle this write ends in.
        _manual = false;
        _destX = _snappedX = destX;
        _destY = _snappedY = destY;
        SetAxes(destX, remaining, _releaseEase, destY, remaining, _releaseEase);
    }

    private double ReleaseDuration(Spring spring, double from, double to, double min, double max, double thrown, double velocity, bool otherAxisDisabled)
    {
        // On a single axis the spring is launched along the throw instead of at the raw pointer speed.
        var direction = to == max ? from > max ? -1 : 1 : from < min ? -1 : 1;
        var distance = Utils.Round(from - to, 0);
        spring.Velocity = otherAxisDisabled && _hasReleaseSpring
            ? distance != 0 ? thrown * direction / Math.Abs(distance) : 0
            : velocity;
        return from == to ? 0 : SettlingDuration(spring);
    }
}
