using MonacoLabs.Presto;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// Follow bindings: a thermostat whose dial glow, power bar and badge are bound through <c>{presto:Follow}</c> and whose needle
/// through <c>presto:Follow.Rotate</c>, plus a virtualized list of rows, all following <see cref="ValueDrivenViewModel"/> with no animation code.
/// </summary>
public partial class ValueDrivenPage : ShowcasePage
{
    public ValueDrivenPage()
    {
        InitializeComponent();
        SceneCode.Xaml = string.Join("\n\n", Snippets.ValueDrivenGlow, Snippets.ValueDrivenNeedle, Snippets.ValueDrivenBadge, Snippets.ValueDrivenBar);
    }

    protected override void OnAttached()
    {
        Presto.CreateTimer(new() { Duration = 1200, Loop = true, OnLoop = _ => ((ValueDrivenViewModel)DataContext!).Step() });
    }
}
