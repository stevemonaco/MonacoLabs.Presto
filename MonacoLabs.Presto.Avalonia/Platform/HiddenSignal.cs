using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Platform;

/// <summary>
/// Sets <see cref="Engine.Hidden"/> on <see cref="Presto.Engine"/> while every desktop window but an <see cref="IToolWindow"/> is minimized or not visible, the
/// mobile app is in the background or the Browser page is hidden.
/// </summary>
internal static class HiddenSignal
{
    private static bool s_windowsHidden;
    private static bool s_backgrounded;

    /// <summary>The windows that must all be minimized or not visible, the desktop lifetime's by default; headless tests, which have no lifetime, substitute theirs.</summary>
    internal static Func<IReadOnlyList<Window>?> Windows = static () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows;

    public static bool Hidden => s_windowsHidden || s_backgrounded;

    /// <summary>Raised on the UI thread after <see cref="Hidden"/> changes.</summary>
    public static event Action? Changed;

    public static void Install()
    {
        Window.WindowStateProperty.Changed.AddClassHandler<Window>((_, _) => Update());
        Visual.IsVisibleProperty.Changed.AddClassHandler<Window>((_, _) => Update());
        // Posted so the lifetime has added or removed the window by the time the list is read.
        Window.WindowOpenedEvent.AddClassHandler(typeof(Window), (_, _) => Dispatcher.UIThread.Post(Update));
        Window.WindowClosedEvent.AddClassHandler(typeof(Window), (_, _) => Dispatcher.UIThread.Post(Update));
        Update();
    }

    internal static void OnActivation(ActivationKind kind, bool activated)
    {
        if (kind == ActivationKind.Background)
            Set(s_windowsHidden, backgrounded: !activated);
    }

    internal static void Update()
    {
        var (any, shown) = (false, false);
        foreach (var window in Windows() ?? [])
        {
            if (window is IToolWindow)
                continue;
            any = true;
            shown |= window.IsVisible && window.WindowState != WindowState.Minimized;
        }
        Set(any && !shown, s_backgrounded);
    }

    private static void Set(bool windowsHidden, bool backgrounded)
    {
        var was = Hidden;
        s_windowsHidden = windowsHidden;
        s_backgrounded = backgrounded;
        if (Hidden == was)
            return;
        Presto.Engine.Hidden = Hidden;
        Changed?.Invoke();
    }
}
