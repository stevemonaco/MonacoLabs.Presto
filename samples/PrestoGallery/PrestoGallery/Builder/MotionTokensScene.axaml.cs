using System.Globalization;
using Avalonia.Controls;
using MonacoLabs.Presto;

namespace PrestoGallery.Builder;

/// <summary>One column of the Motion tokens page: a small screen the recipes play on, headed by the preset it plays under and that preset's values.</summary>
public partial class MotionTokensScene : UserControl
{
    public MotionTokensScene() => InitializeComponent();

    public MotionTokensScene(string name, MotionTokens tokens) : this()
    {
        Tokens = tokens;
        Heading.Text = name;
        Values.Text = string.Create(CultureInfo.InvariantCulture,
            $"{tokens.Short} / {tokens.Medium} / {tokens.Long} ms · distance {tokens.Distance}\nscale {tokens.Scale} · blur {tokens.BlurRadius} · stagger {tokens.StaggerStep} ms");
    }

    public MotionTokens Tokens { get; } = MotionTokens.Standard;
}
