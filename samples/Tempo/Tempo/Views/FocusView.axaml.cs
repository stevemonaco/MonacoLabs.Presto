using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using MonacoLabs.Presto;
using Tempo.Motion;

namespace Tempo.Views;

public partial class FocusView : UserControl
{
    private const double ShortDial = 140;
    private const double ShortSpacing = 8;

    private readonly Thickness _margin;
    private readonly double _spacing;
    private readonly double _summaryHeight;
    private bool _short;

    public FocusView()
    {
        InitializeComponent();
        (_margin, _spacing, _summaryHeight) = (Rows.Margin, Rows.RowSpacing, SummaryRow.MinHeight);
    }

    // In measure rather than on SizeChanged, so the intro's ring flight lands on the final size. The dial takes the height
    // the other rows leave; it is set once per pass, since changing it twice re-invalidates the measure every pass.
    protected override Size MeasureOverride(Size availableSize)
    {
        var size = Math.Min(300, availableSize.Width - 48);
        if (!double.IsInfinity(availableSize.Height))
        {
            var row = new Size(availableSize.Width, double.PositiveInfinity);
            Mode.Measure(row);
            ControlRow.Measure(row);
            SummaryRow.Measure(row);
            var gaps = Rows.RowDefinitions.Count - 1;
            // Always the normal arrangement's dial, so the choice does not flip with the arrangement it makes.
            var stacked = availableSize.Height - _margin.Top - _margin.Bottom - _spacing * gaps - (Mode.DesiredSize.Height - Mode.Margin.Top - Mode.Margin.Bottom)
                - ControlRow.DesiredSize.Height - Math.Max(_summaryHeight, SummaryRow.DesiredSize.Height);
            if (stacked < ShortDial != _short)
                Rearrange(!_short);
            if (_short)
            {
                SummaryRow.Measure(row);
                stacked = availableSize.Height - ShortSpacing * gaps - ControlRow.DesiredSize.Height - SummaryRow.DesiredSize.Height;
            }
            size = Math.Min(size, stacked);
        }
        Dial.Width = Dial.Height = Math.Max(0, size);
        if (_short)
            Mode.Margin = new Thickness(0, 0, 0, Dial.Height * 103 / 300);
        return base.MeasureOverride(availableSize);
    }

    // Short, the mode label sits in the ring above the digits, mirroring the task title's 103 below them in the 300 DIP layout.
    private void Rearrange(bool isShort)
    {
        _short = isShort;
        Rows.Margin = isShort ? default : _margin;
        Rows.RowSpacing = isShort ? ShortSpacing : _spacing;
        SummaryRow.MinHeight = isShort ? 0 : _summaryHeight;
        ((Panel)Mode.Parent!).Children.Remove(Mode);
        if (isShort)
        {
            Mode.VerticalAlignment = VerticalAlignment.Center;
            Dial.Children.Add(Mode);
        }
        else
        {
            Mode.ClearValue(MarginProperty);
            Mode.ClearValue(VerticalAlignmentProperty);
            Rows.Children.Insert(0, Mode);
        }
    }

    // Code-only: Animate.OnTapped plays on the tapped element, and the glyph and its ring are not the button.
    private void SkipClicked(object? sender, RoutedEventArgs e)
    {
        SkipGlyph.Animate(TempoMotion.SkipForward);
        SkipSweep.Animate(TempoMotion.SkipSweep);
    }

    private void AbandonConfirmed(object? sender, EventArgs e)
    {
        StopGlyph.Animate(TempoMotion.AbandonCross);
        AbandonRing.Animate(TempoMotion.AbandonCollapse);
    }

    private void AbandonLetGo(object? sender, EventArgs e) => AbandonHold.Animate(TempoMotion.AbandonShake);
}
