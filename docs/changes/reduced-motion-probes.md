# Read the reduced-motion setting on Android and Linux

## Why

`FollowSystemReducedMotion` and `MotionPreference.System` read the OS setting on Windows, macOS, iOS and in the browser. On Android and Linux they read unknown and leave the flag alone (BRIDGE-REDUCED-009). A user who turned animations off there still gets all of them, unless the app passes a probe of its own. Neither the gallery nor Tempo does, so both ignore the setting on Android.

Backlog: "Built-in reduced-motion probes for Android and Linux".

## What

**Android: the app's head supplies the probe, and the guide gives the line.**

```csharp
PrestoAvalonia.SystemReducedMotionProbe = static () => OperatingSystem.IsAndroidVersionAtLeast(26) ? !ValueAnimator.AreAnimatorsEnabled() : null;
```

`AreAnimatorsEnabled` needs API level 26, and both heads support 24, where the setting reads unknown. It is false when the user removed animations or set the animator duration scale to 0, and also in Battery Saver. The gallery's and Tempo's Android heads get the line.

**Linux: a built-in probe over the desktop portal.** `org.freedesktop.portal.Settings` has the key `reduced-motion` in the namespace `org.freedesktop.appearance`: 1 means reduced, and 0 no preference. xdg-desktop-portal has had it since 1.21, released in January 2026. A missing portal, bus or key reads unknown, as today.

Both are read again when a window or the app is activated, as on the other platforms.

**What does not change:** following stays opt-in, a probe the app passes still wins, and unknown still leaves the flag alone.

## Decisions

**No built-in Android probe.** Reason: the bridge targets plain `net10.0`, and calling Java from there means hand-written JNI. An `android` target would make every build of the bridge need the Android workload. The head has the API at hand and needs one line. Rejected: both of those, and a package for one line.

**Battery Saver counts as reduced on Android.** Reason: the system turns its own animations off then too. An app that disagrees reads `Settings.Global` itself.

**The Linux read is asynchronous and cached.** Reason: a call over D-Bus can take a while or time out, and the probe is read on the UI thread. The first read answers unknown until the reply comes, and then the follower reads again.

## Spec changes

- **BRIDGE-REDUCED**:
  - Changed: BRIDGE-REDUCED-009, Linux leaves the list of platforms that read unknown.
  - Added: what the Linux probe reads, that it never blocks the UI thread, and that a missing portal or key reads unknown.
  - Changed: the decision on Presto's own probes, with the reason for Android above, and the open item, which goes.

## Tasks

1. **Android.** The line in both Android heads and in GUIDE. Check on a phone: turn on Remove animations, return to the app, and the gallery's preference shows reduced; the same with Battery Saver. This needs an Android build.
2. **Linux, on a Linux machine.** Settle the open question, write the probe, and check it on GNOME and KDE with a portal of 1.21 or newer and with an older one. Tests cover the parsing and the missing cases, as the build machine has no portal.
3. **Docs**: GUIDE's reduced-motion section and its Platforms table, and CHANGELOG.

Task 1 does not wait for task 2.

## Open questions

- How does the bridge talk D-Bus? .NET has no client. The choices are a package dependency, for every platform, or calls into a library the desktop already has. Recommended: decide it on a Linux machine as part of task 2, and if neither is clean, ship Linux as a probe in the guide, like Android.
