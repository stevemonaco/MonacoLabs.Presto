using System;
using System.Collections.Generic;
using Avalonia.Controls;

namespace PrestoGallery.ViewModels;

/// <summary>One entry in the gallery: the nav title, the description shown above it, and the factory that builds it.</summary>
public sealed record GalleryPage(string Title, string Description, Func<Control> Create)
{
    /// <summary>A page of sample sections, whose summaries describe it; <see cref="Keywords"/> let the search find it.</summary>
    public GalleryPage(string title, Func<Control> create) : this(title, "", create)
    {
    }

    /// <summary>API names and terms the search matches that no text on the page header shows.</summary>
    public string Keywords { get; init; } = "";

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

    /// <summary>Whether the header has more to say than the title and tags.</summary>
    public bool HasDetails => Description.Length > 0 || Twin is not null;
}
