using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="Composition.Additive"/> and <see cref="Composition.Offset"/> box shadows composing onto the group's base list.</summary>
public sealed class ShadowCompositionTests : BridgeTestBase
{
    [AvaloniaFact]
    public void AnOffsetShadowOnABorderWithoutOneDrawsTheAmountAndKeepsItWhenItCompletes()
    {
        var border = new Border();
        var lift = Animate(border, "0 4 16 0 #000000", Composition.Offset);

        lift.Seek(50);
        var mid = border.BoxShadow;
        lift.Seek(100);

        Assert.Equal(1, mid.Count);
        Assert.Equal((2d, 8d, (byte)128), (mid[0].OffsetY, mid[0].Blur, mid[0].Color.A));
        Assert.Equal(BoxShadows.Parse("0 4 16 0 #000000"), border.BoxShadow);
    }

    [AvaloniaFact]
    public void AnOffsetShadowAddsShadowByShadowAndLeavesTheRestOfALongerListAlone()
    {
        var border = new Border { BoxShadow = BoxShadows.Parse("0 2 4 0 #40000000, 0 8 16 0 #20000000") };

        Animate(border, "0 4 8 0 #20000000", Composition.Offset).Seek(100);

        Assert.Equal(BoxShadows.Parse("0 6 12 0 #60000000, 0 8 16 0 #20000000"), border.BoxShadow);
    }

    [AvaloniaFact]
    public void AnOffsetShadowNeverChangesAShadowsInsetButGivesAGrownShadowItsOwn()
    {
        var inset = new Border { BoxShadow = BoxShadows.Parse("inset 0 0 4 0 #80000000") };
        var outset = new Border { BoxShadow = BoxShadows.Parse("0 0 4 0 #80000000") };
        var bare = new Border();

        Animate(inset, "0 0 4 0 #00000000", Composition.Offset).Seek(100);
        Animate(outset, "inset 0 0 4 0 #00000000", Composition.Offset).Seek(100);
        Animate(bare, "inset 0 0 8 0 #80FFFFFF", Composition.Offset).Seek(100);

        Assert.Equal(BoxShadows.Parse("inset 0 0 8 0 #80000000"), inset.BoxShadow);
        Assert.Equal(BoxShadows.Parse("0 0 8 0 #80000000"), outset.BoxShadow);
        Assert.Equal(BoxShadows.Parse("inset 0 0 8 0 #80FFFFFF"), bare.BoxShadow);
    }

    [AvaloniaFact]
    public void AnAdditiveListLongerThanTheBaseGrowsItsNewShadowInItsOwnColorUnderTheLiveAmount()
    {
        var border = new Border { BoxShadow = BoxShadows.Parse("0 2 4 0 #000000") };
        Animate(border, "0 4 0 0 #00000000", Composition.Offset, duration: 1000).Seek(500);
        var grow = Animate(border, "0 2 4 0 #000000, 0 12 24 0 #40FF0000", Composition.Additive);

        grow.Seek(50);
        var mid = border.BoxShadow;
        grow.Seek(100);

        Assert.Equal(2, mid.Count);
        Assert.Equal(4, mid[0].OffsetY);
        Assert.Equal((6d, 12d, Color.FromArgb(32, 255, 0, 0)), (mid[1].OffsetY, mid[1].Blur, mid[1].Color));
        Assert.Equal(BoxShadows.Parse("0 4 4 0 #000000, 0 12 24 0 #40FF0000"), border.BoxShadow);
    }

    [AvaloniaFact]
    public void AnAdditiveListShorterThanTheBaseFadesTheExtraShadowsOutInTheirOwnColor()
    {
        var border = new Border { BoxShadow = BoxShadows.Parse("0 2 4 0 #000000, 0 12 24 0 #80FF0000") };
        var shrink = Animate(border, "0 2 4 0 #000000", Composition.Additive);

        shrink.Seek(50);
        var mid = border.BoxShadow;
        shrink.Seek(100);

        Assert.Equal((6d, 12d, Color.FromArgb(64, 255, 0, 0)), (mid[1].OffsetY, mid[1].Blur, mid[1].Color));
        Assert.Equal(0, border.BoxShadow[1].Color.A);
        Assert.Equal(BoxShadows.Parse("0 2 4 0 #000000"), new BoxShadows(border.BoxShadow[0]));
    }

    private static Animation Animate(Border border, string value, Composition composition, double duration = 100) =>
        border.Animate(new() { ["BoxShadow"] = value, Duration = duration, Ease = "linear", Composition = composition, Autoplay = false });
}
