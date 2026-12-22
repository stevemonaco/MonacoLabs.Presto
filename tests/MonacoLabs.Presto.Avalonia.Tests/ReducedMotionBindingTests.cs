using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Bindings;

namespace MonacoLabs.Presto.Tests;

public sealed class ReducedMotionBindingTests : BridgeTestBase, IDisposable
{
    public void Dispose() => Presto.Defaults.ReducedMotion = Presto.Defaults.ReduceAll = false;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItIsTrueWhileEitherFlagIsSet(bool invert)
    {
        Presto.Defaults.ReducedMotion = true;
        var box = new CheckBox();
        box.Bind(CheckBox.IsCheckedProperty, PrestoAvalonia.ReducedMotionBinding(invert));
        Assert.Equal(!invert, box.IsChecked);

        Presto.Defaults.ReduceAll = true;
        Presto.Defaults.ReducedMotion = false;
        Assert.Equal(!invert, box.IsChecked);

        Presto.Defaults.ReduceAll = false;
        Assert.Equal(invert, box.IsChecked);

        Presto.Defaults.ReduceAll = true;
        Assert.Equal(!invert, box.IsChecked);

        Presto.Defaults.ReducedMotion = true;
        Presto.Defaults.ReduceAll = false;
        Assert.Equal(!invert, box.IsChecked);
    }

    [AvaloniaFact]
    public void CompiledXamlFollowsTheFlagWhereverItIsSet()
    {
        var view = new ReducedMotionXamlView();
        Show(view);
        CheckBox[] following =
        [
            view.Plain, view.FirstStyled, view.SecondStyled, view.Multi,
            view.Data.GetVisualDescendants().OfType<CheckBox>().Single(),
            view.Templated.GetVisualDescendants().OfType<CheckBox>().Single(),
        ];

        foreach (var reduced in (bool[])[false, true, false])
        {
            Presto.Defaults.ReducedMotion = reduced;
            Assert.All(following, box => Assert.Equal(reduced, box.IsChecked));
            Assert.Equal(!reduced, view.Inverted.IsChecked);
        }
    }

    [AvaloniaFact]
    public void AScopesOwnDefaultsDoNotChangeIt()
    {
        var box = new CheckBox();
        var scope = Presto.CreateScope(new() { Defaults = defaults => defaults.ReducedMotion = true });

        scope.Execute(_ =>
        {
            Assert.True(Engine.Current.Defaults.ReducedMotion);
            box.Bind(CheckBox.IsCheckedProperty, PrestoAvalonia.ReducedMotionBinding());
        });
        Assert.False(box.IsChecked);

        scope.Execute(_ => Presto.Engine.OwnDefaults.ReducedMotion = true);
        Assert.True(box.IsChecked);
    }

    [AvaloniaFact]
    public void TheEngineSubscriptionLastsFromTheFirstBindingToTheLast()
    {
        var source = new ReducedMotionSource();
        Assert.Equal(0, Subscriptions(source));

        var first = new CheckBox().Bind(CheckBox.IsCheckedProperty, source.Bind(invert: false));
        var second = new CheckBox().Bind(CheckBox.IsCheckedProperty, source.Bind(invert: true));
        Assert.Equal(1, Subscriptions(source));

        first.Dispose();
        Assert.Equal(1, Subscriptions(source));
        second.Dispose();
        Assert.Equal(0, Subscriptions(source));

        var again = new CheckBox().Bind(CheckBox.IsCheckedProperty, source.Bind(invert: false));
        Assert.Equal(1, Subscriptions(source));
        again.Dispose();
    }

    [AvaloniaFact]
    public void ABoundViewIsCollectableAndTheNextChangeDropsTheSubscription()
    {
        var source = new ReducedMotionSource();
        var window = Show(new Border());
        var view = ShowAndRemove(window, source);

        FlushAndCollect(window);
        Assert.False(view.IsAlive, "the reduced-motion source kept a bound view alive");

        Presto.Defaults.ReducedMotion = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, Subscriptions(source));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ShowAndRemove(Window window, ReducedMotionSource source)
    {
        var view = new ReducedMotionXamlView();
        view.Other.Bind(CheckBox.IsCheckedProperty, source.Bind(invert: false));
        window.Content = view;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, Subscriptions(source));
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        return new WeakReference(view);
    }

    private static int Subscriptions(ReducedMotionSource source) =>
        Signal(Presto.Engine)?.GetInvocationList().Count(handler => handler.Target == source) ?? 0;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(Engine.ReducedMotionChanged))]
    private static extern ref Action<Engine>? Signal(Engine engine);
}
