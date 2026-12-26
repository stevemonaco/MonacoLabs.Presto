using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase;

/// <summary>Five bars that bounce each to a beat of its own while <see cref="IsPlaying"/>, and otherwise, or under reduced motion, stand still.</summary>
public sealed class Equalizer : StackPanel
{
    public static readonly StyledProperty<bool> IsPlayingProperty = AvaloniaProperty.Register<Equalizer, bool>(nameof(IsPlaying), true);

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<Equalizer, IBrush?>(nameof(Fill));

    private static readonly double[] Low = [.35, .2, .3, .15, .4];
    private static readonly double[] Beats = [380, 290, 440, 330, 410];

    private readonly List<Animation> _bounces = [];

    public Equalizer()
    {
        (Orientation, Spacing) = (Orientation.Horizontal, 2);
        for (var i = 0; i < Low.Length; i++)
        {
            var bar = new Border { Width = 3, CornerRadius = new(1.5) };
            Presto.Set(bar, new AnimationParams { ["ScaleY"] = Low[i] });
            Children.Add(bar);
        }
    }

    public bool IsPlaying
    {
        get => GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Play();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FillProperty)
        {
            foreach (var bar in Children)
                ((Border)bar).Background = Fill;
        }
        else if (change.Property == IsPlayingProperty)
        {
            Stop();
            if (TopLevel.GetTopLevel(this) is not null)
                Play();
        }
    }

    private void Play()
    {
        if (Presto.Defaults.ReducedMotion)
            return;
        for (var i = 0; i < Children.Count; i++)
        {
            var low = Low[i];
            _bounces.Add(IsPlaying
                ? Children[i].Animate(b => b.ScaleY(from: low, to: 1).Duration(Beats[i]).Ease(Eases.InOutSine).Alternate().Loop())
                : Children[i].Animate(b => b.ScaleY(low).Duration(200)));
        }
    }

    private void Stop()
    {
        foreach (var bounce in _bounces)
            bounce.Cancel();
        _bounces.Clear();
    }
}
