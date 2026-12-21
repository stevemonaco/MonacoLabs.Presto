using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="TextReveal"/> on an <see cref="AnimatedText"/>, whose own pieces play what a <see cref="TextBlock"/> is split for: the counterpart of <see cref="TextRevealTests"/> and <see cref="PresenceTextExitTests"/>.</summary>
public sealed class GlyphRevealTests : CompositorTestBase
{
    private const string Sentence = TextRevealTests.Sentence;

    private static readonly AnimationBuilder FadeIn = Presto.Build().Opacity(from: 0).Duration(2000).Ease("linear");
    private static readonly AnimationBuilder Fade = Presto.Build().Opacity(to: 0).Duration(2000).Ease("linear");

    private static AnimatedText Text(TextPieces pieces) => new()
    {
        Text = Sentence, TextWrapping = TextWrapping.Wrap, FontSize = 20, Foreground = Brushes.Black,
        [TextReveal.PiecesProperty] = pieces,
    };

    private static AnimatedText TextFor(string recipe)
    {
        var text = Text(recipe.Replace("Out", "") switch
        {
            nameof(Recipes.WordFade) or nameof(Recipes.WordBlur) => TextPieces.Words,
            nameof(Recipes.CharCascade) => TextPieces.Chars,
            _ => TextPieces.Lines,
        });
        TextReveal.SetMask(text, recipe.StartsWith(nameof(Recipes.LineMask)));
        return text;
    }

    private static AnimationBuilder Recipe(string recipe) => recipe switch
    {
        nameof(Recipes.LineRise) => Recipes.LineRise(),
        nameof(Recipes.LineMask) => Recipes.LineMask(),
        nameof(Recipes.LineWipe) => Recipes.LineWipe(),
        nameof(Recipes.WordFade) => Recipes.WordFade(),
        nameof(Recipes.WordBlur) => Recipes.WordBlur(),
        nameof(Recipes.CharCascade) => Recipes.CharCascade(),
        _ => PresenceTextExitTests.TextExit(recipe),
    };

    private static IReadOnlyList<GlyphPiece> Pieces(AnimatedText text) => TextReveal.GetPieces(text) switch
    {
        TextPieces.Lines => text.Lines,
        TextPieces.Words => text.Words,
        _ => text.Glyphs,
    };

    private static double Value(object target, string member) => (double)Presto.Get(target, member)!;

    private static Animation AnimationOf(AnimatedText text) => Assert.Single(Presto.GetAnimations(Pieces(text)[0]));

    private static void AssertAtRest(AnimatedText text)
    {
        Assert.Equal(1, text.Opacity);
        Assert.False(text.MasksLines);
        Assert.All(Pieces(text), piece =>
        {
            Assert.Empty(Presto.GetAnimations(piece));
            Assert.Equal(1, Value(piece, "Opacity"));
            Assert.Equal(0, Value(piece, "Y"));
        });
    }

    private static void Tap(AnimatedText text, Point at) => Press((Window)TopLevel.GetTopLevel(text)!, text.TranslatePoint(at, TopLevel.GetTopLevel(text)!)!.Value);

    [AvaloniaTheory]
    [InlineData(nameof(Recipes.LineRise))]
    [InlineData(nameof(Recipes.LineMask))]
    [InlineData(nameof(Recipes.WordFade))]
    [InlineData(nameof(Recipes.CharCascade))]
    public void AnArrivalPlaysOnEveryPieceOnceTheyExistAndEndsAtRest(string recipe)
    {
        var text = TextFor(recipe);
        Presence.SetInitial(text, Recipe(recipe));
        double? attachedOpacity = null;
        text.AttachedToVisualTree += (_, _) => attachedOpacity = text.Opacity;

        TextRevealTests.Show(text);

        Assert.Equal(0, attachedOpacity);
        Assert.Equal(1, text.Opacity);
        Assert.Empty(Presto.GetAnimations(text));
        Assert.Equal(recipe == nameof(Recipes.LineMask), text.MasksLines);
        var distance = recipe switch
        {
            nameof(Recipes.WordFade) => Recipes.Tokens.Distance,
            nameof(Recipes.CharCascade) => -Recipes.Tokens.Distance,
            _ => text.Lines[0].Slot.Height,
        };
        Assert.True(Pieces(text).Count > 1);
        Assert.All(Pieces(text), piece =>
        {
            Assert.NotEmpty(Presto.GetAnimations(piece, "Y"));
            Assert.Equal(distance, Value(piece, "Y"), 6);
            Assert.Equal(recipe == nameof(Recipes.LineMask) ? 1 : 0, Value(piece, "Opacity"));
        });

        Frames.Advance(5000, 16);

        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void PiecesOnAnotherControlDoNothing()
    {
        var box = new Border { Height = 10, [TextReveal.PiecesProperty] = TextPieces.Lines };
        Presence.SetInitial(box, FadeIn);

        TextRevealTests.Show(box);

        Assert.NotEmpty(Presto.GetAnimations(box, "Opacity"));
    }

    [AvaloniaFact]
    public void AnEndedRevealDoesNotPlayAgainOnNewGlyphs()
    {
        var text = Text(TextPieces.Chars);
        Presence.SetInitial(text, Presto.Build().Opacity(from: 0).Duration(100));
        TextRevealTests.Show(text);
        Frames.Advance(300, 16);

        text.Text = "Later";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(5, text.Glyphs.Count);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void ATapRevealsThePiecesAndOneMidRevealRestartsIt()
    {
        var text = Text(TextPieces.Words);
        TextRevealTests.Show(text);
        Animate.SetOnTapped(text, FadeIn);

        Tap(text, new Point(10, 10));
        var first = AnimationOf(text);
        Assert.Empty(Presto.GetAnimations(text));
        Frames.Advance(500, 50);
        Tap(text, new Point(60, 40));

        Assert.True(first.Canceled);
        Assert.InRange(AnimationOf(text).CurrentTime, 0, 50);
    }

    [AvaloniaFact]
    public void DetachingEndsTheRevealAtRestAndAttachingAgainPlaysIt()
    {
        var text = TextFor(nameof(Recipes.LineMask));
        Animate.SetOnAttached(text, Recipes.LineMask());
        var panel = (Panel)TextRevealTests.Show(text).Content!;
        Frames.Advance(100, 50);
        var reveal = AnimationOf(text);

        panel.Children.Remove(text);
        Assert.True(reveal.Canceled);
        AssertAtRest(text);

        panel.Children.Add(text);
        Dispatcher.UIThread.RunJobs();
        Assert.True(text.MasksLines);
        Assert.InRange(AnimationOf(text).CurrentTime, 0, 50);
    }

    [AvaloniaFact]
    public void DetachingBeforeTheFirstLayoutReleasesTheHold()
    {
        var panel = (Panel)TextRevealTests.Show(new TextBlock()).Content!;
        var text = Text(TextPieces.Words);
        Animate.SetOnAttached(text, FadeIn);

        panel.Children.Add(text);
        Assert.Equal(0, text.Opacity);
        panel.Children.Remove(text);

        Assert.Equal(1, text.Opacity);
    }

    [AvaloniaFact]
    public void AHiddenRevealWaitsUntilShownAndPausesWithTheControl()
    {
        var text = Text(TextPieces.Words);
        text.IsVisible = false;
        Animate.SetOnAttached(text, FadeIn);
        TextRevealTests.Show(text);
        Frames.Advance(500, 50);
        Assert.Equal(0, text.Opacity);

        text.IsVisible = true;
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(500, 50);
        Assert.InRange(Value(text.Words[0], "Opacity"), .1, .4);

        text.IsVisible = false;
        Assert.True(AnimationOf(text).Paused);
        text.IsVisible = true;
        Assert.False(AnimationOf(text).Paused);
    }

    [AvaloniaFact]
    public void ARevealIsRevertedWithItsScopeForGood()
    {
        var text = TextFor(nameof(Recipes.LineMask));
        Animate.SetOnAttached(text, FadeIn);
        var scope = new Scope();
        var panel = (Panel)TextRevealTests.Show(new TextBlock()).Content!;
        scope.Execute(_ => panel.Children.Add(text));
        Dispatcher.UIThread.RunJobs();
        Assert.NotEmpty(Presto.GetAnimations(text.Lines[0]));

        scope.Revert();
        AssertAtRest(text);

        text.Text = "Later";
        Dispatcher.UIThread.RunJobs();
        AssertAtRest(text);
    }

    [AvaloniaTheory]
    [InlineData(nameof(Recipes.LineWipe), "'ClipInset'")]
    [InlineData(nameof(Recipes.WordBlur), "'Blur'")]
    public void ARecipeForWhatAGlyphDoesNotHaveThrowsNamingIt(string recipe, string member)
    {
        var text = TextFor(recipe);
        TextRevealTests.Show(text);
        Animate.SetOnTapped(text, Recipe(recipe));

        Assert.Contains(member, Assert.Throws<ArgumentException>(() => Tap(text, new Point(10, 10))).Message);
    }

    [AvaloniaTheory]
    [InlineData(TextPieces.Words)]
    [InlineData(TextPieces.Chars)]
    public void AMaskOnAnythingButLinesThrows(TextPieces pieces)
    {
        var text = Text(pieces);
        TextReveal.SetMask(text, true);
        TextRevealTests.Show(text);
        Animate.SetOnTapped(text, FadeIn);

        var thrown = Assert.Throws<InvalidOperationException>(() => Tap(text, new Point(10, 10)));

        Assert.Contains(pieces.ToString(), thrown.Message);
        AssertAtRest(text);
    }

    [AvaloniaTheory]
    [InlineData(nameof(Recipes.LineRise))]
    [InlineData(nameof(Recipes.LineMask))]
    [InlineData(nameof(Recipes.LineWipe))]
    [InlineData(nameof(Recipes.WordFade))]
    [InlineData(nameof(Recipes.WordBlur))]
    [InlineData(nameof(Recipes.CharCascade))]
    public void AReducedRevealFadesTheWholeControl(string recipe)
    {
        Presto.Defaults.ReducedMotion = true;
        var text = TextFor(recipe);
        Presence.SetInitial(text, Recipe(recipe));

        TextRevealTests.Show(text);

        Assert.Equal(Recipes.Tokens.Short, Assert.Single(Presto.GetAnimations(text, "Opacity")).Duration, 6);
        Assert.All(Pieces(text), piece => Assert.Empty(Presto.GetAnimations(piece)));
        Assert.False(text.MasksLines);
    }

    [AvaloniaTheory]
    [InlineData(TextPieces.Chars, TextAlignment.Left)]
    [InlineData(TextPieces.Words, TextAlignment.Center)]
    [InlineData(TextPieces.Lines, TextAlignment.Left)]
    public void ALeavingTextHasOneGhostPerPieceInItsSlotKnowingItsLine(TextPieces pieces, TextAlignment alignment)
    {
        var text = Text(pieces);
        text.TextAlignment = alignment;

        var ghosts = PresenceTextExitTests.Ghosts(PresenceTextExitTests.Leave(text, Fade));

        Assert.Equal(Pieces(text).Count, ghosts.Length);
        var delay = TextSplitter.StaggerByLine(100, 10);
        foreach (var (piece, ghost) in Pieces(text).Zip(ghosts))
        {
            Assert.Equal(piece.Slot.X, Canvas.GetLeft(ghost), 6);
            Assert.Equal(piece.Slot.Y, Canvas.GetTop(ghost), 6);
            Assert.Equal(piece.Slot.Width, ghost.Width, 1d);
            Assert.Equal(piece.Slot.Height, ghost.Height, 1d);
            Assert.Equal(piece.LineIndex, TextSplitter.GetLineIndex(ghost));
            Assert.Equal(delay(piece, 0, 0).Raw, delay(ghost, 0, 0).Raw);
            Assert.Equal(TextSplitter.LineHeightOf(piece), TextSplitter.LineHeightOf(ghost));
        }
    }

    [AvaloniaTheory]
    [InlineData(nameof(Recipes.LineRiseOut))]
    [InlineData(nameof(Recipes.LineMaskOut))]
    [InlineData(nameof(Recipes.LineWipeOut))]
    [InlineData(nameof(Recipes.WordFadeOut))]
    [InlineData(nameof(Recipes.WordBlurOut))]
    [InlineData(nameof(Recipes.CharCascadeOut))]
    public void AnExitAnimatesEveryGhostToItsEndAndDismissesTheHost(string recipe)
    {
        Image[] ghosts = [];
        (double Opacity, double Y)[] ended = [];
        var text = TextFor(recipe);
        var window = PresenceTextExitTests.Leave(text, Recipe(recipe).OnComplete(_ => ended = [.. ghosts.Select(ghost => (ghost.Opacity, Value(ghost, "Y")))]));
        ghosts = PresenceTextExitTests.Ghosts(window);
        Assert.Equal(Pieces(text).Count, ghosts.Length);
        Assert.All(ghosts, ghost => Assert.Equal(recipe == nameof(Recipes.LineMaskOut), ghost.GetVisualParent() is Canvas { Width: > 0, ClipToBounds: true }));

        Frames.Advance(5000, 16);

        var lineHeight = text.Lines[0].Slot.Height;
        Assert.Equal(ghosts.Length, ended.Length);
        Assert.All(ended, end => Assert.Equal(recipe switch
        {
            nameof(Recipes.LineRiseOut) => (0, -lineHeight),
            nameof(Recipes.LineMaskOut) => (1, -lineHeight),
            nameof(Recipes.LineWipeOut) => (1, 0),
            nameof(Recipes.WordFadeOut) => (0, -Recipes.Tokens.Distance),
            nameof(Recipes.WordBlurOut) => (0, 0),
            _ => (0, Recipes.Tokens.Distance),
        }, end));
        Assert.Empty(PresenceTextExitTests.Hosts(window));
    }

    [AvaloniaFact]
    public void LeavingMidRevealGhostsThePiecesWhereTheyAreDrawn()
    {
        var still = PresenceTextExitTests.Ghosts(PresenceTextExitTests.Leave(Text(TextPieces.Words), Fade));
        var text = Text(TextPieces.Words);
        Presence.SetInitial(text, Presto.Build().Y(from: 20).Duration(2000).Ease("linear"));

        var ghosts = PresenceTextExitTests.Ghosts(PresenceTextExitTests.Leave(text, Fade, _ => Frames.Advance(1000, 50)));

        Assert.All(ghosts, ghost => Assert.Equal(10, ghost.RenderTransform!.Value.M32, 1d));
        Assert.Contains(PixelsOf((WriteableBitmap)ghosts[0].Source!).Pixels, channel => channel != 0);
        Assert.Equal(still.Select(ghost => PixelsOf((WriteableBitmap)ghost.Source!).Pixels), ghosts.Select(ghost => PixelsOf((WriteableBitmap)ghost.Source!).Pixels));
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void OverTheCapGhostsCoarsenFromGlyphsToWordsToLinesToOneWholeGhost()
    {
        var text = Text(TextPieces.Chars);
        var window = TextRevealTests.Show(text);
        var max = PieceGhosts.Max;

        int GhostsAt(int cap)
        {
            PieceGhosts.Max = cap;
            var exit = PrestoAvalonia.AnimateExit(text, Fade)!;
            var count = PresenceTextExitTests.Ghosts(window).Length;
            exit.Cancel();
            return count;
        }

        try
        {
            Assert.Equal(text.Glyphs.Count, GhostsAt(max));
            Assert.Equal(text.Words.Count, GhostsAt(text.Words.Count));
            Assert.Equal(text.Lines.Count, GhostsAt(text.Words.Count - 1));
            Assert.Equal(1, GhostsAt(text.Lines.Count - 1));
        }
        finally
        {
            PieceGhosts.Max = max;
        }
    }

    [AvaloniaTheory]
    [InlineData(nameof(Recipes.LineRiseOut))]
    [InlineData(nameof(Recipes.LineMaskOut))]
    [InlineData(nameof(Recipes.LineWipeOut))]
    [InlineData(nameof(Recipes.WordFadeOut))]
    [InlineData(nameof(Recipes.WordBlurOut))]
    [InlineData(nameof(Recipes.CharCascadeOut))]
    public void AReducedExitFadesOneWholeGhost(string recipe)
    {
        Presto.Defaults.ReducedMotion = true;
        var text = TextFor(recipe);

        var ghost = Assert.Single(PresenceTextExitTests.Ghosts(PresenceTextExitTests.Leave(text, Recipe(recipe))));

        Assert.Equal(text.Bounds.Size, ghost.Bounds.Size);
        Assert.Equal(Recipes.Tokens.Short, Assert.Single(Presto.GetAnimations(ghost, "Opacity")).Duration, 6);
    }

    [AvaloniaFact]
    public void AHeldHidePlaysOnTheLiveGlyphsAndHidesOnceItEnds()
    {
        var text = Text(TextPieces.Chars);
        var window = PresenceTextExitTests.Hide(text, Fade);
        Frames.Advance(1000, 50);

        Assert.All(text.Glyphs, glyph => Assert.InRange(Value(glyph, "Opacity"), .4, .6));
        Assert.Equal(1, text.Opacity);
        Assert.True(text.IsVisible);
        Assert.Empty(PresenceTextExitTests.Hosts(window));

        Frames.Advance(1100, 50);

        Assert.False(text.IsVisible);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void NewGlyphsMidHeldHideLeaveTooWithoutEndingIt()
    {
        var text = Text(TextPieces.Chars);
        PresenceTextExitTests.Hide(text, Fade);
        Frames.Advance(1000, 50);

        text.Text = "Hello there";
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(50, 50);

        Assert.True(text.IsVisible);
        Assert.All(text.Glyphs, glyph => Assert.InRange(Value(glyph, "Opacity"), .4, .6));
        Frames.Advance(1100, 50);
        Assert.False(text.IsVisible);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void AHeldHideMidArrivalTakesOverFromIt()
    {
        var text = TextFor(nameof(Recipes.LineMask));
        Presence.SetInitial(text, FadeIn);
        Presence.SetExit(text, Recipes.LineMaskOut(2000));
        Presence.SetHideMode(text, PresenceHideMode.Hold);
        TextRevealTests.Show(text);
        Frames.Advance(500, 50);
        var arrival = AnimationOf(text);

        text.IsVisible = false;

        Assert.True(arrival.Canceled);
        Assert.NotSame(arrival, AnimationOf(text));
        Assert.True(text.MasksLines);
        Assert.Equal(1, Value(text.Lines[0], "Opacity"));
    }

    [AvaloniaFact]
    public void DetachingMidHeldHideReleasesTheHoldAndTheGlyphs()
    {
        var text = Text(TextPieces.Chars);
        var window = PresenceTextExitTests.Hide(text, Fade);
        Frames.Advance(500, 50);

        ((Panel)window.Content!).Children.Remove(text);
        Dispatcher.UIThread.RunJobs();

        Assert.False(text.IsVisible);
        AssertAtRest(text);
        Assert.Empty(PresenceTextExitTests.Hosts(window));
    }

    [AvaloniaFact]
    public void UnderReduceAllAHideIsInstantAndAtRest()
    {
        Presto.Defaults.ReduceAll = true;
        var text = Text(TextPieces.Chars);

        PresenceTextExitTests.Hide(text, Fade);

        Assert.False(text.IsVisible);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void AReducedHeldHidePlaysOnTheWholeControl()
    {
        Presto.Defaults.ReducedMotion = true;
        var text = Text(TextPieces.Chars);

        PresenceTextExitTests.Hide(text, Presto.Build().Y(to: 20).Duration(2000).WhenReduced(reduced => reduced.Opacity(to: 0).Duration(2000).Ease("linear")));
        Frames.Advance(1000, 50);

        Assert.True(text.IsVisible);
        Assert.InRange(text.Opacity, .4, .6);
        Assert.All(text.Glyphs, glyph => Assert.Empty(Presto.GetAnimations(glyph)));
    }
}
