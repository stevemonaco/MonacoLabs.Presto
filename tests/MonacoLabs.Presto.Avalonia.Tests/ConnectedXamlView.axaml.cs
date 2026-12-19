using Avalonia;
using Avalonia.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>A view using every <see cref="Connected"/> property: a bound key, role and anchors, and <c>x:Static</c> motions.</summary>
public sealed partial class ConnectedXamlView : UserControl
{
    public ConnectedXamlView() => InitializeComponent();
}

public static class ConnectedRecipes
{
    public static readonly AnimationBuilder Held = Presto.Build().Duration(600000).Ease(Eases.None);
}

public sealed class ConnectedXamlViewModel(int id, Thickness photoMargin, ConnectedRole role)
{
    public int Id => id;

    public Thickness PhotoMargin => photoMargin;

    public ConnectedRole Role => role;
}
