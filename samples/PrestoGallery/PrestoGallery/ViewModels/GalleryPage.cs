using System;
using System.Collections.Generic;
using Avalonia.Controls;

namespace PrestoGallery.ViewModels;

/// <summary>One entry in the gallery: the nav title, the blurb shown above the page, and the factory that builds it.</summary>
public sealed record GalleryPage(string Title, string Description, Func<Control> Create)
{
    /// <summary>The name of the section holding this page; empty for the pinned page.</summary>
    public string Section { get; init; } = "";

    /// <summary>The name of the group within its section, shown as a subheading in the nav; empty when the section has no groups.</summary>
    public string Group { get; init; } = "";

    /// <summary>The kind of page it is, then any other kind and the features it leans on, in <see cref="ViewModels.Tags.Order"/>.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The header's eyebrow: the section and the group.</summary>
    public string Eyebrow => Group.Length == 0 ? Section : $"{Section} · {Group}";

    /// <summary>The title of the Builder page that redoes this reference page with reduced motion honored.</summary>
    public string? Twin { get; init; }
}
