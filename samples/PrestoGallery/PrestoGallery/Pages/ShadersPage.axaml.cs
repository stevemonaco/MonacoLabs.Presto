using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// SkSL programs, one feature per card: a color filter grade and a shader mask on a <see cref="FilteredImage"/>, a
/// uniform animated by name, a <see cref="ShaderCanvas"/>, a source lens on <see cref="Distort"/> and a shader transition,
/// each beside the asset it loaded and the fallback it draws without shaders.
/// </summary>
public partial class ShadersPage : ShowcasePage
{
    #region snippet ShadersGradePrograms
    private static readonly ShaderProgram Grade = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/grade.sksl"));
    private static readonly ShaderProgram VignetteMask = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/vignette-mask.sksl"));
    private readonly ShaderEffect _grade = new(Grade);
    private readonly ShaderEffect _mask = new(VignetteMask);
    #endregion

    #region snippet ShadersSwirl
    private static readonly ShaderProgram Swirl = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/swirl.sksl"));
    private readonly ShaderEffect _swirl = new(Swirl) { ["turns"] = 1.5 };
    #endregion

    #region snippet NoiseFieldProgram
    private static readonly ShaderProgram NoiseFieldProgram = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/noise-field.sksl"));
    #endregion

    #region snippet ShadersLens
    private static readonly ShaderProgram Lens = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/lens.sksl"));
    private readonly ShaderEffect _lens = new(Lens) { ["radius"] = 56 };
    #endregion

    private static readonly string[] Files = ["mongolia.jpg", "margarita-sunset.jpg", "port-blanc.jpg"];
    private readonly Bitmap?[] _photos = new Bitmap?[Files.Length];
    private int _photo;

    public ShadersPage()
    {
        InitializeComponent();

        Graded.ShaderEffect = _grade;
        GradeCode.Code = $"{Snippets.ShadersGradePrograms}\n\n{Snippets.ShadersGradeSwitch}\n\n{Snippets.ShadersGradeAmount}";
        GradeSource.Code = Grade.Sksl;
        MaskSource.Code = VignetteMask.Sksl;

        Twisted.ShaderEffect = _swirl;
        TwistCode.Code = $"{Snippets.ShadersSwirl}\n\n{Snippets.ShadersTwist}";
        TwistSource.Code = Swirl.Sksl;

        #region snippet NoiseFieldEffect
        var noise = new ShaderEffect(NoiseFieldProgram);
        noise.Set("deep", Palette.Background.Color);
        noise.Set("mid", Palette.AccentDim.Color);
        noise.Set("glow", Palette.Aqua.Color);
        NoiseField.ShaderEffect = noise;
        #endregion
        NoiseCode.CSharp = $"{Snippets.NoiseFieldProgram}\n\n{Snippets.NoiseFieldEffect}\n\n{Snippets.NoiseFieldWarp}";
        NoiseCode.Xaml = Snippets.NoiseFieldCanvas;
        NoiseSource.Code = NoiseFieldProgram.Sksl;

        #region snippet ShadersLensSetup
        _lens.Set("center", new Point(160, 80));
        Lensed.ShaderEffect = _lens;
        #endregion
        LensCode.CSharp = $"{Snippets.ShadersLens}\n\n{Snippets.ShadersLensSetup}\n\n{Snippets.ShadersLensFollow}";
        LensCode.Xaml = Snippets.ShadersLensDistort;
        LensSource.Code = Lens.Sksl;

        #region snippet ShadersSwapTransition
        Swap.SourceTransition = new ImageTransition
        {
            Kind = ImageTransitionKind.Shader,
            Effect = ShaderPresets.Transitions[1].CreateEffect(),
            Builder = Presto.Build().Duration(900).Ease(Eases.InOutQuad),
        };
        #endregion
        var transition = Swap.SourceTransition.Effect!.Program;
        SwapCode.Code = $"{Snippets.ShadersSwapTransition}\n\n{Snippets.ShadersSwapSource}";
        SwapSource.Code = transition.Sksl;

        FallbackNotice.IsVisible = !Array.TrueForAll([Grade, VignetteMask, Swirl, NoiseFieldProgram, Lens, transition], ShaderSupport.CanDraw);
        SupportCode.Code = Snippets.ShadersSupport;
        LoadPhotos();
    }

    // Decoding the three takes longer than the rest of the page, so the page shows without them first.
    private async void LoadPhotos()
    {
        var files = Files.Select(file => AssetLoader.Open(new Uri($"avares://PrestoGallery/Assets/Photos/{file}"))).ToArray();
        var photos = await Task.Run(() => Array.ConvertAll(files, file =>
        {
            using (file)
                return new Bitmap(file);
        }));
        photos.CopyTo(_photos, 0);
        Twisted.Source = photos[1];
        Graded.Source = photos[2];
        Show(_photo);
    }

    protected override void OnAttached()
    {
        #region snippet NoiseFieldWarp
        NoiseField.Animate(b => b.Property("warp", from: .4, to: 2.4).Duration(5000).Ease(Eases.InOutSine).Loop().Alternate()
            .WhenReduced(still => still.Property("warp", 1.4).Duration(0).Loop(false)));
        #endregion
        ShowRenderer();
    }

    private async void ShowRenderer()
    {
        #region snippet ShadersSupport
        if (!ShaderSupport.IsAvailable)
        {
            RendererText.Text = "Shaders cannot draw in this process, so every card above draws its fallback.";
            return;
        }
        var renderer = await ShaderSupport.ProbeAsync(TopLevel.GetTopLevel(this)!);
        RendererText.Text = renderer switch
        {
            ShaderRenderer.Gpu => "This window draws shaders on the GPU.",
            ShaderRenderer.Software => "This window draws shaders in software: full-window effects cost CPU time per pixel.",
            _ => "This window cannot draw shaders, so every card above draws its fallback.",
        };
        #endregion
    }

    private void MaskChanged(object? sender, RoutedEventArgs e)
    {
        #region snippet ShadersGradeSwitch
        Graded.ShaderEffect = MaskToggle.IsChecked == true ? _mask : _grade;
        #endregion
    }

    private void AmountChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        #region snippet ShadersGradeAmount
        _grade["amount"] = e.NewValue;
        _mask["amount"] = e.NewValue;
        #endregion
    }

    private void TwistClicked(object? sender, RoutedEventArgs e) => Scope.Execute(_ =>
    {
        #region snippet ShadersTwist
        Presto.Animate(_swirl, new AnimationParams
        {
            ["progress"] = TweenValue.FromTo(0, 1),
            Duration = 1400,
            Ease = Eases.InOutSine,
            Alternate = true,
            Loop = 1,
        });
        #endregion
    });

    #region snippet ShadersLensFollow
    private void LensMoved(object? sender, PointerEventArgs e) => _lens.Set("center", e.GetPosition(Lensed));
    #endregion

    private void PreviousClicked(object? sender, RoutedEventArgs e) => Show(_photo + _photos.Length - 1);

    private void NextClicked(object? sender, RoutedEventArgs e) => Show(_photo + 1);

    private void Show(int photo)
    {
        _photo = photo % _photos.Length;
        #region snippet ShadersSwapSource
        Swap.Source = _photos[_photo];
        #endregion
    }
}
