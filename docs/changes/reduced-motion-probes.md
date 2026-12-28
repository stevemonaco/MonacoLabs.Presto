# Read the reduced-motion setting on Android

## Why

`FollowSystemReducedMotion` and `MotionPreference.System` read the OS setting on Windows, macOS, iOS and in the browser. On Android they read unknown and leave the flag alone (BRIDGE-REDUCED-009). A user who turned animations off there still gets all of them, unless the app passes a probe of its own. Neither the gallery nor Tempo does, so both ignore the setting on Android.

Linux has the same gap. Its probe needs a Linux desktop to choose how to reach D-Bus and to test it, so it stays in the backlog.

## What

The app's head supplies the probe, and the guide gives the line.

```csharp
PrestoAvalonia.SystemReducedMotionProbe = static () => OperatingSystem.IsAndroidVersionAtLeast(26) ? !ValueAnimator.AreAnimatorsEnabled() : null;
```

`AreAnimatorsEnabled` needs API level 26, and both heads support 24, where the setting reads unknown. It is false when the user removed animations or set the animator duration scale to 0, and also in Battery Saver. The gallery's and Tempo's Android heads get the line.

It is read again when a window or the app is activated, as on the other platforms.

**What does not change:** following stays opt-in, a probe the app passes still wins, and unknown still leaves the flag alone.

## Decisions

**No built-in Android probe.** Reason: the bridge targets plain `net10.0`, and calling Java from there means hand-written JNI. An `android` target would make every build of the bridge need the Android workload. The head has the API at hand and needs one line. Rejected: both of those, and a package for one line.

**Battery Saver counts as reduced on Android.** Reason: the system turns its own animations off then too. An app that disagrees reads `Settings.Global` itself.

## Spec changes

- **BRIDGE-REDUCED**: the decision on Presto's own probes gains the reason for Android above and what the head passes instead. BRIDGE-REDUCED-009 stays as it is, and its open item narrows to Linux.

## Tasks

1. **The line** in both Android heads, and in GUIDE's reduced-motion section and its Platforms table. Build both heads. CHANGELOG only if a package changes.
2. **The check on a phone** becomes a line under the backlog's manual checks: turn on Remove animations, return to the app, and the gallery's preference shows reduced; the same with Battery Saver.

## Open questions

None.