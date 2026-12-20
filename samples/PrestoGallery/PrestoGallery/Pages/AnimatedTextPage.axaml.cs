using System.Diagnostics;
using System.Globalization;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Text;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

public partial class AnimatedTextPage : ShowcasePage
{
    private const int CostFrames = 60;

    #region snippet AnimatedTextMotions
    private static readonly AnimationBuilder Wave = Presto.Build()
        .Y(TweenValue.Keyframes(0, -5, 0, -5, 0, -5, 0, -5, 0, -5, 0, -5, 0))
        .Delay(TextSplitter.StaggerByLine(lineStep: 60, pieceStep: 30))
        .Duration(7200).Ease(Eases.InOutSine)
        .WhenReduced(reduced => reduced.Opacity(from: .4).Duration(900).Ease(Eases.OutQuad));

    private static readonly AnimationBuilder Reveal = Recipes.CharCascade();
    #endregion

    private TextSplitter? _split;
    private AnimationBuilder _motion = Wave;
    private bool _onGlyphs;
    private double _spent;
    private int _frames;

    public AnimatedTextPage()
    {
        InitializeComponent();
        Code.CSharp = $"{Snippets.AnimatedTextMotions}\n\n{Snippets.AnimatedTextSplit}\n\n{Snippets.AnimatedTextPlay}";
    }

    /// <summary>The animation started last, on either side; null until one is.</summary>
    public ThreadedAnimation? Playing { get; private set; }

    private bool IsPlaying => Playing is { UIThread.Completed: false } or { Compositor.Completed: false };

    protected override void OnAttached()
    {
        Playing = null;
        // Ticks before the motions, which are created later; a Loaded job runs once the frame has been drawn and committed.
        Presto.CreateTimer(new()
        {
            OnUpdate = _ =>
            {
                var started = Stopwatch.GetTimestamp();
                Dispatcher.UIThread.Post(() => CountFrame(Stopwatch.GetElapsedTime(started)), DispatcherPriority.Loaded);
            },
        });

        #region snippet AnimatedTextSplit
        _split = PrestoAvalonia.SplitText(SplitParagraph, new() { Words = null, Chars = new() });
        #endregion
    }

    private void Play(AnimationBuilder motion, bool onGlyphs) => Scope.Execute(_ =>
    {
        Playing?.Revert();
        (_motion, _onGlyphs, _spent, _frames) = (motion, onGlyphs, 0, 0);
        var thread = onGlyphs && RenderThread.IsChecked == true ? AnimationThread.Compositor : AnimationThread.UIThread;
        #region snippet AnimatedTextPlay
        object pieces = onGlyphs ? GlyphParagraph.Glyphs : _split!.Chars;
        Playing = PrestoAvalonia.Animate(pieces, motion, thread);
        #endregion
    });

    private void CountFrame(TimeSpan frame)
    {
        if (!IsPlaying) return;
        _spent += frame.TotalMilliseconds;
        if (++_frames < CostFrames) return;
        (_onGlyphs ? GlyphCost : SplitCost).Text = string.Create(
            CultureInfo.InvariantCulture, $"UI thread {_spent / _frames:0.00} ms a frame{(Playing!.OnCompositor ? ", playing on the render thread" : "")}");
        (_spent, _frames) = (0, 0);
    }

    private void PlayGlyphWave(object? sender, RoutedEventArgs e) => Play(Wave, onGlyphs: true);

    private void PlayGlyphReveal(object? sender, RoutedEventArgs e) => Play(Reveal, onGlyphs: true);

    private void PlaySplitWave(object? sender, RoutedEventArgs e) => Play(Wave, onGlyphs: false);

    private void PlaySplitReveal(object? sender, RoutedEventArgs e) => Play(Reveal, onGlyphs: false);

    private void RenderThreadChanged(object? sender, RoutedEventArgs e)
    {
        if (_onGlyphs && IsPlaying) Play(_motion, onGlyphs: true);
    }

    private void Freeze(object? sender, RoutedEventArgs e) => UiThread.Freeze(TimeSpan.FromSeconds(2));
}
