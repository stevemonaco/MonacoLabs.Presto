using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>What an accessibility client sees of a window through its automation peers.</summary>
internal static class AutomationTree
{
    /// <summary>Whether <paramref name="element"/> is a control element that a client walking down from <paramref name="window"/> meets.</summary>
    internal static bool Exposes(Window window, Control element)
    {
        var peer = Peer(element);
        return peer.IsControlElement() && Reaches(Peer(window), peer);
    }

    /// <summary>The role and name of each control element a client meets walking down from <paramref name="root"/>, itself first.</summary>
    internal static string[] Elements(Control root) => [.. Elements(Peer(root))];

    internal static AutomationPeer Peer(Control element) => ControlAutomationPeer.CreatePeerForElement(element);

    /// <summary>The old and new value of each change of <paramref name="property"/> that the peer of <paramref name="element"/> reports from here on.</summary>
    internal static List<(T Old, T New)> Changes<T>(Control element, AutomationProperty property)
    {
        var changes = new List<(T, T)>();
        Peer(element).PropertyChanged += (_, e) =>
        {
            if (e.Property == property)
                changes.Add(((T)e.OldValue!, (T)e.NewValue!));
        };
        return changes;
    }

    /// <summary>Holds that <paramref name="act"/> raises no automation event on <paramref name="element"/>.</summary>
    internal static void AssertSilent(Control element, Action act)
    {
        var peer = Peer(element);
        var events = 0;
        peer.PropertyChanged += (_, _) => events++;
        peer.ChildrenChanged += (_, _) => events++;
        act();
        Assert.Equal(0, events);
    }

    private static IEnumerable<string> Elements(AutomationPeer from)
    {
        if (from.IsControlElement())
            yield return $"{from.GetAutomationControlType()} {from.GetName()}";
        foreach (var element in from.GetChildren().SelectMany(Elements))
            yield return element;
    }

    private static bool Reaches(AutomationPeer from, AutomationPeer peer) => from == peer || from.GetChildren().Any(child => Reaches(child, peer));
}
