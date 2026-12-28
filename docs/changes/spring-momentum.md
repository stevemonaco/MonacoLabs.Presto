# Keep a spring's momentum when another animation replaces it

## Why

A spring that takes over a moving property starts from rest. `card.Animate(b => b.X(200).Ease(spring))` in mid-flight, or a `Motion` hover that turns into a press, stops the property and starts it again, which shows as a hitch. Carrying speed across an interruption is most of what makes a spring feel physical.

Presto already does it in three places: `Animatable` with `PreserveVelocity` (used by `Tilt` and the followers), `ContentSizeTransition`, and the layout motions built on it. The plain `Animate` call and state motion, the two forms the guide recommends, do not.

- CORE-EASES leaves momentum to `PreserveVelocity`, which only `Animatable` has.
- BRIDGE-MOTION rejected it for states ("Interrupted state springs restart at rest velocity") with "Reason: not recorded".

Backlog: "Carry a spring's velocity into the animation that replaces it".

## What

`PreserveVelocity`, a `bool?` on `AnimationParams` with a builder method and a default on `PrestoDefaults`. When it is true, a tween with a spring ease that replaces a running tween of the same property starts at the speed the value has, whatever ease the old tween used.

It applies when all of these hold, and otherwise the spring starts from rest as today:

- The new tween composes by `Replace` and is the property's first keyframe.
- It belongs to a root animation without a delay. A delayed tween holds the value still first, so there is no speed left to keep.
- The old tween has begun, has not ended, and is not paused.

`Motion` states turn it on for themselves. `Animate` leaves it off unless the call or `PrestoDefaults` says otherwise.

It works the same on both threads: a compositor animation is sampled from a paused mirror `Animation`, so the mirror gets the thrown spring and the speed is read from the mirror it takes over from (BRIDGE-THREAD-015 already reads the value there).

**What does not change:** `Animatable`'s own `PreserveVelocity`, `Overlap`, `Additive` and `Offset`, eases that are not springs, timeline children, and every ported timing test.

## Decisions

**Off for `Animate`, on for `Motion` states.** Reason: the core's springs are ported and start at rest, and a carried speed changes the settling time that `Duration` and `Then` report. A state has no handle that anyone reads, and it is interrupted all the time. Rejected: on everywhere, which changes existing animations silently; off everywhere, which leaves the hitch in the most common case. Accepted: every existing springy state looks different when it is interrupted, which a preview version may change.

**The speed comes from the old tween, not from measuring the value.** `Animatable.Velocity` differentiates the running ease. Reason: it is exact, needs no history and allocates nothing. Rejected: a `VelocityTracker` per property.

**The spring is copied and thrown, per channel.** As `Animatable.CarryMomentum` and `CarryChannelMomentum` do, so colors, points and thicknesses keep momentum too. The copies do not raise the spring's `OnComplete`, which CORE-ANIMATABLE already accepts. The three implementations become one shared helper.

**A distance near zero is widened to fit the speed**, as `ContentSizeTransition` does, since a spring's velocity is relative to its distance and has a limit.

**Timeline children are left out.** Reason: their durations are fixed when the timeline is built, before anything is interrupted.

## Spec changes

- **CORE-COMPOSITION**: added, the rule and its conditions above; that a tween failing any of them starts from rest; that the animation's duration is that of the thrown spring.
- **CORE-ANIMATION**: added, `PreserveVelocity` on the params and its default.
- **BRIDGE-MOTION**: added, that a state's spring keeps the speed of the property it takes over, on both threads. The decision "Interrupted state springs restart at rest velocity" is replaced by the first decision above.
- **BRIDGE-THREAD**: added, that a takeover's spring starts at the speed of the mirror it takes over from.
- **CORE-EASES**: the decision on upstream's chained ease names the new parameter too.

## Tasks

1. **One helper.** Move the thrown-spring code out of `Animatable` and `ContentSizeTransition` into one internal place, with no behavior change. Their existing tests are the check.
2. **Core.** The parameter, the builder method, the default, and the takeover in `Composer`. Tests: speed is continuous across a replace for a number, a color and a point; an old tween that is not a spring hands its speed over; a delayed, paused, completed or additive case starts from rest; a retarget to the current value still moves; the duration is the thrown spring's; off by default.
3. **Compositor.** Tests that a compiled takeover starts at the mirror's speed, and that both threads sample the same curve.
4. **States.** On in the tracker, both threads. Tests: hover to press and back, and a reduced-motion form that is not a spring.
5. **Docs and allocation.** GUIDE's spring section, CHANGELOG, `PublicAPI.Unshipped.txt`. The allocation tests stay within budget, since a takeover allocates but a tick does not.
6. **Look at it** on the Desktop gallery: the state motion pages, hovering and pressing quickly, at 1× and 0.1×.

## Open questions

None.
