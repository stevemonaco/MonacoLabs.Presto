using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PrestoGallery.Builder;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;
using PrestoGallery.ViewModels;
using static PrestoGallery.Tests.NavScene;

namespace PrestoGallery.Tests;

/// <summary>A sample's name, summary and stage, with its notes and code folded under the stage.</summary>
public sealed partial class SampleSectionTests
{
    private static SampleSection Section(string header = "Colorize on hover", bool codeOpen = false) => new()
    {
        Header = header,
        Summary = "Gray thumbnails that regain color under the pointer",
        Content = new Border { Height = 80 },
        Notes = new TextBlock { Text = "Why it works" },
        Code = new CodePanel { Code = "var x = 1;" },
        IsCodeOpen = codeOpen,
    };

    private static ToggleButton NotesToggle(SampleSection section) => Part<ToggleButton>(section, "PART_NotesToggle");

    private static ToggleButton CodeToggle(SampleSection section) => Part<ToggleButton>(section, "PART_CodeToggle");

    // Content that has never been open is not in the visual tree yet.
    private static bool Shown(Control control) => control.IsAttachedToVisualTree() && control.IsEffectivelyVisible;

    private static void With(Control content, Action<Window> test, double width = 600)
    {
        var window = SceneHarness.Show(content, width, 800, frames: 2);
        try
        {
            test(window);
        }
        finally
        {
            SceneHarness.Close(window);
        }
    }

    [AvaloniaFact]
    public void AButtonAppearsOnlyWithItsContent()
    {
        var section = new SampleSection { Header = "Shader grade", Content = new Border { Height = 80 } };
        With(new StackPanel { Children = { section } }, _ =>
        {
            Assert.False(NotesToggle(section).IsVisible);
            Assert.False(CodeToggle(section).IsVisible);
            Assert.False(Part<TextBlock>(section, "PART_Summary").IsVisible);

            section.Notes = "Why it works";
            Assert.True(NotesToggle(section).IsVisible);
            Assert.False(CodeToggle(section).IsVisible);

            section.Notes = null;
            section.Code = new CodePanel();
            Assert.False(NotesToggle(section).IsVisible);
            Assert.True(CodeToggle(section).IsVisible);
        });
    }

    [AvaloniaFact]
    public void ClickingTheButtonsShowsAndHidesUnderAStageThatStaysPut()
    {
        var section = Section();
        With(new StackPanel { Children = { section } }, window =>
        {
            var (stage, notes, code) = ((Border)section.Content!, (TextBlock)section.Notes!, (CodePanel)section.Code!);
            var slot = SceneHarness.Slot(stage, window);
            Assert.False(Shown(notes));
            Assert.False(Shown(code));

            SceneHarness.Click(window, NotesToggle(section));
            SceneHarness.Click(window, CodeToggle(section));

            Assert.True(section is { IsNotesOpen: true, IsCodeOpen: true });
            Assert.Equal(slot, SceneHarness.Slot(stage, window));
            Assert.True(SceneHarness.Slot(notes, window).Top >= slot.Bottom);
            Assert.True(SceneHarness.Slot(code, window).Top >= SceneHarness.Slot(notes, window).Bottom);
            Assert.True(Shown(notes) && Shown(code));

            SceneHarness.Click(window, NotesToggle(section));
            SceneHarness.Click(window, CodeToggle(section));

            Assert.False(Shown(notes));
            Assert.False(Shown(code));
        });
    }

    [AvaloniaFact]
    public void NotesAndCodeAreLogicalChildrenOnceWhetherClosedOrOpen()
    {
        var section = Section();
        With(new StackPanel { DataContext = "context", Children = { section } }, _ =>
        {
            AssertOnce();
            SceneHarness.FoldSections(section.GetLogicalParent<StackPanel>()!, open: true);
            AssertOnce();
            SceneHarness.FoldSections(section.GetLogicalParent<StackPanel>()!, open: false);
            AssertOnce();

            var old = (CodePanel)section.Code!;
            section.Code = new CodePanel();
            AssertOnce();
            Assert.Null(old.Parent);
        });

        void AssertOnce()
        {
            foreach (var child in new[] { (Control)section.Notes!, (Control)section.Code! })
            {
                Assert.Single(section.GetLogicalDescendants(), found => found == child);
                Assert.Equal("context", child.DataContext);
            }
        }
    }

    [AvaloniaFact]
    public void ShowAllCodeOpensEverySectionAndOffReturnsEachToItsStart()
    {
        var (open, closed, toggled) = (Section("Open", codeOpen: true), Section("Closed"), Section("Toggled"));
        var page = new StackPanel { Children = { open, closed, toggled } };
        With(new Border { Child = page }, window =>
        {
            SceneHarness.Click(window, CodeToggle(toggled));
            Assert.True(toggled.IsCodeOpen);

            SampleSection.SetShowAllCode((Border)window.Content!, true);
            Assert.All([open, closed, toggled], section => Assert.True(section.IsCodeOpen));
            TestFrames.Tick();

            SceneHarness.Click(window, CodeToggle(open));
            Assert.False(open.IsCodeOpen);

            SampleSection.SetShowAllCode((Border)window.Content!, false);
            Assert.True(open.IsCodeOpen);
            Assert.False(closed.IsCodeOpen);
            Assert.False(toggled.IsCodeOpen);
        });
    }

    [AvaloniaFact]
    public void ASectionAttachedWhileAllCodeShowsIsOpenAndStillReturnsToItsStart()
    {
        var page = new StackPanel();
        SampleSection.SetShowAllCode(page, true);
        With(page, _ =>
        {
            var (closed, open) = (Section("Closed"), Section("Open", codeOpen: true));
            page.Children.AddRange([closed, open]);
            Assert.True(closed.IsCodeOpen && open.IsCodeOpen);

            SampleSection.SetShowAllCode(page, false);
            Assert.False(closed.IsCodeOpen);
            Assert.True(open.IsCodeOpen);
        });
    }

    [AvaloniaFact]
    public void ShowAllCodeAddsNoSpaceToASectionWithoutCode()
    {
        var section = Section();
        section.Code = null;
        var page = new StackPanel { Children = { section } };
        With(page, _ =>
        {
            var height = section.Bounds.Height;
            SampleSection.SetShowAllCode(page, true);
            TestFrames.Tick();
            Assert.Equal(height, section.Bounds.Height);
        });
    }

    [AvaloniaFact]
    public void TheButtonsAreNamedAfterTheSection()
    {
        var section = Section();
        With(new StackPanel { Children = { section } }, _ =>
        {
            Assert.Equal("Notes for Colorize on hover", AutomationProperties.GetName(NotesToggle(section)));
            Assert.Equal("Code for Colorize on hover", AutomationProperties.GetName(CodeToggle(section)));

            section.Header = "Develop in";
            Assert.Equal("Code for Develop in", AutomationProperties.GetName(CodeToggle(section)));
        });
    }

    [AvaloniaFact]
    public void PlainTextNotesWrap()
    {
        var section = Section();
        section.Notes = string.Join(' ', Enumerable.Repeat("explanation", 40));
        section.IsNotesOpen = true;
        With(new StackPanel { Children = { section } }, _ =>
        {
            var text = Assert.Single(section.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == (string)section.Notes!);
            Assert.True(text.TextLayout.TextLines.Count > 1);
            Assert.Equal(12, text.FontSize);
            Assert.Equal(Palette.InkDim, text.Foreground);
        });
    }

    [AvaloniaTheory]
    [InlineData(600, false)]
    [InlineData(220, true)]
    public void TheButtonsFollowTheNameAndWrapBelowItWhenNarrow(double width, bool wraps)
    {
        var section = Section("Slideshow transitions");
        With(new StackPanel { Children = { section } }, window =>
        {
            var name = SceneHarness.Slot(Part<TextBlock>(section, "PART_Header"), window);
            var (notes, code) = (SceneHarness.Slot(NotesToggle(section), window), SceneHarness.Slot(CodeToggle(section), window));
            Assert.Equal(wraps, notes.Top >= name.Bottom);
            Assert.Equal(notes.Top, code.Top);
            Assert.True(name.Right <= width && code.Right <= width);
            if (wraps)
                Assert.Equal(name.Left, notes.Left);
            else
                Assert.Equal(name.Right + 12, notes.Left, 1);
        }, width);
    }

    [AvaloniaFact]
    public void ConvertedPagesHaveTheirSectionsWithOnlyLiveCodeOpen()
    {
        (Func<Control> Create, string[] Headers, string[] Open, string[] WithoutCode)[] pages =
        [
            (() => new AnimatablePage(),
                ["Particle grid", "Follower", "Projectile toss", "Preserved velocity"],
                [],
                []),
            (() => new CompositorPage(),
                ["Thread comparison", "Brushes", "Choosing the thread", "From XAML"],
                [],
                ["Thread comparison"]),
            (() => new DraggablePage(),
                ["Release and snap", "Touch", "List to list"],
                ["Release and snap"],
                []),
            (() => new EffectsPage(),
                ["Blur", "Blur and BackdropBlur", "Drop shadow", "BoxShadow and DropShadowEffect", "Flip card", "Pointer tilt", "Reveals", "Blur-out exit"],
                ["Blur and BackdropBlur", "Drop shadow"],
                []),
            (() => new FramesPage(),
                ["Sprite sheet", "Image sequence"],
                [],
                ["Sprite sheet", "Image sequence"]),
            (() => new GlassPage(),
                ["Player bar", "Lens", "Toolbar", "Every property", "Your own program"],
                ["Every property"],
                []),
            (() => new ImageEffectsPage(),
                ["Filters", "Colorize on hover", "Develop in", "Duotone by theme", "Hue cycle", "Shader grade", "Slideshow transitions", "Dissolve and pixelate"],
                ["Filters", "Slideshow transitions"],
                ["Shader grade"]),
            (() => new KeyframesPage(),
                ["Per-property keyframes", "Array keyframes", "Percent keyframes", "Playback ease"],
                [],
                []),
            (() => new LayoutPage(),
                ["Cards", "Flex and wrap panels", "Content size"],
                [],
                ["Cards", "Flex and wrap panels", "Content size"]),
            (() => new LifecyclePage(),
                ["Rows", "Content swap", "Wizard", "Transfer between lists", "Exit on hide"],
                ["Rows"],
                []),
            (() => new LottiePage(),
                ["Scenes", "Spinner", "Source", "One-shot", "Markers", "Player", "In a timeline"],
                [],
                ["Scenes"]),
            (() => new PageTransitionsPage(),
                ["In an app", "Side by side", "Your own pair"],
                ["In an app"],
                ["Side by side"]),
            (() => new ParticlesPage(),
                ["Emitter", "On a board", "Fire and smoke", "Blending", "Comet", "Sparklers", "Under the UI"],
                ["Emitter"],
                []),
            (() => new RipplePage(),
                ["Surfaces", "List"],
                [],
                []),
            (() => new ShadersPage(),
                ["Filters", "Uniform by name", "Shader canvas", "Source lens", "Shader transition", "Where shaders draw"],
                [],
                []),
            (() => new ShapesPage(),
                ["Drawing a stroke", "Motion path", "Spline through points", "Morph"],
                [],
                []),
            (() => new SpringsPage(),
                ["Spring lab", "Three regimes", "Continuous velocity", "Throw it", "Ease or follower", "Presets in real UI", "Chained springs"],
                ["Spring lab"],
                []),
            (() => new StaggerPage(),
                ["Values", "Timing", "Shaping the spread", "Timeline", "Grid"],
                ["Grid"],
                []),
            (() => new StatesPage(),
                ["Controls", "Composed states", "Local states"],
                [],
                []),
            (() => new TextPage(),
                ["Split and stagger", "Scramble", "Text reveals"],
                [],
                []),
            (() => new TimelinePage(),
                ["Positions", "Immediate render"],
                [],
                []),
            (() => new ValueDrivenPage(),
                ["Thermostat", "Virtualized list"],
                [],
                []),
            (() => new ValueTypesPage(),
                ["Numbers", "Colors", "Brushes, borders and shadows", "Geometry", "Other properties"],
                [],
                []),
            (() => new VisibilityPage(),
                ["Cards", "Expander"],
                [],
                []),
            (() => new ColorSpacesPage(),
                ["Hue cycle", "Status flip"],
                [],
                []),
            (() => new CountersPage(),
                ["Text tween", "Odometer", "Rolling digits"],
                [],
                []),
            (() => new MotionTokensPage(),
                ["Recipes under three presets", "One recolor, five color spaces"],
                [],
                []),
            (() => new PropertiesPage(),
                ["Settings", "Keyframes", "Typed values"],
                [],
                []),
            (() => new TimelineBuilderPage(),
                ["Timeline", "On the compositor"],
                [],
                []),
            (() => new XamlPage(),
                ["Static builder", "Recipe extension", "Binding", "Cues"],
                [],
                []),
        ];

        foreach (var (create, headers, open, withoutCode) in pages)
        {
            var sections = create().GetLogicalDescendants().OfType<SampleSection>().ToList();
            Assert.Equal(headers, sections.Select(section => section.Header));
            Assert.Equal(open, sections.Where(section => section.IsCodeOpen).Select(section => section.Header));
            Assert.Equal(withoutCode, sections.Where(section => section.Code is null).Select(section => section.Header));
        }
    }

    [AvaloniaFact]
    public void TheSkslTagShowsOnlyOnASectionThatNeedsAShader()
    {
        var section = Section();
        With(new StackPanel { Children = { section } }, _ =>
        {
            Assert.False(Part<Border>(section, "PART_Sksl").IsVisible);
            section.UsesSksl = true;
            Assert.True(Part<Border>(section, "PART_Sksl").IsVisible);
        });
    }

    [AvaloniaFact]
    public void EveryPageWhoseSourceUsesAShaderIsTaggedAndSoAreItsSections()
    {
        string[] whole = ["Glass"];
        Dictionary<string, string[]> some = new()
        {
            ["Image effects"] = ["Shader grade", "Slideshow transitions"],
            ["Shaders"] = ["Filters", "Uniform by name", "Shader canvas", "Source lens", "Shader transition"],
        };
        var sources = Path.Combine(RepositoryRoot(), "samples", "PrestoGallery", "PrestoGallery");
        Assert.All(NavScene.Pages, entry =>
        {
            var page = entry.Create();
            var folder = page.GetType().Namespace!["PrestoGallery.".Length..].Replace('.', Path.DirectorySeparatorChar);
            var files = Directory.GetFiles(Path.Combine(sources, folder), page.GetType().Name + ".axaml*");
            Assert.NotEmpty(files);
            var uses = files.Any(file => UsesShader().IsMatch(File.ReadAllText(file)));
            Assert.True(uses == entry.Tags.Contains(Tags.Sksl), $"{entry.Title} {(uses ? "uses a shader but is not tagged" : "is tagged but uses no shader")}");

            var sections = page.GetLogicalDescendants().OfType<SampleSection>().ToList();
            var expected = whole.Contains(entry.Title) ? sections.Select(section => section.Header!) : some.GetValueOrDefault(entry.Title, []);
            Assert.Equal(expected, sections.Where(section => section.UsesSksl).Select(section => section.Header!));
            Assert.Equal(uses && sections.Count > 0, sections.Any(section => section.UsesSksl));
        });
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "MonacoLabs.Presto.slnx")))
            folder = folder.Parent;
        return folder.FullName;
    }

    [GeneratedRegex(@"ShaderProgram\.|new ShaderEffect\(|ShaderPresets\.|<\w+:(Glass|ShaderCanvas)\b|new (Glass|ShaderCanvas)\b")]
    private static partial Regex UsesShader();

    [AvaloniaFact]
    public void EveryPageNamesItsSectionsUniquely()
    {
        var problems = NavScene.Pages.SelectMany(entry => NameProblems(entry.Title, entry.Create())).ToList();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [AvaloniaFact]
    public void APageHasEitherADescriptionOrSectionsAndKeywords()
    {
        Assert.All(NavScene.Pages, page =>
        {
            var sectioned = page.Create().GetLogicalDescendants().OfType<SampleSection>().Any();
            Assert.Equal(sectioned, page.Description.Length == 0);
            Assert.Equal(sectioned, page.Keywords.Length > 0);
        });
    }

    [AvaloniaFact]
    public void TheNameCheckReportsBlankAndRepeatedNames()
    {
        var page = new StackPanel { Children = { Section("Filters"), Section("Filters"), Section("Hue cycle"), Section(" ") } };

        Assert.Equal(["Test: a section has no name", "Test: 2 sections are named \"Filters\""], NameProblems("Test", page));
    }

    private static IEnumerable<string> NameProblems(string title, Control page)
    {
        var names = page.GetLogicalDescendants().OfType<SampleSection>().Select(section => section.Header).ToList();
        if (names.Any(string.IsNullOrWhiteSpace))
            yield return $"{title}: a section has no name";
        foreach (var repeated in names.GroupBy(name => name).Where(group => group.Count() > 1))
            yield return $"{title}: {repeated.Count()} sections are named \"{repeated.Key}\"";
    }
}
