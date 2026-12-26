using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Gestures;
using MonacoLabs.Presto.Shaders;
using IPageTransition = Avalonia.Animation.IPageTransition;

namespace PrestoGallery.Showcase.Pages;

public partial class PhotoViewerPage : ShowcasePage
{
    private static readonly string[] Files = ["mongolia.jpg", "margarita-sunset.jpg", "port-blanc.jpg"];
    private static readonly ShaderUniform Origin = new("origin", ShaderUniformType.Float2);

    #region snippet PhotoViewerTransitions
    private readonly ImageTransition[] _transitions = [.. ShaderPresets.Transitions.Select(preset =>
    {
        // Decal leaves what an old photo of another aspect does not cover to the carousel beneath, instead of smearing its edges.
        var effect = preset.CreateEffect();
        effect.TileMode = ShaderTileMode.Decal;
        return new ImageTransition
        {
            Kind = ImageTransitionKind.Shader,
            Effect = effect,
            Builder = Presto.Build().Duration(900).Ease(Eases.InOutQuad),
        };
    })];
    #endregion

    private readonly ImageTransition _burn;
    private readonly List<Image> _photos;
    private readonly ObservableCollection<Panel> _pages;
    private readonly ObservableCollection<Image> _thumbs;
    private readonly IPageTransition? _slide;
    private List<Transformable> _viewers = [];
    private ImageTransition? _picked;
    private Image? _shown;
    private Point? _tap;
    private Rect _burnArea;
    private ParticleEffect? _embers;
    private bool _deleting;

    public PhotoViewerPage()
    {
        InitializeComponent();
        var bitmaps = Files.Select(file => new Bitmap(AssetLoader.Open(new Uri($"avares://PrestoGallery/Assets/Photos/{file}")))).ToArray();
        _photos = [.. bitmaps.Select(bitmap => new Image
        {
            Source = bitmap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        })];
        _pages = [.. _photos.Select(photo => new Panel { ClipToBounds = true, Children = { photo } })];
        _thumbs = [.. bitmaps.Select(bitmap => new Image { Source = bitmap, Height = 48 })];
        Photos.ItemsSource = _pages;
        Filmstrip.ItemsSource = _thumbs;
        _slide = Photos.PageTransition;

        #region snippet PhotoViewerBurn
        _burn = _transitions[0] with
        {
            Builder = Presto.Build().Duration(1600).Ease(Eases.None).OnUpdate(timer => _embers?.MoveTo(Front(timer.Progress).Center)),
        };
        #endregion

        TransitionPicker.ItemsSource = new[] { "Slide" }.Concat(ShaderPresets.Transitions.Select(preset => preset.Name)).ToList();
        TransitionPicker.SelectedIndex = 0;
        HowCode.Code = $"{Snippets.PhotoViewerTransformable}\n\n{Snippets.PhotoViewerTransitions}\n\n{Snippets.PhotoViewerSwap}\n\n{Snippets.PhotoViewerBurn}\n\n{Snippets.PhotoViewerBurnAway}";
    }

    protected override void OnAttached()
    {
        #region snippet PhotoViewerTransformable
        _viewers = [.. _photos.Select(photo => photo.CreateTransformable(new TransformableParams
        {
            Rotate = true,
            RotationSnap = 90,
            OnUpdate = viewer =>
            {
                ScaleText.Text = Utils.RoundPad(viewer.Scale, 2);
                RotationText.Text = Utils.RoundPad(viewer.Rotation, 1);
            },
            OnRelease = viewer => VelocityText.Text = Utils.RoundPad(viewer.Velocity, 2),
        }))];
        #endregion
    }

    private void PhotoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (Photos.SelectedIndex >= 0)
            Show(_photos[Photos.SelectedIndex], _picked);
    }

    // The carousel has already snapped to the photo, so the swap draws over it and hides once it ends.
    private Animation? Show(Image photo, ImageTransition? transition)
    {
        if (photo == _shown)
            return null;
        var previous = _shown;
        _shown = photo;
        Backdrop.Source = photo.Source;
        if (previous is null || _viewers.Count == 0)
            return null;
        _viewers[_photos.IndexOf(previous)].Reset(animate: false);
        if (transition is null)
            return null;

        var placed = Placed(photo.Source!);
        #region snippet PhotoViewerSwap
        if (transition.Effect!.Program.Uniforms.Contains(Origin))
            transition.Effect.Set("origin", (_tap ?? new Rect(Stage.Bounds.Size).Center) - placed.Position);
        if (Swap.Source is null)
            Swap.Source = previous.Source;
        var swap = Swap.TransitionTo(photo.Source,
            Presto.Defaults.ReducedMotion ? transition with { Kind = ImageTransitionKind.Crossfade } : transition);
        swap.Then(_ => Swap.Source = null);
        #endregion
        return swap;
    }

    private void TransitionPicked(object? sender, SelectionChangedEventArgs e)
    {
        var index = TransitionPicker.SelectedIndex - 1;
        _picked = index >= 0 ? _transitions[index] : null;
        Photos.PageTransition = _picked is null ? _slide : null;
        TransitionSource.IsVisible = _picked is not null;
        if (_picked is null)
            return;
        TransitionSource.Header = new Uri(ShaderPresets.Transitions[index].Asset).AbsolutePath.TrimStart('/');
        TransitionSource.Code = _picked.Effect!.Program.Source;
    }

    // A tap on the photo itself is left to its double-tap zoom.
    private void StageTapped(object? sender, TappedEventArgs e)
    {
        if (_deleting || e.Source == _shown)
            return;
        _tap = e.GetPosition(Stage);
        Photos.SelectedIndex = (Photos.SelectedIndex + 1) % _photos.Count;
        _tap = null;
    }

    private void DeleteClicked(object? sender, RoutedEventArgs e) => Delete();

    private void PageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;
        e.Handled = true;
        Delete();
    }

    private async void Delete()
    {
        if (_deleting || _shown is not { } doomed || _photos.Count < 2)
            return;
        _deleting = true;
        DeleteButton.IsEnabled = Filmstrip.IsEnabled = false;
        var index = _photos.IndexOf(doomed);
        var next = _photos[index == _photos.Count - 1 ? index - 1 : index + 1];
        Photos.PageTransition = null;

        #region snippet PhotoViewerBurnAway
        _burnArea = Placed(next.Source!);
        _embers = Recipes.Sparkles(Embers, Front(0), rate: 240, color: Palette.Amber.Color);
        var burn = Show(next, _burn);
        Photos.SelectedIndex = _photos.IndexOf(next);
        try
        {
            if (burn is not null)
                await burn.ThenOrCancel();
        }
        catch (OperationCanceledException)
        {
        }
        _embers?.Stop();
        #endregion

        // _photos first: the carousel's selection shifts as a page goes, and PhotoChanged reads _photos.
        _photos.RemoveAt(index);
        _viewers.RemoveAt(index);
        _pages.RemoveAt(index);
        _thumbs.RemoveAt(index);
        // The shift reaches the filmstrip while it still holds the doomed thumb, whose removal clears its selection.
        Filmstrip.SelectedIndex = Photos.SelectedIndex;
        Photos.PageTransition = _picked is null ? _slide : null;
        Filmstrip.IsEnabled = true;
        DeleteButton.IsEnabled = _photos.Count > 1;
        _deleting = false;
    }

    private Rect Placed(IImage image)
    {
        var stage = Stage.Bounds.Size;
        var size = Stretch.Uniform.CalculateSize(stage, image.Size);
        return new Rect(new Point((stage.Width - size.Width) / 2, (stage.Height - size.Height) / 2), size);
    }

    // burn-transition.sksl's front: its mean height runs from -0.25 to 1.25 of the photo's height above its bottom edge.
    private Rect Front(double progress)
    {
        var y = _burnArea.Bottom - (_burnArea.Height * ((1.5 * progress) - 0.25));
        return new Rect(_burnArea.X, y - 8, _burnArea.Width, 16);
    }

    private void ResetClicked(object? sender, RoutedEventArgs e) => _viewers[_photos.IndexOf(_shown!)].Reset();
}
