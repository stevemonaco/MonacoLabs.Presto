using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>The Follow bindings page's model: a thermostat's target temperature that a needle, glow, bar and badge follow, and a list of rows whose progress keeps changing.</summary>
public sealed partial class ValueDrivenViewModel : ObservableObject
{
    private static readonly (AnimationBuilder Builder, string Code)[] TimingChoices =
    [
        Snippet.Of(Presto.Build().Ease(Springs.Gentle)),
        Snippet.Of(Presto.Build().Ease(Springs.Snappy)),
        Snippet.Of(Presto.Build().Ease(Springs.Bouncy)),
        Snippet.Of(Presto.Build().Ease(Springs.Stiff)),
        Snippet.Of(Presto.Build().Duration(600).Ease(Eases.OutQuint)),
    ];

    private const double TrackWidth = 220;

    private int _built;

    public ValueDrivenViewModel() => Rows = NewRows();

    #region snippet ValueDrivenModel
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DialAngle), nameof(Glow), nameof(Power), nameof(PowerWidth), nameof(BadgeMargin))]
    public partial double Target { get; set; } = 21;

    public double DialAngle => Share * 270 - 135;

    public IBrush Glow => new ImmutableSolidColorBrush(HsvColor.ToRgb(205 - Share * 190, .55, .9));

    public double Power => Share * 100;

    public double PowerWidth => Share * TrackWidth;

    public Thickness BadgeMargin => new(Share * TrackWidth, 0, 0, 0);

    private double Share => (Target - 10) / 20;
    #endregion

    public IReadOnlyList<string> Timings { get; } = ["Gentle", "Snappy", "Bouncy", "Stiff", "600 ms outQuint"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Timing), nameof(ModelCode))]
    public partial int TimingIndex { get; set; }

    public AnimationBuilder Timing => TimingChoices[TimingIndex].Builder;

    public string ModelCode => $"{Snippets.ValueDrivenModel}\n\npublic AnimationBuilder Timing => {TimingChoices[TimingIndex].Code};";

    [ObservableProperty]
    public partial IReadOnlyList<ValueDrivenRow> Rows { get; set; }

    /// <summary>Moves about a third of the rows to new progress values.</summary>
    public void Step()
    {
        foreach (var row in Rows)
        {
            if (Random.Shared.NextDouble() < .3)
                row.Progress = Random.Shared.Next(0, 101);
        }
    }

    [RelayCommand]
    private void Lower() => Target = Math.Max(10, Target - 1);

    [RelayCommand]
    private void Raise() => Target = Math.Min(30, Target + 1);

    [RelayCommand]
    private void Randomize() => Target = Random.Shared.Next(20, 61) / 2.0;

    [RelayCommand]
    private void Shuffle() => Rows = [.. Rows.OrderBy(_ => Random.Shared.Next())];

    [RelayCommand]
    private void Replace() => Rows = NewRows();

    private ValueDrivenRow[] NewRows() =>
        [.. Enumerable.Range(0, 200).Select(_ => new ValueDrivenRow($"Job {++_built}", Random.Shared.Next(0, 101)))];
}
