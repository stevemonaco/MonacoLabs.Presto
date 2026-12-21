using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Tests;

public sealed class TargetOwnerTests : BridgeTestBase
{
    [AvaloniaFact]
    public void AComposedRenderTransformResolvesToItsVisual()
    {
        var box = Box();
        Seeked(box, new AvaloniaAnimationParams { ["X"] = 30, ["Rotate"] = 45 });

        var group = Assert.IsType<TransformGroup>(box.RenderTransform);
        Assert.Same(box, TargetOwner.Find(box));
        Assert.Same(box, TargetOwner.Find(group));
        Assert.All(group.Children, child => Assert.Same(box, TargetOwner.Find(child)));
    }

    [AvaloniaFact]
    public void ACodecCreatedBrushResolvesToItsVisual()
    {
        var box = Box();
        var original = box.Background;
        Seeked(box, new AvaloniaAnimationParams { ["Background"] = "#0000ff" });

        Assert.NotSame(original, box.Background);
        Assert.Same(box, TargetOwner.Find(box.Background!));
    }

    [AvaloniaFact]
    public void AGlyphPieceResolvesToItsControlWhichResolvingItSeedsFramesWith()
    {
        var text = new AnimatedText { Text = "ab" };
        var window = Show(text);
        AvaloniaFrameSource.Forget();
        Presto.Set(text.Glyphs[0], new() { ["X"] = 1 });

        Assert.All([text.Glyphs[1], text.Words[0], text.Lines[0]], piece => Assert.Same(text, TargetOwner.Find(piece)));
        var source = new AvaloniaFrameSource();
        source.Start(static () => { });
        Assert.Same(window, source.RequestedTopLevel);
        source.Stop();
    }

    [AvaloniaFact]
    public void APlainObjectResolvesToNull() => Assert.Null(TargetOwner.Find(new object()));
}
