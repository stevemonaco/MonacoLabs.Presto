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
            new("Value types", "Every value the tween parser accepts: numbers, unit strings, relative values, from-to arrays, colors, Avalonia structs, a typed AvaloniaProperty, function values and discrete values.",
                () => new ValueTypesPage()) { Twin = "Properties and keyframes" },
            new("Keyframes", "Duration-based and percentage-based keyframes with per-frame duration, delay and ease, and a playback ease over the whole sequence.",
                () => new KeyframesPage()) { Twin = "Properties and keyframes" },
            new("Timeline", "Presto.CreateTimeline: children at absolute, relative, previous-child and label positions, a positioned timer, .Call, .Sync and a scrub slider.",
                () => new TimelinePage()) { Twin = "Timeline and compositor" },
            new("Stagger", "Presto.Stagger: value and time staggers, ranges, start, total, eases, jitter, modifiers and grids, plus a stagger that positions timeline children.",
                () => new StaggerPage()) { Twin = "Ripple grid" },
            new("Eases", "Every ease plotted from its delegate beside a dot moving through it: power, back, elastic, bezier, steps, linear stops, springs, SVG paths, wiggle, rough and the string parser.",
                () => new EasesPage()) { Twin = "Playground" },
            new("Springs", "Springs set physically or by bounce and perceived duration: the three damping regimes, velocity carried through a retarget, a thrown puck, presets in real UI and a chain trailing the pointer.",
                () => new SpringsPage()),
            new("Animatable", "Presto.CreateAnimatable: dots that follow the pointer, each property registered with its own duration, and a ball tossed on a Projectile arc.",
                () => new AnimatablePage()) { Twin = "Reusable builders" },
            new("Effect shorthands", "The effect shorthands on real controls: Blur, DropShadow beside BoxShadow, a Flip card, a pointer tilt, and ClipInset, ClipCircle and MaskSweep reveals, each printing the code it ran.",
                () => new EffectsPage()),
            new("Compositor", "The same rings and comet as a CompositorScene on the render thread and as Ellipses on the UI thread, beside controls whose animations were compiled onto the compositor. Freeze the UI thread from Settings to see which keep moving.",
                () => new CompositorPage()),
            new("Layout", "AnimateLayout and AnimateSharedElement play grid moves as FLIP on the render thread; Animate.ContentSize eases real layout size as content opens or swaps.",
                () => new LayoutPage()),
            new("Lifecycle", "Presence.Initial, Enter and Exit across three views, a crossfading ContentControl and a Wait-mode wizard, with batch exits, Animate.ItemGroup transfers and Presence.ExitOnHide. The log shows what Presence classified.",
                () => new LifecyclePage()),
            new("Visibility", "Show and hide through a bound IsVisible: Presence.Enter and Exit under the Hold and Ghost hide modes, and an Expander whose rows re-enter through Presence.EnterOnShow.",
                () => new VisibilityPage()),
            new("Page transitions", "The page recipes in a small app of Avalonia's page hosts: a TabbedPage, a NavigationPage push and a modal each play a picked PrestoPageTransition recipe and a Carousel follows a drag. Below it, every recipe loops side by side.",
                () => new PageTransitionsPage()),
            new("States", "Motion.Hover, Press and Focus on real controls, plus Motion.State and Motion.States for bound, composed and layered states: a checklist, a status chip and an unfolding menu.",
                () => new StatesPage()),
            new("Follow bindings", "{presto:Follow} and Follow: a thermostat whose needle, glow, power bar and badge are bound to one target temperature, each easing or springing to every new value with no animation code, and a virtualized list whose rows do the same.",
                () => new ValueDrivenPage()),
            new("Motion values", "One MotionValue, five properties: a PointerValue mapped, sprung and bound onto a card's position, tilt, opacity, color and blur.",
                () => new DerivedValuesPage()),
            new("Draggable", "PrestoAvalonia.CreateDraggable: a spring-released card bounded by its container, a grid-snapped card, an x-only rail with a handle, sliders in a scrolling list and TouchHold.",
                () => new DraggablePage()) { Twin = "Reorder" },
            new("Scroll", "PrestoAvalonia.OnScroll: a reveal the observer plays, named thresholds and a timeline scrubbed in sync mode, plus ScrollTo, ScrollIntoView, Scroll.CueFor and Scroll.FadeEdges.",
                () => new ScrollPage()) { Twin = "Recipe gallery" },
            new("Shapes", "PrestoAvalonia.CreateDrawable and CreateMotionPath: a stroke drawn through \"Draw\", a control riding a path's contour, and another on a Catmull-Rom spline.",
                () => new ShapesPage()) { Twin = "Submit flow" },
            new("Text", "PrestoAvalonia.SplitText: a headline split into lines and characters, with a staggered effect that re-runs when the width changes.",
                () => new TextPage()) { Twin = "Recipe gallery" },
            new("Animated text", "AnimatedText puts every glyph on a composition visual of its own; beside it, a TextBlock split by TextSplitter plays the same builders over the same 2,000 characters, so the UI-thread frame times compare.",
                () => new AnimatedTextPage()),
            new("Image effects", "CSS color filters on FilteredImage: live sliders, hover colorize, a develop-in, an animated duotone and a hue cycle, plus SourceTransition between photos (Crossfade, Dissolve, Pixelate, Ripple or Wipe).",
                () => new ImageEffectsPage()),
            new("Shaders", "SkSL programs, one feature per card: a ColorFilter and a Shader on a FilteredImage, an animated source effect, a ShaderCanvas on the render thread, a pointer lens through Distort and a shader image transition.",
                () => new ShadersPage()),
            new("Frames", "Frame-by-frame playback from a SpriteSheet and an ImageSequence: fps, direction and a two-way scrub, {presto:PlayFrames} from XAML, and a sequence on a timeline.",
                () => new FramesPage()),
            new("Particles", "ParticleScene emitters simulated and drawn on the render thread: a playground that prints its EmitterParams, Recipes.Burst and Sparkles, curves and color ramps for flame and smoke, blend modes, and emitters riding an EmitterPath.",
                () => new ParticlesPage()),
            new("Ripple", "Ripple: Material press ink on any Control, drawn on the render thread, with StateLayer hover tints and ripples from the keyboard.",
                () => new RipplePage()),
            new("Lottie", "Lottie and dotLottie files played by LottieView through Skottie: {presto:LottiePlayback} from XAML on either thread, markers, segments, one-shots, and a Frame you can tween or scrub.",
                () => new LottiePage())),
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
            new GalleryPage("Cube", "A cube with no 3D renderer under it: eight points projected by hand, each face a flat square under a perspective matrix, drawn on the render thread. Its looks, its build and its throw are tweens of plain numbers.",
                () => new CubePage()),
            new GalleryPage("Kinetic poem", "A lyric video on one 120 BPM timeline: Recipes.WriteIn, Shatter, Wave and Fall and a Melt warp, joined with Timeline.Sync so the whole piece scrubs.",
                () => new KineticPoemPage()),
            new GalleryPage("Kinetic poster", "A poster that composes itself on one scrubbable timeline: Recipes.WriteIn, MorphGlyphs, the Twist and Wave warps, Shatter, Disintegrate and a final Distort melt.",
                () => new KineticPosterPage()),
            new GalleryPage("Micro-interactions", "Everyday UI patterns on real controls: a SubmitButton, a like that pops and bursts, a TabStrip underline, an Accordion, ToastHost toasts, a shaking TextBox and a label that morphs into a check.",
                () => new MicroInteractionsPage()),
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
            new GalleryPage("DevTools", "Four kinds of motion left running for the Presto inspector: a looping, alternating timeline with a label, a staggered equalizer, an Animatable spring retargeted every 1.4 s and an animation created with Autoplay off. Press Ctrl+Shift+F12 in a debug build, or Toggle inspector, to open the overlay over the window: freeze, step one frame or slow everything to 0.25×, select the timeline to scrub it and read its Gantt and tweens, hover a row to outline what it moves, use pick mode on a shape to find its animations, and watch the spring on the Springs page. Closing the overlay puts the engine back to normal speed.",
                () => new DevToolsPage())),
        .. Kind("Builder",
            new GalleryPage("Builder basics", "The Animation basics like-button with the fluent builder: Presto.Build() chains the shorthands, opacity, a brush and the playback settings, and the printed code is the call that ran.",
                () => new BuilderBasicsPage()),
            new GalleryPage("Properties and keyframes", "Builder stages with their code: per-property from, to, ease, duration and delay; per-property and animation-level keyframes; and typed values for any AvaloniaProperty.",
                () => new PropertiesPage()),
            new GalleryPage("Reusable builders", "A builder is a reusable recipe: one static Pop plays on whichever button you click or across the row with a stagger, and every Animate snapshots it.",
                () => new RecipesPage()),
            new GalleryPage("Timeline and compositor", "One fadeUp builder added to a timeline at several positions, with a scrub slider, above a gear spun on the render thread by AnimateOnCompositor(builder).",
                () => new TimelineBuilderPage()),
            new GalleryPage("XAML", "Builders attached from markup: an x:Static builder, the {presto:Fade} extension on Presence.Arrive, a binding on Animate.OnAttached, and view-model cues picked up by Animate.Cue.",
                () => new XamlPage()),
            new GalleryPage("Reorder", "Two drag-to-reorder lists set up in XAML with Reorder.Enabled and Animate.ItemLayout=\"{presto:Reflow}\"; Alt+Up/Down moves the focused row and Escape cancels a drag.",
                () => new ReorderPage()),
            new GalleryPage("Motion tokens", "Recipes read a design system's tokens: FadeUp, SlideIn and PopIn take their durations, eases and distances from Recipes.Tokens, so the same calls play side by side under the Standard, Expressive and Reduced presets, and one Recolor blends through each color space the tokens can name. Reduced motion in Settings plays each recipe's reduced form.",
                () => new MotionTokensPage()),
            new GalleryPage("Color spaces", "Color tweens along CSS Color 4 paths with k.Color(from, to, space, hue): RGB against OKLCH hue cycles, and a status pill recolored in the space you pick.",
                () => new ColorSpacesPage()),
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
            new GalleryPage("Counters", "Stat tiles counted by Text tweens with a textModifier each, an odometer rolled by one Y tween with a per-strip function value, and Recipes.RollDigits.",
                () => new CountersPage()),
            new GalleryPage("Toast stack", "A ToastHost whose item template attaches {presto:Slide} on Presence.Arrive and Exit, a ToastHost.Countdown bar and {presto:Reflow}, all from XAML; the page only calls Show.",
                () => new ToastsPage()),
            new GalleryPage("Form states", "A sign-up form as a state machine: the card and badge bind Motion.State to the view model and list a MotionState per value in XAML.",
                () => new FormStatesPage()),
            new GalleryPage("Storyboard", "A looping scene on one timeline built with Autoplay(false): play, restart or seek it, read its progress and callbacks back live, and change PlaybackEase, FrameRate or PlaybackRate.",
                () => new StoryboardPage())),
    ];

    private static readonly Dictionary<string, string[]> Features = new()
    {
        [Tags.Shader] = ["Aurora", "Foil cards", "Image effects", "Lantern lake", "Liquid", "Photo viewer", "Shader lab", "Shaders"],
        [Tags.Particles] = ["Arena", "Kinetic poster", "Micro-interactions", "Particle field", "Particle type", "Particles", "Photo viewer",
            "Stickers", "Storefront", "Submit flow", "XAML"],
        [Tags.RenderThread] = ["Activity feed", "Animated text", "Arena", "Aurora", "Card gallery", "Compositor", "Connected cards",
            "Connected in code", "Cube", "Inbox", "Lantern lake", "Layout", "Load-in", "Loaders", "Lottie", "Page transitions", "Particle field",
            "Particle type", "Particles", "Photo viewer", "Recipe gallery", "Ripple", "Shader lab", "Shaders", "States", "Storefront",
            "Stress bench", "Timeline and compositor"],
        [Tags.Touch] = ["Adaptive sheet", "Arena", "Board", "Carousel", "Cube", "Draggable", "Gestures", "Inbox", "Lantern lake",
            "Page transitions", "Particles", "Photo viewer", "Reorder", "Schedule", "Swipe deck", "Type lab"],
        [Tags.Xaml] = ["Activity feed", "Adaptive sheet", "Bloom navigation", "Chat log", "Connected in XAML", "Form states", "Frames",
            "Image effects", "Inbox", "Lifecycle", "Load-in", "Lottie", "Micro-interactions", "Page transitions", "Popups", "Recipe gallery",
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
            Group("Feedback", "Form states", "Loaders", "Micro-interactions", "Ripple", "States", "Submit flow"),
            Group("Gestures", "Board", "Draggable", "Gestures", "Photo viewer", "Reorder", "Swipe deck"),
            Group("Layout", "Card gallery", "Layout", "Storefront"),
            Group("Lists", "Activity feed", "Chat log", "Inbox"),
            Group("Media & text", "Effect shorthands", "Lottie", "Marquee", "Text"),
            Group("Navigation", "Bloom navigation", "Carousel", "Connected cards", "Connected in code", "Connected in XAML", "Liquid", "Page transitions"),
            Group("Overlays", "Adaptive sheet", "Popups", "Toast stack"),
            Group("Presence", "Lifecycle", "Load-in", "Visibility"),
            Group("Scrolling", "Scroll", "Scroll story")),
        Section("Effects",
            Group("Image & shaders", "Aurora", "Foil cards", "Image effects", "Lantern lake", "Shader lab", "Shaders"),
            Group("Particles & sprites", "Frames", "Particle field", "Particle type", "Particles"),
            Group("Scenes", "Arena", "Cube", "Parallax", "Ripple grid", "Stickers"),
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
