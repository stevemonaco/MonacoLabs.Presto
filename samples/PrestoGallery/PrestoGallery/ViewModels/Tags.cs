namespace PrestoGallery.ViewModels;

/// <summary>The tags a gallery page carries: the kind of page it is, then the features it leans on.</summary>
public static class Tags
{
    /// <summary>One feature per page, in the params indexer form.</summary>
    public const string Reference = "Reference";

    /// <summary>Several features composed into something an app would show.</summary>
    public const string Demo = "Demo";

    /// <summary>Written with the fluent builder, printing the code that ran.</summary>
    public const string Builder = "Builder";

    /// <summary>Needs an SkSL shader, the page's own or one inside a control such as <c>Glass</c>; built-in image filters do not count.</summary>
    public const string Sksl = "SkSL shader";

    public const string Particles = "Particles";
    public const string RenderThread = "Render thread";
    public const string Touch = "Touch";
    public const string Xaml = "XAML";

    /// <summary>The order tags are shown in after the page's own kind, which always comes first.</summary>
    public static readonly string[] Order = [Reference, Demo, Builder, Sksl, Particles, RenderThread, Touch, Xaml];
}
