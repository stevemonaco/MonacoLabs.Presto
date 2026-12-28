using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.DevTools;

/// <summary>The panel's own control looks, so it reads the same whatever theme the inspected app uses.</summary>
internal static class DevToolsUi
{
    internal const string BackgroundKey = "PrestoDevToolsBackground";
    internal const string BorderKey = "PrestoDevToolsBorder";
    internal const string TextKey = "PrestoDevToolsText";
    internal const string HoverKey = "PrestoDevToolsHover";
    internal const string CheckedKey = "PrestoDevToolsChecked";

    internal const string AccentKey = "PrestoDevToolsAccent";

    internal const double ControlHeight = 24;

    internal const string PauseIcon = "M3,2 H6.5 V14 H3 Z M9.5,2 H13 V14 H9.5 Z";
    internal const string StepIcon = "M2,2 L10,8 L2,14 Z M11,2 H13.5 V14 H11 Z";
    internal const string PlayIcon = "M4,2 L14,8 L4,14 Z";
    internal const string ReverseIcon = "M12,2 L2,8 L12,14 Z";
    internal const string RestartIcon = "M2.5,2 H5 V14 H2.5 Z M14,2 L6,8 L14,14 Z";
    internal const string CloseIcon = "M2,3.4 L3.4,2 L8,6.6 L12.6,2 L14,3.4 L9.4,8 L14,12.6 L12.6,14 L8,9.4 L3.4,14 L2,12.6 L6.6,8 Z";
    internal const string CollapseIcon = "M2,5.4 L3.4,4 L8,8.6 L12.6,4 L14,5.4 L8,11.4 Z";
    internal const string WindowIcon = "M2,2 H14 V14 H2 Z M3.5,5.5 V12.5 H12.5 V5.5 Z";
    internal const string DockIcon = "M2,2 H14 V14 H2 Z M3.5,3.5 V9 H12.5 V3.5 Z";
    internal const string OverlaysIcon = "M8,1 L15,5 L8,9 L1,5 Z M1,8 L2.8,7 L8,10 L13.2,7 L15,8 L8,12 Z M1,11 L2.8,10 L8,13 L13.2,10 L15,11 L8,15 Z";
    internal const string PickIcon = "M3,2 L14,7 L9,9 L7,14 Z";

    internal const string ExpandIcon = "M5,2.5 L11,8 L5,13.5 Z";

    private static readonly ControlTheme s_button = ButtonTheme(
        State(":pointerover", TemplatedControl.BackgroundProperty, new DynamicResourceExtension(HoverKey)),
        State(":checked", TemplatedControl.BackgroundProperty, new DynamicResourceExtension(CheckedKey)));
    private static readonly ControlTheme s_expander = ButtonTheme(
        new Style(x => x.Nesting()) { Setters = { new Setter(Visual.OpacityProperty, 0.6) } },
        State(":pointerover", Visual.OpacityProperty, 1d));
    private static readonly ControlTheme s_meter = MeterTheme();

    internal static ResourceDictionary Palette(string background, string border, string text, string hover, string check, string accent) => new()
    {
        [BackgroundKey] = new SolidColorBrush(Color.Parse(background)),
        [BorderKey] = new SolidColorBrush(Color.Parse(border)),
        [TextKey] = new SolidColorBrush(Color.Parse(text)),
        [HoverKey] = new SolidColorBrush(Color.Parse(hover)),
        [CheckedKey] = new SolidColorBrush(Color.Parse(check)),
        [AccentKey] = new SolidColorBrush(Color.Parse(accent)),
    };

    internal static T Flat<T>(T button, string? tip = null) where T : Button
    {
        button.Theme = s_button;
        if (tip != null)
            ToolTip.SetTip(button, tip);
        return button;
    }

    internal static T Icon<T>(T button, string icon, string name, string? tip = null) where T : Button
    {
        button.Content = Glyph(icon);
        button.Width = 28;
        button.Padding = default;
        AutomationProperties.SetName(button, name);
        return Flat(button, tip ?? name);
    }

    /// <summary>A disclosure arrow, which points down while checked and only brightens under the pointer, alone or before a <paramref name="title"/> that is part of the button.</summary>
    internal static ToggleButton Expander(Control? title = null)
    {
        var glyph = Glyph(ExpandIcon, 8);
        glyph.Margin = new Thickness(5, 0);
        var expander = new ToggleButton
        {
            Theme = s_expander,
            Padding = default,
            Height = double.NaN,
            MinHeight = 16,
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = title == null ? glyph : new DockPanel { Children = { glyph, title } },
        };
        expander.IsCheckedChanged += (_, _) => glyph.RenderTransform = expander.IsChecked == true ? new RotateTransform(90) : null;
        AutomationProperties.SetName(expander, "Expand");
        return expander;
    }

    /// <summary>A row of column titles over a list whose rows use the same <paramref name="columns"/>, each with a tooltip saying what it shows.</summary>
    internal static Grid Titles(string columns, params (string Title, string Tip)[] titles)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions(columns) };
        for (var i = 0; i < titles.Length; i++)
        {
            var title = Cell(0.5);
            title.Text = titles[i].Title;
            title.FontSize = 11;
            ToolTip.SetTip(title, titles[i].Tip);
            Grid.SetColumn(title, i);
            header.Children.Add(title);
        }
        return header;
    }

    /// <summary>Gives a themed box the row's height, which themes otherwise size and align each in their own way.</summary>
    internal static T Box<T>(T box) where T : TemplatedControl
    {
        box.FontSize = 12;
        box.MinHeight = 0;
        box.Height = ControlHeight;
        box.Padding = new Thickness(6, 0);
        box.VerticalAlignment = VerticalAlignment.Center;
        return box;
    }

    internal static ProgressBar Meter() => new() { Theme = s_meter, Maximum = 1 };

    internal static TextBlock Cell(double opacity = 1) => new()
    {
        FontSize = 12,
        Opacity = opacity,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Margin = new Thickness(0, 0, 8, 0),
    };

    internal static TextBlock Hint(string? text = null) => new()
    {
        Text = text,
        FontSize = 12,
        Opacity = 0.6,
        Margin = new Thickness(10, 8),
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
    };

    private static Path Glyph(string data, double size = 11)
    {
        var path = new Path { Data = Geometry.Parse(data), Width = size, Height = size, Stretch = Stretch.Uniform };
        path.Bind(Shape.FillProperty, path.GetObservable(TextElement.ForegroundProperty));
        return path;
    }

    private static ControlTheme ButtonTheme(params Style[] states)
    {
        var theme = new ControlTheme(typeof(Button))
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, 12d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(8, 0)),
                new Setter(Layoutable.HeightProperty, ControlHeight),
                new Setter(Layoutable.VerticalAlignmentProperty, VerticalAlignment.Center),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4)),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.ForegroundProperty, new DynamicResourceExtension(TextKey)),
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<Button>((_, scope) => new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                    [!ContentPresenter.BackgroundProperty] = new TemplateBinding(TemplatedControl.BackgroundProperty),
                    [!ContentPresenter.CornerRadiusProperty] = new TemplateBinding(TemplatedControl.CornerRadiusProperty),
                    [!ContentPresenter.PaddingProperty] = new TemplateBinding(TemplatedControl.PaddingProperty),
                }.RegisterInNameScope(scope))),
            },
        };
        foreach (var state in states)
            theme.Children.Add(state);
        theme.Children.Add(State(":disabled", Visual.OpacityProperty, 0.4));
        return theme;
    }

    private static ControlTheme MeterTheme() => new(typeof(ProgressBar))
    {
        Setters =
        {
            new Setter(Layoutable.HeightProperty, 4d),
            new Setter(Layoutable.VerticalAlignmentProperty, VerticalAlignment.Center),
            new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<ProgressBar>((_, scope) => new Border
            {
                CornerRadius = new CornerRadius(2),
                ClipToBounds = true,
                [!Border.BackgroundProperty] = new DynamicResourceExtension(BorderKey),
                Child = new Border
                {
                    Name = "PART_Indicator",
                    HorizontalAlignment = HorizontalAlignment.Left,
                    [!Border.BackgroundProperty] = new DynamicResourceExtension(AccentKey),
                }.RegisterInNameScope(scope),
            })),
        },
    };

    private static Style State(string pseudoClass, AvaloniaProperty property, object value) =>
        new(x => x.Nesting().Class(pseudoClass)) { Setters = { new Setter(property, value) } };
}
