using System.Numerics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers the animated members of a <see cref="GlyphPiece"/>, against the same shorthands on a <see cref="TextBlock"/>.</summary>
public sealed class GlyphMemberTests : CompositorTestBase
{
    private static readonly Point At = new(70, 60);

    private static T Styled<T>(T control, string text) where T : Control
    {
        control.SetValue(TextBlock.TextProperty, text);
        control.SetValue(TextBlock.FontFamilyProperty, Inter);
        control.SetValue(TextBlock.FontSizeProperty, 48d);
        control.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
        (control.ClipToBounds, control.UseLayoutRounding) = (false, false);
        return control;
    }

    private static void ShowOnCanvas(params (Control Control, Point At)[] placed)
    {
        var canvas = new Canvas { UseLayoutRounding = false, Background = Brushes.White };
        foreach (var (control, at) in placed)
        {
            Canvas.SetLeft(control, at.X);
            Canvas.SetTop(control, at.Y);
            canvas.Children.Add(control);
        }
        new Window { Content = canvas, Background = Brushes.White, Width = 300, Height = 240 }.Show();
        Tick();
    }

    private static AnimatedText ShowGlyphs(string text)
    {
        var glyphs = Styled(new AnimatedText(), text);
        ShowOnCanvas((glyphs, At));
        return glyphs;
    }

    [AvaloniaTheory]
    [InlineData("glyph", "SkewX:25")]
    [InlineData("glyph", "Rotate:30 RotateY:50")]
    [InlineData("glyph", "SkewX:20 SkewY:10 ScaleX:1.6 ScaleY:.8 RotateX:40 RotateY:35 Rotate:30 X:12 Y:-9")]
    [InlineData("glyph", "SkewX:20 Scale:1.4 ScaleX:.7 Rotate:-50 X:8")]
    [InlineData("word", "SkewX:20 SkewY:10 ScaleX:1.6 ScaleY:.8 RotateX:40 RotateY:35 Rotate:30 X:12 Y:-9")]
    [InlineData("line", "SkewX:20 SkewY:10 ScaleX:1.6 ScaleY:.8 RotateX:40 RotateY:35 Rotate:30 X:12 Y:-9")]
    [InlineData("line", "SkewY:-20 RotateX:60 Rotate:15 Opacity:.5")]
    public void AMixOfMembersDrawsAsTheSameShorthandsOnAControl(string level, string mix)
    {
        var text = ShowGlyphs(level switch { "glyph" => "OF", "word" => "O Fa", _ => "O\nFa" });
        var pieces = GlyphThreadTests.PiecesOf(text, level);
        TextBlock still = Styled(new TextBlock(), "O"), moved = Styled(new TextBlock(), pieces[1].Text);
        ShowOnCanvas((still, At + pieces[0].Slot.Position), (moved, At + pieces[1].Slot.Position));
        var rest = Capture(text);
        Assert.Equal(Capture(moved), rest);

        Presto.Animate(pieces[1], GlyphThreadTests.Mix(mix)).Complete();
        Presto.Animate(moved, GlyphThreadTests.Mix(mix)).Complete();
        Run(2);

        var drawn = Capture(text);
        Assert.NotEqual(rest, drawn);
        Assert.Equal(Capture(moved), drawn);
        // A composition visual is not in a bitmap, where the control draws its pieces itself.
        Assert.Equal(Snapshot((Visual)moved.Parent!), Snapshot((Visual)text.Parent!));
    }

    [AvaloniaTheory]
    [InlineData("glyph")]
    [InlineData("word")]
    [InlineData("line")]
    public void MembersAreWrittenToTheCompositionVisual(string level)
    {
        var text = ShowGlyphs("O F\na b");
        var piece = GlyphThreadTests.PiecesOf(text, level)[1];
        var visual = piece.Visual!;

        Presto.Set(piece, new() { ["X"] = 5, ["Y"] = -7, ["Scale"] = 2, ["ScaleX"] = .5, ["ScaleY"] = 3, ["Rotate"] = "0.25turn", ["Opacity"] = .4 });
        Assert.Equal(new Vector3D(5, -7, 0), visual.Translation);
        Assert.Equal(new Vector3D(1, 6, 1), visual.Scale);
        Assert.Equal(MathF.PI / 2, visual.RotationAngle, 5);
        Assert.Equal(Quaternion.Identity, visual.Orientation);
        Assert.Equal(new Vector3D(piece.Slot.Center.X, piece.Slot.Center.Y, 0), visual.CenterPoint);
        Assert.Equal(.4f, visual.Opacity);

        Presto.Set(piece, new() { ["RotateY"] = $"{Math.PI}rad", ["Opacity"] = 1.5 });
        Assert.Equal(0, visual.RotationAngle);
        Assert.Equal(-1, Vector3.Transform(Vector3.UnitZ, visual.Orientation).Z, 5);
        Assert.Equal(1, Vector3.Transform(Vector3.UnitX, visual.Orientation).Y * -1, 5);
        Assert.Equal(1, visual.Opacity);
    }

    [AvaloniaFact]
    public void APieceDrawsInItsOwnForegroundOrThatOfWhatHoldsIt()
    {
        var text = ShowGlyphs("OF O");
        var rest = Capture(text);

        var word = Presto.Set(text.Words[0], new() { ["Foreground"] = "#ff0000" });
        var glyph = Presto.Set(text.Glyphs[1], new() { ["Foreground"] = "#0000ff" });
        text.Foreground = Brushes.Lime;
        Run(2);

        Assert.InRange(Extent(text, Colors.Red)!.Value.Right, At.X + 1, At.X + text.Glyphs[0].Slot.Right);
        Assert.InRange(Extent(text, Colors.Blue)!.Value.Left, At.X + text.Glyphs[1].Slot.Left, At.X + text.Glyphs[1].Slot.Right);
        Assert.InRange(Extent(text, Colors.Lime)!.Value.Left, At.X + text.Glyphs[2].Slot.Left, At.X + text.Glyphs[2].Slot.Right);

        glyph.Revert();
        Run(2);
        Assert.Null(Extent(text, Colors.Blue));
        Assert.True(Extent(text, Colors.Red)!.Value.Right > At.X + text.Glyphs[1].Slot.Left);

        word.Revert();
        text.Foreground = Brushes.Black;
        Run(2);
        Assert.Equal(rest, Capture(text));
    }

    [AvaloniaFact]
    public void ASkewOfAWordOrLineSkewsItsGlyphsTogether()
    {
        var text = ShowGlyphs("OF");
        Presto.Set(text.Glyphs[1], new() { ["SkewX"] = 15 });
        Presto.Set(text.Words[0], new() { ["SkewY"] = 10 });
        Presto.Set(text.Lines[0], new() { ["SkewX"] = -20 });
        Run(2);

        TextBlock first = Styled(new TextBlock(), "O"), second = Styled(new TextBlock(), "F");
        Canvas.SetLeft(second, text.Glyphs[1].Slot.X);
        second.RenderTransform = new SkewTransform(15, 0);
        ShowOnCanvas((new Canvas
        {
            Width = text.Lines[0].Slot.Width,
            Height = text.Lines[0].Slot.Height,
            UseLayoutRounding = false,
            Children = { first, second },
            RenderTransform = new TransformGroup { Children = { new SkewTransform(0, 10), new SkewTransform(-20, 0) } },
        }, At));

        Assert.Equal(Capture(first), Capture(text));
    }

    [AvaloniaFact]
    public void ADrawnMemberIsNeverCutOffOnTheFrameItTrails()
    {
        var text = ShowGlyphs("F");
        Presto.Set(text.Glyphs[0], new() { ["Y"] = 20 });
        Run(2);
        var moved = Capture(text);
        Presto.Set(text.Glyphs[0], new() { ["Y"] = 0 });
        Run(2);

        Presto.Set(text.Glyphs[0], new() { ["Y"] = 20, ["SkewX"] = 60 });
        Tick();
        Assert.Equal(moved, Capture(text));

        Tick();
        Assert.NotEqual(moved, Capture(text));
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(20)]
    public void DrawnMembersReachTheRenderThreadInOneMessageAFrame(int count)
    {
        var text = ShowGlyphs(new string('F', 20));
        var root = (CompositionCustomVisual)ElementComposition.GetElementChildVisual(text)!;
        Presto.Animate(text.Glyphs.Take(count), new() { ["SkewX"] = 40, ["SkewY"] = 5, ["Foreground"] = "#ff0000", ["Y"] = 9, Duration = 400 });
        Presto.Animate(text.Lines, new() { ["SkewX"] = 20, Duration = 400 });

        for (var frame = 0; frame < 3; frame++)
        {
            Tick();
            Assert.Null(MessagesOf(root));
            Frames.Advance(Frame);
            Assert.Single(MessagesOf(root)!);
        }
    }

    [AvaloniaFact]
    public void ComposedMembersSendNoMessage()
    {
        var text = ShowGlyphs("OF");
        Presto.Animate(text.Glyphs, new() { ["Y"] = 9, ["Rotate"] = 40, ["RotateX"] = 40, ["Scale"] = 2, ["Opacity"] = 0, Duration = 400 });

        Frames.Advance(Frame);

        Assert.Null(MessagesOf((CompositionCustomVisual)ElementComposition.GetElementChildVisual(text)!));
    }

    [AvaloniaFact]
    public void AnUnknownMemberThrowsListingTheMembers()
    {
        var text = ShowGlyphs("OF");

        var thrown = Assert.Throws<ArgumentException>(() => Presto.Animate(text.Glyphs, new() { ["Blur"] = 4 }));

        Assert.Contains("'Blur'", thrown.Message);
        Assert.Contains("X, Y, Scale, ScaleX, ScaleY, Rotate, RotateX, RotateY, SkewX, SkewY, Opacity, Foreground", thrown.Message);
    }

    [AvaloniaFact]
    public void ARevertReturnsEveryMemberToRest()
    {
        var text = ShowGlyphs("OF");
        var rest = Capture(text);
        var glyph = text.Glyphs[1];
        var mix = GlyphThreadTests.Mix("X:12 Y:-9 Scale:1.4 ScaleX:1.6 ScaleY:.8 Rotate:30 RotateX:40 RotateY:35 SkewX:20 SkewY:10 Opacity:.5 Foreground:#ff0000");
        Presto.Animate(glyph, mix).Complete();

        var again = Presto.Animate(glyph, mix with { Duration = 50 });
        again.Complete();
        again.Revert();
        Run(2);

        Assert.Equal(rest, Capture(text));
        Assert.Equal("0deg", Presto.Get(glyph, "SkewX"));
        Assert.Equal(1d, Presto.Get(glyph, "Scale"));
    }

    [AvaloniaFact]
    public void GlyphsStaggerAndPlayInATimeline()
    {
        var text = ShowGlyphs("OFOF");
        var timeline = Presto.CreateTimeline(new() { Autoplay = false })
            .Add(text.Glyphs, new() { ["Y"] = 30, Duration = 100, Delay = Presto.Stagger(50), Ease = "linear" })
            .Add(text.Lines, new() { ["Opacity"] = 0, Duration = 100, Ease = "linear" });

        timeline.Seek(150);
        Assert.Equal([30, 30, 15, 0], text.Glyphs.Select(glyph => glyph.Visual!.Translation.Y));
        Assert.Equal(1, text.Lines[0].Visual!.Opacity);

        timeline.Seek(300);
        Assert.All(text.Glyphs, glyph => Assert.Equal(30, glyph.Visual!.Translation.Y));
        Assert.Equal(.5f, text.Lines[0].Visual!.Opacity);
    }

    [AvaloniaFact]
    public void DetachingPausesAndAttachingAgainResumesOnTheSamePieces()
    {
        var text = ShowGlyphs("OF");
        var canvas = (Canvas)text.Parent!;
        var animation = Presto.Animate(text.Glyphs, new() { ["Y"] = 40, ["SkewX"] = 30, Duration = 400, Ease = "linear" });
        Run(5);
        var (frame, glyphs, at) = (Capture(text), text.Glyphs, text.Glyphs[0].Visual!.Translation);

        canvas.Children.Clear();
        Run(5);
        Assert.True(animation.Paused);

        canvas.Children.Add(text);
        Tick();
        Assert.False(animation.Paused);
        Assert.Same(glyphs, text.Glyphs);
        Assert.Equal(at, text.Glyphs[0].Visual!.Translation);

        Settle(() => animation.Completed);
        Assert.Equal(40, text.Glyphs[0].Visual!.Translation.Y);
        Run(2);
        Assert.NotEqual(frame, Capture(text));
    }

    [AvaloniaFact]
    public void APresenceGhostShowsTheTextWithItsMembers()
    {
        var text = ShowGlyphs("OF");
        var block = Styled(new TextBlock(), "OF");
        ShowOnCanvas((block, At));
        Presto.Set(text.Lines[0], new() { ["Foreground"] = "#ff0000" });
        block.Foreground = Brushes.Red;

        var ghost = Capture(Leave(text));

        Assert.Contains(ghost, channel => channel != 255);
        Assert.Equal(Capture(Leave(block)), ghost);

        Panel Leave(Control control)
        {
            var panel = (Panel)control.Parent!;
            Presence.SetExit(control, HeldMove.X(to: 1));
            panel.Children.Remove(control);
            Run(2);
            Assert.Single(GhostImages(panel));
            return panel;
        }
    }

    [AvaloniaFact]
    public void AVisualBrushShowsTheText()
    {
        var text = ShowGlyphs("OF");
        Presto.Set(text.Glyphs[1], new() { ["Foreground"] = "#ff0000" });
        Run(2);
        var copy = new Border { Width = 120, Height = 90, Background = new VisualBrush(text) { Stretch = Stretch.None } };

        ShowOnCanvas((copy, default));

        Assert.NotNull(Extent(copy, Colors.Black));
        Assert.NotNull(Extent(copy, Colors.Red));
    }

    [AvaloniaFact]
    public void APieceCanBeDrawnAloneAtItsSlot()
    {
        var text = ShowGlyphs("OFO");
        Presto.Set(text.Glyphs[1], new() { ["Foreground"] = "#ff0000" });
        Presto.Set(text.Words[0], new() { ["X"] = 100 });
        using var bitmap = new RenderTargetBitmap(new PixelSize(300, 240));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.White, new Rect(0, 0, 300, 240));
            text.Glyphs[1].Draw(context);
        }

        var image = new Image { Source = bitmap, Width = 300, Height = 240 };
        ShowOnCanvas((image, default));

        var slot = text.Glyphs[1].Slot;
        Assert.InRange(Extent(image, Colors.Red)!.Value.Center.X, slot.Left, slot.Right);
        Assert.Null(Extent(image, Colors.Black));
    }

    [AvaloniaFact]
    public void MaskedLinesMoveBehindTheirSlots()
    {
        var text = ShowGlyphs("OF\nOF");
        var rest = Capture(text);
        text.MasksLines = true;
        Run(2);
        Assert.Equal(rest, Capture(text));

        var slot = text.Lines[1].Slot.Translate(At);
        Presto.Set(text.Lines[1], new() { ["Foreground"] = "#ff0000", ["Y"] = slot.Height / 2 });
        Run(2);
        var red = Extent(text, Colors.Red)!.Value;
        Assert.InRange(red.Top, slot.Center.Y, slot.Bottom);
        Assert.InRange(red.Bottom, slot.Bottom - 1, slot.Bottom + 1);
        Assert.Equal(Snapshot((Visual)text.Parent!).Count(channel => channel != 0), Capture(text).Count(channel => channel != 0));

        text.MasksLines = false;
        Run(2);
        Assert.True(Extent(text, Colors.Red)!.Value.Bottom > slot.Bottom + 5);
    }

    private static byte[] Snapshot(Visual visual)
    {
        using var bitmap = VisualSnapshot.Render(visual, 1);
        return PixelsOf(bitmap).Pixels;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_messages")]
    private static extern ref List<object>? MessagesOf(CompositionCustomVisual visual);
}
