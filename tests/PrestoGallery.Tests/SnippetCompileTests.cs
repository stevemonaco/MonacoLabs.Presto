using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Lottie;
using PrestoGallery.Builder;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

/// <summary>The code a page prints compiles against the real API once its free identifiers are declared.</summary>
public sealed class SnippetCompileTests
{
    [AvaloniaFact]
    public void AnimationBasicsPrintsACompilingCall() => AssertCompiles(
        "Button LikeButton;",
        Printed(new AnimationBasicsPage(), panel => panel.Name == "Code") + ";");

    [AvaloniaFact]
    public void TimelinePrintsACompilingChain() => AssertCompiles(
        """
        Button SyncedButton, AbsoluteButton, LabelButton; ToggleSwitch AppendToggle; Slider RelativeSlider;
        TextBox PreviousEndTextBox; CheckBox PreviousStartCheck; TextBlock TimerChildText, CallText, ReadoutText;
        Timeline? _timeline; int _callHits; void UpdateReadouts() { }
        """,
        Printed(new TimelinePage(), panel => panel.Name == "Code"));

    [AvaloniaFact]
    public void TimelinePrintsACompilingTweenTo() => AssertCompiles(
        "Timeline timeline;",
        Printed(new TimelinePage(), panel => panel.Name == "ToFlashCode"));

    [AvaloniaFact]
    public void TimelinePrintsCompilingFlashes() => AssertCompiles(
        "Ellipse ImmediateFlash, DeferredFlash;",
        Printed(new TimelinePage(), panel => panel.Name == "FlashCode"));

    [AvaloniaFact]
    public void BuilderBasicsPrintsACompilingBuilder() => AssertCompiles(
        "Button LikeButton;",
        Printed(new BuilderBasicsPage(), panel => panel.Name == "CodeText") + ";");

    [AvaloniaFact]
    public void CarouselPrintsACompilingParallaxRegion() => AssertCompiles(
        "Panel slide, background, art, text; Pager Pager; int index;",
        Printed(new Showcase.Pages.CarouselPage(), panel => panel.Header == "How it's built"));

    [AvaloniaFact]
    public void CompositorThreadModesPrintCompilingCode() => AssertCompiles(
        $"TextBlock UnfitLabel, readout; Border dot; AnimationBuilder builder; AnimationThread thread;\n{Snippets.ThreadBuilders}",
        $"{Snippets.ThreadQuery}\n{Snippets.ThreadModes}");

    [AvaloniaFact]
    public void DraggablePrintsACompilingSpring() => AssertCompiles(
        """
        Border SpringCard; Canvas Stage; int _drags, _updates;
        Func<string, Action<Draggable>> Record; Action<Draggable> ShowState;
        """,
        Printed(new DraggablePage(), panel => panel.Name == "SpringCode") + ";");

    [AvaloniaFact]
    public void DraggablePrintsACompilingSliderAndTouchHoldCard() => AssertCompiles(
        "Border track, HoldCard; Canvas HoldStage;",
        $"""
        {Printed(new DraggablePage(), panel => panel.Name == "TouchRailCode")};
        {Printed(new DraggablePage(), panel => panel.Name == "HoldCode")};
        """);

    [AvaloniaFact]
    public void DraggablePrintsACompilingListToListCarry() => AssertCompiles(
        "ListBox list, other;",
        Printed(new DraggablePage(), panel => panel.Name == "CarryCode").Replace("private static ", "static "));

    [AvaloniaFact]
    public void SpringLabPrintsACompilingDrop() => AssertCompiles(
        "Border Weight; const double Drop = 120; void DrawCoil(double y) { }",
        Printed(new SpringsPage(), panel => panel.Name == "LabCode"));

    [AvaloniaFact]
    public void SpringRegimesPrintCompilingSpringsAndRace() => AssertCompiles(
        $"Border UnderDot, CriticalDot, OverDot; const double RaceDistance = 300;\n{Snippets.SpringRegimes}",
        Snippets.SpringRace);

    [AvaloniaFact]
    public void SpringVelocityPrintsACompilingFollowerAndRetarget() => AssertCompiles(
        "Border TweenPuck, SpringPuck; MotionValue _targetX, _targetY, _followerX; const double TweenDuration = 600; double x, y;",
        Printed(new SpringsPage(), panel => panel.Name == "VelocityCode"));

    [AvaloniaFact]
    public void SpringThrowPrintsACompilingChaseMoveAndRelease() => AssertCompiles(
        "Border ThrowPuck; Animatable _throw; VelocityTracker _trackX = new(), _trackY = new(); double x, y;",
        Printed(new SpringsPage(), panel => panel.Name == "ThrowCode"));

    [AvaloniaFact]
    public void SpringEaseOrFollowerPrintsCompilingRows() => AssertCompiles(
        "StackPanel EaseRow, FollowerRow; Spring _rowSpring; MotionValue _rowTarget; bool _easeDown; const double RowDrop = 150; Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e;",
        Printed(new SpringsPage(), panel => panel.Name == "EaseFollowerCode"));

    [AvaloniaFact]
    public void SpringPresetsPrintCompilingHandlers() => AssertCompiles(
        """
        Border ToggleThumb, TabIndicator, Badge; StackPanel Tabs; TextBlock BadgeCount; object sender;
        bool _toggled, open; int _unread; double SheetTop, ScrimOpacity;
        const double ToggleTravel = 26, TabWidth = 64, SheetOpen = 50, SheetClosed = 140, ScrimShown = .5;
        """,
        $"{Snippets.SpringPresetToggle}\n{Snippets.SpringPresetTabs}\n{Snippets.SpringPresetBadge}\n{Snippets.SpringPresetSheetOpen}");

    [AvaloniaFact]
    public void SpringChainPrintsCompilingSetupMoveAndSwap() => AssertCompiles(
        """
        Canvas ChainStage; Border[] chain; Spring _chainSpring; MotionValue _pointerX, _pointerY; object sender;
        Avalonia.Input.PointerEventArgs e; static readonly (double Bounce, double Duration)[] ChainSprings = [];
        """,
        $"{{\n{Snippets.SpringChain}\n}}\n{{\n{Snippets.SpringChainMove}\n}}\n{{\n{Snippets.SpringChainSwap}\n}}");

    [AvaloniaFact]
    public void AnimatedTextPrintsCompilingMotionsAndCalls() => AssertCompiles(
        $"""
        AnimatedText GlyphParagraph; TextBlock SplitParagraph; TextSplitter? _split; ThreadedAnimation? Playing;
        Func<AnimatedText, ThreadedAnimation>? _glyphEffect; Func<TextSplitter, MonacoLabs.Presto.Timer>? _splitEffect;
        AnimationBuilder motion = Wave; AnimationThread thread; bool onGlyphs;
        {Snippets.AnimatedTextMotions}
        """,
        $"{Snippets.AnimatedTextSplit}\n{Snippets.AnimatedTextPlay}");

    [AvaloniaFact]
    public void LottiePrintsCompilingPlayback() => AssertCompiles(
        $"""
        LottieView Toggle, Switch, Picked, OneShot; TextBlock SwitchLabel, MarkerList, FileError, Completions;
        StackPanel MarkerButtons; ControlScope Scope; ComboBox FilePicker; Button Replay; int _completions;
        {Snippets.LottiePick}
        {Snippets.LottieOpen}
        """,
        $"{Snippets.LottieCompleted}\n{Snippets.LottieMarkers}\n{Snippets.LottieTimeline}");

    [AvaloniaFact]
    public void ParticlesPrintsACompilingBoardCometSparklerAndPageSwitch() => AssertCompiles(
        $$"""
        Border Card; Panel Board, SparklerStage; CompositorCanvas BoardParticles, Comet, Sparklers; Slider InheritSlider; Avalonia.Controls.Shapes.Path CometTrack; ControlScope Scope;
        ParticleEffect? _aqua, _amber; IPointer? _held; TappedEventArgs e;
        Border OverSheet, UnderSheet; StackPanel BadgePage; TextBlock OtherPage; CompositorCanvas BehindSheet; ParticleEffect? _overSheet;
        {{Snippets.ParticlesHex}}
        {{Snippets.ParticlesCometEmitters}}
        {{Snippets.ParticlesSparkler}}
        {{Snippets.ParticlesLaps}}
        {{Snippets.ParticlesTakeover}}
        {{Snippets.ParticlesUnderTheUi}}
        """,
        $"{Snippets.ParticlesBoard}\n{Snippets.ParticlesBoardSparkles}\n{Snippets.ParticlesBoardBurst}\n{Snippets.ParticlesCometTrack}\n{Snippets.ParticlesComet}\n{Snippets.ParticlesFly}");

    [AvaloniaFact]
    public void StickersPrintsACompilingTimelineFlightAndRays() => AssertCompiles(
        $$"""
        sealed class Demo : Viewbox
        {
            static readonly TimelineLabel s_contact = new("contact"); StickerKind _kind; Scope? _play; Panel Rays; Ellipse RingOut;
            Avalonia.Controls.Shapes.Path Ring, IconStroke, Icon, _fan;
            Panel Sheet, Places, Flights; ControlScope Scope; Button? _earning; Sticker? _playing;
            void Finish() { } void NamePlaces() { } static Sticker? Earned(Button place) => null;
            static ISolidColorBrush Shade(Color color, double lightness) => null!;
        {{new Showcase.Pages.StickersPage().GetControl<CodeTabs>("StickerCode").CSharp}}
        }
        """,
        "");

    [AvaloniaTheory]
    [InlineData("Noise field")]
    [InlineData("Burn")]
    public void ShaderLabCopiesCompilingCSharp(string preset)
    {
        var page = new Showcase.Pages.ShaderLabPage();
        var window = SceneHarness.Show(page, 1280, 900, frames: 5);
        page.GetControl<ComboBox>("PresetBox").SelectedIndex = ShaderPresets.Lab.ToList().FindIndex(p => p.Name == preset);
        page.GetLogicalDescendants().OfType<Button>().First(button => Equals(button.Content, "Copy as C#"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var code = page.GetControl<CodePanel>("CopiedCode").Code!;
        SceneHarness.Close(window);

        var field = code.IndexOf("\n\n", StringComparison.Ordinal);
        AssertCompiles($"ShaderCanvas Canvas; FilteredImage Photo;\n{code[..field]}", code[(field + 2)..]);
    }

    private static string Printed(Control page, Func<CodePanel, bool> panel)
    {
        var window = SceneHarness.Show(page, 1280, 900, frames: 5);
        var code = page.GetLogicalDescendants().OfType<CodePanel>().Single(panel).Code!;
        SceneHarness.Close(window);
        return code;
    }

    private static void AssertCompiles(string members, string body)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Collections.ObjectModel;
            using System.Globalization;
            using System.IO;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Avalonia;
            using Avalonia.Controls;
            using Avalonia.Controls.Shapes;
            using Avalonia.Controls.Templates;
            using Avalonia.Input;
            using Avalonia.Interactivity;
            using Avalonia.Layout;
            using Avalonia.Media;
            using Avalonia.VisualTree;
            using MonacoLabs.Presto;
            using MonacoLabs.Presto.Compositor;
            using MonacoLabs.Presto.Values;
            using MonacoLabs.Presto.Controls;
            using MonacoLabs.Presto.Draggables;
            using MonacoLabs.Presto.Lottie;
            using MonacoLabs.Presto.Shaders;
            using MonacoLabs.Presto.Text;
            using PrestoGallery.Showcase;

            sealed class Scratch
            {
            {{members}}

            void Run()
            {
            {{body}}
            }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Concat(new[] { typeof(object), typeof(Presto), typeof(PrestoAvalonia), typeof(AvaloniaObject), typeof(Control), typeof(CodePanel), typeof(LottieView) }
                .Select(type => type.Assembly.Location))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Scratch", [CSharpSyntaxTree.ParseText(source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, $"{string.Join(Environment.NewLine, errors)}{Environment.NewLine}{source}");
    }
}
