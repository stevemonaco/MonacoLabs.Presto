using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

/// <summary>The reference pages print the exact code they ran.</summary>
public sealed class ReferencePageCodeTests
{
    [AvaloniaFact]
    public void ShapesPrintsTheDrawAnimationsTimingAndLoop()
    {
        var page = new ShapesPage();
        var window = SceneHarness.Show(page, 900, 1600);

        var code = page.GetControl<CodePanel>("DrawCode").Code;
        Assert.Contains("Duration = 2200", code);
        Assert.Contains("Loop = true", code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ShapesPrintsTheMorphDestinationItUsed()
    {
        var page = new ShapesPage();
        var window = SceneHarness.Show(page, 900, 1600);
        var morph = ButtonNamed(page, "Morph");
        var code = page.GetControl<CodePanel>("MorphCode");

        SceneHarness.Click(window, morph);
        Assert.Contains("\"StarGeometry\"", code.Code);

        SceneHarness.Click(window, morph);
        Assert.Contains("\"CircleGeometry\"", code.Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheMorphCodeAsksForAPressBeforeTheFirstOne()
    {
        var page = new ShapesPage();
        var window = SceneHarness.Show(page, 900, 1600);
        SceneHarness.FoldSections(page, open: true);

        foreach (var name in new[] { "MorphCode", "MorphBuilderCode" })
        {
            var panel = page.GetControl<CodePanel>(name);
            Assert.Equal("// Press Morph", panel.Code);
            Assert.True(panel.IsEffectivelyVisible, name);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PressingMorphTwiceLeavesOneAnimationOnThePath()
    {
        var page = new ShapesPage();
        var window = SceneHarness.Show(page, 900, 1600);

        SceneHarness.Click(window, ButtonNamed(page, "Morph"));
        TestFrames.Tick(5);
        SceneHarness.Click(window, ButtonNamed(page, "Morph"));

        Assert.Single(Presto.GetAnimations(page.GetControl<Avalonia.Controls.Shapes.Path>("MorphPath")));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void KeyframesPrintsThePercentAndPlaybackEaseCalls()
    {
        var page = new KeyframesPage();
        var window = SceneHarness.Show(page, 900, 900);

        Assert.Contains("Keyframes = new Dictionary<string, Keyframe>", page.GetControl<CodePanel>("PercentCode").Code);
        Assert.Contains("PlaybackEase = Eases.InOutQuad", page.GetControl<CodePanel>("MarchCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ValueTypesPrintsOnlyTheValuesBesideASpecimenAndTheWholeCallInTheSectionsCode()
    {
        var page = new ValueTypesPage();
        var window = SceneHarness.Show(page, 900, 2400);

        Assert.Equal("[\"X\"] = 220,", page.GetControl<CodePanel>("NumberValues").Code);
        var panels = page.GetLogicalDescendants().OfType<CodePanel>().ToLookup(panel => panel.Classes.Contains("compact"));
        Assert.Equal(panels[false].Count(), panels[true].Count());
        Assert.All(panels[true], panel => Assert.False(string.IsNullOrWhiteSpace(panel.Code), panel.Name));
        Assert.All(panels[true], panel => Assert.DoesNotMatch(@"\b(Duration|Ease|Loop|Alternate)\b", panel.Code));
        Assert.All(panels[false], panel => Assert.Matches(@"(?s)Animate\(.*Duration.*Ease.*Loop.*Alternate", panel.Code));
        Assert.Contains("GradientStops", page.GetControl<CodePanel>("GradientCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void StaggerPrintsOnlyTheValuesBesideAStripAndTheWholeCallInTheSectionsCode()
    {
        var page = new StaggerPage();
        var window = SceneHarness.Show(page, 900, 1600);

        Assert.Equal("[\"Y\"] = -14,\nDelay = Presto.Stagger(60),", page.GetControl<CodePanel>("TimeValues").Code);
        var timeCode = page.GetControl<CodePanel>("TimeCode").Code;
        Assert.Contains("Presto.Stagger(60)", timeCode);
        Assert.Contains("Duration = 450", timeCode);
        foreach (var strip in new[] { "Value", "Range", "Time", "Start", "Total", "Ease", "Jitter", "Modifier" })
        {
            var values = page.GetControl<CodePanel>($"{strip}Values");
            Assert.Contains("compact", values.Classes);
            Assert.Contains("Presto.Stagger(", values.Code);
            Assert.DoesNotMatch(@"(?m)^(Duration|Ease|Loop|Alternate)\b", values.Code);
            Assert.Matches(@"(?s)Animate\(.*Duration.*Ease.*Loop.*Alternate", page.GetControl<CodePanel>($"{strip}Code").Code);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void StaggerPrintsTheGridOriginThatWasPicked()
    {
        var page = new StaggerPage();
        var window = SceneHarness.Show(page, 900, 1600);
        var code = page.GetControl<CodePanel>("ExplicitCode");
        Assert.DoesNotContain("Center", code.Code);

        page.GetControl<ComboBox>("FromBox").SelectedIndex = 1;

        Assert.Contains("StaggerFrom from = StaggerFrom.Center;", code.Code);
        Assert.Contains("Grid = [7, 4]", code.Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ClickingTheMeasuredGridRipplesItFromThatPointUntilAnOriginIsNamed()
    {
        var page = new StaggerPage();
        var window = SceneHarness.Show(page, 900, 1600);
        var tiles = page.GetControl<UniformGrid>("AutoTiles").Children;
        var named = page.GetControl<CodePanel>("ExplicitCode");
        var measured = page.GetControl<CodePanel>("AutoCode");
        var from = page.GetControl<ComboBox>("FromBox");
        from.SelectedIndex = 2;

        tiles[10].BringIntoView();
        TestFrames.Tick();
        var center = SceneHarness.Center(tiles[10], window);
        SceneHarness.Click(window, tiles[10]);

        Assert.Contains($"StaggerFrom from = StaggerFrom.Point({Math.Round(center.X)}, {Math.Round(center.Y)});", measured.Code);
        Assert.Contains("StaggerFrom from = StaggerFrom.Last;", named.Code);
        TestFrames.Tick(5);
        Assert.True(Scale(tiles[10]) > Scale(tiles[3]) && Scale(tiles[3]) > 1, "the wave did not leave the clicked tile for its neighbor");
        Assert.Equal(1, Scale(tiles[13]));

        from.SelectedIndex = 2;

        Assert.Contains("StaggerFrom from = StaggerFrom.Last;", measured.Code);
        TestFrames.Tick(5);
        Assert.True(Scale(tiles[^1]) > 1, "the wave did not leave the last tile");
        Assert.Equal(1, Scale(tiles[10]));
        SceneHarness.Close(window);

        static double Scale(Control tile) => SceneHarness.At(tile, "Scale");
    }

    [AvaloniaFact]
    public void ScrollPrintsItsObserversInCSharp()
    {
        var page = new ScrollPage();
        var window = SceneHarness.Show(page, 900, 900);

        var code = string.Join("\n", page.GetLogicalDescendants().OfType<CodePanel>().Select(panel => panel.Code));
        Assert.Contains("Enter = \"bottom-=120 top\"", code);
        Assert.Contains("Sync = true", code);
        Assert.DoesNotContain("enter:", code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TextPrintsItsRevealsInXamlAndTheScrambleItRan()
    {
        var page = new TextPage();
        var window = SceneHarness.Show(page, 900, 1600);

        Assert.Equal(Snippets.TextLineRise, page.GetControl<CodePanel>("LineRiseCode").Code);
        Assert.Contains("{presto:LineRise}", Snippets.TextLineRise);
        SceneHarness.Click(window, ButtonNamed(page, "Change text"));
        SceneHarness.Click(window, ButtonNamed(page, "Scramble"));
        Assert.Contains("Presto.ScrambleText(new ScrambleTextParams", page.GetControl<CodePanel>("ScrambleCode").Code);
        Assert.Contains("From = ScrambleFrom.Center", page.GetControl<CodePanel>("ScrambleCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AnimatablePrintsTheTossItRuns()
    {
        var page = new AnimatablePage();
        var window = SceneHarness.Show(page, 900, 1400);

        Assert.Contains("Projectile.Launch(speed: .6", page.GetControl<CodePanel>("TossCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DetachingAnimatableMidTossLeavesTheBallWithNoAnimations()
    {
        var page = new AnimatablePage();
        var window = SceneHarness.Show(page, 900, 1400);
        var ball = page.GetControl<Border>("Ball");
        SceneHarness.Click(window, ButtonNamed(page, "Toss"));
        TestFrames.Tick(5);
        Assert.NotEmpty(Presto.GetAnimations(ball));

        SceneHarness.Close(window);

        Assert.Empty(Presto.GetAnimations(ball));
    }

    [AvaloniaFact]
    public void TimelinePrintsItsWholeChainInOnePanel()
    {
        var page = new TimelinePage();
        var window = SceneHarness.Show(page, 900, 1200);

        var code = page.GetControl<CodePanel>("Code").Code;
        Assert.Contains(".Label(\"flash\", \"+=200\")", code);
        Assert.Contains(".Sync(", code);
        Assert.Contains("var synced = SyncedButton.Animate(", code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OnlyTheImmediateFlashShowsThroughItsDelayOnEveryPlay()
    {
        var page = new TimelinePage();
        var window = SceneHarness.Show(page, 900, 2400);
        var immediate = page.GetControl<Avalonia.Controls.Shapes.Ellipse>("ImmediateFlash");
        var deferred = page.GetControl<Avalonia.Controls.Shapes.Ellipse>("DeferredFlash");
        Assert.Contains("ImmediateRender = immediateRender", page.GetControl<CodePanel>("FlashCode").Code);

        for (var play = 0; play < 2; play++)
        {
            SceneHarness.Click(window, ButtonNamed(page, "Flash"));
            TestFrames.Tick(30);
            Assert.Equal((1, 0), (immediate.Opacity, deferred.Opacity));

            TestFrames.Tick(40);
            Assert.InRange(deferred.Opacity, .01, .99);
            Assert.Equal(immediate.Opacity, deferred.Opacity);

            TestFrames.Tick(40);
            Assert.Equal((0, 0), (immediate.Opacity, deferred.Opacity));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ScrubbingTheTimelineSeeksWithoutTheReadoutEchoReseeking()
    {
        var page = new TimelinePage();
        var readout = Scrub(page, out var window);

        var times = Regex.Match(readout, @"^\s*(\d+) / (\d+) ms");
        Assert.Equal(Math.Round(0.37 * double.Parse(times.Groups[2].Value)), double.Parse(times.Groups[1].Value));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ScrubbingControlsSeeksWithoutTheReadoutEchoReseeking()
    {
        var page = new ControlsPage();
        var readout = Scrub(page, out var window);

        Assert.Matches(@"Progress\s+0\.370", readout);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DraggablePrintsTheRealParamsForTheSelectedRelease()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 1200);
        var spring = page.GetControl<CodePanel>("SpringCode");

        Assert.Contains("Snap = Utils.Snap(40)", page.GetControl<CodePanel>("SnapCode").Code);
        Assert.Contains("Trigger = Handle", page.GetControl<CodePanel>("RailCode").Code);
        Assert.Contains("Y = new DraggableAxisParams { Enabled = false }", page.GetControl<CodePanel>("TouchRailCode").Code);
        Assert.Contains("TouchHold = 350", page.GetControl<CodePanel>("HoldCode").Code);
        Assert.Contains("DirectionLock = true", page.GetControl<CodePanel>("LockCode").Code);
        Assert.Contains("Carry = new()", page.GetControl<CodePanel>("CarryCode").Code);
        Assert.EndsWith(Snippets.DraggableCarryMove, page.GetControl<CodePanel>("CarryCode").Code);
        Assert.Contains("ReleaseStiffness = 40", spring.Code);
        Assert.Contains("OnGrab = Record(\"OnGrab\")", spring.Code);

        page.GetControl<ComboBox>("ReleaseBox").SelectedIndex = 1;

        Assert.Contains("ReleaseInertia = new Inertia()", spring.Code);
        Assert.DoesNotContain("ReleaseStiffness", spring.Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EasesPrintsTheSelectedEaseExpressionInItsAnimateCall()
    {
        var page = new EasesPage();
        var window = SceneHarness.Show(page, 900, 900);
        var box = page.GetControl<ComboBox>("EaseBox");
        var code = page.GetControl<CodePanel>("Code");

        for (var i = 0; i < box.ItemCount; i++)
        {
            box.SelectedIndex = i;
            var name = box.SelectedItem!.ToString()!;
            var expression = name == "linear" ? "Eases.None"
                : name.StartsWith("Eases.", StringComparison.Ordinal) ? name
                : $"Eases.{char.ToUpperInvariant(name[0])}{name[1..]}";
            Assert.Contains($"var ease = {expression};", code.Code);
            Assert.Contains("Dot.Animate(new()", code.Code);
        }

        page.GetControl<TextBox>("EaseNameBox").Text = "out(2)";
        TestFrames.Tick();
        Assert.Contains("EaseParser.Parse(\"out(2)\")", code.Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PageTransitionsPrintsTheMarkupOfTheHostThatLastNavigated()
    {
        var page = new PageTransitionsPage();
        var window = SceneHarness.Show(page, 900, 1600, frames: 5);
        var stack = page.GetControl<NavigationPage>("Stack");
        var tabs = page.GetControl<TabbedPage>("Tabs");
        var code = page.GetControl<CodePanel>("HostCode");
        void Land() => Assert.True(SceneHarness.Pump(() => !stack.IsNavigating, 200).Result);

        Assert.StartsWith("<TabbedPage", code.Code);
        Assert.Contains("PageTransition=\"{presto:PageFadeThrough}\"", code.Code);

        page.GetControl<ComboBox>("PushPicker").SelectedIndex = 1;
        Assert.StartsWith("<TabbedPage", code.Code);
        SceneHarness.Click(window, stack.GetVisualDescendants().OfType<Button>().First(row => row.DataContext is Datasets.Place));
        Assert.StartsWith("<NavigationPage", code.Code);
        Assert.Contains("PageTransition=\"{presto:PageSharedAxis Axis=X}\"", code.Code);
        Assert.Contains("ModalTransition=\"{presto:PageCover}\"", code.Code);
        Land();

        page.GetControl<ComboBox>("ModalPicker").SelectedIndex = 2;
        Assert.Contains("ModalTransition=\"{presto:PageCover Edge=Top}\"", code.Code);

        stack.GetVisualDescendants().OfType<Carousel>().Single().Next();
        Assert.StartsWith("<Carousel", code.Code);
        Assert.Contains("PageTransition=\"{presto:PageSlide Edge=Right}\"", code.Code);

        _ = stack.PopAsync();
        Assert.StartsWith("<NavigationPage", code.Code);
        Land();
        page.GetControl<ComboBox>("TabsPicker").SelectedIndex = 2;
        tabs.SelectedIndex = 1;
        Assert.StartsWith("<TabbedPage", code.Code);
        Assert.Contains("PageTransition=\"{presto:PageSharedAxis Axis=Y}\"", code.Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LottiePrintsItsMarkupAndThePlayCallItRan()
    {
        var page = new LottiePage();
        var window = SceneHarness.Show(page, 1100, 2000);

        var player = page.GetControl<CodeTabs>("PlayerCode");
        var oneShot = page.GetControl<CodeTabs>("OneShotCode");

        Assert.Contains("OneShot.RestartPlayback()", oneShot.CSharp);
        Assert.Contains("{presto:LottiePlayback Segment=on, Loop=False, Speed=0.5}", oneShot.Xaml);
        Assert.Contains("LottieComposition.FromStream(", page.GetControl<CodeTabs>("SourceCode").CSharp);

        page.GetControl<Slider>("SpeedSlider").Value = 1.5;
        page.GetControl<ToggleSwitch>("ReverseToggle").IsChecked = true;

        Assert.Contains("Player.Play(loop: true, reverse: true, speed: 1.5)", player.CSharp);
        Assert.Contains("1 - Player.Progress", player.CSharp);
        SceneHarness.Close(window);
    }

    // Returns the page's readout after the slider moves to 0.37, asserting the echo left the slider there.
    private static string Scrub(Control page, out Window window)
    {
        window = SceneHarness.Show(page, 900, 1200);
        var slider = page.GetControl<Slider>("ScrubSlider");

        slider.Value = 0.37;

        Assert.Equal(0.37, slider.Value, 6);
        return page.GetControl<TextBlock>("ReadoutText").Text!;
    }

    private static Button ButtonNamed(Control page, string content) =>
        page.GetLogicalDescendants().OfType<Button>().First(button => Equals(button.Content, content));
}
