using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto;

/// <summary>
/// Why the <see cref="Motion"/> states of an element play on its UI thread until <see cref="End"/>: an exit or a snapshot has them stand still
/// on the element's own properties, or an animation on the UI thread moves what would combine with them on the compositor.
/// </summary>
/// <remarks>Loans are kept per element rather than by its states, since one can start before the element has any.</remarks>
internal sealed class StateLoan
{
    private static readonly ConditionalWeakTable<Control, List<StateLoan>> s_loans = new();

    private readonly Control _control;
    private readonly List<StateLoan> _loans;
    private readonly IReadOnlyList<string>? _moves;
    private readonly CompositorAnimation? _moved;
    private readonly bool _stood;
    private bool _settled;

    /// <param name="control">The element.</param>
    /// <param name="moves">The properties the animation about to start moves, or null for an exit or a snapshot.</param>
    /// <param name="moved">That animation, when it has just moved from the compositor; the loan settles as it ends.</param>
    public StateLoan(Control control, IReadOnlyList<string>? moves, CompositorAnimation? moved = null)
    {
        _control = control;
        _moves = moves;
        _moved = moved;
        _loans = s_loans.GetValue(control, static _ => []);
        _loans.Add(this);
        _stood = Motion.TrackerOf(control)?.Lend(stand: moves is null) == true;
        moved?.WhenEnded(Settle);
    }

    public static IReadOnlyList<StateLoan> On(Control control) => s_loans.TryGetValue(control, out var loans) ? loans : [];

    /// <summary>Whether it is for an exit or a snapshot, which every state has to make way for.</summary>
    [MemberNotNullWhen(false, nameof(_moves))]
    public bool Stands => _moves is null;

    private bool IsMovedLoop => !_settled && _moved is { OnUIThread: true, End: >= Constants.MaxValue };

    /// <summary>Whether another animation of the element, given by the properties it moves, has to play on the UI thread too.</summary>
    public bool Combines(IEnumerable<string> other) => Stands || ThreadChoice.Combine(_control, _settled ? Held(_moves) : _moves, other);

    /// <summary>Tells that the animation has ended, so that only a value it holds away from rest still combines.</summary>
    /// <remarks>Posted, since a state that takes its last property ends it mid-transition, and a revert ends it before its values are gone.</remarks>
    public void Settle() => Dispatcher.UIThread.Post(() =>
    {
        _settled = true;
        Motion.TrackerOf(_control)?.TakeBack();
        ReturnLoops(_control);
    });

    public void End()
    {
        _loans.Remove(this);
        Motion.TrackerOf(_control)?.TakeBack(replay: _stood);
        ReturnLoops(_control);
    }

    /// <summary>
    /// Returns the loops of <paramref name="control"/> that moved from the compositor, once nothing else on the UI thread combines with
    /// them, and the states only they kept there.
    /// </summary>
    /// <remarks>Posted, since it is asked for while the animations that end are still being taken off the element.</remarks>
    public static void ReturnLoops(Control control)
    {
        if (!On(control).Any(loan => loan.IsMovedLoop))
            return;
        Dispatcher.UIThread.Post(() =>
        {
            var states = Motion.TrackerOf(control);
            List<StateLoan> loops = [.. On(control).Where(loan => loan.IsMovedLoop)];
            // One that has to stay keeps those it combines with.
            while (loops.Find(loop => states?.Keeps(loop._moves!, loops) == true || On(control).Except(loops).Any(loan => loan.Combines(loop._moves!))) is { } staying)
                loops.Remove(staying);
            foreach (var loop in loops)
            {
                loop._loans.Remove(loop);
                loop._moved!.ForgetEnd(loop.Settle);
                loop._moved.MoveToCompositor();
            }
            if (loops.Count > 0)
                states?.TakeBack();
        });
    }

    // What an ended animation leaves away from rest. A value a state has taken over goes back with the state.
    private IEnumerable<string> Held(IEnumerable<string> moves) => moves.Where(name =>
        ThreadChoice.Combined(_control, name) != null && Presto.Canonicalize(_control, name) is var property && Motion.TrackerOf(_control)?.Drives(property) != true && !IsAtRest(property));

    private bool IsAtRest(string property)
    {
        if (TransformShorthands.Parse(property) is { } shorthand)
            return RenderTransformComposer.Get(_control, shorthand) == RenderTransformComposer.Identity(shorthand);
        var (at, rest) = (Presto.Get(_control, property), MotionTracker.Rest(_control, property).Raw);
        return Equals(at, rest) || (at is IBrush brush && rest is IBrush own && brush.ToImmutable().Equals(own.ToImmutable()));
    }
}
