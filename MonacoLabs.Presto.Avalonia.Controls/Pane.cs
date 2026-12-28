using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;

namespace MonacoLabs.Presto;

/// <summary>
/// A collapsible side pane in a <see cref="Grid"/> column: collapsing eases the column's width to 0 and expanding eases it
/// back to the width it had, such as one a <see cref="GridSplitter"/> dragged it to.
/// </summary>
/// <remarks>
/// <para>
/// While the width moves, the column's <see cref="ColumnDefinition.MinWidth"/> is lifted, and it is restored once an expand
/// completes. Below that minimum the content keeps its width and is clipped, through a negative right margin, rather than
/// reflowed, so the column's cell should clip (a <see cref="Border"/> with <see cref="Visual.ClipToBounds"/>). The column
/// ends on a local pixel width, so a splitter resizes it as before.
/// </para>
/// <para>
/// Canceled, the column stays at the width it has, with its minimum restored if it is at least that wide and otherwise lifted
/// until the next completed expand. Reverted while it runs, it is as it was before the call.
/// </para>
/// <para>
/// From the start of a collapse until an expand, Tab and screen readers skip the content. A control in it that has the focus
/// keeps it, and Tab goes on from there to what is outside.
/// </para>
/// <para>Collapsing takes <see cref="MotionTokens.Short"/> and expanding <see cref="MotionTokens.Medium"/>; under
/// <see cref="PrestoDefaults.ReducedMotion"/> the width jumps.</para>
/// </remarks>
public static class Pane
{
    private static readonly ConditionalWeakTable<ColumnDefinition, State> s_states = new();
    private static readonly ConditionalWeakTable<Control, IDisposable?[]> s_tabHolds = new();

    /// <summary>Whether <paramref name="column"/> was last collapsed rather than expanded.</summary>
    public static bool IsCollapsed(ColumnDefinition column) => s_states.TryGetValue(column, out var state) && state.Collapsed;

    /// <summary>Eases <paramref name="column"/> to 0 wide, remembering its width, with <paramref name="content"/> clipped rather than reflowed.</summary>
    public static Animation Collapse(ColumnDefinition column, Control content) => Move(column, content, collapse: true);

    /// <summary>Eases <paramref name="column"/> back to the width it had when it was collapsed.</summary>
    public static Animation Expand(ColumnDefinition column, Control content) => Move(column, content, collapse: false);

    /// <summary>Collapses <paramref name="column"/> if it is expanded, and expands it otherwise.</summary>
    public static Animation Toggle(ColumnDefinition column, Control content) => Move(column, content, !IsCollapsed(column));

    private static Animation Move(ColumnDefinition column, Control content, bool collapse)
    {
        PrestoAvalonia.EnsureInitialized();
        var state = s_states.GetValue(column, c => new State(c.MinWidth, content));
        var inFlight = state.InFlight;
        if (!state.Collapsed && !inFlight)
            state.Expanded = column.ActualWidth;
        var before = (column.Width, column.MinWidth, content.Margin.Right, state.UnclippedRight, state.Collapsed);
        state.UnclippedRight ??= before.Right;
        state.Collapsed = collapse;
        column.MinWidth = 0;
        var width = collapse ? 0 : state.Expanded;
        var tokens = Recipes.Tokens;
        // Let go of first: the animation takes the width over from a run in flight, which ends that run before this one is known.
        state.Run = null;
        var run = state.Run = Presto.Animate(column, new AnimationParams
        {
            ["Width"] = width,
            Duration = collapse ? tokens.Short : tokens.Medium,
            Ease = tokens.Ease,
            WhenReduced = new() { ["Width"] = width, Duration = 0 },
            OnUpdate = _ => Clip(column.Width.Value),
        });
        Hide(content, collapse);
        run.ReleaseWhenEnded(Release);
        return run;

        void Clip(double at) => SetRightMargin(content, Math.Min(0, at - state.MinWidth));

        void Release(bool reverted)
        {
            if (run != state.Run)
                return;
            if (reverted)
            {
                // Without a run it took over from, the width before the call is under the hold the revert is about to drop.
                if (inFlight)
                    column.Width = before.Width;
                column.MinWidth = before.MinWidth;
                SetRightMargin(content, before.Right);
                state.UnclippedRight = before.UnclippedRight;
                state.Collapsed = before.Collapsed;
                Hide(content, state.Collapsed);
                return;
            }
            var end = run.Completed ? width : column.Width.Value;
            Hide(content, collapse && end == 0);
            var whole = run.Completed ? !collapse : end >= state.MinWidth;
            // Handed back as a local value, so the animation's hold no longer masks a splitter's writes.
            column.Width = new GridLength(end);
            // Not a revert of the run, which would cancel its waits and leave it uncompleted.
            var tween = run._headTween!;
            tween.Accessor.Revert(tween.Target, null);
            if (!whole)
            {
                Clip(end);
                return;
            }
            column.MinWidth = state.MinWidth;
            SetRightMargin(content, state.UnclippedRight ?? 0);
            state.UnclippedRight = null;
        }
    }

    /// <summary>Takes <paramref name="content"/> out of the automation tree and the tab order, or puts it back.</summary>
    private static void Hide(Control content, bool hidden)
    {
        HiddenPeer.Set(content, hidden);
        if (s_tabHolds.TryGetValue(content, out var holds) == hidden)
            return;
        if (hidden)
        {
            // The mode alone lets Tab into content that is a tab stop itself, or a list with a selected item.
            s_tabHolds.Add(content,
            [
                content.SetValue(KeyboardNavigation.TabNavigationProperty, KeyboardNavigationMode.None, BindingPriority.Animation),
                content.SetValue(KeyboardNavigation.IsTabStopProperty, false, BindingPriority.Animation),
                content.SetValue(KeyboardNavigation.TabOnceActiveElementProperty, null, BindingPriority.Animation),
            ]);
            return;
        }
        s_tabHolds.Remove(content);
        foreach (var hold in holds!)
            hold?.Dispose();
    }

    private static void SetRightMargin(Control content, double right)
    {
        var margin = content.Margin;
        content.Margin = new Thickness(margin.Left, margin.Top, right, margin.Bottom);
    }

    private sealed class State
    {
        public State(double minWidth, Control content)
        {
            MinWidth = minWidth;
            // A splitter can widen a collapsed column, and an app can move the content out of it.
            content.EffectiveViewportChanged += (_, e) =>
            {
                if (Collapsed && !InFlight)
                    Hide(content, e.EffectiveViewport.Width == 0);
            };
        }

        public double MinWidth { get; }

        public double Expanded { get; set; }

        public bool Collapsed { get; set; }

        /// <summary>The content's own right margin, while a run or its end has the clipping one in its place.</summary>
        public double? UnclippedRight { get; set; }

        public Animation? Run { get; set; }

        public bool InFlight => Run is { Completed: false, Canceled: false };
    }
}
