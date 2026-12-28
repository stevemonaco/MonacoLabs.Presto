using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto;

/// <summary>
/// <c>{presto:MorphIcon}</c>: a <see cref="CueAction"/> that morphs the icon of its <see cref="Path"/> with
/// <see cref="Recipes.MorphIcon"/>. A cue morphs to <see cref="To"/>. A watched <c>bool</c> shows <see cref="To"/> while true and
/// the path's own icon while false, and a watched <see cref="Geometry"/> is morphed to itself.
/// </summary>
public sealed class MorphIconExtension : MarkupExtension
{
    /// <summary>The icon to morph to, unless the value is an icon itself.</summary>
    public Geometry? To { get; set; }

    /// <summary>Milliseconds to show <see cref="To"/> before morphing back; 0, the default, keeps it.</summary>
    public double HoldDuration { get; set; }

    /// <summary>Whether the icon is scaled into the bounds of the path's own; on by default.</summary>
    public bool Fit { get; set; } = true;

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) => new MorphIconAction(To, HoldDuration > 0 ? HoldDuration : null, Fit);

    private sealed class MorphIconAction(Geometry? to, double? holdDuration, bool fit) : CueAction
    {
        private readonly ConditionalWeakTable<Path, Geometry> _own = new();

        protected internal override void Invoke(Visual target, object? value, bool first)
        {
            var path = Require<Path>(target, "{presto:MorphIcon}");
            Geometry? icon;
            if (value is false)
            {
                if (!_own.TryGetValue(path, out icon))
                    return;
                _own.Remove(path);
            }
            else if (value is Geometry given)
            {
                icon = given;
            }
            else
            {
                // A first value only says where a watch starts, which a momentary or unconditional icon has no state for.
                if (first && (value is not true || holdDuration != null))
                    return;
                icon = to ?? throw new InvalidOperationException("{presto:MorphIcon} needs To, unless the value it is given is a Geometry.");
                if (value is true && holdDuration == null && path.Data is { } own)
                    _own.TryAdd(path, own);
            }
            var morph = Recipes.MorphIcon(path, icon, holdDuration, fit);
            if (first)
                morph.Complete();
        }
    }
}
