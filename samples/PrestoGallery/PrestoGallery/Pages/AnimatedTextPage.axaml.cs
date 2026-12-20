using System.Diagnostics;
using System.Globalization;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;
using PrestoGallery.Showcase;
using Timer = MonacoLabs.Presto.Timer;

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
    private Func<AnimatedText, ThreadedAnimation>? _glyphEffect;
    private Func<TextSplitter, Timer>? _splitEffect;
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
        Scope.Add(_ => RemoveEffects);
    }

    private void Play(AnimationBuilder motion, bool onGlyphs) => Scope.Execute(_ =>
    {
        RemoveEffects();
        (_motion, _onGlyphs, _spent, _frames) = (motion, onGlyphs, 0, 0);
        var thread = onGlyphs && RenderThread.IsChecked == true ? AnimationThread.Compositor : AnimationThread.UIThread;
        #region snippet AnimatedTextPlay
        // An effect runs again over the pieces a resize makes, carrying on from where the last run had got.
        if (onGlyphs) GlyphParagraph.AddEffect(_glyphEffect = text => Playing = PrestoAvalonia.Animate(text.Glyphs, motion, thread));
        else _split!.AddEffect(_splitEffect = split => (Playing = PrestoAvalonia.Animate(split.Chars, motion, thread)).UIThread!);
        #endregion
    });

    private void RemoveEffects()
    {
        if (_glyphEffect is not null) GlyphParagraph.RemoveEffect(_glyphEffect);
        if (_splitEffect is not null) _split?.RemoveEffect(_splitEffect);
        (_glyphEffect, _splitEffect) = (null, null);
    }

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
