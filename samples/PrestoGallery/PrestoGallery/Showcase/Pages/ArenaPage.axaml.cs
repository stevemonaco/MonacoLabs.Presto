using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Values;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A board of turrets and targets that pans and zooms, with its <see cref="CompositorCanvas"/>es inside it, so every shot is
/// placed in board coordinates. A shot is one timeline: aim, a weapon, and the impact.
/// </summary>
public partial class ArenaPage : ShowcasePage
{
    private const double MuzzleReach = 40;
    private const double ShellSpeed = 0.9;
    private const double FlameSpeed = 0.9;
    private const double MissileSpeed = 0.5;
    private const double TracerSpeed = 1.1;

    #region snippet ArenaEmitters
    private static readonly EmitterParams Shell = new()
    {
        Burst = 1, Speed = (ShellSpeed, ShellSpeed), Spread = 0,
        Size = new(5, 5), Opacity = new(1, 1), Colors = [Palette.Amber.Color.ToPresto()], Shape = ParticleShape.Streak,
    };

    private static readonly EmitterParams MuzzlePuff = new()
    {
        Burst = 10, Lifetime = (250, 500), Speed = (0.03, 0.2), Spread = 25, Drag = 5,
        Size = new(4, 14), Opacity = new(.6, 0), Colors = [Palette.AccentPale.Color.ToPresto()],
    };

    private static readonly EmitterParams Flame = new()
    {
        Rate = 220, Speed = (FlameSpeed, FlameSpeed * 1.15), Spread = 5, Area = (10, 10),
        Size = ParticleCurve.Through((0, 24), (.5, 56, Eases.OutQuad), (1, 24)), Opacity = new(.3, .16),
        ColorOverLife = new(
            (0, PrestoColor.Parse("#FFFBEA")), (.12, PrestoColor.Parse("#FFC23A")), (.3, PrestoColor.Parse("#FF7A1E")),
            (.55, PrestoColor.Parse("#D8301A")), (1, PrestoColor.Parse("#7A140A00"))),
        Shape = ParticleShape.Glow() with { Blend = Blend.Add },
    };

    private static readonly EmitterParams Debris = new()
    {
        Burst = 16, Lifetime = (400, 800), Speed = (0.1, 0.5), Spread = 180, Drag = 5, Spin = (-0.6, 0.6),
        Size = new(9, 4), Colors = [Palette.Coral.Color.ToPresto(), Palette.InkDim.Color.ToPresto()], Shape = ParticleShape.RoundedRect(2),
    };

    private static readonly EmitterParams Smoke = new()
    {
        Burst = 18, Lifetime = (900, 1600), Speed = (0.01, 0.09), Spread = 180, Drag = 2, Area = (24, 24),
        Size = new(14, 46), Opacity = new(.35, 0), Colors = [Palette.InkDim.Color.ToPresto(), Palette.Border.Color.ToPresto()],
    };

    private static readonly EmitterParams MissileSmoke = new()
    {
        Rate = 110, Lifetime = (400, 700), Speed = (0, 0.015), Spread = 180,
        Size = new(5, 16), Opacity = new(.45, 0), Colors = [Palette.InkDim.Color.ToPresto()],
    };

    private static readonly EmitterParams TracerLine = new()
    {
        Rate = 600, Lifetime = (90, 90), Speed = (0, 0), Size = new(3, 1), Colors = [Palette.Amber.Color.ToPresto()],
    };

    private static readonly EmitterParams Dust = new()
    {
        Burst = 5, Lifetime = (200, 400), Speed = (0.03, 0.14), Spread = 180, Drag = 3,
        Size = new(5, 12), Opacity = new(.6, 0), Colors = [Palette.Amber.Color.ToPresto(), Palette.InkDim.Color.ToPresto()],
    };

    private static readonly EmitterParams Sparks = new()
    {
        Rate = 240, Lifetime = (300, 700), Speed = (0.03, 0.16), Spread = 180, Gravity = 0.0004, Area = (96, 36),
        Size = new(4, 1), Colors = [Palette.Amber.Color.ToPresto(), Palette.Coral.Color.ToPresto()], Shape = ParticleShape.Streak,
    };
    #endregion

    private IPointer? _dragging;
    private Point _grip;
    private ParticleEffect? _sparks;

    public ArenaPage()
    {
        InitializeComponent();
        HowCode.Code = $"{Snippets.ArenaTransform}\n\n{Snippets.ArenaFire}\n\n{Snippets.ArenaShell}\n\n{Snippets.ArenaFlamer}\n\n{Snippets.ArenaLaser}\n\n{Snippets.ArenaBeam}\n\n{Snippets.ArenaMissiles}\n\n{Snippets.ArenaTracer}\n\n{Snippets.ArenaSparks}\n\n{Snippets.ArenaExplosion}\n\n{Snippets.ArenaEmitters}";
    }

    protected override void OnAttached()
    {
        #region snippet ArenaTransform
        Board.CreateTransformable(new() { PanAtRest = true, DoubleTapScale = null });
        #endregion
    }

    // The board captures the pointer to pan, so no target sees a tap of its own.
    private void BoardTapped(object? sender, TappedEventArgs e)
    {
        var at = e.GetPosition(Targets);
        if (Targets.Children.FirstOrDefault(target => target.Bounds.Inflate(8).Contains(at)) is { } hit) Fire(hit);
    }

    #region snippet ArenaSparks
    // Moved by hand, since a Draggable measures in window units and would outrun the pointer on a zoomed board.
    private void CardPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_dragging is not null || !e.GetCurrentPoint(Card).Properties.IsLeftButtonPressed) return;
        // Handled, so the board does not pan, and the page around it must not scroll either.
        e.Handled = true;
        e.PreventGestureRecognition();
        e.Pointer.Capture(Card);
        _dragging = e.Pointer;
        _grip = e.GetPosition(Card);
        if (!Presto.Defaults.ReducedMotion) _sparks = Effects.Emit(Sparks, Card.Bounds.Center);
    }

    private void CardMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != _dragging) return;
        var corner = e.GetPosition(Board) - _grip;
        Canvas.SetLeft(Card, corner.X);
        Canvas.SetTop(Card, corner.Y);
        _sparks?.MoveTo(new Rect(corner, Card.Bounds.Size).Center);
    }

    private void CardReleased(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer != _dragging) return;
        _dragging = null;
        _sparks?.Stop();
        _sparks = null;
    }
    #endregion

    // A tap on the card would otherwise fire at a target beneath it.
    private void CardTapped(object? sender, TappedEventArgs e) => e.Handled = true;

    #region snippet ArenaFire
    private void Fire(Control target) => Scope.Execute(_ =>
    {
        var turret = Turrets.Children.Cast<Turret>().MinBy(turret => Point.Distance(turret.Bounds.Center, target.Bounds.Center))!;
        if (Presto.Defaults.ReducedMotion)
        {
            // Emit ignores reduced motion, so the page checks it: the turret and then its target blink, and nothing flies.
            Presto.Animate(new[] { turret, target }, new() { ["Opacity"] = TweenValue.FromTo(.3, 1), Duration = 300, Delay = Presto.Stagger(150) });
            return;
        }
        Vector path = target.Bounds.Center - turret.Bounds.Center;
        var muzzle = turret.Bounds.Center + (path.Normalize() * MuzzleReach);
        var distance = path.Length - MuzzleReach;
        var heading = Utils.RadToDeg(Math.Atan2(path.Y, path.X));
        var facing = Convert.ToDouble(Presto.Get(turret.Barrel, "Rotate", withUnit: false));
        var turn = Math.IEEERemainder(heading + 90 - facing, 360);

        var shot = Presto.CreateTimeline()
            .Add(turret.Barrel, b => b.Rotate(facing + turn).Duration(240).Ease(Eases.OutCubic));
        if (Flamer.IsSelected) FireFlamer(shot, muzzle, distance, heading);
        else if (Laser.IsSelected) FireLaser(shot, muzzle, target.Bounds.Center);
        else if (Missiles.IsSelected) FireMissiles(shot, muzzle, target.Bounds.Center, distance);
        else if (Tracer.IsSelected) FireTracer(shot, muzzle, target.Bounds.Center, distance);
        else FireShell(shot, turret, muzzle, distance, heading);
        shot.Label("impact")
            .AddEffect(() => Recipes.Burst(Effects, target.Bounds, color: Palette.Amber.Color, distance: 40), "impact")
            .AddEffect(() => Explode(target), "impact")
            .Add(target, b => b.Scale(.4).Opacity(0).Duration(120), "impact");
    });
    #endregion

    #region snippet ArenaShell
    // A weapon adds itself to the shot, which it ends at the moment it hits.
    private void FireShell(Timeline shot, Turret turret, Point muzzle, double distance, double heading)
    {
        var flight = distance / ShellSpeed;
        shot.AddEffect(() => Effects.Emit([
                (Shell with { Angle = heading, Lifetime = (flight, flight) }, muzzle),
                (MuzzlePuff with { Angle = heading }, muzzle),
            ]), duration: flight)
            .Add(turret.Gun, b => b.Y(from: 8, to: 0).Duration(180), "<<");
    }
    #endregion

    #region snippet ArenaFlamer
    private void FireFlamer(Timeline shot, Point muzzle, double distance, double heading)
    {
        // Drag slows a flame to 1/e^slowing of its speed by the time it hits, whatever the distance.
        const double slowing = 1.5;
        var flight = distance / FlameSpeed * slowing / (1 - Math.Exp(-slowing));
        var jet = Flame with { Angle = heading, Duration = flight, Drag = 1000 * slowing / flight, Lifetime = (flight * 1.6, flight * 1.9) };
        shot.AddEffect(() => Effects.Emit(jet, muzzle), duration: flight);
    }
    #endregion

    #region snippet ArenaLaser
    private void FireLaser(Timeline shot, Point muzzle, Point hit) =>
        shot.Add(new TimerParams { Duration = BeamScene.FlashIn, OnBegin = _ => Beams.Invoke<BeamScene>(beams => beams.Fire(muzzle, hit)) });
    #endregion

    #region snippet ArenaMissiles
    private void FireMissiles(Timeline shot, Point muzzle, Point target, double distance)
    {
        const int count = 8;
        const double stagger = 50;
        var flight = distance / MissileSpeed;
        // Seeded, so every salvo spreads the same way.
        var random = new Random(8);
        ProjectileParams[] salvo = [.. Enumerable.Range(0, count).Select(i => new ProjectileParams
        {
            From = muzzle,
            To = target + new Vector((random.NextDouble() * 40) - 20, (random.NextDouble() * 40) - 20),
            Arc = distance > 250 ? distance * .35 : 0,
            Duration = flight,
            Delay = i * stagger,
            Head = new(ParticleShape.RoundedRect(2), 9, Palette.Ink.Color),
            Trail = MissileSmoke,
            Impact = Dust,
        })];
        shot.AddEffect(() => Effects.Launch(salvo), duration: flight + ((count - 1) * stagger));
    }
    #endregion

    #region snippet ArenaTracer
    private void FireTracer(Timeline shot, Point muzzle, Point target, double distance)
    {
        const int count = 10;
        const double stagger = 45;
        var flight = distance / TracerSpeed;
        var round = new ProjectileParams
        {
            From = muzzle, To = target, Duration = flight,
            Head = new(ParticleShape.Circle, 5, Palette.AccentPale.Color), Trail = TracerLine, Impact = Dust,
        };
        shot.AddEffect(
            () => Effects.Launch(Enumerable.Range(0, count).Select(i => round with { Delay = i * stagger })),
            duration: flight + ((count - 1) * stagger));
    }
    #endregion

    #region snippet ArenaExplosion
    private ParticleEffect Explode(Control target)
    {
        var smoke = Effects.Emit([(Smoke, target.Bounds.Center), (Debris, target.Bounds.Center)]);
        RiseAfter(smoke, target);
        return smoke;
    }

    private async void RiseAfter(ParticleEffect smoke, Control target)
    {
        await smoke;
        if (!this.IsAttachedToVisualTree()) return;
        Scope.Execute(_ => { target.Animate(b => b.Scale(1).Opacity(1).Duration(400).Ease(Eases.OutBack())); });
    }
    #endregion
}
