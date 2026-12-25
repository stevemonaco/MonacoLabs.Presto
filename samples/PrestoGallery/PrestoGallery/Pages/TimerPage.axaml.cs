using System.Globalization;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Pages;

/// <summary>A stopwatch drawn by a timer's callbacks alone: OnUpdate sweeps the ring and writes the time, OnLoop lights a pip.</summary>
public partial class TimerPage : ShowcasePage
{
    private const int PipCount = 8;

    private int _loops;
    private Timer? _timer;

    public TimerPage()
    {
        InitializeComponent();
        for (var i = 0; i < PipCount; i++)
            Pips.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = Palette.SurfaceHigh });
        TimerCode.Code = Snippets.TimerCreate;
    }

    protected override void OnAttached()
    {
        #region snippet TimerCreate
        _timer = Presto.CreateTimer(new()
        {
            Duration = 1000,
            Loop = true,
            FrameRate = FrameRateSlider.Value,
            OnUpdate = timer =>
            {
                CurrentTimeText.Text = timer.CurrentTime.ToString("0", CultureInfo.InvariantCulture);
                Sweep.SweepAngle = 360 * timer.IterationProgress;
            },
            OnLoop = _ => ShowLoops(++_loops),
        });
        #endregion
    }

    private void ShowLoops(int loops)
    {
        LoopsText.Text = loops.ToString(CultureInfo.InvariantCulture);
        var lit = loops == 0 ? 0 : ((loops - 1) % PipCount) + 1;
        for (var i = 0; i < PipCount; i++)
            ((Ellipse)Pips.Children[i]).Fill = i < lit ? Palette.Aqua : Palette.SurfaceHigh;
    }

    private void Play(object? sender, RoutedEventArgs e) => _timer?.Play();

    private void Pause(object? sender, RoutedEventArgs e) => _timer?.Pause();

    private void Restart(object? sender, RoutedEventArgs e)
    {
        ShowLoops(_loops = 0);
        _timer?.Restart();
    }

    private void FrameRateChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_timer is not null)
            _timer.Fps = e.NewValue;
    }
}
