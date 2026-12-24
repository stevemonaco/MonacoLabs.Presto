using Avalonia;
using Avalonia.Controls.Primitives;

namespace PrestoGallery.Showcase;

/// <summary>A page's longer explanation behind a header, collapsed until asked for, in the chrome of a collapsed <see cref="CodePanel"/>.</summary>
public sealed class NotesPanel : HeaderedContentControl
{
    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<NotesPanel, bool>(nameof(IsExpanded));

    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }
}
