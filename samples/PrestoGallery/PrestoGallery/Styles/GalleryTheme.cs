using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;
using PrestoGallery.Showcase;

namespace PrestoGallery.Styles;

/// <summary>Fluent 2 in the <see cref="Palette"/>'s colors, changed through its resource keys only, so every template stays stock.</summary>
public sealed class GalleryTheme : Avalonia.Styling.Styles
{
    public GalleryTheme()
    {
        Add(new Fluent2Theme
        {
            Palettes = { [ThemeVariant.Dark] = new ColorPaletteResources { Accent = Palette.Accent.Color } },
        });

        Resources["ControlCornerRadius"] = new CornerRadius(6);
        ((ResourceDictionary)Resources).ThemeDictionaries[ThemeVariant.Dark] = Dark();
    }

    private static ResourceDictionary Dark()
    {
        var resources = new ResourceDictionary
        {
            // Fluent 2 fills dark controls with Light2, and the one it derives from an accent this light is nearly white.
            ["SystemAccentColorLight1"] = Palette.AccentBright.Color,
            ["SystemAccentColorLight2"] = Palette.Accent.Color,
            ["SystemAccentColorLight3"] = Palette.AccentPale.Color,

            ["ComboBoxBackgroundUnfocused"] = Palette.SurfaceHigh,

            ["TextControlBackground"] = Palette.SurfaceHigh,
            ["TextControlBackgroundPointerOver"] = Palette.Border,
            ["TextControlBackgroundFocused"] = Palette.Background,
            ["TextControlPlaceholderForeground"] = Palette.InkDim,
            ["ComboBoxPlaceHolderForeground"] = Palette.InkDim,

            ["TabItemHeaderForeground"] = Palette.InkDim,
            ["TabItemHeaderForegroundPointerOver"] = Palette.Ink,
            ["TabStripItemForeground"] = Palette.InkDim,
            ["TabStripItemForegroundPointerOver"] = Palette.Ink,

            ["SliderTrackFill"] = Palette.Border,
            ["SliderTrackFillPointerOver"] = Palette.Border,
            ["SliderTrackFillPressed"] = Palette.Border,
            ["SliderOuterThumbBackground"] = Palette.Border,

            ["HyperlinkButtonForeground"] = Palette.AccentBright,
            ["HyperlinkButtonForegroundPointerOver"] = Palette.AccentPale,
            ["HyperlinkButtonForegroundPressed"] = Palette.Accent,

            ["ExpanderHeaderBackground"] = Palette.SurfaceHigh,
            ["ExpanderHeaderBackgroundPointerOver"] = Palette.Border,
            ["ExpanderHeaderBackgroundPressed"] = Palette.AccentDeep,
            ["ExpanderHeaderBorderBrush"] = Palette.Border,
            ["ExpanderHeaderBorderBrushPointerOver"] = Palette.AccentDim,
            ["ExpanderHeaderBorderBrushPressed"] = Palette.AccentDim,
            ["ExpanderContentBackground"] = Palette.Surface,
            ["ExpanderContentBorderBrush"] = Palette.Border,

            ["ComboBoxDropDownBackground"] = Palette.SurfaceHigh,
            ["ComboBoxDropDownBorderBrush"] = Palette.Border,
            ["FlyoutPresenterBackground"] = Palette.SurfaceHigh,
            ["FlyoutThemeBorderBrush"] = Palette.Border,
            ["MenuFlyoutPresenterBackground"] = Palette.SurfaceHigh,
            ["MenuFlyoutPresenterBorderBrush"] = Palette.Border,
            ["ToolTipBackground"] = Palette.SurfaceHigh,
            ["ToolTipBorderBrush"] = Palette.Border,
        };

        foreach (var control in new[] { "Button", "ToggleButton", "ComboBox" })
        {
            resources[$"{control}Background"] = Palette.SurfaceHigh;
            resources[$"{control}BackgroundPointerOver"] = Palette.Border;
            resources[$"{control}BackgroundPressed"] = Palette.AccentDeep;
            resources[$"{control}BorderBrush"] = Palette.Border;
            resources[$"{control}BorderBrushPointerOver"] = Palette.AccentDim;
            resources[$"{control}BorderBrushPressed"] = Palette.AccentDim;
        }

        return resources;
    }
}
