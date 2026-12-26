using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PrestoGallery.ViewModels;

/// <summary>A section as the nav shows it: the pages matching the search under their subheadings, and whether it is expanded.</summary>
public sealed partial class NavSection : ObservableObject
{
    private readonly GallerySection _section;
    private readonly object[] _rows;
    private bool _searching;
    private bool _ownExpanded = true;

    public NavSection(GallerySection section)
    {
        _section = section;
        _rows = [.. section.Groups.SelectMany(group => group.Name.Length == 0 ? group.Pages : group.Pages.Prepend<object>(group))];
        Pages = [.. section.Pages];
        Rows = [.. _rows];
    }

    public string Name => _section.Name;

    /// <summary>The section with no header, whose pages sit above every other section and stay expanded.</summary>
    public bool IsPinned => _section.IsPinned;

    /// <summary>The section's pages that match the search, in catalog order.</summary>
    public ObservableCollection<GalleryPage> Pages { get; }

    /// <summary>What the nav shows under the section: <see cref="Pages"/>, each group's led by its <see cref="GalleryGroup"/> subheading.</summary>
    public ObservableCollection<object> Rows { get; }

    /// <summary>Forced on while a search is active and for the pinned section; otherwise the user's own choice.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    partial void OnIsExpandedChanged(bool value)
    {
        if (IsPinned && !value)
            IsExpanded = true;
        else if (!_searching)
            _ownExpanded = value;
    }

    // A section or group name match shows all its pages; a tag matches by its whole name or the start of it.
    internal bool Filter(string query)
    {
        var all = query.Length == 0 || (!IsPinned && Name.Contains(query, StringComparison.OrdinalIgnoreCase));
        var shown = new HashSet<GalleryPage>(_section.Groups.SelectMany(group =>
            all || (group.Name.Length > 0 && group.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                ? group.Pages
                : group.Pages.Where(page => Matches(page, query))));
        Sync(Pages, _section.Pages, shown.Contains);
        Sync(Rows, _rows, row => row is GalleryPage page ? shown.Contains(page) : ((GalleryGroup)row).Pages.Any(shown.Contains));
        _searching = query.Length > 0;
        IsExpanded = _searching || _ownExpanded;
        return Pages.Count > 0;
    }

    private static bool Matches(GalleryPage page, string query) =>
        page.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || page.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
        || page.Keywords.Contains(query, StringComparison.OrdinalIgnoreCase)
        || page.Tags.Any(tag => tag.StartsWith(query, StringComparison.OrdinalIgnoreCase));

    internal static void Sync<T>(ObservableCollection<T> visible, IEnumerable<T> catalog, Func<T, bool> show)
    {
        var index = 0;
        foreach (var item in catalog)
        {
            var shown = index < visible.Count && EqualityComparer<T>.Default.Equals(visible[index], item);
            if (!show(item))
            {
                if (shown)
                    visible.RemoveAt(index);
                continue;
            }
            if (!shown)
                visible.Insert(index, item);
            index++;
        }
    }
}
