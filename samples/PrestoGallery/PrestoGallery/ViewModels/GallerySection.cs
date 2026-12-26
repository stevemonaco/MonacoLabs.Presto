using System.Collections.Generic;
using System.Linq;

namespace PrestoGallery.ViewModels;

/// <summary>A named group of gallery pages, shown as one root in the nav; the pinned section has no name and shows no header.</summary>
public sealed record GallerySection(string Name, IReadOnlyList<GalleryGroup> Groups)
{
    /// <summary>Every page of the section, group by group.</summary>
    public IReadOnlyList<GalleryPage> Pages { get; } = [.. Groups.SelectMany(group => group.Pages)];

    public bool IsPinned => Name.Length == 0;
}
