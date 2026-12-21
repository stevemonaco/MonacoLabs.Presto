using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Text;
using static MonacoLabs.Presto.PrestoKeys;

namespace PrestoGallery.Showcase.Pages;

public partial class KineticPosterPage : ShowcasePage
{
    private static readonly TimelineLabel Ink = new("ink"), Numeral = new("count"), Bend = new("bend"), Break = new("break"), Dust = new("dust"), Melt = new("melt");

    private static readonly (TimelineLabel Label, string Caption)[] Acts =
    [
        (Ink, "Ink: Recipes.WriteIn, held"),
        (Numeral, "Count: Recipes.MorphGlyphs, held"),
        (Bend, "Bend: TextWarpKind.Twist and Wave"),
        (Break, "Break: Recipes.Shatter, held, driven forth and back"),
        (Dust, "Dust: Recipes.Disintegrate and Assemble, played, so a scrub shows the word whole or gone"),
        (Melt, "Melt: Distort over the whole poster"),
    ];

    public KineticPosterPage() => InitializeComponent();

    protected override void OnAttached() => AfterFirstArrange(Poster, Build);

    private void Build()
    {
        #region snippet KineticPosterTimeline
        var outlines = new SplitTextParams { Words = null, Chars = new SplitPieceParams(), Outlines = true };
        PrestoAvalonia.SplitText(TheLine, outlines);
        PrestoAvalonia.SplitText(Bends, outlines);
        TextWarp.SetKind(TheLine, TextWarpKind.Twist);
        TextWarp.SetKind(Bends, TextWarpKind.Wave);

        const double shatterTime = 750, disintegrateTime = 1300, assembleTime = 1100;
        var shatter = Recipes.Shatter(Breaks, distance: 140, seed: 5, duration: shatterTime, hold: true);

        var timeline = Presto.CreateTimeline()
            .Label(Ink, 0)
            .Sync(Recipes.WriteIn(Signal, duration: 1100, ease: Eases.InOutSine, step: 150, hold: true), Ink)
            .Label(Numeral, 2400)
            .Add(Eight, Recipes.Fade(), Numeral)
            .Sync(Recipes.MorphGlyphs(Eight, "&", hold: true), Numeral + 700)
            // A block holds one text effect at a time, so the & swaps for a copy of itself that becomes the B.
            .Add(Eight, b => b.Opacity(0).Duration(1), Numeral + 1600)
            .Add(Count, b => b.Opacity(from: 0, to: 1).Duration(1), Numeral + 1600)
            .Sync(Recipes.MorphGlyphs(Count, "B", hold: true), Numeral + 1650)
            .Label(Bend, 5000)
            .Add(TheLine, Recipes.Fade(), Bend)
            .Add(TheLine, b => b.Property(Warp, TweenValue.FromTo(2.4, 0)).Duration(1500).Ease(Eases.OutBack()), Bend)
            .Add(Bends, Recipes.Fade(), Bend + 900)
            .Add(Bends, b => b.Property(Warp, TweenValue.FromTo(.5, 0)).Property(WarpPhase, TweenValue.FromTo(0, 4 * Math.PI))
                .Property(WarpRadius, TweenValue.FromTo(120, 320)).Duration(1800).Ease(Eases.OutSine), Bend + 900)
            .Label(Break, 7700)
            .Add(Breaks, Recipes.Fade(), Break)
            .Sync(shatter, Break + 600)
            // The print keeps the line, so the shatter is driven back to its start at its own pace.
            .Add(shatter, b => b.Property("CurrentTime", TweenValue.FromTo(shatter.Duration, 0)).Duration(shatterTime).Ease(Eases.OutQuad), Break + 1500)
            .Label(Dust, 10000)
            .Add(Noise, Recipes.Fade(), Dust)
            .AddEffect(() => Recipes.Disintegrate(Noise, duration: disintegrateTime), Dust + 550, duration: disintegrateTime)
            .AddEffect(() => Recipes.Assemble(Noise, duration: assembleTime), Dust + (550 + disintegrateTime), duration: assembleTime)
            .Label(Melt, 13000)
            .Add(Sheet, b => b.Property("Turbulence", k => k.To(40, ease: Eases.OutSine).To(0, ease: Eases.InOutSine)).Duration(2000), Melt)
            // Fractal noise does not repeat, so the phase flows forth and back instead of jumping on its loop.
            .Add(Sheet, b => b.Property("TurbulencePhase", TweenValue.FromTo(0, 1.5)).Duration(1000).Ease(Eases.InOutSine).Loop(1).Alternate(), Melt);

        // Unlike OnUpdate, the progress value also moves when a seek lands on 0.
        timeline.ProgressValue.Changed += _ => Caption.Text = Acts.Last(act => timeline.Labels[act.Label.Name] <= timeline.IterationCurrentTime).Caption;
        // A tween renders nothing before it starts, so one pass to the end and back hides every line before the first frame.
        timeline.Pause().Seek(timeline.Duration).Seek(0).Play();
        Bar.Timer = timeline;
        #endregion
    }

    private void SeekAct(object? sender, RoutedEventArgs e)
    {
        if (Bar.Timer is not Timeline timeline || sender is not Button { Tag: string act }) return;
        timeline.Seek(timeline.Labels[act]);
        Bar.Refresh();
    }

    private void Print(object? sender, RoutedEventArgs e)
    {
        Controls.IsVisible = false;
        // Hiding the button drops the focus, and without it Escape does not reach the page.
        Stage.Focus();
    }

    private void StagePressed(object? sender, PointerPressedEventArgs e) => Controls.IsVisible = true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Escape || Controls.IsVisible) return;
        Controls.IsVisible = true;
        e.Handled = true;
    }
}
