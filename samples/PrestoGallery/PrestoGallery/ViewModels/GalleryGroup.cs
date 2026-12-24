using System.Collections.Generic;

namespace PrestoGallery.ViewModels;

/// <summary>Pages under one subheading of a section; a group with no name shows no subheading.</summary>
public sealed record GalleryGroup(string Name, IReadOnlyList<GalleryPage> Pages);
