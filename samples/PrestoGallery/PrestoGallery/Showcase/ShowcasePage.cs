using Avalonia;
using Avalonia.Controls;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase;

/// <summary>
/// Base page for the showcase demos. Everything built inside <see cref="Scope"/> — animations, timelines, timers,
/// draggables, observers — is reverted when the page leaves the visual tree, so no page writes that cleanup itself.
/// </summary>
public abstract class ShowcasePage : UserControl
{
    protected ShowcasePage() => Scope = PrestoAvalonia.CreateScope(this);

    /// <summary>The page's lifetime, current while <see cref="OnAttached"/> runs; it reverts itself on detach.</summary>
    public ControlScope Scope { get; }

    /// <summary>
    /// Whether the page fills the shell's viewport and scrolls inside itself (a chat log, a scroll story), instead of
    /// growing to its content and scrolling with the shell.
    /// </summary>
    public bool FillsViewport { get; set; }

    /// <summary>
    /// Whether a flip of reduced motion while the page is attached reverts and rebuilds it, as a detach and an attach
    /// would, for a page whose reduced form is a different picture. Set it before the page is attached.
    /// </summary>
    public bool FollowsReducedMotion { get; set; }

    /// <summary>Builds the page's animations, with <see cref="Scope"/> current so they register with it.</summary>
    protected virtual void OnAttached()
    {
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (FollowsReducedMotion)
            Presto.Engine.ReducedMotionChanged += HandleReducedMotionChanged;
        Scope.Execute(_ => OnAttached());
    }

    // ControlScope stops listening for detach after its first revert, and a page can be attached again or replayed.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Presto.Engine.ReducedMotionChanged -= HandleReducedMotionChanged;
        Scope.Revert();
    }

    // The measure pass reruns the placements OnAttached waits on through PrestoAvalonia.AfterArrange.
    private void HandleReducedMotionChanged(Engine engine)
    {
        Scope.Revert();
        Scope.Execute(_ => OnAttached());
        InvalidateMeasure();
    }
}
