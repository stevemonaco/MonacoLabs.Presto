using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary>Setting and animating a shader effect's uniforms by name.</summary>
public sealed class ShaderEffectTests : BridgeTestBase
{
    private static readonly ShaderProgram Program = ShaderProgram.Shader("""
        uniform float progress;
        uniform float2 center;
        layout(color) uniform half4 tint;
        uniform float3 axis;
        uniform int count;
        half4 main(float2 p) { return tint * progress; }
        """);

    [AvaloniaFact]
    public void SettingAUniformStoresItAndRaisesChangedOnce()
    {
        var effect = new ShaderEffect(Program);
        var changes = 0;
        effect.Changed += _ => changes++;

        effect["progress"] = 0.5;
        Assert.Equal(1, changes);
        effect.Set("center", new Point(1, 2));
        effect.Set("center", new Vector(3, 4));
        effect.Set("tint", Color.FromArgb(255, 255, 0, 51));
        effect.Set("axis", 1, 2, 3);
        effect.Set("count", 2);

        Assert.Equal(6, changes);
        Assert.Equal(0.5, effect["progress"]);
        Assert.Equal([0.5f, 3, 4, 1, 0, 51 / 255f, 1, 1, 2, 3, 2], effect.Snapshot.ToArray());
    }

    [AvaloniaFact]
    public void TileModeRaisesChangedOnceAndReachesTheElement()
    {
        var effect = new ShaderEffect(Program);
        var changes = 0;
        effect.Changed += _ => changes++;
        var before = effect.Snapshot;

        effect.TileMode = ShaderTileMode.Decal;
        effect.TileMode = ShaderTileMode.Decal;

        Assert.Equal(1, changes);
        Assert.False(before == effect.Snapshot);
        Assert.Equal(ShaderTileMode.Decal, FilterElement.Program.Of(effect).TileMode);
    }

    [AvaloniaFact]
    public void AnUndeclaredNameOrAWrongTypeThrowsArgumentException()
    {
        var effect = new ShaderEffect(Program);
        var changes = 0;
        effect.Changed += _ => changes++;

        Assert.Throws<ArgumentException>(() => effect["missing"] = 1);
        Assert.Throws<ArgumentException>(() => effect.Set("progress", new Point(1, 2)));
        Assert.Throws<ArgumentException>(() => effect.Set("center", Colors.Red));
        Assert.Throws<ArgumentException>(() => effect.Set("tint", 1.0));
        Assert.Throws<ArgumentException>(() => effect.Set("axis", 1, 2));
        Assert.Throws<ArgumentException>(() => effect["center"]);
        Assert.Equal(0, changes);
    }

    [AvaloniaFact]
    public void AnimatingUniformsInterpolatesThroughTheCodecs()
    {
        var effect = new ShaderEffect(Program);
        effect.Set("tint", Colors.Black);

        var animation = Presto.Animate(effect, new()
        {
            ["progress"] = 1,
            ["center"] = TweenValue.Of(new Point(10, 20)),
            ["tint"] = TweenValue.Of(Colors.White),
            ["count"] = 3,
            Duration = 100,
            Ease = "linear",
            Autoplay = false,
        });
        animation.Seek(50);

        var values = effect.Snapshot.ToArray();
        var gray = values[3];
        Assert.InRange(gray, 0.2f, 0.8f);
        Assert.Equal([0.5f, 5, 10, gray, gray, gray, 1, 0, 0, 0, 2], values);
    }

    [AvaloniaFact]
    public void AnEffectWhoseMembersWereBuiltBeforeTheCodecsAnimatesThroughThem()
    {
        var program = ShaderProgram.Shader("uniform float2 center; half4 main(float2 p) { return half4(center, 0, 1); }");
        var codec = Presto.Codecs[typeof(Point)];
        Presto.Codecs.Remove(typeof(Point));
        try
        {
            _ = new ShaderEffect(program);
        }
        finally
        {
            Presto.Codecs[typeof(Point)] = codec;
        }
        var effect = new ShaderEffect(program);

        Presto.Animate(effect, new() { ["center"] = TweenValue.Of(new Point(10, 20)), Duration = 100, Ease = "linear", Autoplay = false }).Seek(50);

        Assert.Equal([5f, 10], effect.Snapshot.ToArray());
    }
}
