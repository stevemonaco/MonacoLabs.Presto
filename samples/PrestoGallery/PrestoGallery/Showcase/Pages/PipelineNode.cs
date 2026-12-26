using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Prebuilt;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A job as drawn on the Pipeline page: a card with its name, its status in words, and a ring that fills while it works.</summary>
public sealed class PipelineNode : Border
{
    private readonly PipelineJob _job;
    private readonly TextBlock _text = new() { FontSize = 11, Foreground = Palette.InkDim };
    private readonly Ellipse _track = new() { Stroke = Palette.Border, StrokeThickness = 2 };

    public PipelineNode(PipelineJob job)
    {
        _job = job;
        Width = 118;
        Height = 54;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Padding = new Thickness(10, 0);
        CornerRadius = new CornerRadius(12);
        BorderThickness = new Thickness(1.5);
        BorderBrush = Palette.Border;
        Background = Palette.SurfaceHigh;
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Panel
                {
                    Width = 20,
                    Height = 20,
                    Children = { _track, Ring, Mark },
                },
                new StackPanel
                {
                    Children = { new TextBlock { Text = job.Name, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Palette.Ink }, _text },
                },
            },
        };
        Status = PipelineStatus.Waiting;
    }

    /// <summary>The share of the work that is done, from the top of the circle; <c>Draw</c> fills it.</summary>
    public Path Ring { get; } = new() { Data = Geometry.Parse("M10,1 A9,9 0 0 1 10,19 A9,9 0 0 1 10,1"), Stroke = Palette.Amber, StrokeThickness = 2 };

    /// <summary>The check or cross of a job that is done.</summary>
    public Path Mark { get; } = new() { StrokeThickness = 2.4, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };

    public PipelineStatus Status
    {
        get;
        set
        {
            field = value;
            Ring.IsVisible = value == PipelineStatus.Running;
            Mark.IsVisible = value is PipelineStatus.Passed or PipelineStatus.Failed;
            _track.IsVisible = !Mark.IsVisible;
            Mark.Data = value == PipelineStatus.Failed ? Draws.Cross : Draws.Check;
            Mark.Stroke = value == PipelineStatus.Failed ? Palette.Coral : Palette.Aqua;
            _text.Text = value == PipelineStatus.Passed ? string.Create(CultureInfo.CurrentCulture, $"{_job.Work / 1000:0.0} s") : value.ToString();
        }
    }
}
