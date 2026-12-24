using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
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
            new("Timer", "Presto.CreateTimer: a one second timer looping at 30 fps, reporting its current time and loop count.",
                () => new TimerPage()) { Twin = "Storyboard" },
            new("Playback settings", "Duration, delay, loops, loop delay, alternate, reversed and autoplay rebuild the animation; frame rate and playback rate retune the running one. The target is a real Button, so click it while it moves: drop the frame rate to 5 fps and it still counts every click.",
                () => new PlaybackSettingsPage()) { Twin = "Storyboard" },
            new("Callbacks", "Every callback an animation fires, in the order one frame fires them, with a counter each; plus awaiting the animation and its Then() callback. The target is a real Button: click it mid-flight and its own counter goes up while the callback counters keep ticking.",
                () => new CallbacksPage()) { Twin = "Storyboard" },
            new("Controls", "Play, pause, resume, restart, reverse, alternate, seek, stretch, complete, cancel, revert and reset, with the animation's state read back live. The target is a real Button, so click it while you scrub or reverse it; Revert hands it back to its own style.",
                () => new ControlsPage()) { Twin = "Storyboard" },
            new("Animation basics", "Presto.Animate: transform shorthands, opacity and a background color on one control, eased and alternating on loop. It's a real Button: click it while it moves and watch the like counter go up.",
                () => new AnimationBasicsPage()) { Twin = "Builder basics" },
            new("Value types", "Every value the tween parser accepts: numbers, unit strings, relative values, from-to arrays, colors, the codec-backed Avalonia struct types, a typed AvaloniaProperty, per-target function values, and discrete values (a bool and two enums) that flip at the midpoint. The targets are real Buttons, a ProgressBar and a profile card whose border, corners and avatar brush are its own properties; hover or click them mid-flight.",
                () => new ValueTypesPage()) { Twin = "Properties and keyframes" },
            new("Keyframes", "Duration-based and percentage-based keyframes, per-frame duration, delay and ease, and a playback ease over the whole sequence. The travelers are real Buttons and a ToggleSwitch: flip the switch while it rides the keyframe path.",
                () => new KeyframesPage()) { Twin = "Properties and keyframes" },
            new("Timeline", "Presto.CreateTimeline: children added at absolute, appended, relative, previous-child and label positions, a positioned timer, .Call, .Sync and a scrub slider. Each lane moves a real control, a Button, ToggleSwitch, Slider, TextBox or CheckBox: pause the timeline and use them where they stopped.",
                () => new TimelinePage()) { Twin = "Timeline and compositor" },
            new("Stagger", "Presto.Stagger: value and time staggers, ranges, start, total, ease distribution, jitter, modifier, a named grid against the measured auto-grid, which ripples from wherever you click it, and a stagger positioning timeline children.",
                () => new StaggerPage()) { Twin = "Ripple grid" },
            new("Eases", "Every ease plotted from its delegate next to a dot moving through it: the power, back and elastic families, cubic bezier, steps, irregular, linear stops, springs, a custom ease from SVG path data, wiggle, rough, slow-mo, expo-scale and the string parser.",
                () => new EasesPage()) { Twin = "Playground" },
            new("Springs", "Springs: a lab that sets one spring physically or by bounce and perceived duration, with its damping ratio, curve and a weight on a coil; the three damping regimes raced; continuous velocity against a restarted tween; a thrown puck; an ease against a spring follower; presets in real UI; and chained springs trailing the pointer.",
                () => new SpringsPage()),
            new("Animatable", "Presto.CreateAnimatable: a grid of dots following the pointer, each property registered with its own duration — X and Y from a center-out stagger, Rotate written through with none — beside a single dot easing after it, both created in a scope that reverts them when you navigate away, and a ball tossed on a Projectile arc.",
                () => new AnimatablePage()) { Twin = "Reusable builders" },
            new("Effect shorthands", "The effect shorthands on real controls: text and a picture blurred out and back, a drop shadow steered by five sliders, BoxShadow beside a DropShadowEffect on identical cards, a Flip card turning in perspective, a card tilting after the pointer and springing back, ClipInset, ClipCircle and MaskSweep reveals over one picture, and a row leaving with a blur-out Presence.Exit. Each writes one bridge-owned effect, clip or mask and removes it at rest, and every stage prints the code it ran.",
                () => new EffectsPage()),
            new("Compositor", "Both panels play the same rings and comet: the left is a CompositorScene ticked and drawn on the render thread, the right is real Ellipses animated on the UI thread, and the row below is a real Button, card, gear and ToggleSwitch whose animations were compiled onto the compositor. Press Freeze and watch the UI panel, its fps and the ProgressBar stop dead while everything else keeps moving and the scene counts how long the UI thread has been frozen. Pause, Resume, Reverse and the speed slider drive the compositor controls. At the bottom, PrestoAvalonia.Thread moves XAML triggers and arrivals over; Deal and freeze shows a list arriving through a blocked UI thread.",
                () => new CompositorPage()),
            new("Layout", "AnimateLayout and AnimateSharedElement: a grid of titled icon cards that shuffles, gains and loses cards, each easing into its new cell as FLIP played by the render thread, beside a panel that grows under PositionAndSize and a square that moves between two containers. Below, Animate.ContentSize eases real layout size instead: a FAQ card opens to its answer's natural height, and Next view swaps a panel's content, the old view fading out as a ghost while the box eases between the two views' sizes. Try Shuffle with slow on, then Freeze the UI thread and watch the cards keep easing.",
                () => new LayoutPage()),
            new("Lifecycle", "Presence.Initial, Enter and Exit side by side: three views, the last a virtualized list, whose rows rise in a stagger when a view loads, slide in when added on their own and leave on a ghost when removed, while a whole view navigated away plays nothing. The log beside them is written by each builder's OnBegin, so it shows what Presence classified. Navigate, show a view again, add and remove rows to see each moment; Remove three and Clear rows remove rows as one batch whose exits stagger from the first, last or center row, logged by name, while a Sync or Wait picker on the rows' host decides whether the empty line waits for them. Below, a ContentControl swaps between two views that crossfade, the old one leaving on its ghost as the new one enters, and a three-step wizard whose host sets Presence.Mode to Wait, so each step slides in only after the last has slid out, with a picker to compare it with Sync. A list filtered by tag chips through a FilteredView sends its rows flying to a Done list in the same Animate.ItemGroup when clicked, with no exit and no entrance. Last, a card hidden through its own IsVisible, whose Presence.ExitOnHide lets its rows leave from the last up first, with a picker for Presence.HideOrder; switch it back on midway and everything plays back.",
                () => new LifecyclePage()),
            new("Visibility", "Show and hide through a bound IsVisible: two cards whose switches set nothing but IsVisible play Presence.Enter and Exit, one under the default Presence.HideMode, Hold, which keeps the card in its slot while it exits and plays back if you switch it on again mid-way, the other under Ghost, which closes the layout at once and exits on a snapshot. Below, a Fluent Expander's rows re-enter in a stagger each time it opens, through Presence.EnterOnShow on its content border, as the sidebar's sections do. The log shows each Show, Hide and replayed Enter.",
                () => new VisibilityPage()),
            new("Page transitions", "PrestoPageTransition on Avalonia's three page hosts. Pick a page recipe, or a custom Enter and Exit builder pair, and press Next and Back to play it forward and reversed in a TransitioningContentControl, with the C# and XAML that set it printed beneath it; press the freeze button and the transition keeps playing on the render thread while the ProgressBar stops. Drag the Carousel's page sideways and a Presto PageSlide follows your finger, then push and pop the NavigationPage to see PagePush slide over and dim.",
                () => new PageTransitionsPage()),
            new("States", "Motion.Hover, Press and Focus on real Buttons, a TextBox, a checklist and cards, which lift on hover, squish on press and grow on keyboard focus. The checklist slides done items through a shared :checked state, a card's hover nudges its arrow through a style setter on Motion.State, a status chip's bound Motion.State pulses, shakes and settles, and a menu panel's Open state unfolds it and staggers its items in, with pickers for Order and StaggerFrom. A chip composes Mode, Selected and Busy into one Motion.State with StateTokens and shows the tokens it holds, and a row of cards layers one card's Motion.LocalStates over a style's Motion.States, so Busy recolors only that card. Render thread moves the stage's states to the compositor through PrestoAvalonia.Thread, Replay entrance grows a card that its hover takes along to the UI thread, and Freeze blocks that thread while the chip pulses and the menu opens. Tab through it to see focus-visible differ from a click, and watch the log record each state change.",
                () => new StatesPage()),
            new("Value-driven", "{presto:Follow} and Follow: a view model's Level drives a bar's Width, a gauge needle's Follow.Rotate, a swatch's Background brush and a card's Margin, each easing to every new value with no animation code. Mash + and − and the springs carry their momentum into each retarget; pick a timing to retime the gauge live. Below, 200 virtualized rows ease their bound progress bars as values change, while shuffled, replaced or freshly scrolled-in rows snap to their new item instead of sweeping.",
                () => new ValueDrivenPage()),
            new("Derived values", "One MotionValue, five properties: PointerValue across a stage is mapped to a card's Follow.X, mapped and sprung into its Follow.Rotate, bound to its Opacity with Follow.Bind, mapped through three colors onto its Background and, through VelocityOf, into a Follow.Blur, with the C# that builds the graph printed beneath it. Sweep fast and the card blurs; stop sharply and the tilt springs on past the pointer. The header's opacity is derived in a view model and written by {presto:Follow} with Duration=0.",
                () => new DerivedValuesPage()),
            new("Draggable", "PrestoAvalonia.CreateDraggable: a spring-released card bounded by its container, a grid-snapped card and an x-only rail dragged by its handle, with the first one's X, Y, progress and callbacks read back live. Drag a card by its body, then tick its CheckBox: the CheckBox keeps its own clicks and never starts a drag. Below them is a scrolling list of x-only sliders and a card with TouchHold.",
                () => new DraggablePage()) { Twin = "Reorder" },
            new("Scroll", "PrestoAvalonia.OnScroll: a card revealed by an animation the observer plays and pauses, a card watching named thresholds, and a timeline scrubbed by the scroll position in sync mode, with progress, velocity and direction read back live. Back to top and the section buttons ease the panel there through ScrollTo and ScrollIntoView, and the observers fire and scrub along the way; a wheel mid-flight stops it. Last, a list's shadows fade in through Scroll.CueFor as rows pass its edges, a chip row's ends fade through Scroll.FadeEdges only while chips lie past them, and ScrollRemainingValue reads back how far the list can still scroll.",
                () => new ScrollPage()) { Twin = "Recipe gallery" },
            new("Shapes", "PrestoAvalonia.CreateDrawable and PrestoAvalonia.CreateMotionPath: a stroke drawn onto a Path through its \"Draw\" property, a control riding a second path's contour with X, Y and Rotate sampled from it, and a third riding a Catmull-Rom spline through six points, turned by its autoRotate argument, with a curviness slider that redraws its track.",
                () => new ShapesPage()) { Twin = "Submit flow" },
            new("Text", "PrestoAvalonia.SplitText: a headline taken apart into per-line and per-character controls, with a staggered effect that re-runs over the new pieces whenever the width changes.",
                () => new TextPage()) { Twin = "Recipe gallery" },
            new("Animated text", "AnimatedText, a text control that puts every glyph on a composition visual of its own, beside a TextBlock that TextSplitter takes apart into controls. Both hold the same 2,000 characters and play the same two builders, a wave and Recipes.CharCascade, so only the control differs; play one side and then the other and compare the time the UI thread takes for a frame. The AnimatedText plays on the render thread, where freezing the UI thread leaves it running; the switch moves it to the UI thread, where the split text plays.",
                () => new AnimatedTextPage()),
            new("Image effects", "CSS color filters on FilteredImage: one photo with a slider per filter, bound two-way, and the XAML and builder its values amount to printed live; gray thumbnails that colorize on hover through Motion.Hover and Recipes.Colorize and turn gray again when the pointer leaves; a photo developing in on Presence.Initial with Recipes.Develop; a duotone card whose two colors animate whenever its theme variant changes; a hue cycle looped from Animate.OnAttached; a slideshow whose SourceTransition plays the kind picked (Crossfade, Dissolve, Pixelate, Ripple or Wipe) on every Previous and Next, interrupting from the composite on screen when clicked quickly; and a card that dissolves in on Presence.Enter and pixelates out before it is removed, since an exit ghost is only a snapshot. Flip the card's switch to put it in a light ThemeVariantScope and back, and press Reset to return the photo to its identity, where it draws plain.",
                () => new ImageEffectsPage()),
            new("Shaders", "SkSL programs, one feature per card. Switch a FilteredImage between a ColorFilter grade and a Shader mask and set both through their amount uniform; press Twist and Presto.Animate turns a swirl source effect by its progress uniform; watch a noise field that a ShaderCanvas fills on the render thread with the time, size and pointer it supplies, its warp swelling through ShaderCanvas.Animate, and keep drifting while the UI thread is frozen; move the pointer over a Distort and a source lens follows it; step through photos that swap through an ImageTransitionKind.Shader swirl. Each card prints its code beside the .sksl asset it loaded and says what it draws without shaders, and a notice shows when a program did not compile.",
                () => new ShadersPage()),
            new("Frames", "Frame-by-frame playback from a SpriteSheet and an ImageSequence. The adventurer plays its 24 poses, cut from a 9 × 3 sheet, at the fps and in the direction the controls pick, and the scrub slider is bound two-way to Frame, pausing it on whatever frame you drag to and playing on from there when you let go. Its hue slider is bound to HueRotate, a color filter every frame player inherits. The zombie is started from XAML alone with {presto:PlayFrames Fps=12}, and below it a timeline plays an eight-frame image sequence and writes each caption in step with it.",
                () => new FramesPage()),
            new("Particles", "An emitter playground over a ParticleScene, whose particles are simulated and drawn on the render thread rather than tweened. Press on the stage to move the origin, drag to aim and release to emit; the sliders, the spin-over-life picker (a SpinOverLife curve that settles or reverses each particle's spin), shape and palette feed the EmitterParams printed beneath it, and with a rate above 0 the stream follows every change. Stop ends emission and lets the particles die out, Clear removes them at once, and the count reads the scene a few times a second. Below it, recipes draw into a canvas of the page's own on a board you can pan and zoom: tap it for a Recipes.Burst at that point, while Recipes.Sparkles follow a drifting card. Under it, a flame and a smoke puff are one emitter each: ParticleCurve.Through swells and shrinks the flame and fades the smoke in and out, and a ColorOverLife ramp takes the flame from white through yellow, orange and red to smoke; under reduced motion both are still pictures. Last, a flame and a spark burst of soft ParticleShape.Glow particles over a colored backdrop are drawn with the Blend you pick: Normal, Add, Screen or Multiply. A comet rides a spline track, its tail left along the way, and in the sparkler section two sparklers lap a figure-eight on a looping EmitterPath, a quarter lap apart through its Offset; a slider sets how much of the first sparkler's velocity its sparks take with them (InheritVelocity) while the second stays at 0, and press and drag to take the first one over. Each new first sparkler is emitted inStepWith the second, so they stay a quarter lap apart. Under the UI, a sheet slides over two sparkling badges: one sparkles above it in the window's overlay, the other below it in a canvas passed as into, and switching the framed page away ends both. Turning reduced motion on or off with the page open swaps every effect for its still picture or pulse and back.",
                () => new ParticlesPage()),
            new("Ripple", "Ripple: Material press ink on any Control, drawn on the render thread over the content. Hold a press and the ink grows from your finger until it covers the element, then fades as you let go. Buttons show white ink, the theme accent when no Color is set, and an unbounded circle on an icon button; three focusable cards ripple from the center on Enter or Space and tint on hover through StateLayer; and a scrolling list's rows cancel a held ripple when the list scrolls. Under reduced motion a press only tints.",
                () => new RipplePage()),
            new("Lottie", "Lottie files played by LottieView through Skottie, which play by themselves from a Playback or have their Frame tweened like any other property. Two spinners loop from XAML alone with {presto:LottiePlayback}, one on the render thread, the default, and one with Thread=UIThread: freeze the UI thread and only the first keeps turning. The next view keeps one Playback and plays whichever file you pick or open, and a one-shot counts its PlaybackCompleted events and replays through RestartPlayback. The toggle icon's markers become a button each, Play(\"on\") and Play(\"off\"), while its twin plays the hover segment through Motion.Hover. The large spinner plays at the speed and in the direction picked, its scrub slider is bound two-way to Progress and pauses it while dragged, and its HueRotate and Grayscale sliders are filters it inherits. A timeline plays the on segment and slides a label in on the same clock.",
                () => new LottiePage())),
        .. Kind("Demo",
            new GalleryPage("Title sequence", "One 9-second timeline builds a whole title card in eight labeled beats. Letterbox bars close while the camera slowly pushes in, a comet flies in on a motion path and draws its trail behind it, the monogram draws itself with a spring pop and morphs into the mark through an OKLCH hue sweep while the dot grid ripples out from the center, added on top of its drift. PRESTO then swings up in 3D out of a blur and a wave passes through it, the subtitle scrambles and flickers on, a shine sweeps the title and the cards flip in on a spring. Press Loop to watch it repeat, try the SEEK buttons to jump to a beat by its label, and scrub, reverse or drag the speed and duration sliders to retime the whole sequence without a jump. Under reduced motion it opens on its final frame and plays only when you press play.",
                () => new TitleSequencePage()),
            new GalleryPage("Morph lab", "The whole Shapes surface at once: a path looping through six geometries as a chain of MorphTo children with the ease and the sampling precision live, so low precision is visibly polygonal; a signature that writes itself and erases through keyframed \"Draw\" values; and a marker riding a track's contour with its rotation taken from the tangent, followed by five more strung out behind it at increasing motion path offsets, each supplied per index by a function value. Under reduced motion each plays once and the signature stays drawn.",
                () => new MorphLabPage()),
            new GalleryPage("Shader lab", "A live SkSL editor. Start from a preset: the noise field and plasma fill a ShaderCanvas, while CRT scanlines, chromatic split, swirl, ripple and burn are source effects over a photo. Type and the program recompiles after a pause; a compile error shows under the editor with the line it names, while the last good program keeps drawing. Every uniform the program declares that its host does not supply gets a control built from ShaderProgram.Uniforms: a slider for a float or int, an XY pad for a float2, a palette swatch for a layout(color) color, and values carry over while you edit. A program with progress gets a transport bar to scrub or play it on a timeline, and Copy as C# prints and copies the ShaderProgram and ShaderEffect code that reproduces what is on screen.",
                () => new ShaderLabPage()),
            new GalleryPage("Particle field", "Thousands of plain Particle objects and no Avalonia objects below the canvas: particles laid out on a grid and drifting on one animation with a center-out grid stagger, ticked and drawn by the scene's own engine on the render thread, parting around the pointer through a push damped per frame with Utils.Damp rather than tweened, and bursting outwards within 260px of each click as a spring on Composition.Additive, so the dots keep drifting while they fly. The count slider walks the field from 500 to 20 000, and freezing the dispatcher for two seconds leaves the fps the scene draws in its top-left corner climbing while the UI-thread one beside the slider stalls.",
                () => new ParticleFieldPage()),
            new GalleryPage("Card gallery", "The imperative counterpart to Storefront's declarative grid: each card is handed AnimateLayout in code, and its arrival and departure are compositor animations started by hand, where Storefront declares the same in XAML with Animate.ItemLayout and Presence. Opening the page plays one wave of cards rising into place from the top-left corner. Filter by a chip, flip the sort or the grid/list switch, and every card eases from where it was drawn into its new slot on the render thread, while leaving cards shrink out and are removed in their animation's OnComplete. The Position/Position+Size switch re-arms every card, so the grid/list switch either snaps each card to its new width and eases only the move, or eases the size too. Drop mid-reflow pulls a card out a third of the way through a re-sort. Click a card to lift it into the detail pane over a grid that blurs behind it, then click it again, even mid-flight, and it reverses from where it is drawn. Filtering or re-sorting while a card is open closes it first.",
                () => new GalleryFlipPage()),
            new GalleryPage("Board", "Three lanes of draggable cards. Drag one and watch the lane under it open a gap where it would land, following the card through the drag and the throw; a gentle drop fills the gap with nothing else moving. Fling a card to throw it a lane further, or at the bin to spin it off the board. Hold a card near the bottom edge to auto-scroll the board, or press Escape mid-drag and it springs back to its slot. Above them, drag a priority by its grip and it lifts while the others slide aside; press Escape mid-drag to put it back, or move the focused one with Alt+Left/Right.",
                () => new BoardPage()),
            new GalleryPage("Dashboard", "Four counters, twelve bars, a donut and a sparkline, all retargeted where they stand: a counter is a Text tween whose TextModifier formats the number with Utils.RoundPad, a bar is its Height under a staggered animation, a donut slice is the pair of contour fractions CreateDrawable reveals, and the sparkline morphs its Data into the next dataset. A timer behind the live switch pushes a fresh round of seeded data every 800 ms, so the default replace composition is on show: each push reads the value on screen as its from and retires the tweens it overrides, and nothing snaps back to a starting value. The transport drives the reveal timeline that counts the whole board up from zero and draws the arcs and the stroke; replaying it after a push rewinds to the values it was built with. Under reduced motion the reveal and every push land at once.",
                () => new DashboardPage()),
            new GalleryPage("Scroll story", "A long article driven entirely by where its ScrollViewer is: a hero that is a Parallax scene of three layers, each moving by its Depth, beside a loose numeral in chapter two that lags at its own Scroll.Speed, three chapters that Presence.Reveal fades up as they cross a named threshold, their headings masking in by line, with every crossing of their enter and leave thresholds and its direction reported to the rail, a pull-quote whose whole crossing is shaped by an eased sync, and a stage the observer pins in place for 960px of scroll, whose timeline is seeked frame by frame to the scroll position, panning a strip of panels and counting itself up, and snapped to the panel labels once scrolling stops. The pinned timeline is created with Autoplay = false and handed to Link(). A rail across the top follows ScrollValue MotionValues through Follow: the scroll's progress fills it, and the sign and size of its velocity turn and stretch a vane through springs. Every observer is re-measured when the window resizes. Under reduced motion the hero layers and the numeral scroll with the page.",
                () => new ScrollStoryPage()),
            new GalleryPage("Parallax", "Pictures cut into layers under one camera: the host sets a Parallax.Scene and each layer a Parallax.Depth, negative behind the picture plane and positive in front of it. Night crossing is a panorama of nine layers that follows the pointer, the scroll and an idle drift at once, its title standing between the second and third ridge so the land cuts into the letters, with a slider that mixes every color from dusk to night in Oklch. Shadow box is five sheets of cut paper in a frame that tilts under the pointer: the light stays still, so ParallaxValue slides each sheet's shadow, longer and softer the higher the sheet. The dive stays pinned for 1200px of scroll while its diver sinks 40 meters: a ScrollObserver's ProgressValue is the scene's ShiftY, so the kelp, the shoals and the anchor rope climb past at their own depths as the light thins and the lamp comes on, until bubbles rise from the floor. Through the letters is a train window in the shape of the word DAWN, cut through a thick sheet whose inner walls are drawn in perspective for a viewer the pointer moves. Behind it the land goes by without end on five Marquee strips, the distance of each giving both its Speed and its Depth, until the pause button rolls the train to a stop. A finger is no pointer to follow, so on a phone scroll the pictures past. Under reduced motion every layer stands at its place, the frame hangs flat with its shadows at rest, the fireflies glow without blinking, the train stands behind walls seen from the center, and the dive still darkens around a diver who hangs halfway down.",
                () => new ParallaxPage()),
            new GalleryPage("Aurora", "A landing-page hero: a full-bleed mesh gradient that a ShaderCanvas draws on the render thread, its colors handed in from the gallery palette as uniforms, a glow that trails the pointer through Follow on sprung pointer values, and a title that rises in line by line. Press Block the UI thread for 2 s and the background keeps moving while the dispatcher sleeps. Under reduced motion the gradient holds still; without shaders the hero is flat deep blue.",
                () => new AuroraPage()),
            new GalleryPage("Interruption lab", "What happens when an animation is interrupted mid-flight. Click a pane or press Burst for five quick retargets of three pucks at once, one per composition mode, and compare their trails: replace and overlap trace the same sharp path, while additive rounds every corner and arrives first. Press Cancel newest mid-burst and replace just stops where it is, while overlap is yanked back toward the older targets it was still animating to underneath. Sweep the pointer quickly across the tiles: retarget eases each one back from wherever it had got to, while restart snaps it to fully raised before it falls.",
                () => new InterruptionPage()),
            new GalleryPage("Lantern lake", "Paper lanterns on a night lake, each with motion of its own and room for yours on top. The water is a shader under a moon and stars: waves in perspective, a moonlit glitter path, a warm wash that follows the formation and each lantern's reflection wavering in long streaks. Their own motion is Additive on the transform's X, Y and Rotate: a home from the formation picker, Scatter, River, Ring or Heart, plus a bob, a drift and a sway that loop forever, and a flicker on each halo. A switch glides every lantern to its new home while its loops play on. Your touch is Offset, layered on that: tap the water and rings ripple outward, lifting, pushing and tilting each lantern they reach, which then settles back onto its own bob; press Gust for wind from the left, a darker cat's-paw of ruffled water sweeping across, twice to stack two; drag across the water to stir the lanterns, which stay where you pushed them, still bobbing, until the next formation switch brings them home exactly. Show own motion draws each lantern's ghost, where its own motion alone would put it, so you can watch a lantern leave it and come back. Reset rebuilds the lake in Scatter. Under reduced motion the lanterns hold still: a tap or a gust only brightens them, a stir places its amount at once and a switch lands at once.",
                () => new LanternLakePage()),
            new GalleryPage("Typography", "The text module composed into five panels. The paragraph's words rise out of their own masks line by line; drag the width slider mid-reveal and the text re-wraps while the reveal carries on instead of starting over. The headline's last word drops out letter by letter and the next one rises in while its Animate.ContentSize host eases the gap to the new word's width, so the headline never jumps. Sweep the pointer across MOTION to lift and brighten the letters nearest it, then leave and watch them spring back, or pick Bulge to split it into vector outlines and run a TextWarp magnifier along under the pointer. VARIABLE is split into outlines of Archivo's variable face, and a wave runs through its letters' weight and width axes, each letter's FontVariations tweened axis by axis. Meanwhile the terminal types, decodes and counts to 100 on a loop. Under reduced motion the headline keeps its word, the bulge holds the word straight, VARIABLE rests at its own weight and the terminal runs once.",
                () => new TypographyPage()),
            new GalleryPage("Type lab", "Kinetic type in five experiments, set in a bundled Archivo family with nine weights and six widths. A ribbon of text rides a Bézier through TextPath: drag its four handles and the letters follow, press Morph to turn the curve into a circle and then an S-curve with the text glued on, or Flow to run it along the contour. A headline breathes from FontWeight 100 to 900 in a staggered, alternating wave, and the line beneath does the same from ExtraCondensed to Expanded FontStretch. Click the shatter word and MorphText bursts it into the next one, its leftover letters breaking into vector shards of their outlines or, with Vector shards off, flying away as bitmap snapshots; switch the burst off for a plain morph, or Shape morph on to grow each new letter out of a leftover old one. A SplitFlap departures board flips its rows as flights update every few seconds. Drag any letter of the elastic word and its neighbors follow on a spring trail that weakens with distance, then everything springs home with overshoot when you let go. Under reduced motion the waves hold a static ramp of weights and widths and the curve swaps shape at once; the shatter word crossfades, the board's changed cells fade in, and a dragged letter moves alone and drops home at once.",
                () => new TypeLabPage()),
            new GalleryPage("Glyph lab", "Letters as vector outlines, in Inter, Archivo and the bundled Playfair Display and Dancing Script. Recipes.WriteIn traces a script word's strokes and then fills them: replay it at another speed, letter by letter or all at once. One large glyph cycles A to Z and 0 to 9 through Recipes.MorphGlyphs in the font you pick; show its contours to see each one in its own color, holes dashed, and a dotted ring where an unpaired contour collapses or grows. O, 8, B and 0 morph side by side, with their counters kept on the left and garbled on the right, where each outline is one figure. Click the shatter word to break it into vector shards with Recipes.Shatter, as many per letter as the slider says, and press Reverse mid-flight to reassemble it. Under reduced motion the word fades in, the glyphs crossfade through one pass of the alphabet and stop, the single figures swap at once, and the shatter word fades out and back in as the next one.",
                () => new GlyphLabPage()),
            new GalleryPage("Morph clock", "Numbers that change shape instead of being swapped. A clock in Archivo with tabular figures is one HH:mm:ss block that ticks every second through Recipes.MorphGlyphs, which pairs numerals from the end, so only the digits that change morph and the rest stay the block's own text. A countdown from 0:10 runs down with Start and Stop and morphs 0:00 into DONE. Three button labels morph into a glyph and back: Submit becomes Sending and then a check as it steps through the submit states, Play turns into Pause, and the menu's three bars cross into an X. Press Refresh and three stats change three ways at once: morphing outlines, RollDigits' odometer and a SplitFlap board. Under reduced motion the clock and countdown change at once, the labels and morphing stats crossfade, RollDigits sets its number at once and the board's changed cells fade in.",
                () => new MorphClockPage()),
            new GalleryPage("Particle type", "A word drawn by thousands of particles. GlyphPoints.Sample reads points along or inside the outline PrestoAvalonia.TextOutline gives for it, and ParticleScene.AddFormation sets one particle on each, every one on a spring to its own point, stepped and drawn on the render thread. Move the pointer through the word and Repel pushes the particles aside until you leave and they spring back. Click the stage and Retarget flies the particles to the next word, fading the spares out and spawning the shortfall: Nearest pairs each point with the nearest particle, Sweep sets them off left to right, Burst throws them outward first and Swarm sends each one across the word, and the duration slider sets how long they take to settle. Switch between edge, fill or both, change the spacing and watch the live count, or pick another color. The freeze button retargets and then blocks the UI thread for two seconds, and the particles still fly into the next word. Beneath the stage, Recipes.Disintegrate blows a caption away as particles and Recipes.Assemble gathers them back into it. Under reduced motion each new word, spacing or sampling fades in on its points instead of flying there, the pointer pushes nothing, and the caption only fades out and in.",
                () => new ParticleTypePage()),
            new GalleryPage("Arena", "A board of turrets and targets that pans and zooms, with its CompositorCanvases inside it, so every shot is placed in board coordinates and stays on the board however you move it. Tap a target and the nearest turret swings round and fires: the shell and the muzzle puff are emitters of the page's own started through canvas.Emit, and at the impact debris and smoke fly out with a ring of sparks from Recipes.Burst(canvas, rect). Four more weapons can be chosen instead of the shell: the flamer's jet is one emitter of additive glows whose ColorOverLife ramp runs from white-hot to deep red, and the laser's beam is drawn by a small CompositorScene of the page's own with PushBlend, so both light up the board beneath them; missiles and a tracer burst go through canvas.Launch, each round a head with a trail and an impact of its own, and a salvo flies flat at a near target and in a lob at a far one. Drag the card and the sparks behind it follow through ParticleEffect.MoveTo. A shot is one timeline that plays its effects through AddEffect, created in the page's scope, so leaving the page mid-shot ends it all, and the target comes back once its smoke has faded, which the effect's own Then() reports. Under reduced motion the turret and then its target blink, nothing flies, and the card drags without sparks.",
                () => new ArenaPage()),
            new GalleryPage("Kinetic poem", "A lyric video on one 120 BPM timeline, seven phrases a bar each with a label apiece: the opening line is a Recipes.WriteIn and BREAK a Recipes.Shatter on the beat, both held with hold: true and joined with Timeline.Sync so they scrub like the rest, words slam in from 2.5× scale on the beat, STRETCH spreads its letters from the center, a line ripples through a bounded Recipes.Wave, another drops away letter by letter with Recipes.Fall, and the line after BREAK melts off the bottom of the frame through a TextWarpKind.Melt warp on the \"Warp\" shorthand, with seeds so every play is the same. A beat dot pulses with the timeline, so it follows a scrub, a seek or a reverse. Jump to a phrase with the SEEK buttons, or scrub, pause and reverse it from the bar. Under reduced motion each phrase only fades in and out, the melt holds straight and the dot only dims.",
                () => new KineticPoemPage()),
            new GalleryPage("Kinetic poster", "A portrait poster that composes itself on one timeline and comes to rest as a finished print, in two colors, ink and one red on warm paper, and three bundled fonts. Each act is the effect its words describe: Signal is written in with Recipes.WriteIn, a large 8 morphs into an & and then a B with Recipes.MorphGlyphs, its counters opening and closing, THE LINE BENDS untwists and settles out of the Twist and Wave warps, UNTIL IT BREAKS flies apart through Recipes.Shatter and comes back together, NOISE turns to dust and back with Recipes.Disintegrate and Assemble, and at last a Distort melts the whole poster and lets it set. The recipes are held with hold: true and joined with Timeline.Sync, so the whole piece scrubs back and forth from the bar, and a chip jumps to each act. Only the dust cannot be scrubbed: its particles are played, through Timeline.AddEffect, so a scrub shows NOISE whole or gone. Print hides the controls to show the poster alone; press it, or Escape, to bring them back. Under reduced motion each line only fades, nothing flies or melts, and the same print is left.",
                () => new KineticPosterPage()),
            new GalleryPage("Micro-interactions", "Six everyday UI patterns, each on real controls: a submit button that SubmitButton.Run collapses to a spinner and then draws a check in, a like that presses in, pops and bursts (Motion.Press, Animate.OnTapped and Recipes.Burst), a TabStrip underline that stretches between tabs under labels that lift on hover (Motion.Hover), an Accordion whose sections fold open one at a time with a springing chevron, toasts from a ToastHost that slide in and out through Presence and restack through Animate.ItemLayout, and a TextBox that shakes through Recipes.Shake. A Save button's label morphs into a check mark through Recipes.MorphGlyphs and back after a pause. Place order's width animates in whole device-pixel steps measured from where it started, so both edges move together and the label does not shake. Every button also carries a press Ripple. Press Notify a few times, hover a toast to hold its countdown or swipe it away, and submit the email field without an @. Under reduced motion the Save label crossfades to the check and back.",
                () => new MicroInteractionsPage()),
            new GalleryPage("Loaders", "Nine loading indicators, each one builder printed beneath it: staggers, a center-out grid wave, a MorphTo blob, a Draw ring, squash keyframes and a TextModifier counter. Drag the speed slider to retune every loader's own Speed while the rest of the gallery keeps its pace, and flip Pause all to freeze them mid-motion. Render thread plays the same builders for the equalizer, orbiting dots, grid wave, ball, typing and ripples through AnimateOnCompositor, so those six keep moving through the UI-thread freeze; the blob, ring and counter animate Data, Draw and Text, which have no composition property, so they stay on the UI thread and stop with it.",
                () => new LoadersPage()),
            new GalleryPage("Carousel", "Five slides on an x-only draggable that coasts on inertia and lands on a slide: a soft swipe moves one, a hard flick skips several and bounces off the last. Drag one halfway and watch its background, art and title slide at different rates: each slide is a Parallax scene shifted by the pager's OffsetOf. The arrows and the Left/Right keys spring to a slide too. The ring around the active dot draws the four-second autoplay, which holds while the pointer is over the strip and stays empty under reduced motion, where slides jump instead of springing and their layers hold still.",
                () => new Showcase.Pages.CarouselPage()),
            new GalleryPage("Marquee", "Three Marquees that lay their content out once and repeat it end to end. The logo wall's copies are real Buttons built from its ContentTemplate, so click a name in any copy and the readout shows it; its edges fade, the speed slider eases it to a new Speed, and Pause, the pointer over it or Tab focus inside it eases it to a stop. Beside it a ticker scrolls up, and a now-playing title in a narrow label rests while it fits and scrolls once Long title makes it overflow. Under reduced motion the wall and the ticker scroll on, since a Marquee moves so that its content can be read, and the title swaps to a still one you scroll by hand: IsVisible of both is bound to {presto:ReducedMotion}.",
                () => new Showcase.Pages.MarqueePage()),
            new GalleryPage("Connected", "Twelve album cards; click one and its art and title fly into the detail view on transitions of their own, 560 and 460 ms long, so the title lands first while the other cards scatter away from it, the nearest first, on one compositor animation staggered from the opened card. Press Back or Escape at any point, or click the card again while it closes, and every piece reverses from where it is drawn.",
                () => new ConnectedPage()),
            new GalleryPage("Connected navigation", "A connected animation between two views, as the Community Toolkit does between pages: scroll the gallery, click a destination, and it is swapped for a detail view built from scratch while the photo arcs and the city name flies into place on the render thread, the two views meeting only through prepared keys. The text, facts and buttons ride in behind them on one staggered compositor builder. Press Back or Escape, even mid-flight, to fly them home into the scrolled list as the other cards ripple back in outward from the one you opened, and turn on Block the UI thread to see the flights land while the dispatcher sleeps.",
                () => new ConnectedNavPage()),
            new GalleryPage("Connected XAML", "The same destinations with no animation code at all: a view model swaps a gallery for a detail page through DataTemplates, and the views' XAML carries the rest. Connected.Key marks the photo and city name as the same thing in both views, Connected.Motion gives the photo its arc both ways, and Connected.AnchorAround brings everything else in the detail view in around the photo's flight. Scroll the list, open a destination and go back, then flip the switch to host the pages in a cross-fading TransitioningContentControl, where the two views overlap and the photo flies from the live one. The XAML that does it is printed beneath the stage.",
                () => new ConnectedXamlPage()),
            new GalleryPage("Bloom navigation", "Four tabs, each with its own hue, on a TransitioningContentControl whose PageTransition is {presto:PageBloom}. Click one and the new page grows in a circle from the pointer, or from the stage's center when you pick it with the keyboard, until it covers the farthest corner; at 65% its tiles rise in from the center out, as the underline, labels and header follow. Click tabs quickly and each interrupted bloom finishes its circle under the next, so none stack. Under reduced motion the page fades in instead.",
                () => new BloomNavPage()),
            new GalleryPage("Gestures", "Four draggables with their live velocity. Pull the feed down (PullToRefresh): it stiffens as it goes and the arrow turns as the ring draws; it springs home from a short pull and holds at the threshold from a long one while the ring spins, then three new rows slide in and the list springs back. Swipe an inbox row either way to reveal archive or delete; past 40% the icon pops and the release carries the row off and collapses its gap, and Undo brings the last one back from the side it left. Pull the curtain down by its handle, or tap the handle to step it closed, half and full: it rests at the nearest of the three, and the content under it sinks, shrinks and dims in step, springs included. Flick the bottom sheet: its release coasts on inertia to the nearest stop, and a hard flick overshoots the open or closed stop and bounces back onto it. Drag the card's handle down to scrub its opening timeline, then let go: it settles on closed, half or open, a flick advancing one rest, and grabbing it mid-settle carries on from where it is. Move the pointer over the trails stage and two trails of eight dots chase it (MotionValue.Trail): in blue each dot is a spring following the one before, and in aqua each replays the pointer 40 ms after the one before. Drag the ring beside it: the dot below follows its Resist(-80, 80) value, so past either end of the track it stretches only a fifth as far as you drag.",
                () => new GesturesPage()),
            new GalleryPage("Photo viewer", "Three photos under one Transformable each. Pinch to zoom about your fingers, turn two fingers to rotate and let go to land on a quarter turn, double-tap or double-click to zoom in and again to zoom out, or hold Ctrl and scroll to zoom about the cursor. Push past the zoom limits and the photo rubber-bands, then springs back; once zoomed, one finger or the mouse pans it within its edges and a flick coasts. At rest a swipe goes to the Carousel and changes the photo, which resets the one you left; pick one from the filmstrip too. The dimmed backdrop behind the photos is a FilteredImage whose SourceTransition dissolves it to each new photo. Pick a shader transition (burn, swirl, directional warp, ripple or glitch) in place of the slide and the photo itself swaps through it; tap beside the photo for the next one, and the ripple spreads from the tap. Delete, or the Delete key, burns the photo away along a rising front trailed by sparks. Under reduced motion both crossfade. The readout follows Scale, Rotation and the release speed, and Reset eases everything home.",
                () => new PhotoViewerPage()),
            new GalleryPage("Liquid", "A tab bar whose pill stretches: click a tab and the pill's leading edge darts there in 300 ms while the trailing edge follows 70 ms later on a slower ease, squashing as it goes, both edges plain doubles on one animation with per-property tween params. Click across the bar quickly and it retargets from wherever it is without snapping. Press the gooey button to spring three actions out of it and again, even mid-flight, to pull them back in: a single Path rebuilt every frame joins each one to the button with a metaball neck that thins and breaks as it leaves. Below, heat haze shimmers up from a hot plate through a Distort source effect, and a click drops a water ring whose radius is a uniform animated outward.",
                () => new LiquidPage()),
            new GalleryPage("Liquid type", "Display type through the Distort decorator's raster effects. A serif title flows like water: Turbulence displaces its pixels through noise, as strongly as the slider says, while a looped TurbulencePhase moves the noise along the line. Two words drift together inside one Distort with Goo set, fuse where they meet and pull apart again as the neck between them thins and breaks. Hover the heading and its Glitch jumps up and back to 0 within 300 ms, splitting its color channels and shifting bands; Raise error glitches a banner in. A last strip sets the same word side by side as a vector Wave warp of its outlines and as raster Turbulence, with when to use each. Under reduced motion every Distort stays at identity and the warp holds still: the words sit apart, nothing flows or glitches, the slider is disabled and the banner only fades in.",
                () => new LiquidTypePage()),
            new GalleryPage("Swipe deck", "Twenty destinations dealt three at a time. Drag the top card: it tilts about its bottom edge and leans a few degrees in 3D towards its travel, stamps LIKE or NOPE on the side it travels, and lifts the two cards beneath it as it goes. Let go short of 110 px and it springs home; drag past it, or flick it in any direction, and it flies off along its throw while the next card is promoted onto a draggable of its own. The buttons dismiss the same way, and Undo flies the last card back to the top from where it left.",
                () => new SwipeDeckPage()),
            new GalleryPage("Foil cards", "Five invented trading cards, drawn in code and finished with Shine. Move the pointer over one: Tilt turns it, and every foil on it slides with the turn. The ace of spades is inked in opaque gold over a rosette that takes the colored foil; the lumen moth floats over its meadow, apart from it, on a layer pushed by TiltValue, with silver dust on its wings; the moonbell morpho crosses a full moon above lily of the valley, the blue of its wings all foil; Aries is inked in copper, the ram standing off its zodiac ring; the eclipse is gilded, its corona foiled. A white glint crosses each card only while it leans, the foils stay at rest, and small stars twinkle on their own. Pick a foil: Rainbow, Sunlit, Frost, or Diffraction, an SkSL program in Shine.ShaderEffect that reads each card's tilt and keeps the last gradient as its fallback. Blend the colored foils Normal or Screen, and change how much of a foil shows at rest and how far the cards turn. Appraise rolls a number the page draws itself from a DigitRoll.",
                () => new FoilCardsPage()),
            new GalleryPage("Stickers", "A sheet with a place for each of six reward stickers, all drawn in code. Tap an empty place and its sticker plays large over the sheet, then flies along a curve onto its place; tap an earned one to play it again where it is, and Start over empties the sheet. The leaf and the wave spring in with a twist. The peak and the flame slam down, send out a ring and shake the sheet. The sun and the moon add turning rays, sparks and twinkles, and once on its place each takes the other's icon. Every sticker is one timeline, with everything that answers the landing placed on a label. Earning another sticker finishes the first at once. Under reduced motion a sticker only fades in on its place.",
                () => new StickersPage()),
            new GalleryPage("Chart morph", "Eight data points, four charts. Switch between Bars, Donut, Scatter and Line and every point morphs its own Path into its next shape with MorphTo, staggered from the center (from the first wedge for the donut), keeping its color the whole way; the axis labels count to the new scale and the gridlines fade out for the donut. In Line the stroke draws itself once the markers land and undraws before any morph away. Press Shuffle or switch again mid-morph and each point carries on from the shape it is drawn as, and hover a point to lift it and read its values.",
                () => new ChartMorphPage()),
            new GalleryPage("Storefront", "A shop front built almost entirely from library recipes in XAML. A shimmering skeleton stands in while a timer plays the fetch, then the products fade up in order. That Shimmer masks each card by itself on the UI thread, where the Skeleton span on the Load-in page sweeps every bone with one band of light on the render thread. Hover a card to lift it, press it, tilt its picture with the pointer or Tab to it for a glow, and hover a sold-out card's gray picture to colorize it through a FilteredImage; pick category chips to recolor them through a :checked Motion.States entry, and the leaving cards shrink out from the middle of the batch outward while the staying cards reflow. Add pops the button, flies the picture to the cart and bumps the badge with a burst of particles, and clicking a card opens a quick view in a Modal, revealed in a circle from the card over a blurred grid and shrinking back into it when it closes, by its button, Escape or a click outside. Flip Reduced motion in the sidebar to see every recipe's reduced form in context.",
                () => new StorefrontPage()),
            new GalleryPage("Load-in", "An account overview waiting on five requests at once. While they are out, a Skeleton span sweeps one band of light across the bones of every section, and each section swaps to its content as its own response lands: the bones fade, the content rises a little, the figures count up and the bars grow. The strip at the bottom lists the requests and what became of them. Pick a network: Fast, Typical, Slow 3G, or Flaky, where the orders fail once and offer a Retry. Heavy parse blocks the UI thread for 400 ms as each response arrives, and Freeze 2 s does it on demand: the sections still waiting keep sweeping, as the span runs on the render thread. Reload fades the content out and brings the skeletons back. The swap is Presence.ExitOnHide on the bones and EnterOnShow on the content, bound to one flag, and the orders, fewer than their bones, ease to their height through Animate.ContentSize.",
                () => new LoadInPage()),
            new GalleryPage("Activity feed", "A live feed of 2,000 events in a virtualized ListBox that uses every Presence trigger. The first screen rises in as the page opens; scroll slowly and each row fades up the first time it is shown, so scrolling back up plays nothing and a scrollbar drag lands at rest. Every four seconds a new event slides in at the top and the unread badge pulses; scroll down first and a pill arrives through Presence.Arrive to count them instead; click it to jump to the newest through ScrollToIndex, which from far down jumps close first and eases the last stretch. Scrolled down, new events insert at once while Presence.ScrollAnchor keeps the rows being read still. Day headers are items of their own, and the rows below an insert or a dismissal ease into place through Animate.ItemLayout. Dismiss collapses a row out, and near the bottom the skeleton rows of a Skeleton span stand in, swept together on the render thread, while the next 50 events load. The counters tally each trigger's plays; set Reveal to Every time, or move it to OnAttached, and scrolling back replays rows.",
                () => new ActivityFeedPage()),
            new GalleryPage("Inbox", "A mail client with 2,000 messages in a virtualized ListBox, written as an app would write it: a view model that holds no animation, and motion that is almost all XAML. Swipe a row right to archive it or left to snooze it, and Undo in the toast puts it back; a shorter swipe, or a right-click, leaves it open on its action. Click a row to read it: beside the list from 640 wide, in its place below that. Drag an avatar onto a folder to file its message, with a finger by resting on it first, since one that moves first scrolls; let go elsewhere and it fades where it is. A swipe can start on the avatar too. Click an avatar to pick its message, then click more rows: Archive empties the list outward from the last one picked, and the folder menu files them where you say. Turn on Busy UI thread, which stalls that thread again and again: rows still arrive, leave and tint, as PrestoAvalonia.Thread on the page puts them on the render thread.",
                () => new InboxPage()),
            new GalleryPage("Chat log", "A chat log in a virtualized ListBox whose scroller sets Scroll.StickToEnd from a template style. Messages of one to three lines arrive every 2.5 seconds, or type one and Send; at the end each new bubble slides in from its side while the log eases on to the new end, retargeting if more arrive mid-ease. Scroll up and StickToEnd lets go: new messages leave the view alone and a Jump to newest pill fades in. Click it and ScrollToIndex eases to the last message aligned at the end, where StickToEnd re-arms and follows again. Under reduced motion the log jumps instead.",
                () => new ChatLogPage()),
            new GalleryPage("Popups", "Popover on the five popup owners, dressed as an editor toolbar. Every presenter scales and slides out of its anchor through Recipes.PopoverIn, from whichever edge it ended up on, and plays PopoverOut back into it before it closes, whether you pick an item, click away or press Escape. The two menus first let their items leave one after another, through Presence.ExitOnHide, and then fold away. Inside, Presence.Arrive staggers the rows: the File menu's items, the status drop-down's options and a right-clicked sketch's menu slide in one after another, the Share flyout's avatars pop in and the rich tooltip's lines rise. The Share flyout sets its own springier Popover, which wins over the style, and its link is a CodePanel whose Copy morphs into a check. Reopen the context menu or the drop-down while it closes and it plays back from where it stands; the tooltip closes at once and its ghost fades. Under reduced motion they fade in and close at once.",
                () => new PopupsPage()),
            new GalleryPage("Adaptive sheet", "One app, two sheets, three widths. A notes app sits on a stage you size as a phone, a tablet or the whole card, and an Avalonia ContainerQuery on that stage restyles its two Sheets at 720 DIP; the page has no width code of its own. Click a note: wide, its details slide in as a right drawer you can also swipe in from the edge; narrow, they rise as a bottom sheet with a grab handle that rests at half or full height. The gear opens settings as a Popover flyout anchored at it when wide and as a bottom sheet when narrow. Change the width while either sheet is open: it stays open and lands at once on its new edge or anchor. Click outside or press Escape to close it. Turn on Unsaved changes in the details and they refuse: CanDismiss is false, so Escape, a click outside and a drag closed only shake them, though the narrow sheet still drags between half and full height. Watch IsOpen, DetentIndex, Edge and Presentation follow in the readout.",
                () => new AdaptiveSheetPage()),
            new GalleryPage("Stress bench", "Up to 20 000 squares animated three ways: Presto animations on the UI thread, a compositor animation per visual, or one compositor scene drawing them all. Raise the count and switch modes to see where the UI frame times in the graph, the fps readouts and the gen-0 count give way. The graph is itself drawn on the render thread, so a stalled UI thread shows as a coral bar that keeps growing, and the worker switch adds a third engine on a thread of its own.",
                () => new StressBenchPage()),
            new GalleryPage("DevTools", "Four kinds of motion left running for the Presto inspector: a looping, alternating timeline with a label, a staggered equalizer, an Animatable spring retargeted every 1.4 s and an animation created with Autoplay off. Press Ctrl+Shift+F12 in a debug build, or Toggle inspector, to open the overlay over the window: freeze, step one frame or slow everything to 0.25×, select the timeline to scrub it and read its Gantt and tweens, hover a row to outline what it moves, use pick mode on a shape to find its animations, and watch the spring in the springs panel. Closing the overlay puts the engine back to normal speed.",
                () => new DevToolsPage())),
        .. Kind("Builder",
            new GalleryPage("Builder basics", "The Animation basics like-button spelled with the fluent builder: Presto.Build() chains the transform shorthands, opacity, a Palette brush and the playback settings, and the code beneath the stage is the exact call that ran, captured at compile time. It's a real Button, so click it while it moves and watch the counter go up; Replay restarts it. Under reduced motion it only changes color, once.",
                () => new BuilderBasicsPage()),
            new GalleryPage("Properties and keyframes", "Three builder stages, each with the code that ran beneath it: one property with its own from, to and ease beside another with its own duration and delay; a ball bouncing through per-property keyframes above a square following animation-level keyframes at 0, 30 and 100 percent; and a card whose Palette background, CornerRadius and BorderThickness are typed values, the last set through any AvaloniaProperty. Replay restarts a stage.",
                () => new PropertiesPage()),
            new GalleryPage("Reusable builders", "A builder is a reusable recipe: one static Pop builder plays on whichever button you click, and the same recipe runs over the whole row with a stagger delay layered on its snapshot. The slider changes the recipe's duration, printed as the Pop.Duration line under it, so the next play uses it while a pop already running keeps its own, because every Animate snapshots the builder.",
                () => new RecipesPage()),
            new GalleryPage("Timeline and compositor", "One fadeUp builder assembled into a timeline, each card added at its own position with Add(target, builder, position); the slider scrubs it and Play resumes. Below, a gear spun by AnimateOnCompositor(builder) runs on the render thread, so press Freeze and watch it keep turning while the timeline above stops dead for two seconds.",
                () => new TimelineBuilderPage()),
            new GalleryPage("XAML", "Builders attached from markup, three ways, plus cues: a builder written out in full and shared through x:Static on a row of cards, and the library's {presto:Fade} markup extension whose Delay cascades a list in, both entrances on Presence.Arrive; and a binding on Animate.OnAttached to a view model that swaps Recipes.Float for a looping Recipes.Shake when you flip the switch. Last, a view model that only raises Cue properties, which Animate.Cue picks up: a failed save shakes the field through OnCue={presto:Shake}, a good one shows a toast through DoOnCue={presto:ShowToast} that its own button dismisses, and Cheer throws a {presto:Burst}. The x:Static, binding and cue panels print their XAML and the C# it points at, the {presto:Fade} panel its XAML; Replay re-attaches them all.",
                () => new XamlPage()),
            new GalleryPage("Reorder", "Two drag-to-reorder lists set up entirely in XAML with Reorder.Enabled and Animate.ItemLayout=\"{presto:Reflow}\". Drag a row and the others reflow around it; Alt+Up/Down moves the focused row and Escape cancels a drag. The left list lifts with the default {presto:Reorder}, the right with Intensity=2, which doubles its scale-up and shadow.",
                () => new ReorderPage()),
            new GalleryPage("Motion tokens", "The library recipes read a design system's tokens instead of literals: FadeUp, SlideIn and PopIn take their durations, eases and distances from Recipes.Tokens, so picking the Standard, Expressive or Reduced MotionTokens preset restyles every animation on the stage at once. The Reduced motion switch in the sidebar sets Presto.Defaults.ReducedMotion, so on Replay each recipe plays its reduced form, a short fade, whatever the preset. The preset is put back when you leave the page. The printed code is the settings and the calls that ran.",
                () => new MotionTokensPage()),
            new GalleryPage("Color spaces", "Color tweens along CSS Color 4 paths with k.Color(from, to, space, hue), which expands one tween into keyframes whose eases are slices of its own. Two glows loop a hue cycle: RGB keyframes visibly pulse from bright yellow to dark blue, while an OKLCH full turn at fixed lightness and chroma glows evenly, and the readouts under them show each one's OKLCH L and its contrast with the white text. Below, Next status flips a pill from syncing to warning to error in the space picked: Default fades blue to amber through gray, Oklch goes around the hue wheel and stays saturated. The printed code is the builder that ran. Under reduced motion each glow turns once.",
                () => new ColorSpacesPage()),
            new GalleryPage("Recipe gallery", "Every library recipe on its own tile, grouped by family, with the one-line call that plays it printed beneath: entrances, exits that put their tile back when they end, attention jolts, loops and loading indicators that Play toggles, interactions and a tilt on real buttons through Motion.Hover, Press and Focus, and the Typewriter, CountUp and RollDigits text recipes. Pick a token preset, drag the duration and intensity sliders, or flip Reduced motion in the sidebar to play every reduced form instead. The XAML tab builds a stage from the markup extensions: a fade-up, a pop, a shake, a lifting button, a tilting card and rows that fade out when removed.",
                () => new RecipeGalleryPage()),
            new GalleryPage("Playground", "Every control edits one step of a builder chain over six squares: transforms, duration, an ease by name, a stagger delay and where it spreads from, loop and alternate. The squares replay as you change it, and the code beneath is the C# for exactly that chain, ready to paste.",
                () => new PlaygroundPage()),
            new GalleryPage("Warp studio", "Three lines of Archivo split into outline pieces and bent by the Warp shorthands. Pick any of the seven TextWarpKind values, drag the strength, phase and radius, stagger the warp line by line, loop the phase, or let the pointer drive WarpOrigin. Presets set it all at once: a waving Flag, a Rainbow arc, a Magnifier that follows the pointer, a Whirlpool, a slow Drip, a Star Wars crawl and a Jelly the pointer kicks. The code beneath is the SplitText, TextWarp.SetKind and Animate calls for exactly those settings. Under reduced motion the shorthands hold their identities, so the headline stays straight and the phase runs once instead of looping.",
                () => new WarpStudioPage()),
            new GalleryPage("Ripple grid", "Click any cell and a wave runs out from it across a 16 by 9 grid. Grid staggers do all the work: one sets each cell's delay by its distance from the click, and two more, as ranges inside the Scale and Rotate keyframes, dip and twist the nearest cells hardest, except under reduced motion, where only the color wave runs. Click again mid-wave and it restarts from the new cell.",
                () => new RippleGridPage()),
            new GalleryPage("Submit flow", "A submit button driven by small recipes awaited in turn: it collapses into a circle, spins while a Presto timer stands in for the request, then turns aqua, pops with Recipes.Pulse, draws a tick and throws Recipes.Confetti, or turns coral, shakes with Recipes.Shake and draws a cross, before springing back. Tick \"Fail the next request\" to see the error branch. Under reduced motion the button snaps between shapes and the spinner holds still.",
                () => new SubmitFlowPage()),
            new GalleryPage("Counters", "Four stat tiles counted by Text tweens, each with its own textModifier for currency, thousands or percentages and counting on from the value it shows. Below, an odometer rolls its digit strips with one Y tween whose target digit comes per strip from a function value, staggered from the last digit; tick Mechanical to add a Modifier that snaps each strip to whole digits. New data retargets both, and each tile pops through Animate.OnChanged as its watched value changes. At the bottom, Recipes.RollDigits rolls a readout to a random value, moving only the characters that change.",
                () => new CountersPage()),
            new GalleryPage("Toast stack", "A ToastHost whose item template attaches its entrance and exit, {presto:Slide} recipes on Presence.Arrive and Presence.Exit, and marks its countdown bar with ToastHost.Countdown, which fades instead of shrinking under reduced motion, all from XAML. The page only calls Show with a five-second duration. When the bar runs out, or you press ✕, the toast leaves: the exit plays on a ghost while {presto:Reflow} on Animate.ItemLayout closes up the stack. Hover a toast to hold its countdown, or swipe it away. Press Notify a few times: past MaxCount, four here, the oldest leaves on its own.",
                () => new ToastsPage()),
            new GalleryPage("Form states", "A sign-up form as a state machine: Idle, Validating, Error and Success. The card and badge bind Motion.State to the view model's State and list a MotionState per value in XAML, so each transition plays the entering state and returns whatever it no longer names to rest: a breathing pulse and spinning badge while checking, a shake on error, a spring pop on success, and a gentle float at rest; under reduced motion nothing loops, travels, spins or shakes.",
                () => new FormStatesPage()),
            new GalleryPage("Storyboard", "A looping scene of hops, landing flashes, an equalizer, a turning sun and a swooping comet, all one timeline built paused with Autoplay(false): Play, Restart or drag the slider to seek it, and read CurrentTime, IterationProgress, OnLoop calls and OnUpdate calls per second back live. Change PlaybackEase, FrameRate or PlaybackRate and it rebuilds at the same moment; drop to 6 fps and the updates per second follow. The comet's spring trail is not in the timeline: pause or scrub and it keeps settling onto the comet.",
                () => new StoryboardPage())),
    ];

    private static readonly Dictionary<string, string[]> Features = new()
    {
        [Tags.Shader] = ["Aurora", "Foil cards", "Image effects", "Lantern lake", "Liquid", "Photo viewer", "Shader lab", "Shaders"],
        [Tags.Particles] = ["Arena", "Kinetic poster", "Micro-interactions", "Particle field", "Particle type", "Particles", "Photo viewer",
            "Stickers", "Storefront", "Submit flow", "XAML"],
        [Tags.RenderThread] = ["Activity feed", "Animated text", "Arena", "Aurora", "Card gallery", "Compositor", "Connected",
            "Connected navigation", "Inbox", "Lantern lake", "Layout", "Load-in", "Loaders", "Lottie", "Page transitions", "Particle field",
            "Particle type", "Particles", "Photo viewer", "Recipe gallery", "Ripple", "Shader lab", "Shaders", "States", "Storefront",
            "Stress bench", "Timeline and compositor"],
        [Tags.Touch] = ["Adaptive sheet", "Arena", "Board", "Carousel", "Draggable", "Gestures", "Inbox", "Lantern lake", "Particles",
            "Photo viewer", "Reorder", "Swipe deck", "Type lab"],
        [Tags.Xaml] = ["Activity feed", "Adaptive sheet", "Bloom navigation", "Chat log", "Connected XAML", "Form states", "Frames",
            "Image effects", "Inbox", "Lifecycle", "Load-in", "Lottie", "Micro-interactions", "Popups", "Recipe gallery", "Reorder", "Ripple",
            "Scroll story", "States", "Storefront", "Toast stack", "Visibility", "XAML"],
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
            Group("Reactive values", "Animatable", "Derived values", "Value-driven"),
            Group("XAML & recipes", "Motion tokens", "Recipe gallery", "XAML")),
        Section("UI",
            Group("Data", "Chart morph", "Counters", "Dashboard"),
            Group("Feedback", "Form states", "Loaders", "Micro-interactions", "Ripple", "States", "Submit flow"),
            Group("Gestures", "Board", "Draggable", "Gestures", "Photo viewer", "Reorder", "Swipe deck"),
            Group("Layout", "Card gallery", "Layout", "Storefront"),
            Group("Lists", "Activity feed", "Chat log", "Inbox"),
            Group("Media & text", "Effect shorthands", "Lottie", "Marquee", "Text"),
            Group("Navigation", "Bloom navigation", "Carousel", "Connected", "Connected navigation", "Connected XAML", "Liquid", "Page transitions"),
            Group("Overlays", "Adaptive sheet", "Popups", "Toast stack"),
            Group("Presence", "Lifecycle", "Load-in", "Visibility"),
            Group("Scrolling", "Scroll", "Scroll story")),
        Section("Effects",
            Group("Image & shaders", "Aurora", "Foil cards", "Image effects", "Lantern lake", "Shader lab", "Shaders"),
            Group("Particles & sprites", "Frames", "Particle field", "Particle type", "Particles"),
            Group("Scenes", "Arena", "Parallax", "Ripple grid", "Stickers"),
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
            if (_compact == value) return;
            var starting = _compact is null;
            _compact = value;
            OnPropertyChanged();
            if (!starting)
            {
                if (!value) AtHome = false;
            }
            else if (value && !_startGiven) AtHome = true;
            else CurrentPage = SelectedPage?.Create();
        }
    }

    public bool CanGoBack => _history.Count > 0 || (IsCompact && !AtHome);

    /// <summary>The app-wide motion preference; <c>MainView</c> binds it to <c>Motion.Preference</c>.</summary>
    [ObservableProperty]
    public partial MotionPreference Motion { get; set; } = MotionPreference.Full;

    /// <summary>The OS reduce-motion preference, shown whichever <see cref="Motion"/> is chosen.</summary>
    [ObservableProperty]
    public partial string SystemMotion { get; private set; } = "";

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
        if (_compact is null) return;
        if (_goingBack) IsBack = true;
        else
        {
            IsBack = !IsCompact && oldValue is not null && Order(newValue) < Order(oldValue);
            if (IsCompact && AtHome) _history.Clear();
            else if (oldValue is not null) Remember(oldValue);
        }
        CurrentPage = newValue?.Create();
        AtHome = false;
    }

    partial void OnAtHomeChanged(bool value)
    {
        if (!value) CurrentPage ??= SelectedPage?.Create();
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
            if (IsCompact) AtHome = true;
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
        if (_history.Count == HistoryLimit) _history.RemoveAt(0);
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
        if (VisibleSections.Count > 0) OpenFromNav(VisibleSections[0].Pages[0]);
    }

    /// <summary>Filters the nav by <paramref name="tag"/>; a header chip's click, which in the compact layout goes Home to show the matches.</summary>
    [RelayCommand]
    private void SearchTag(string tag)
    {
        SearchText = tag;
        if (IsCompact) AtHome = true;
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
                    if (!placed.Add(title)) throw new InvalidOperationException($"'{title}' is placed twice.");
                    return byTitle[title] with { Section = section.Name, Group = group.Name, Tags = TagsOf(byTitle[title]) };
                }),
            ])),
        ])).ToArray();
        if (byTitle.Keys.FirstOrDefault(title => !placed.Contains(title)) is { } missing) throw new InvalidOperationException($"'{missing}' is not placed.");
        return result;
    }

    private static string[] TagsOf(GalleryPage page) =>
        [page.Tags[0], .. Tags.Order.Where(tag => tag != page.Tags[0] && Features.TryGetValue(tag, out var titles) && titles.Contains(page.Title))];
}
