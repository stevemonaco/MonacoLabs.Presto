using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Shaders;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A live SkSL editor: typing recompiles after a pause and an error keeps the last good program drawing, each uniform the
/// host does not supply gets a control, <c>progress</c> gets a transport bar, and Copy as C# prints the code that reproduces it.
/// </summary>
public partial class ShaderLabPage : ShowcasePage
{
    private const double ScrubDuration = 2000;

    private static readonly ShaderUniform SizeUniform = new("size", ShaderUniformType.Float2);
    private static readonly ShaderUniform TimeUniform = new("time", ShaderUniformType.Float);
    private static readonly ShaderUniform PointerUniform = new("pointer", ShaderUniformType.Float2);
    private static readonly ShaderUniform ProgressUniform = new("progress", ShaderUniformType.Float);

    private static readonly IReadOnlyList<ImmutableSolidColorBrush> Swatches =
        [Palette.Background, Palette.Surface, Palette.Ink, .. Palette.AccentBrushRamp, Palette.Aqua, Palette.Amber, Palette.Coral, Palette.Violet, Palette.Lime, Palette.Rose];

    private ShaderPreset _preset = ShaderPresets.Lab[0];
    private ShaderEffect _effect;
    private Timer? _debounce;
    private Animation? _time;
    private Timeline? _scrub;

    public ShaderLabPage()
    {
        InitializeComponent();
        PresetBox.ItemsSource = ShaderPresets.Lab.Select(preset => preset.Name).ToList();
        PresetBox.SelectedIndex = 0;
        PresetBox.SelectionChanged += (_, _) => Select(ShaderPresets.Lab[PresetBox.SelectedIndex]);
        Select(_preset);
        HowCode.Code = $"{Snippets.ShaderLabRecompile}\n\n{Snippets.ShaderLabTime}\n\n{Snippets.ShaderLabScrub}";
    }

    protected override void OnAttached() => Drive();

    [MemberNotNull(nameof(_effect))]
    private void Select(ShaderPreset preset)
    {
        _preset = preset;
        Host(preset.CreateEffect());
        Editor.Text = preset.Program.Source;
        BuildControls();
    }

    private void EditorChanged(object? sender, TextChangedEventArgs e)
    {
        _debounce?.Cancel();
        if (Editor.Text == _effect.Program.Source)
        {
            ErrorBox.IsVisible = false;
            return;
        }
        _debounce = Scope.Execute(_ => Presto.CreateTimer(new() { Duration = 400, OnComplete = _ => Recompile() }));
    }

    private void Recompile()
    {
        #region snippet ShaderLabRecompile
        ShaderProgram program;
        try
        {
            program = ShaderProgram.Shader(Editor.Text ?? "");
        }
        catch (FormatException error)
        {
            // The last good program keeps drawing.
            ErrorText.Text = Describe(error);
            ErrorBox.IsVisible = true;
            return;
        }
        ErrorBox.IsVisible = false;
        var effect = new ShaderEffect(program);
        foreach (var uniform in program.Uniforms)
        {
            if (_effect.Program.Uniforms.Contains(uniform))
                CopyValue(uniform, _effect, effect);
        }
        #endregion
        var rebuild = !program.Uniforms.SequenceEqual(_effect.Program.Uniforms);
        Host(effect);
        if (rebuild)
            BuildControls();
    }

    [MemberNotNull(nameof(_effect))]
    private void Host(ShaderEffect effect)
    {
        _effect = effect;
        var onCanvas = _preset.OnCanvas;
        Canvas.ShaderEffect = onCanvas ? effect : null;
        Photo.ShaderEffect = onCanvas ? null : effect;
        Canvas.IsVisible = onCanvas;
        Photo.IsVisible = !onCanvas;
        Drive();
    }

    // Time runs on the photo's effect only: a ShaderCanvas supplies its own.
    private void Drive()
    {
        _time?.Cancel();
        _scrub?.Cancel();
        if (!this.IsAttachedToVisualTree())
            return;
        var uniforms = _effect.Program.Uniforms;
        Bar.IsVisible = uniforms.Contains(ProgressUniform);
        Scope.Execute(_ =>
        {
            if (!_preset.OnCanvas && uniforms.Contains(TimeUniform))
            {
                #region snippet ShaderLabTime
                _time = Presto.Animate(_effect, b => b.Property("time", from: 0, to: 60).Duration(60_000).Ease(Eases.None).Loop()
                    .WhenReduced(still => still.Property("time", 0).Duration(0).Loop(false)));
                #endregion
            }
            if (!Bar.IsVisible)
            {
                Bar.Timer = null;
                return;
            }
            var progress = _effect["progress"];
            #region snippet ShaderLabScrub
            _scrub = Presto.CreateTimeline(new TimelineParams { Autoplay = false })
                .Add(_effect, new AnimationParams { ["progress"] = TweenValue.FromTo(0, 1), Duration = ScrubDuration, Ease = Eases.None });
            Bar.Timer = _scrub;
            #endregion
            _scrub.Seek(progress * ScrubDuration);
            Bar.Refresh();
        });
    }

    private bool IsSupplied(ShaderUniform uniform) =>
        uniform == SizeUniform || uniform == TimeUniform || (uniform == PointerUniform && _preset.OnCanvas);

    private void BuildControls()
    {
        Uniforms.Children.Clear();
        foreach (var uniform in _effect.Program.Uniforms)
        {
            if (IsSupplied(uniform) || uniform == ProgressUniform)
                continue;
            Uniforms.Children.Add(uniform.Type switch
            {
                ShaderUniformType.Float or ShaderUniformType.Int => SliderFor(uniform),
                ShaderUniformType.Float2 => PadFor(uniform),
                ShaderUniformType.Color => SwatchFor(uniform),
                _ => Caption(uniform, "read-only"),
            });
        }
    }

    private Control SliderFor(ShaderUniform uniform)
    {
        var value = _effect[uniform.Name];
        var slider = new Slider { Name = uniform.Name, Width = 150, Minimum = Math.Min(0, value * 2), Maximum = Math.Max(1, value * 2), Value = value };
        if (uniform.Type == ShaderUniformType.Int)
        {
            slider.IsSnapToTickEnabled = true;
            slider.TickFrequency = 1;
        }
        var caption = Caption(uniform, Number(value));
        slider.ValueChanged += (_, e) =>
        {
            _effect.Set(uniform.Name, e.NewValue);
            caption.Text = CaptionText(uniform, Number(e.NewValue));
        };
        return Labeled(caption, slider);
    }

    private Control PadFor(ShaderUniform uniform)
    {
        var pad = new XyPad { Name = uniform.Name, Width = 96, Height = 72, Extent = new(Preview.Width, Preview.Height), Value = (Point)Presto.Get(_effect, uniform.Name)! };
        var caption = Caption(uniform, Pair(pad.Value));
        pad.PropertyChanged += (_, e) =>
        {
            if (e.Property != XyPad.ValueProperty)
                return;
            _effect.Set(uniform.Name, pad.Value);
            caption.Text = CaptionText(uniform, Pair(pad.Value));
        };
        return Labeled(caption, pad);
    }

    private Control SwatchFor(ShaderUniform uniform)
    {
        var fill = new Border { Width = 40, Height = 20, CornerRadius = new(4), Background = new ImmutableSolidColorBrush((Color)Presto.Get(_effect, uniform.Name)!) };
        var choices = new WrapPanel { Width = 180, ItemSpacing = 6, LineSpacing = 6 };
        var flyout = new Flyout { Content = choices };
        foreach (var brush in Swatches)
        {
            var choice = new Button { Padding = new(2), Content = new Border { Width = 22, Height = 22, CornerRadius = new(4), Background = brush } };
            choice.Click += (_, _) =>
            {
                _effect.Set(uniform.Name, brush.Color);
                fill.Background = brush;
                flyout.Hide();
            };
            choices.Children.Add(choice);
        }
        return Labeled(Caption(uniform, null), new Button { Name = uniform.Name, Padding = new(4), Content = fill, Flyout = flyout });
    }

    private static StackPanel Labeled(TextBlock caption, Control control) => new() { Spacing = 2, Children = { caption, control } };

    private static TextBlock Caption(ShaderUniform uniform, string? value) => new() { Classes = { "caption" }, Text = CaptionText(uniform, value) };

    private static string CaptionText(ShaderUniform uniform, string? value)
    {
        var declaration = $"{(uniform.Type == ShaderUniformType.Color ? "color" : uniform.Type.ToString().ToLowerInvariant())} {uniform.Name}";
        return value is null ? declaration : $"{declaration} · {value}";
    }

    private static void CopyValue(ShaderUniform uniform, ShaderEffect from, ShaderEffect to)
    {
        switch (uniform.Type)
        {
            case ShaderUniformType.Float or ShaderUniformType.Int:
                to.Set(uniform.Name, from[uniform.Name]);
                break;
            case ShaderUniformType.Float2:
                to.Set(uniform.Name, (Point)Presto.Get(from, uniform.Name)!);
                break;
            case ShaderUniformType.Color:
                to.Set(uniform.Name, (Color)Presto.Get(from, uniform.Name)!);
                break;
        }
    }

    // Skia names each error as "error: <line>: <message>".
    private static string Describe(FormatException error)
    {
        var lines = SkiaError().Matches(error.Message).Select(match => $"Line {match.Groups[1].Value}: {match.Groups[2].Value}").ToList();
        return lines.Count > 0 ? string.Join('\n', lines) : error.Message;
    }

    [GeneratedRegex(@"error: (\d+): ([^\r\n]+)")]
    private static partial Regex SkiaError();

    private async void CopyClicked(object? sender, RoutedEventArgs e)
    {
        var code = CSharp();
        CopiedCode.Code = code;
        CopiedCode.IsVisible = true;
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return;
        try
        {
            await clipboard.SetTextAsync(code);
        }
        catch (COMException)
        {
            // Another process holds the Windows clipboard (CLIPBRD_E_CANT_OPEN); the printed code still shows.
        }
    }

    private string CSharp()
    {
        var code = new StringBuilder("private static readonly ShaderProgram Program = ShaderProgram.Shader(\"\"\"\n");
        foreach (var line in _effect.Program.Source.ReplaceLineEndings("\n").TrimEnd().Split('\n'))
            code.Append("    ").Append(line).Append('\n');
        code.Append("    \"\"\");\n\nvar effect = new ShaderEffect(Program);\n");
        foreach (var uniform in _effect.Program.Uniforms)
        {
            if (!IsSupplied(uniform) && Literal(uniform) is { } value)
                code.Append($"effect.Set(\"{uniform.Name}\", {value});\n");
        }
        return code.Append(_preset.OnCanvas ? "Canvas.ShaderEffect = effect;" : "Photo.ShaderEffect = effect;").ToString();
    }

    private string? Literal(ShaderUniform uniform) => uniform.Type switch
    {
        ShaderUniformType.Float => Number(_effect[uniform.Name]),
        ShaderUniformType.Int => Number(Math.Round(_effect[uniform.Name])),
        ShaderUniformType.Float2 => $"new Point({Pair((Point)Presto.Get(_effect, uniform.Name)!)})",
        ShaderUniformType.Color => $"Color.Parse(\"{Presto.Get(_effect, uniform.Name)}\")",
        _ => null,
    };

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Pair(Point point) => $"{Number(point.X)}, {Number(point.Y)}";
}
