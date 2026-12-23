using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class ShaderLabPageTests
{
    private const string Declarations = """
        uniform float2 size;
        uniform float time;
        uniform float level;
        uniform float2 center;
        layout(color) uniform half4 tint;
        uniform float3 axis;

        """;

    [AvaloniaFact]
    public void AnEditThatFailsToCompileKeepsTheLastProgramAndShowsTheLineItNames()
    {
        var (page, window) = Open();
        var canvas = page.GetControl<ShaderCanvas>("Canvas");
        var drawn = canvas.ShaderEffect;

        page.GetControl<TextBox>("Editor").Text = "half4 main(float2 p) {\n    return half4(nope);\n}";
        TestFrames.Tick(30);

        Assert.Same(drawn, canvas.ShaderEffect);
        Assert.True(page.GetControl<Border>("ErrorBox").IsVisible);
        Assert.StartsWith("Line 2: ", page.GetControl<SelectableTextBlock>("ErrorText").Text);
        Assert.Contains("nope", page.GetControl<SelectableTextBlock>("ErrorText").Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AValidEditReplacesTheProgramAfterAPauseInTyping()
    {
        var (page, window) = Open();
        var canvas = page.GetControl<ShaderCanvas>("Canvas");
        var drawn = canvas.ShaderEffect;
        const string sksl = "uniform float level;\nhalf4 main(float2 p) { return half4(half(level), 0, 0, 1); }";

        page.GetControl<TextBox>("Editor").Text = sksl;
        TestFrames.Tick(5);
        Assert.Same(drawn, canvas.ShaderEffect);
        TestFrames.Tick(30);

        Assert.Equal(sksl, canvas.ShaderEffect!.Program.Source);
        Assert.False(page.GetControl<Border>("ErrorBox").IsVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EachDeclaredUniformGetsAControlOfItsTypeThatSetsTheEffectAndKeepsItsValueAcrossARecompile()
    {
        var (page, window) = Open();
        var canvas = page.GetControl<ShaderCanvas>("Canvas");
        var editor = page.GetControl<TextBox>("Editor");
        editor.Text = $"{Declarations}half4 main(float2 p) {{ return tint * half(level); }}";
        TestFrames.Tick(30);
        var effect = canvas.ShaderEffect!;

        Named<Slider>(page, "level").Value = .5;
        Named<XyPad>(page, "center").Value = new Point(10, 20);
        var swatch = Named<Button>(page, "tint");
        var choice = ((WrapPanel)((Flyout)swatch.Flyout!).Content!).Children.OfType<Button>().First();
        choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(.5, effect["level"], 6);
        Assert.Equal(new Point(10, 20), Presto.Get(effect, "center"));
        Assert.Equal(Palette.Background.Color, Presto.Get(effect, "tint"));
        Assert.DoesNotContain(page.GetLogicalDescendants().OfType<Control>(), control => control.Name is "size" or "time" or "axis");
        Assert.Contains(page.GetControl<WrapPanel>("Uniforms").GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "float3 axis · read-only");

        editor.Text = $"{Declarations}uniform float extra;\nhalf4 main(float2 p) {{ return tint * half(level + extra); }}";
        TestFrames.Tick(30);

        Assert.NotSame(effect, canvas.ShaderEffect);
        Assert.Equal(.5, canvas.ShaderEffect!["level"], 6);
        Assert.Equal(.5, Named<Slider>(page, "level").Value, 6);
        Assert.Equal(new Point(10, 20), Presto.Get(canvas.ShaderEffect, "center"));
        Assert.NotNull(Named<Slider>(page, "extra"));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgressShowsTheTransportAndScrubbingSetsTheEffect(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var bar = page.GetControl<TransportBar>("Bar");
        Assert.False(bar.IsVisible);

        Pick(page, "Burn");
        var effect = page.GetControl<FilteredImage>("Photo").ShaderEffect!;
        Assert.True(bar.IsVisible);
        Assert.Equal(.45, effect["progress"], 3);

        bar.GetControl<Slider>("Scrubber").Value = .8;
        TestFrames.Tick();

        Assert.Equal(.8, effect["progress"], 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ASourcePresetIsHostedOnThePhotoAndACanvasPresetOnTheCanvas()
    {
        var (page, window) = Open();
        var canvas = page.GetControl<ShaderCanvas>("Canvas");
        var photo = page.GetControl<FilteredImage>("Photo");

        Pick(page, "CRT scanlines");
        Assert.Same(Preset("CRT scanlines").Program, photo.ShaderEffect!.Program);
        Assert.Null(canvas.ShaderEffect);
        Assert.True(photo.IsVisible);
        Assert.False(canvas.IsVisible);

        Pick(page, "Plasma");
        Assert.Same(Preset("Plasma").Program, canvas.ShaderEffect!.Program);
        Assert.Null(photo.ShaderEffect);
        Assert.True(canvas.IsVisible);
        Assert.False(photo.IsVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASourcePresetsTimeRunsOnTheUiThreadAndStandsStillWhenReduced(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        Pick(page, "Chromatic split");
        var effect = page.GetControl<FilteredImage>("Photo").ShaderEffect!;
        TestFrames.Tick();
        var before = effect["time"];

        TestFrames.Tick(20);

        Assert.Equal(reduced, effect["time"] == before);
        SceneHarness.Close(window);
    }

    private static (ShaderLabPage Page, Window Window) Open()
    {
        var page = new ShaderLabPage();
        return (page, SceneHarness.Show(page, 1280, 1400));
    }

    private static ShaderPreset Preset(string name) => ShaderPresets.Lab.Single(preset => preset.Name == name);

    private static void Pick(ShaderLabPage page, string name) =>
        page.GetControl<ComboBox>("PresetBox").SelectedIndex = ShaderPresets.Lab.ToList().FindIndex(preset => preset.Name == name);

    private static T Named<T>(Control page, string name) where T : Control =>
        page.GetLogicalDescendants().OfType<T>().Single(control => control.Name == name);
}
