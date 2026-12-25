using Avalonia.Data.Core;
using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary>
/// The base of the recipe markup extensions, such as <c>{presto:Fade}</c>: each provides a new builder from its
/// <see cref="Recipes"/> factory per element. Set on <see cref="Presence.ExitProperty"/>, <see cref="Popover.CloseProperty"/>,
/// <see cref="PrestoPageTransition.Exit"/> or <see cref="PrestoPageTransition.BackExit"/>, or with <see cref="Out"/> set,
/// it provides the recipe's exit form instead, and throws <see cref="NotSupportedException"/> when the recipe has none.
/// </summary>
public abstract class RecipeExtension : MarkupExtension
{
    /// <summary>The duration in ms, or the recipe's token default when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>The delay in ms before it plays, or before the first element of a batch plays with <see cref="Stagger"/>.</summary>
    public double? Delay { get; set; }

    /// <summary>An ease in the <see cref="EaseParser"/> grammar, such as <c>"outBack"</c>, or the recipe's token default when unset.</summary>
    public string? Ease { get; set; }

    /// <summary>The ms each element of a batch starts after the one before.</summary>
    public double? Stagger { get; set; }

    /// <summary>Where <see cref="Stagger"/> measures from, in the <see cref="MonacoLabs.Presto.StaggerFrom.Parse"/> grammar; the first element when unset.</summary>
    public StaggerFrom? StaggerFrom { get; set; }

    /// <summary>
    /// Whether <see cref="Stagger"/> measures from the batch's <see cref="Presence.IsOriginProperty"/> element, in both
    /// directions, or from its first element when none is marked. It cannot be combined with <see cref="StaggerFrom"/>.
    /// </summary>
    public bool? FromOrigin { get; set; }

    /// <summary>The <c>columns,rows</c> the elements are laid out in, so <see cref="Stagger"/> steps by the distance between cells.</summary>
    public int[]? Grid { get; set; }

    /// <summary>Whether <see cref="Stagger"/> steps by the distance between the elements where they are laid out, as <see cref="PrestoAvalonia.Stagger"/> does.</summary>
    public bool? AutoGrid { get; set; }

    /// <summary>
    /// Whether to provide the exit form. Unset, the exit form is provided on <see cref="Presence.ExitProperty"/>, <see cref="Popover.CloseProperty"/> and a page
    /// transition's exits only; a style <c>Setter</c> is not the property, so it needs <c>Out="True"</c>.
    /// </summary>
    public bool? Out { get; set; }

    /// <inheritdoc/>
    public sealed override object ProvideValue(IServiceProvider serviceProvider)
    {
        var target = serviceProvider?.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget;
        // Compiled XAML names a plain object's CLR property with an IPropertyInfo that does not know its declaring type.
        var exit = Out ?? (ReferenceEquals(target?.TargetProperty, Presence.ExitProperty) || ReferenceEquals(target?.TargetProperty, Popover.CloseProperty)
            || target is { TargetObject: PrestoPageTransition, TargetProperty: IPropertyInfo { Name: nameof(PrestoPageTransition.Exit) or nameof(PrestoPageTransition.BackExit) } });
        if (exit && !HasExitForm)
            throw new NotSupportedException($"{{presto:{GetType().Name[..^"Extension".Length]}}} has no exit form, so it cannot be set where an exit is asked for.");
        if (Stagger is null && (StaggerFrom is not null || FromOrigin is not null || Grid is not null || AutoGrid is not null))
            throw new InvalidOperationException($"{nameof(StaggerFrom)}, {nameof(FromOrigin)}, {nameof(Grid)} and {nameof(AutoGrid)} need {nameof(Stagger)} set.");
        if (StaggerFrom is not null && FromOrigin is not null)
            throw new InvalidOperationException($"{nameof(StaggerFrom)} and {nameof(FromOrigin)} both say where {nameof(Stagger)} starts, so only one can be set.");
        Configure(target);
        var builder = Build(exit, Ease is { } name ? (EaseValue?)EaseParser.Parse(name) : null);
        if (Stagger is not { } step)
            return builder;
        var from = FromOrigin == true ? MonacoLabs.Presto.StaggerFrom.Marked(Presence.IsBatchOrigin) : StaggerFrom ?? default;
        var stagger = new StaggerParams { Start = Delay, From = from, Grid = Grid };
        return builder.Delay(AutoGrid == true ? PrestoAvalonia.Stagger(step, stagger) : Presto.Stagger(step, stagger));
    }

    /// <summary>Prepares the element the recipe is set on, when XAML names one; <paramref name="target"/> is null from code.</summary>
    protected virtual void Configure(IProvideValueTarget? target)
    {
    }

    /// <summary>Whether the recipe has an exit form; without one, asking for the exit form throws.</summary>
    protected virtual bool HasExitForm => true;

    /// <summary>Calls the recipe's factory with <see cref="Duration"/>, <see cref="Delay"/> and <paramref name="ease"/>: its exit form when <paramref name="exit"/> is set.</summary>
    protected abstract AnimationBuilder Build(bool exit, EaseValue? ease);
}
