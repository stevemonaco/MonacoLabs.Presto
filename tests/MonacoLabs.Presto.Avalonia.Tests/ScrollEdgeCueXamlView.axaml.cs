using Avalonia.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>Sets <see cref="Scroll.CueForProperty"/> and <see cref="Scroll.ProgressForProperty"/> from XAML, and the cue's edge and ramp and a progress bar from styles.</summary>
public sealed partial class ScrollEdgeCueXamlView : UserControl
{
    public ScrollEdgeCueXamlView() => InitializeComponent();
}
