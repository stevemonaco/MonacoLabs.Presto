using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

/// <summary>Two <see cref="MorphSurface"/>s: a pill at the top of a phone that unlocks it, plays, counts, rings and uploads, and a button that opens into a form.</summary>
public partial class IslandPage : ShowcasePage
{
    private const double Countdown = 60;
    private const double SongLength = 214;

    public static readonly StyledProperty<bool> IsPlayingProperty = AvaloniaProperty.Register<IslandPage, bool>(nameof(IsPlaying), true);
    public static readonly StyledProperty<double> PlayedProperty = AvaloniaProperty.Register<IslandPage, double>(nameof(Played));
    public static readonly StyledProperty<string> ElapsedProperty = AvaloniaProperty.Register<IslandPage, string>(nameof(Elapsed), "");

    public static readonly IBrush Glossy = new ImmutableSolidColorBrush(Colors.Black);
    public static readonly IBrush Cover = Palette.HueGradient(20).ToImmutable();

    public static readonly AnimationBuilder Drain = Presto.Build().Draw(from: "0 1", to: "0 0").Duration(Countdown * 1000).Ease(Eases.None);

    public static readonly AnimationBuilder CountDown = Presto.Build()
        .Text(from: Countdown, to: 0, textModifier: left => Clocked(Math.Ceiling(left))).Duration(Countdown * 1000).Ease(Eases.None);

    public static readonly AnimationBuilder CountUp = Presto.Build()
        .Text(from: 0, to: 3600, textModifier: Clocked).Duration(3_600_000).Ease(Eases.None);

    public static readonly AnimationBuilder Send = Presto.Build().Property(RangeBase.ValueProperty, from: 0, to: 100).Duration(2400).Ease(Eases.InOutSine);

    public static readonly AnimationBuilder Scan = Presto.Build()
        .Draw(from: "0 0", to: "0 1").Opacity(k => k.To(1, duration: 1000).To(0, duration: 160)).Duration(700).Ease(Eases.OutCubic)
        .WhenReduced(still => still.Opacity(from: 1, to: 0).Delay(1000).Duration(160));

    public static readonly AnimationBuilder Unlocked = Tick.Delay(1080);

    public static readonly AnimationBuilder Ring = Presto.Build()
        .Scale(from: 1, to: 1.7).Opacity(from: .55, to: 0).Duration(1100).Ease(Eases.OutCubic).Loop().WhenReduced(still => still.Opacity(0).Duration(0).Loop(false));

    // How long the automatic run holds each state, in its order.
    private static readonly (string State, double Hold)[] Run =
    [
        ("Idle", 1100), ("Unlock", 2100), ("Track", 2200), ("Player", 3600), ("Timer", 2400), ("Call", 2800), ("Talking", 2600), ("Upload", 2900), ("Sent", 1500),
    ];

    // What a state turns into by itself, also when it was chosen.
    private static readonly Dictionary<string, string> Outcomes = new() { ["Unlock"] = "Idle", ["Upload"] = "Sent", ["Sent"] = "Idle" };

    private Timer? _song;
    private Timer? _next;
    private string _state = "";

    public IslandPage()
    {
        InitializeComponent();
        HowCode.Xaml = string.Join("\n\n", Snippets.IslandSurface, Snippets.IslandPlayers, Snippets.IslandInvite, Snippets.IslandForm);
        HowCode.CSharp = string.Join("\n\n", Snippets.IslandBecome, Snippets.IslandFocus);
    }

    public static AnimationBuilder Tick => Presto.Build().Draw(from: "0 0", to: "0 1").Opacity(from: 0, to: 1).Duration(320).Ease(Eases.OutCubic)
        .WhenReduced(still => still.Opacity(from: 0, to: 1).Duration(160));

    public bool IsPlaying
    {
        get => GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    /// <summary>How much of the song has played, 0 to 100.</summary>
    public double Played
    {
        get => GetValue(PlayedProperty);
        set => SetValue(PlayedProperty, value);
    }

    /// <summary>How much of the song has played, as a clock shows it.</summary>
    public string Elapsed
    {
        get => GetValue(ElapsedProperty);
        set => SetValue(ElapsedProperty, value);
    }

    protected override void OnAttached()
    {
        IsPlaying = true;
        _song = Presto.CreateTimer(new() { Duration = SongLength * 1000, Loop = true, FrameRate = 4, OnUpdate = song => ShowPosition(song.IterationProgress) });
        _song.IterationProgress = .38;
        _state = "";
        AutoBox.IsChecked = true;
        Show("Idle");
        Become(Invite, "InviteButton");
    }

    private static string Clocked(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    private void ShowPosition(double progress) => (Played, Elapsed) = (progress * 100, Clocked(progress * SongLength));

    #region snippet IslandBecome
    // Each template says on its root what the surface becomes; changing the content is all there is to do.
    private void Become(MorphSurface surface, string template) => surface.Content = ((IDataTemplate)Resources[template]!).Build(null);
    #endregion

    private void Show(string state)
    {
        if (state != _state)
        {
            _state = state;
            Become(Island, state);
            var large = state is "Unlock" or "Player" or "Call";
            var down = state == "Player" ? 124 : large ? 40 : 0;
            Scope.Execute(_ => Clock.Animate(b => b.Y(down).Scale(large ? .92 : 1).Opacity(large ? .5 : 1).Ease(Eases.Spring(bounce: .1, duration: 600))
                .WhenReduced(still => still.Opacity(large ? .5 : 1).Duration(200))));
        }
        Schedule();
    }

    private void Schedule()
    {
        _next?.Cancel();
        _next = null;
        var at = Array.FindIndex(Run, step => step.State == _state);
        var next = AutoBox.IsChecked == true ? Run[(at + 1) % Run.Length].State : Outcomes.GetValueOrDefault(_state);
        if (next is not null)
            _next = Scope.Execute(_ => Presto.CreateTimer(new() { Duration = Run[at].Hold, OnComplete = _ => Show(next) }));
    }

    private void Choose(string state)
    {
        AutoBox.IsChecked = false;
        Show(state);
    }

    private void StateClicked(object? sender, RoutedEventArgs e) => Choose((string)((Button)sender!).Content!);

    // The player opens and closes under a tap, as on a phone, but not one on its own button.
    private void IslandTapped(object? sender, TappedEventArgs e)
    {
        if (_state is "Track" or "Player" && (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null)
            Choose(_state == "Track" ? "Player" : "Track");
    }

    private void PlayPauseClicked(object? sender, RoutedEventArgs e)
    {
        AutoBox.IsChecked = false;
        IsPlaying = !IsPlaying;
        if (IsPlaying)
            _song!.Resume();
        else
            _song!.Pause();
    }

    private void AcceptCall(object? sender, RoutedEventArgs e) => Choose("Talking");

    private void EndCall(object? sender, RoutedEventArgs e) => Choose("Idle");

    private void AutoChanged(object? sender, RoutedEventArgs e)
    {
        if (_state.Length > 0)
            Schedule();
    }

    #region snippet IslandFocus
    private void OpenForm(object? sender, RoutedEventArgs e) => Turn("InviteForm");

    private void CloseForm(object? sender, RoutedEventArgs e) => Turn("InviteButton");

    private void InviteKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Invite.Content is Button)
            return;
        Turn("InviteButton");
        e.Handled = true;
    }

    // The new content is in the tree at once, so the focus moves with it instead of being lost with the old one.
    private void Turn(string template)
    {
        Become(Invite, template);
        ((Control)Invite.Content!).GetSelfAndLogicalDescendants().OfType<InputElement>().First(element => element.Focusable).Focus();
    }
    #endregion
}
