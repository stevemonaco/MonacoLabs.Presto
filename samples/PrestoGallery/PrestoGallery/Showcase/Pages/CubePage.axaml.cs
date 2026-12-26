using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

public partial class CubePage : ShowcasePage
{
    private const int PictureSide = 384;

    // Kept for the page's life: a scene of an earlier attach may still be drawing them on the render thread.
    private readonly IReadOnlyList<Bitmap> _pictures = [.. Enumerable.Range(0, CubeGeometry.FaceCount).Select(Picture)];
    private readonly RadioButton[] _looks;
    private Point? _grabbed;
    private bool _attaching;

    public CubePage()
    {
        InitializeComponent();
        _looks = [WireLook, LineLook, SolidLook, PictureLook, GlassLook];
        HowCode.Code = $"{Snippets.CubeProject}\n\n{Snippets.CubeFace}\n\n{Snippets.CubeBuild}\n\n{Snippets.CubeLook}\n\n{Snippets.CubeRelease}";
    }

    /// <summary>The look whose button is checked.</summary>
    public CubeLook Look => CubeLook.All[Math.Max(0, Array.FindIndex(_looks, look => look.IsChecked == true))];

    /// <summary>The scene of the current attach; its state belongs to the render thread.</summary>
    public CubeScene? Scene => Stage.Scene as CubeScene;

    protected override void OnAttached()
    {
        _attaching = true;
        ExplodeToggle.IsChecked = false;
        _attaching = false;
        Stage.Scene = new CubeScene(Look, _pictures, Presto.Defaults.ReducedMotion);
        var distance = 1 / PerspectiveSlider.Value;
        Send(scene => scene.Dolly(distance));
    }

    private static RenderTargetBitmap Picture(int face)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(PictureSide, PictureSide));
        using var context = bitmap.CreateDrawingContext();
        var picture = Scenery.Picture(200 + (face * 58), face);
        context.DrawImage(picture, new Rect(0, 0, PictureSide, PictureSide));
        return bitmap;
    }

    private void Send(Action<CubeScene> action) => Stage.Invoke(action);

    private void PickLook(object? sender, RoutedEventArgs e)
    {
        // The button that lost the check hears of it after this one, so the sender says which look, not the group.
        if (sender is not RadioButton { IsChecked: true } picked || _looks is null || Scene is null)
            return;
        var look = CubeLook.All[Array.IndexOf(_looks, picked)];
        Send(scene => scene.Show(look));
    }

    private void Build(object? sender, RoutedEventArgs e)
    {
        ExplodeToggle.IsChecked = false;
        Send(scene => scene.Build());
    }

    private void ExplodeChanged(object? sender, RoutedEventArgs e)
    {
        if (_attaching)
            return;
        var apart = ExplodeToggle.IsChecked == true;
        Send(scene => scene.Explode(apart));
    }

    private void PerspectiveChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (Stage is null)
            return;
        var distance = 1 / e.NewValue;
        Send(scene => scene.Dolly(distance));
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Pad).Properties.IsLeftButtonPressed)
            return;
        e.PreventGestureRecognition(); // the page must not scroll under the drag
        _grabbed = e.GetPosition(Pad);
        e.Pointer.Capture(Pad);
        Send(scene => scene.Grab());
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_grabbed is not { } last)
            return;
        e.PreventGestureRecognition();
        var at = e.GetPosition(Pad);
        _grabbed = at;
        var by = at - last;
        Send(scene => scene.Turn(by));
    }

    private void Released(object? sender, PointerReleasedEventArgs e) => Drop();

    private void CaptureLost(object? sender, PointerCaptureLostEventArgs e) => Drop();

    private void Drop()
    {
        if (_grabbed is null)
            return;
        _grabbed = null;
        Send(scene => scene.Release());
    }
}
