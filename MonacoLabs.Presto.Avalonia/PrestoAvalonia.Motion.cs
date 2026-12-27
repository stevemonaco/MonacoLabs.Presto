using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using MonacoLabs.Presto.Bindings;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    private static readonly List<SystemMotionReader> s_systemMotionReaders = [];
    private static bool s_reducedMotionHooked;
    private static MotionPreference? s_motionPreference;
    private static Func<bool?>? s_systemReducedMotionProbe;
    private static IDisposable? s_preferenceFollower;

    /// <summary>
    /// Where <see cref="PrestoDefaults.ReducedMotion"/> of <see cref="Presto.Engine"/> comes from: the OS setting, followed
    /// through <see cref="SystemReducedMotionProbe"/>, or fixed off or on. <c>null</c>, the default, stops following and leaves
    /// the flag to the app. <see cref="PrestoDefaults.ReduceAll"/> is never written; <c>Motion.Preference</c> sets this from XAML.
    /// </summary>
    public static MotionPreference? MotionPreference
    {
        get => s_motionPreference;
        set
        {
            if (value == s_motionPreference)
                return;
            s_motionPreference = value;
            ApplyMotionPreference();
        }
    }

    /// <summary>Reads the OS reduce-motion setting for <see cref="MotionPreference"/> in place of the built-in probe; <c>null</c> uses the built-in one.</summary>
    public static Func<bool?>? SystemReducedMotionProbe
    {
        get => s_systemReducedMotionProbe;
        set
        {
            if (value == s_systemReducedMotionProbe)
                return;
            s_systemReducedMotionProbe = value;
            if (s_motionPreference == MonacoLabs.Presto.MotionPreference.System)
                ApplyMotionPreference();
        }
    }

    /// <summary>
    /// A one-way <c>bool</c> binding that is true while <see cref="PrestoDefaults.ReducedMotion"/> or <see cref="PrestoDefaults.ReduceAll"/>
    /// is set on <see cref="Presto.Engine"/>, or while neither is with <paramref name="invert"/>; <c>{presto:ReducedMotion}</c> is the XAML form.
    /// </summary>
    public static BindingBase ReducedMotionBinding(bool invert = false) => ReducedMotionSource.Shared.Bind(invert);

    private static void ApplyMotionPreference()
    {
        s_preferenceFollower?.Dispose();
        s_preferenceFollower = null;
        if (s_motionPreference == MonacoLabs.Presto.MotionPreference.System)
        {
            using (Presto.Engine.MakeCurrent())
                s_preferenceFollower = FollowSystemReducedMotion(s_systemReducedMotionProbe);
        }
        else if (s_motionPreference is { } preference)
        {
            Presto.Engine.OwnDefaults.ReducedMotion = preference == MonacoLabs.Presto.MotionPreference.Reduced;
        }
    }

    /// <summary>
    /// Keeps <see cref="PrestoDefaults.ReducedMotion"/> on the <see cref="Engine.Current"/> engine in step with the OS
    /// reduce-motion setting until the returned handle is disposed, which stops following and leaves the flag as it is.
    /// </summary>
    /// <param name="probe">Reads the setting in place of the built-in one; <c>null</c> from it means unknown and leaves the flag alone.</param>
    /// <param name="changed">Called with the new value whenever following changes the flag.</param>
    /// <remarks>
    /// The built-in probe reads Windows, macOS, iOS and the browser, and returns unknown elsewhere, Android included. The
    /// setting is read now, again whenever a window or the app is activated, on browser change events, and on
    /// <see cref="RefreshSystemReducedMotion"/>.
    /// </remarks>
    public static IDisposable FollowSystemReducedMotion(Func<bool?>? probe = null, Action<bool>? changed = null)
    {
        var engine = Engine.Current;
        probe ??= ReducedMotionProbe.Read;
        return ReadSystemReducedMotion(() =>
        {
            if (probe() is not { } reduced || reduced == engine.OwnDefaults.ReducedMotion)
                return;
            engine.OwnDefaults.ReducedMotion = reduced;
            changed?.Invoke(reduced);
        });
    }

    /// <summary>
    /// Reports the OS reduce-motion setting now and whenever it changes until the returned handle is disposed, without
    /// touching <see cref="PrestoDefaults.ReducedMotion"/>; it is read at the same moments <see cref="FollowSystemReducedMotion"/> reads it.
    /// </summary>
    /// <param name="changed">Called with the setting; <c>null</c> means the platform cannot read it.</param>
    /// <param name="probe">Reads the setting in place of the built-in one.</param>
    public static IDisposable WatchSystemReducedMotion(Action<bool?> changed, Func<bool?>? probe = null)
    {
        probe ??= ReducedMotionProbe.Read;
        var reported = false;
        bool? last = null;
        return ReadSystemReducedMotion(() =>
        {
            var reduced = probe();
            if (reported && reduced == last)
                return;
            reported = true;
            last = reduced;
            changed(reduced);
        });
    }

    /// <summary>Reads the OS reduce-motion setting again for every <see cref="FollowSystemReducedMotion"/> and <see cref="WatchSystemReducedMotion"/> still active.</summary>
    public static void RefreshSystemReducedMotion()
    {
        foreach (var reader in s_systemMotionReaders.ToArray())
            reader.Read();
    }

    private static SystemMotionReader ReadSystemReducedMotion(Action read)
    {
        ActivationHook.TryHook();
        if (!s_reducedMotionHooked)
        {
            s_reducedMotionHooked = true;
            WindowBase.IsActiveProperty.Changed.AddClassHandler<WindowBase>((window, _) =>
            {
                if (window.IsActive)
                    RefreshSystemReducedMotion();
            });
            ReducedMotionProbe.Listen(RefreshSystemReducedMotion);
        }
        var reader = new SystemMotionReader(read);
        s_systemMotionReaders.Add(reader);
        read();
        return reader;
    }

    private sealed class SystemMotionReader(Action read) : IDisposable
    {
        public void Read() => read();

        public void Dispose() => s_systemMotionReaders.Remove(this);
    }
}
