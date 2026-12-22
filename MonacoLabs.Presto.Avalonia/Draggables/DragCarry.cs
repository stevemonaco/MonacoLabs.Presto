using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace MonacoLabs.Presto.Draggables;

/// <summary>Has a <see cref="Draggable"/> drag a copy above the whole window while the element it came from stays where it is.</summary>
public sealed record DragCarry
{
    /// <summary>
    /// Picks the element to carry from the visual that was pressed, or null to leave the press alone; unset, it is the
    /// draggable's target. Presses a control inside has handled are offered too.
    /// </summary>
    public Func<Visual, Control?>? Source { get; init; }

    /// <summary>Builds the copy from <see cref="Draggable.Item"/>, in a box of the source's size; unset, the copy is a snapshot of the source.</summary>
    public IDataTemplate? ContentTemplate { get; init; }

    /// <summary>The source's opacity while its copy is out; at 1, the default, it is left as it is.</summary>
    public double SourceOpacity { get; init; } = 1;
}
