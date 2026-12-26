using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Rendering;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonacoLabs.Presto;
using PrestoGallery.Builder;
using PrestoGallery.Pages;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.ViewModels;

public partial class MainViewModel : ObservableObject
{
    // Each page once, under the kind of page it is; Catalog places them in the nav.
    private static readonly GalleryPage[] Defined =
    [
        .. Kind("Reference",
            new("Timer", "Presto.CreateTimer: a one-second looping timer whose callbacks draw a stopwatch. OnUpdate sweeps the ring, OnLoop counts, and FrameRate sets how often it ticks.",
                () => new TimerPage()) { Twin = "Storyboard" },
            new("Playback settings", "Duration, delay, loops, alternate, reversed and autoplay rebuild the animation; frame rate and playback rate retune the running one.",
                () => new PlaybackSettingsPage()) { Twin = "Storyboard" },
            new("Callbacks", "Every callback an animation fires, counted in the order one frame fires them, plus awaiting it and Then().",
                () => new CallbacksPage()) { Twin = "Storyboard" },
            new("Controls", "Play, pause, resume, restart, reverse, alternate, seek, stretch, complete, cancel, revert and reset, with the animation's state read back live.",
                () => new ControlsPage()) { Twin = "Storyboard" },
            new("Animation basics", "Presto.Animate: transform shorthands, opacity and a background color on one Button, eased and alternating on a loop.",
                () => new AnimationBasicsPage()) { Twin = "Builder basics" },
            new("Value types", () => new ValueTypesPage())
                { Twin = "Properties and keyframes", Keywords = "numbers, unit strings, relative values, from-to arrays, colors, Avalonia structs, AvaloniaProperty, FunctionValue, discrete values" },
            new("Keyframes", () => new KeyframesPage())
                { Twin = "Properties and keyframes", Keywords = "duration-based and percentage keyframes, PlaybackEase" },
            new("Timeline", () => new TimelinePage())
                { Twin = "Timeline and compositor", Keywords = "Presto.CreateTimeline, positions, labels, positioned timer, .Call, .Sync, scrub" },
            new("Stagger", () => new StaggerPage())
                { Twin = "Ripple grid", Keywords = "Presto.Stagger, ranges, start, total, ease, jitter, modifier, grid, timeline positions" },
            new("Eases", "Every ease plotted from its delegate beside a dot moving through it: power, back, elastic, bezier, steps, linear stops, springs, SVG paths, wiggle, rough and the string parser.",
                () => new EasesPage()) { Twin = "Playground" },
            new("Springs", () => new SpringsPage())
                { Keywords = "Eases.Spring, bounce, perceived duration, damping, velocity, retarget, throw, chain, pointer" },
            new("Animatable", () => new AnimatablePage())
                { Twin = "Reusable builders", Keywords = "Presto.CreateAnimatable, pointer follower, Projectile, velocity" },
            new("Effect shorthands", () => new EffectsPage())
                { Keywords = "Blur, BackdropBlur, DropShadow, BoxShadow, Flip, Tilt, ClipInset, ClipCircle, MaskSweep, reveals" },
            new("Compositor", () => new CompositorPage())
                { Keywords = "CompositorScene, AnimateOnCompositor, render thread, UI-thread freeze, brushes" },
            new("Layout", () => new LayoutPage())
                { Keywords = "AnimateLayout, AnimateSharedElement, Animate.Layout, Animate.ContentSize, FLIP, FlexPanel, WrapPanel" },
            new("Lifecycle", () => new LifecyclePage())
                { Keywords = "Presence.Initial, Presence.Enter, Presence.Exit, Presence.ExitOnHide, Animate.ItemGroup, ContentControl, wizard, transfer" },
            new("Visibility", () => new VisibilityPage())
                { Keywords = "IsVisible, Presence.Enter, Presence.Exit, Presence.EnterOnShow, Hold and Ghost hide modes, Expander" },
            new("Page transitions", () => new PageTransitionsPage())
                { Keywords = "PrestoPageTransition, NavigationPage, TabbedPage, Carousel, modal, push, tabs, drag" },
            new("States", () => new StatesPage())
                { Keywords = "Motion.Hover, Motion.Press, Motion.Focus, Motion.State, Motion.States, checklist, status chip, menu" },
            new("Follow bindings", () => new ValueDrivenPage())
                { Keywords = "{presto:Follow}, thermostat, virtualized list, bound values, springs" },
            new("Motion values", "One MotionValue, five properties: a PointerValue mapped, sprung and bound onto a card's position, tilt, opacity, color and blur.",
                () => new DerivedValuesPage()),
            new("Draggable", () => new DraggablePage())
                { Twin = "Reorder", Keywords = "PrestoAvalonia.CreateDraggable, snap, bounds, handle, rail, release spring, TouchHold, touch, list to list" },
            new("Scroll", "PrestoAvalonia.OnScroll: a reveal the observer plays, named thresholds and a timeline scrubbed in sync mode, plus ScrollTo, ScrollIntoView, Scroll.CueFor and Scroll.FadeEdges.",
                () => new ScrollPage()) { Twin = "Recipe gallery" },
            new("Shapes", () => new ShapesPage())
                { Twin = "Submit flow", Keywords = "PrestoAvalonia.CreateDrawable, CreateMotionPath, Draw, MorphTo, stroke, Catmull-Rom spline" },
            new("Text", () => new TextPage())
                { Twin = "Recipe gallery", Keywords = "PrestoAvalonia.SplitText, lines, words, characters, scramble, reveals" },
            new("Animated text", "AnimatedText puts every glyph on a composition visual of its own; beside it, a TextBlock split by TextSplitter plays the same builders over the same 2,000 characters, so the UI-thread frame times compare.",
                () => new AnimatedTextPage()),
            new("Image effects", () => new ImageEffectsPage())
                { Keywords = "FilteredImage, color filters, SourceTransition, Crossfade, Dissolve, Pixelate, Ripple, Wipe, duotone, hue, sepia, slideshow" },
            new("Shaders", () => new ShadersPage())
                { Keywords = "SkSL, ShaderProgram, ColorFilter, FilteredImage, ShaderCanvas, Distort, uniforms, lens, image transition" },
            new("Frames", () => new FramesPage())
                { Keywords = "SpriteSheet, ImageSequence, {presto:PlayFrames}, fps, scrub" },
            new("Particles", () => new ParticlesPage())
                { Keywords = "ParticleScene, EmitterParams, EmitterPath, Recipes.Burst, Recipes.Sparkles, flame, smoke, blend modes, render thread" },
            new("Ripple", () => new RipplePage())
                { Keywords = "Material press ink, StateLayer, hover tint, keyboard, render thread" },
            new("Lottie", () => new LottiePage())
                { Keywords = "LottieView, {presto:LottiePlayback}, Skottie, dotLottie, markers, segments, Frame, scrub" }),
        .. Kind("Demo",
            new GalleryPage("Title sequence", "One scrubbable timeline combining Parallax, FilteredImage grading, a Screen-blended SkSL shader, render-thread particles, WriteIn, shape morphing, variable-font outlines, diffraction Shine, and BackdropBlur cards.",
                () => new TitleSequencePage()),
            new GalleryPage("Morph lab", "Shapes at full stretch: a path looping through six geometries with MorphTo, a signature written and erased through \"Draw\" keyframes, and markers riding a contour at staggered offsets.",
                () => new MorphLabPage()),
            new GalleryPage("Shader lab", "A live SkSL editor: presets for a ShaderCanvas and for source effects, recompiled as you type, with a control for every uniform in ShaderProgram.Uniforms and Copy as C#.",
                () => new ShaderLabPage()),
            new GalleryPage("Particle field", "Up to 20,000 plain Particle objects ticked and drawn by a scene's own engine on the render thread: drifting on a grid stagger, parting around the pointer and bursting from each click.",
                () => new ParticleFieldPage()),
            new GalleryPage("Card gallery", "Storefront's grid done imperatively: each card gets AnimateLayout in code, so filtering, sorting and switching between grid and list ease on the render thread, and a click lifts a card into a detail pane.",
                () => new GalleryFlipPage()),
            new GalleryPage("Board", "Three lanes of draggable cards: a gap opens where a card would land, a fling throws it a lane further or into the bin, and Escape springs it home.",
                () => new BoardPage()),
            new GalleryPage("Dashboard", "Counters, staggered bars, a CreateDrawable donut and a morphing sparkline, all retargeted where they stand as live data arrives, with a reveal timeline on a transport bar.",
                () => new DashboardPage()),
            new GalleryPage("Scroll story", "An article driven by its ScrollViewer: a Parallax hero, a numeral lagging at its own Scroll.Speed, chapters revealed by Presence.Reveal, a pinned stage whose timeline the scroll scrubs, and a rail following ScrollValue.",
                () => new ScrollStoryPage()),
            new GalleryPage("Parallax", "Pictures cut into layers under one camera with Parallax.Scene and Parallax.Depth: a panorama following the pointer and the scroll, a shadow box that tilts, a pinned dive, and a train window over Marquee strips.",
                () => new ParallaxPage()),
            new GalleryPage("Aurora", "A landing-page hero: a mesh gradient drawn by a ShaderCanvas on the render thread, a glow trailing the pointer through Follow, and a title that rises line by line.",
                () => new AuroraPage()),
            new GalleryPage("Interruption lab", "What happens when an animation is interrupted mid-flight: replace, overlap and additive composition compared by their trails, and retarget against restart on hover tiles.",
                () => new InterruptionPage()),
            new GalleryPage("Lantern lake", "Lanterns on a shader lake, each looping its own Additive bob, drift and sway while your taps, gusts and drags layer on top through Offset.",
                () => new LanternLakePage()),
            new GalleryPage("Typography", "The text module in five panels: masked line reveals that survive a re-wrap, a word swap eased by Animate.ContentSize, pointer-driven letters and a TextWarp bulge, variable-font axes, and a typing terminal.",
                () => new TypographyPage()),
            new GalleryPage("Type lab", "Kinetic type in Archivo: text on a draggable TextPath, FontWeight and FontStretch waves, MorphText shattering one word into the next, a SplitFlap board and an elastic word on a spring trail.",
                () => new TypeLabPage()),
            new GalleryPage("Glyph lab", "Letters as vector outlines: Recipes.WriteIn traces a script word, Recipes.MorphGlyphs cycles one glyph through the alphabet with its contours shown, and Recipes.Shatter breaks a word into shards.",
                () => new GlyphLabPage()),
            new GalleryPage("Morph clock", "Numbers that change shape instead of being swapped: a clock and a countdown through Recipes.MorphGlyphs, button labels that morph into glyphs, and one stat three ways: morph, RollDigits and SplitFlap.",
                () => new MorphClockPage()),
            new GalleryPage("Date picker", "A calendar for a day and one for a range: months swap under Animate.ContentSize with Presence.Enter and Exit, Selection.Indicator glides to the picked day, and a range band follows the pointer across the weeks.",
                () => new DatePickerPage()),
            new GalleryPage("Schedule", "A day or a week of events to drag, resize, add and delete: CreateDraggable aims at a snapped slot, and AnimateLayout eases the overlapping neighbors to their new widths.",
                () => new SchedulePage()),
            new GalleryPage("Particle type", "A word drawn by thousands of particles: GlyphPoints.Sample reads its outline, ParticleScene.AddFormation springs a particle to each point, Repel parts them and Retarget flies them into the next word.",
                () => new ParticleTypePage()),
            new GalleryPage("Arena", "Turrets and targets on a board that pans and zooms: shells, flames, lasers and missiles are emitters and effects on CompositorCanvases, and each shot is one timeline through AddEffect.",
                () => new ArenaPage()),
            new GalleryPage("Canvas", "A wall of 500 cards in clusters, seen through a Transformable that is also the camera: FlyTo and FitTo travel to a card and back out, and Zoom fades between three levels of detail.",
                () => new CanvasPage()),
            new GalleryPage("Cube", "A cube with no 3D renderer under it: eight points projected by hand, each face a flat square under a perspective matrix, drawn on the render thread. Its looks, its build and its throw are tweens of plain numbers.",
                () => new CubePage()),
            new GalleryPage("Live orders", "Up to 2,000 invented orders a second over a dotted globe: one CompositorScene draws land, arcs and rings with FillDots and StrokeLines on the render thread, fed by one Post a frame.",
                () => new LiveOrdersPage()),
            new GalleryPage("Kinetic poem", "A lyric video on one 120 BPM timeline: Recipes.WriteIn, Shatter, Wave and Fall and a Melt warp, joined with Timeline.Sync so the whole piece scrubs.",
                () => new KineticPoemPage()),
            new GalleryPage("Kinetic poster", "A poster that composes itself on one scrubbable timeline: Recipes.WriteIn, MorphGlyphs, the Twist and Wave warps, Shatter, Disintegrate and a final Distort melt.",
                () => new KineticPosterPage()),
            new GalleryPage("Micro-interactions", "Everyday UI patterns on real controls: a SubmitButton, a like that pops and bursts, a TabStrip underline, an Accordion, ToastHost toasts, a shaking TextBox and a label that morphs into a check.",
                () => new MicroInteractionsPage()),
            new GalleryPage("Island", "A pill at the top of a phone that unlocks it, plays a song, rings, counts and uploads, and a button that opens into a form where it stands: two MorphSurfaces, with MorphSurface.Key carrying the album cover from one player to the other. Tap the pill to open the player.",
                () => new IslandPage()),
            new GalleryPage("Loaders", "Nine loading indicators, each one builder printed beneath it. Render thread plays six of them through AnimateOnCompositor, so they keep moving while the UI thread is frozen.",
                () => new LoadersPage()),
            new GalleryPage("Carousel", "Five slides on an x-only draggable that coasts on inertia and lands on a slide, each a Parallax scene shifted by the pager's offset, with a ring that draws the autoplay.",
                () => new Showcase.Pages.CarouselPage()),
            new GalleryPage("Marquee", "Three Marquees that lay their content out once and repeat it end to end: a logo wall of real Buttons, a vertical ticker and a title that scrolls only when it overflows.",
                () => new Showcase.Pages.MarqueePage()),
            new GalleryPage("Connected cards", "Twelve album cards: click one and its art and title fly into the detail view on transitions of their own while the other cards scatter, and Back reverses every piece from where it is drawn.",
                () => new ConnectedPage()),
            new GalleryPage("Connected in code", "A connected animation between two views, set up in C#: the photo and the city name fly on the render thread between prepared keys, and the rest rides in on one staggered compositor builder.",
                () => new ConnectedNavPage()),
            new GalleryPage("Connected in XAML", "The Connected in code navigation with no animation code: Connected.Key, Connected.Motion and Connected.AnchorAround in the views' XAML, across a DataTemplate swap or a cross-fading TransitioningContentControl.",
                () => new ConnectedXamlPage()),
            new GalleryPage("Bloom navigation", "Four tabs on a TransitioningContentControl whose PageTransition is {presto:PageBloom}: each page grows in a circle from the pointer, and its tiles rise in behind it.",
                () => new BloomNavPage()),
            new GalleryPage("Gestures", "Draggables with their live velocity: PullToRefresh, swipe-to-archive rows with Undo, a curtain and a bottom sheet that rest at stops, a card that scrubs a timeline, MotionValue.Trail and Resist.",
                () => new GesturesPage()),
            new GalleryPage("Photo viewer", "Photos under a Transformable: pinch, rotate, double-tap and Ctrl+scroll zoom with rubber-banding, pan and flick, shader transitions between photos and a burn-away delete.",
                () => new PhotoViewerPage()),
            new GalleryPage("Liquid", "A tab pill whose edges lead and trail on separate tweens, a gooey button joined to its actions by metaball necks, and heat haze and water rings through a Distort source effect.",
                () => new LiquidPage()),
            new GalleryPage("Liquid type", "Display type through the Distort decorator's raster effects: Turbulence that flows like water, Goo that fuses two words and a Glitch on hover, beside a vector Wave warp for comparison.",
                () => new LiquidTypePage()),
            new GalleryPage("Swipe deck", "Twenty cards dealt three at a time: drag the top one to tilt and stamp it, let go to spring it home or throw it off, and Undo flies the last one back.",
                () => new SwipeDeckPage()),
            new GalleryPage("Foil cards", "Five trading cards drawn in code and finished with Shine: Tilt turns a card under the pointer and its foils slide with the turn, as gradients or an SkSL diffraction program.",
                () => new FoilCardsPage()),
            new GalleryPage("Glass", () => new GlassPage())
                { Keywords = "GlassGroup, refraction, backdrop, frosted, liquid glass, lens, MergeDistance, ShaderEffect, Dispersion, Frost, Rim" },
            new GalleryPage("Pipeline", "A build pipeline joined by Connectors: Pulse carries the work from job to job on one timeline, a failed job turns its line red, and the lines stay on jobs that are dragged or make room for another.",
                () => new PipelinePage()),
            new GalleryPage("Stickers", "Six reward stickers, each one timeline: a sticker plays large, flies along a curve onto its place on the sheet, and lands with rings, sparks and a shake.",
                () => new StickersPage()),
            new GalleryPage("Chart morph", "Eight data points, four charts: each point morphs its own Path between bar, wedge, dot and line marker with MorphTo, staggered and interruptible.",
                () => new ChartMorphPage()),
            new GalleryPage("Storefront", "A shop front built almost entirely from library recipes in XAML: a Shimmer skeleton, hover, press and tilt states, filter chips that reflow the grid, fly-to-cart, and a quick view in a Modal.",
                () => new StorefrontPage()),
            new GalleryPage("Load-in", "An account overview waiting on five requests: a Skeleton span sweeps every section's bones on the render thread, and each section swaps to its content through Presence.ExitOnHide and EnterOnShow as its response lands.",
                () => new LoadInPage()),
            new GalleryPage("Activity feed", "A live feed of 2,000 events in a virtualized ListBox that uses every Presence trigger: first-screen and reveal entrances, inserts held still by Presence.ScrollAnchor, Animate.ItemLayout reflow, and a Skeleton while more load.",
                () => new ActivityFeedPage()),
            new GalleryPage("Inbox", "A mail client over 2,000 virtualized messages with almost all its motion in XAML: swipe to archive or snooze, drag an avatar onto a folder, pick several, and watch rows keep animating on the render thread under a busy UI thread.",
                () => new InboxPage()),
            new GalleryPage("Chat log", "A chat log in a virtualized ListBox with Scroll.StickToEnd: new bubbles slide in while the log eases to the end, and scrolling up swaps following for a Jump to newest pill.",
                () => new ChatLogPage()),
            new GalleryPage("Popups", "Popover on the five popup owners, dressed as an editor toolbar: each presenter scales out of its anchor through Recipes.PopoverIn and back through PopoverOut, with its rows staggered by Presence.Arrive.",
                () => new PopupsPage()),
            new GalleryPage("Adaptive sheet", "One notes app, two Sheets, three widths: a ContainerQuery turns the details from a right drawer into a bottom sheet with detents, and CanDismiss refuses to close with unsaved changes.",
                () => new AdaptiveSheetPage()),
            new GalleryPage("Stress bench", "Up to 20,000 squares animated three ways: Presto on the UI thread, a compositor animation per visual, or one compositor scene, with frame times, fps and gen-0 counts to compare.",
                () => new StressBenchPage()),
            new GalleryPage("DevTools", "Four kinds of motion left running for the Presto inspector: a looping, alternating timeline with a label, a staggered equalizer, an Animatable spring retargeted every 1.4 s and an animation created with Autoplay off.",
                () => new DevToolsPage())),
        .. Kind("Builder",
            new GalleryPage("Builder basics", "The Animation basics like-button with the fluent builder: Presto.Build() chains the shorthands, opacity, a brush and the playback settings, and the printed code is the call that ran.",
                () => new BuilderBasicsPage()),
            new GalleryPage("Properties and keyframes", () => new PropertiesPage())
                { Keywords = "Presto.Build, per-property from, to, ease, duration, delay, typed values, AvaloniaProperty" },
            new GalleryPage("Reusable builders", "A builder is a reusable recipe: one static Pop plays on whichever button you click or across the row with a stagger, and every Animate snapshots it.",
                () => new RecipesPage()),
            new GalleryPage("Timeline and compositor", () => new TimelineBuilderPage())
                { Keywords = "CreateTimeline, AnimateOnCompositor, shared builder, scrub, render thread" },
            new GalleryPage("XAML", () => new XamlPage())
                { Keywords = "x:Static builder, {presto:Fade}, Presence.Arrive, Animate.OnAttached, Animate.Cue, view-model cues" },
            new GalleryPage("Reorder", "Two drag-to-reorder lists set up in XAML with Reorder.Enabled and Animate.ItemLayout=\"{presto:Reflow}\"; Alt+Up/Down moves the focused row and Escape cancels a drag.",
                () => new ReorderPage()),
            new GalleryPage("Motion tokens", () => new MotionTokensPage())
                { Keywords = "Recipes.Tokens, FadeUp, SlideIn, PopIn, Recolor, Standard, Expressive and Reduced presets, color space" },
            new GalleryPage("Color spaces", () => new ColorSpacesPage())
                { Keywords = "k.Color, RGB, OKLCH, OKLab, hue, CSS Color 4, status pill" },
            new GalleryPage("Recipe gallery", "Every library recipe on its own tile with the one-line call that plays it: entrances, exits, attention, loops, loaders, interactions and text. The XAML tab builds a stage from the markup extensions.",
                () => new RecipeGalleryPage()),
            new GalleryPage("Playground", "Every control edits one step of a builder chain over six squares, and the code beneath is the C# for exactly that chain, ready to paste.",
                () => new PlaygroundPage()),
            new GalleryPage("Warp studio", "Text split into outline pieces and bent by the Warp shorthands: seven TextWarpKind values with strength, phase, radius and stagger, presets, and the code for the current settings.",
                () => new WarpStudioPage()),
            new GalleryPage("Ripple grid", "Click a cell and a wave runs out across a 16 by 9 grid, driven by grid staggers: one for each cell's delay, two more as ranges inside the Scale and Rotate keyframes.",
                () => new RippleGridPage()),
            new GalleryPage("Submit flow", "A submit button driven by small recipes awaited in turn: collapse, spin, then a tick with Recipes.Pulse and Confetti, or a cross with Recipes.Shake.",
                () => new SubmitFlowPage()),
            new GalleryPage("Counters", () => new CountersPage())
                { Keywords = "Text tween, textModifier, odometer, Recipes.RollDigits, numbers" },
            new GalleryPage("Toast stack", "A ToastHost whose item template attaches {presto:Slide} on Presence.Arrive and Exit, a ToastHost.Countdown bar and {presto:Reflow}, all from XAML; the page only calls Show.",
                () => new ToastsPage()),
            new GalleryPage("Form states", "A sign-up form as a state machine: the card and badge bind Motion.State to the view model and list a MotionState per value in XAML.",
                () => new FormStatesPage()),
            new GalleryPage("Storyboard", "A looping scene on one timeline built with Autoplay(false): play, restart or seek it, read its progress and callbacks back live, and change PlaybackEase, FrameRate or PlaybackRate.",
                () => new StoryboardPage())),
    ];

    private static readonly Dictionary<string, string[]> Features = new()
    {
        [Tags.Sksl] = ["Aurora", "Foil cards", "Glass", "Image effects", "Lantern lake", "Liquid", "Photo viewer", "Shader lab", "Shaders", "Title sequence"],
        [Tags.Particles] = ["Arena", "Kinetic poster", "Micro-interactions", "Particle field", "Particle type", "Particles", "Photo viewer",
            "Stickers", "Storefront", "Submit flow", "XAML"],
        [Tags.RenderThread] = ["Activity feed", "Animated text", "Arena", "Aurora", "Card gallery", "Compositor", "Connected cards",
            "Connected in code", "Cube", "Inbox", "Lantern lake", "Layout", "Live orders", "Load-in", "Loaders", "Lottie", "Page transitions", "Particle field",
            "Particle type", "Particles", "Photo viewer", "Recipe gallery", "Ripple", "Shader lab", "Shaders", "States", "Storefront",
            "Stress bench", "Timeline and compositor"],
        [Tags.Touch] = ["Adaptive sheet", "Arena", "Board", "Canvas", "Carousel", "Cube", "Draggable", "Gestures", "Glass", "Inbox", "Lantern lake",
            "Live orders", "Page transitions", "Particles", "Photo viewer", "Pipeline", "Reorder", "Schedule", "Swipe deck", "Type lab"],
        [Tags.Xaml] = ["Activity feed", "Adaptive sheet", "Bloom navigation", "Chat log", "Connected in XAML", "Form states", "Frames", "Glass",
            "Image effects", "Inbox", "Island", "Lifecycle", "Load-in", "Lottie", "Micro-interactions", "Page transitions", "Popups", "Recipe gallery",
            "Reorder", "Ripple", "Scroll story", "States", "Storefront", "Toast stack", "Visibility", "XAML"],
        // Pages of one kind that are just as much another.
        [Tags.Demo] = ["Counters", "Ripple grid", "Storyboard", "Submit flow", "Toast stack", "Warp studio"],
        [Tags.Builder] = ["Loaders"],
    };

    /// <summary>Every page: the pinned one, then each section's groups, all in alphabetical order; static so launch options can resolve a page before the app starts.</summary>
    public static IReadOnlyList<GallerySection> Catalog { get; } = Place(
        Pinned("Title sequence"),
        Section("Core",
            Group("Basics", "Animation basics", "Keyframes", "Stagger", "Value types"),
            Group("Builders", "Builder basics", "Playground", "Properties and keyframes", "Reusable builders", "Timeline and compositor"),
            Group("Easing & interpolation", "Color spaces", "Eases", "Springs"),
            Group("Playback & threads", "Callbacks", "Compositor", "Controls", "Interruption lab", "Playback settings", "Timeline", "Timer"),
            Group("Reactive values", "Animatable", "Motion values", "Follow bindings"),
            Group("XAML & recipes", "Motion tokens", "Recipe gallery", "XAML")),
        Section("UI",
            Group("Data", "Chart morph", "Counters", "Dashboard"),
            Group("Date & time", "Date picker", "Schedule"),
            Group("Feedback", "Form states", "Island", "Loaders", "Micro-interactions", "Ripple", "States", "Submit flow"),
            Group("Gestures", "Board", "Draggable", "Gestures", "Photo viewer", "Reorder", "Swipe deck"),
            Group("Layout", "Card gallery", "Layout", "Storefront"),
            Group("Lists", "Activity feed", "Chat log", "Inbox"),
            Group("Media & text", "Effect shorthands", "Lottie", "Marquee", "Text"),
            Group("Navigation", "Bloom navigation", "Carousel", "Connected cards", "Connected in code", "Connected in XAML", "Liquid", "Page transitions"),
            Group("Overlays", "Adaptive sheet", "Popups", "Toast stack"),
            Group("Presence", "Lifecycle", "Load-in", "Visibility"),
            Group("Scrolling", "Scroll", "Scroll story")),
        Section("Effects",
            Group("Image & shaders", "Aurora", "Foil cards", "Glass", "Image effects", "Lantern lake", "Shader lab", "Shaders"),
            Group("Particles & sprites", "Frames", "Particle field", "Particle type", "Particles"),
            Group("Scenes", "Arena", "Canvas", "Cube", "Live orders", "Parallax", "Pipeline", "Ripple grid", "Stickers"),
            Group("Sequences", "Kinetic poem", "Kinetic poster", "Storyboard"),
            Group("Shapes & morphs", "Glyph lab", "Morph clock", "Morph lab", "Shapes", "Warp studio"),
            Group("Type", "Animated text", "Liquid type", "Type lab", "Typography")),
        Section("Tools",
            Group("", "DevTools", "Stress bench")));

    public IReadOnlyList<GallerySection> Sections => Catalog;

    [ObservableProperty]
    public partial GalleryPage? SelectedPage { get; set; }

    [ObservableProperty]
    public partial Control? CurrentPage { get; set; }

    /// <summary>Whether the page transition plays backwards: going back, or in the wide layout a page above the previous one in the nav.</summary>
    [ObservableProperty]
    public partial bool IsBack { get; set; }

    /// <summary>Whether the compact layout shows Home, the nav at full width, instead of <see cref="CurrentPage"/>.</summary>
    [ObservableProperty]
    public partial bool AtHome { get; private set; }

    private const int HistoryLimit = 50;
    private readonly List<GalleryPage> _history = [];
    private readonly bool _startGiven;
    private bool _goingBack;
    private bool? _compact;

    /// <summary>Whether the view shows the compact layout, reported by the view from its width.</summary>
    /// <remarks>
    /// No page is built before the first report: a compact start with no start page goes <see cref="AtHome"/> and builds none
    /// until one is chosen, and any other start builds <see cref="SelectedPage"/>. A later switch keeps the open page and the
    /// history; going wide from Home opens <see cref="SelectedPage"/>, the page Home was reached from, or after a compact start
    /// the first page, as a wide start does.
    /// </remarks>
    public bool IsCompact
    {
        get => _compact ?? false;
        set
        {
            if (_compact == value)
                return;
            var starting = _compact is null;
            _compact = value;
            OnPropertyChanged();
            if (!starting)
            {
                if (!value)
                    AtHome = false;
            }
            else if (value && !_startGiven)
            {
                AtHome = true;
            }
            else
            {
                CurrentPage = SelectedPage?.Create();
            }
        }
    }

    public bool CanGoBack => _history.Count > 0 || (IsCompact && !AtHome);

    /// <summary>The app-wide motion preference; <c>MainView</c> binds it to <c>Motion.Preference</c>.</summary>
    [ObservableProperty]
    public partial MotionPreference Motion { get; set; } = MotionPreference.Full;

    /// <summary>The OS reduce-motion preference, shown whichever <see cref="Motion"/> is chosen.</summary>
    [ObservableProperty]
    public partial string SystemMotion { get; private set; } = "";

    private static readonly double[] s_speeds = [0.1, 0.25, 0.5, 1, 2];

    /// <summary>The choices the settings card offers for <see cref="Speed"/>, slowest first.</summary>
    public static IReadOnlyList<double> Speeds => s_speeds;

    /// <summary>The app-wide playback rate, written to <c>Presto.Engine.Speed</c>.</summary>
    [ObservableProperty]
    public partial double Speed { get; set; } = 1;

    /// <summary>Whether the gallery plays other than at full motion and speed, or repaints other than by default; the settings gear is tinted while it does.</summary>
    public bool HasCustomSettings => Speed != 1 || Motion == MotionPreference.Reduced || UnionDirtyRects;

    partial void OnSpeedChanged(double value)
    {
        Presto.Engine.Speed = value;
        OnPropertyChanged(nameof(HasCustomSettings));
    }

    partial void OnMotionChanged(MotionPreference value) => OnPropertyChanged(nameof(HasCustomSettings));

    /// <summary>Moves <see cref="Speed"/> <paramref name="by"/> steps along <see cref="Speeds"/>, stopping at either end.</summary>
    public void StepSpeed(int by) => Speed = s_speeds[Math.Clamp(Array.IndexOf(s_speeds, Speed) + by, 0, s_speeds.Length - 1)];

    /// <summary>Switches to full motion when motion is reduced, by choice or by the system, and to reduced motion otherwise.</summary>
    public void ToggleReducedMotion() => Motion = Presto.Defaults.ReducedMotion ? MotionPreference.Full : MotionPreference.Reduced;

    /// <summary>The Avalonia diagnostic overlays drawn over the window; <c>MainView</c> keeps them in step with the window's own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFps), nameof(ShowsDirtyRects), nameof(ShowsLayoutGraph), nameof(ShowsRenderGraph))]
    public partial RendererDebugOverlays Overlays { get; set; }

    /// <summary>Whether Avalonia repaints one box around every changed area instead of each on its own; <c>MainWindow</c> reopens to apply it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCustomSettings))]
    public partial bool UnionDirtyRects { get; set; }

    /// <summary>Whether every sample section shows its code; <c>MainView</c> binds it to <c>SampleSection.ShowAllCode</c> on its page host.</summary>
    [ObservableProperty]
    public partial bool ShowsAllCode { get; set; }

    private RendererDebugOverlays _lastOverlays = RendererDebugOverlays.Fps;

    public bool ShowsFps
    {
        get => Overlays.HasFlag(RendererDebugOverlays.Fps);
        set => ShowOverlay(RendererDebugOverlays.Fps, value);
    }

    public bool ShowsDirtyRects
    {
        get => Overlays.HasFlag(RendererDebugOverlays.DirtyRects);
        set => ShowOverlay(RendererDebugOverlays.DirtyRects, value);
    }

    public bool ShowsLayoutGraph
    {
        get => Overlays.HasFlag(RendererDebugOverlays.LayoutTimeGraph);
        set => ShowOverlay(RendererDebugOverlays.LayoutTimeGraph, value);
    }

    public bool ShowsRenderGraph
    {
        get => Overlays.HasFlag(RendererDebugOverlays.RenderTimeGraph);
        set => ShowOverlay(RendererDebugOverlays.RenderTimeGraph, value);
    }

    /// <summary>Hides every overlay, or shows the ones hidden last, the frame rate at first.</summary>
    public void ToggleOverlays()
    {
        if (Overlays == RendererDebugOverlays.None)
        {
            Overlays = _lastOverlays;
            return;
        }
        _lastOverlays = Overlays;
        Overlays = RendererDebugOverlays.None;
    }

    private void ShowOverlay(RendererDebugOverlays overlay, bool shown) => Overlays = shown ? Overlays | overlay : Overlays & ~overlay;

    /// <summary>The sections the nav shows, filtered in place by <see cref="SearchText"/> so surviving rows keep their containers.</summary>
    public ObservableCollection<NavSection> VisibleSections { get; }

    private readonly NavSection[] _nav;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    public bool HasNoMatches => VisibleSections.Count == 0;

    /// <summary><see cref="SelectedPage"/> while the nav shows it, otherwise null: the page stays open while the search filters it out.</summary>
    public GalleryPage? NavSelectedPage => SelectedPage is { } page && VisibleSections.Any(section => section.Pages.Contains(page)) ? page : null;

    public MainViewModel() : this(null)
    {
    }

    /// <summary>Selects <paramref name="start"/>, or the first page when it is null; <see cref="IsCompact"/>'s first report opens it.</summary>
    public MainViewModel(GalleryPage? start)
    {
        _nav = [.. Sections.Select(section => new NavSection(section))];
        VisibleSections = [.. _nav];
        _startGiven = start is not null;
        SelectedPage = start ?? Sections[0].Pages[0];
        PrestoAvalonia.WatchSystemReducedMotion(reduced => SystemMotion = reduced switch
        {
            true => "OS preference: reduced motion",
            false => "OS preference: full motion",
            null => "OS preference: not available here",
        });
    }

    // In the compact layout a change while at Home is a choice from the nav, which starts a new history.
    partial void OnSelectedPageChanged(GalleryPage? oldValue, GalleryPage? newValue)
    {
        OnPropertyChanged(nameof(NavSelectedPage));
        if (_compact is null)
            return;
        if (_goingBack)
            IsBack = true;
        else
        {
            IsBack = !IsCompact && oldValue is not null && Order(newValue) < Order(oldValue);
            if (IsCompact && AtHome)
                _history.Clear();
            else if (oldValue is not null)
                Remember(oldValue);
        }
        CurrentPage = newValue?.Create();
        AtHome = false;
    }

    partial void OnAtHomeChanged(bool value)
    {
        if (!value)
            CurrentPage ??= SelectedPage?.Create();
    }

    /// <summary>Opens <paramref name="page"/> from a tap on its nav row, also when it is already selected but the compact layout is at Home.</summary>
    public void OpenFromNav(GalleryPage page)
    {
        SelectedPage = page;
        AtHome = false;
    }

    /// <summary>Opens the previous page; with none, the compact layout goes Home and the wide one does nothing.</summary>
    [RelayCommand]
    public void GoBack()
    {
        if (_history.Count == 0)
        {
            if (IsCompact)
                AtHome = true;
            return;
        }
        var previous = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        _goingBack = true;
        try
        {
            SelectedPage = previous;
        }
        finally
        {
            _goingBack = false;
        }
    }

    private void Remember(GalleryPage page)
    {
        if (_history.Count == HistoryLimit)
            _history.RemoveAt(0);
        _history.Add(page);
    }

    partial void OnSearchTextChanged(string value)
    {
        var query = value?.Trim() ?? "";
        NavSection.Sync(VisibleSections, _nav, section => section.Filter(query));
        OnPropertyChanged(nameof(HasNoMatches));
        OnPropertyChanged(nameof(NavSelectedPage));
    }

    /// <summary>Opens the first page the nav shows; Enter in the search box.</summary>
    public void OpenFirstMatch()
    {
        if (VisibleSections.Count > 0)
            OpenFromNav(VisibleSections[0].Pages[0]);
    }

    /// <summary>Filters the nav by <paramref name="tag"/>; a header chip's click, which in the compact layout goes Home to show the matches.</summary>
    [RelayCommand]
    private void SearchTag(string tag)
    {
        SearchText = tag;
        if (IsCompact)
            AtHome = true;
    }

    [RelayCommand]
    private void Open(string title) => SelectedPage = Sections.SelectMany(section => section.Pages).First(page => page.Title == title);

    private int Order(GalleryPage? page) => Sections.SelectMany(section => section.Pages).TakeWhile(entry => entry != page).Count();

    private static GalleryPage[] Kind(string kind, params GalleryPage[] pages) => [.. pages.Select(page => page with { Tags = [kind] })];

    private static (string Name, string[] Titles) Group(string name, params string[] titles) => (name, titles);

    private static (string Name, (string Name, string[] Titles)[] Groups) Section(string name, params (string Name, string[] Titles)[] groups) =>
        (name, groups);

    private static (string Name, (string Name, string[] Titles)[] Groups) Pinned(string title) => ("", [("", [title])]);

    // Throws at startup when a page is placed twice or not at all, so the nav can never lose one.
    private static GallerySection[] Place(params (string Name, (string Name, string[] Titles)[] Groups)[] sections)
    {
        var byTitle = Defined.ToDictionary(page => page.Title);
        var placed = new HashSet<string>();
        var result = sections.Select(section => new GallerySection(section.Name,
        [
            .. section.Groups.OrderBy(group => group.Name, StringComparer.OrdinalIgnoreCase).Select(group => new GalleryGroup(group.Name,
            [
                .. group.Titles.OrderBy(title => title, StringComparer.OrdinalIgnoreCase).Select(title =>
                {
                    if (!placed.Add(title))
                        throw new InvalidOperationException($"'{title}' is placed twice.");
                    return byTitle[title] with { Section = section.Name, Group = group.Name, Tags = TagsOf(byTitle[title]) };
                }),
            ])),
        ])).ToArray();
        if (byTitle.Keys.FirstOrDefault(title => !placed.Contains(title)) is { } missing)
            throw new InvalidOperationException($"'{missing}' is not placed.");
        return result;
    }

    private static string[] TagsOf(GalleryPage page) =>
        [page.Tags[0], .. Tags.Order.Where(tag => tag != page.Tags[0] && Features.TryGetValue(tag, out var titles) && titles.Contains(page.Title))];
}
