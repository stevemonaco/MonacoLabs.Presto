using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class CubePageTests
{
    private const int BuildFrames = 220;

    [AvaloniaFact]
    public void TheCubeTracesItsEdgesFillsItsFacesAndSettlesIntoItsTurn()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(20);

        Assert.InRange(scene.State.Trace, .01, .6);
        Assert.All(scene.Faces, face => Assert.Equal(0, face.Opacity));
        Assert.InRange(scene.State.Spin, .01, CubeScene.IdleSpin - .01);

        TestFrames.Tick(BuildFrames);

        Assert.Equal(1, scene.State.Trace);
        Assert.All(scene.Faces, face => Assert.Equal(1, face.Opacity));
        Assert.All(scene.Faces, face => Assert.Equal(0, face.Lift, 3));
        Assert.Equal(CubeScene.IdleSpin, scene.State.Spin);
        Assert.Same(CubeLook.Solid, scene.Look);
        Assert.Contains("PushPreTransform(_geometry.Matrix(face))", page.GetControl<Showcase.CodePanel>("HowCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheCubeKeepsTurningWhileTheUIThreadsEngineStandsStill()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(BuildFrames);
        var yaw = scene.State.Yaw;

        for (var i = 0; i < 30; i++)
        {
            CompositorClock.Advance(16);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Assert.Equal(Wrap(yaw + (CubeScene.IdleSpin * .48)), scene.State.Yaw, .5);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PickingALookTweensTheCubeToItsNumbers()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(BuildFrames);

        page.GetControl<RadioButton>("GlassLook").IsChecked = true;
        TestFrames.Tick(20);

        Assert.Same(CubeLook.Glass, scene.Look);
        Assert.InRange(scene.State.Fill, CubeLook.Glass.Fill + .02, CubeLook.Solid.Fill - .02);

        TestFrames.Tick(40);

        var glass = CubeLook.Glass;
        Assert.Equal<double>(
            [glass.Edge, glass.Hidden, glass.Fill, glass.Shade, glass.Picture, glass.Gloss, glass.Glow],
            [scene.State.Edge, scene.State.Hidden, scene.State.Fill, scene.State.Shade, scene.State.Picture, scene.State.Gloss, scene.State.Glow]);

        // The group unchecks the old button after the new one hears of its check.
        page.GetControl<RadioButton>("LineLook").IsChecked = true;
        TestFrames.Tick(60);

        Assert.Same(CubeLook.HiddenLine, scene.Look);
        Assert.Equal(0, scene.State.Fill);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ExplodeLiftsEveryFaceOffTheCubeAndBuildSetsThemBack()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        var explode = page.GetControl<ToggleButton>("ExplodeToggle");
        TestFrames.Tick(BuildFrames);

        explode.IsChecked = true;
        TestFrames.Tick(6);

        Assert.True(scene.Faces[0].Lift > scene.Faces[5].Lift, "the faces left together, with no stagger");

        TestFrames.Tick(120);

        Assert.All(scene.Faces, face => Assert.Equal(CubeScene.Apart, face.Lift, 2));

        SceneHarness.Click(window, page.GetControl<Button>("BuildButton"));
        TestFrames.Tick(BuildFrames);

        Assert.False(explode.IsChecked);
        Assert.All(scene.Faces, face => Assert.Equal(0, face.Lift, 2));
        Assert.All(scene.Faces, face => Assert.Equal(1, face.Opacity));
        Assert.Equal(CubeScene.IdleSpin, scene.State.Spin);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ADragHoldsTheCubeUnderThePointerAndAThrowBecomesItsTurn()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        var stage = page.GetControl<CompositorCanvas>("Stage");
        var grab = SceneHarness.Center(stage, window);
        TestFrames.Tick(BuildFrames);

        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick();

        Assert.True(scene.Held);
        Assert.Equal(0, scene.State.Spin);
        var (yaw, pitch) = (scene.State.Yaw, scene.State.Pitch);

        for (var i = 1; i <= 10; i++)
        {
            window.MouseMove(grab + new Vector(i * 12, i * 4));
            TestFrames.Tick();
        }

        // The near side of the bounding sphere follows the pointer: an arc of one radius is one radian.
        var degrees = 180 / (Math.PI * CubeGeometry.RadiusFor(stage.Bounds.Size));
        Assert.Equal(yaw + (120 * degrees), scene.State.Yaw, .01);
        Assert.Equal(pitch - (40 * degrees), scene.State.Pitch, .01);

        window.MouseUp(grab + new Vector(120, 40), MouseButton.Left);
        TestFrames.Tick();

        Assert.False(scene.Held);
        Assert.True(scene.State.Spin > CubeScene.IdleSpin * 3, $"the throw left the cube turning at {scene.State.Spin}");

        TestFrames.Tick(130);

        Assert.Equal(CubeScene.IdleSpin, scene.State.Spin);
        Assert.InRange(scene.State.Pitch, -CubeScene.MaxPitch, pitch - (40 * degrees) - .5);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ACubeLetGoAtRestTurnsTheWayItWasGoingAndKeepsItsTilt()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        var grab = SceneHarness.Center(page.GetControl<CompositorCanvas>("Stage"), window);
        TestFrames.Tick(BuildFrames);

        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(grab + new Vector(-60, 0));
        TestFrames.Tick(12);
        var pitch = scene.State.Pitch;
        window.MouseUp(grab + new Vector(-60, 0), MouseButton.Left);
        TestFrames.Tick();

        Assert.InRange(scene.State.Spin, 0, 3);

        TestFrames.Tick(130);

        Assert.Equal(CubeScene.IdleSpin, scene.State.Spin);
        Assert.Equal(pitch, scene.State.Pitch);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PerspectiveMovesTheEyeAndReattachingKeepsItAndTheLook()
    {
        var (page, window) = Show();
        var slider = page.GetControl<Slider>("PerspectiveSlider");
        page.GetControl<RadioButton>("WireLook").IsChecked = true;
        slider.Value = .5;
        TestFrames.Tick(3);

        Assert.Equal(2, page.Scene!.State.Distance, 6);

        var (first, host) = (page.Scene, window.Content);
        window.Content = null;
        TestFrames.Tick();
        window.Content = host;
        TestFrames.Tick(3);

        Assert.NotSame(first, page.Scene);
        Assert.Equal(2, page.Scene!.State.Distance, 6);
        Assert.Same(CubeLook.Wireframe, page.Scene.Look);
        Assert.Equal(0, page.Scene.State.Fill);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ReducedMotionShowsTheCubeBuiltAndStillAndADragStillTurnsIt()
    {
        using var motion = ReducedMotion.On();
        var (page, window) = Show();
        var scene = page.Scene!;
        var grab = SceneHarness.Center(page.GetControl<CompositorCanvas>("Stage"), window);
        TestFrames.Tick(60);

        Assert.Equal(1, scene.State.Trace);
        Assert.All(scene.Faces, face => Assert.Equal(1, face.Opacity));
        Assert.Equal((0d, 0d), (scene.State.Spin, scene.State.Hover));
        var yaw = scene.State.Yaw;

        window.MouseDown(grab, MouseButton.Left);
        for (var i = 1; i <= 6; i++)
        {
            window.MouseMove(grab + new Vector(i * 15, 0));
            TestFrames.Tick();
        }
        window.MouseUp(grab + new Vector(90, 0), MouseButton.Left);
        TestFrames.Tick(30);

        Assert.True(scene.State.Yaw > yaw + 10, "the drag did not turn the cube");
        Assert.Equal(0, scene.State.Spin);

        page.GetControl<ToggleButton>("ExplodeToggle").IsChecked = true;
        TestFrames.Tick(20);

        Assert.All(scene.Faces, face => Assert.Equal(CubeScene.Apart, face.Lift, 6));
        SceneHarness.Close(window);
    }

    private static (CubePage Page, Window Window) Show()
    {
        var page = new CubePage();
        return (page, SceneHarness.Show(page, 1100, 760));
    }

    private static double Wrap(double degrees) => degrees % 360;
}
