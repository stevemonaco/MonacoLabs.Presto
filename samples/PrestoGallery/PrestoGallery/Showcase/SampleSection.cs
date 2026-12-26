using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.LogicalTree;

namespace PrestoGallery.Showcase;

/// <summary>
/// One sample of a page: its name and a one-line summary over the stage, which is the content, with its notes and code
/// folded under the stage behind buttons in the header.
/// </summary>
public sealed class SampleSection : ContentControl
{
    public static readonly StyledProperty<string?> HeaderProperty = AvaloniaProperty.Register<SampleSection, string?>(nameof(Header));

    public static readonly StyledProperty<string?> SummaryProperty = AvaloniaProperty.Register<SampleSection, string?>(nameof(Summary));

    public static readonly StyledProperty<object?> NotesProperty = AvaloniaProperty.Register<SampleSection, object?>(nameof(Notes));

    public static readonly StyledProperty<object?> CodeProperty = AvaloniaProperty.Register<SampleSection, object?>(nameof(Code));

    public static readonly StyledProperty<bool> IsNotesOpenProperty = AvaloniaProperty.Register<SampleSection, bool>(nameof(IsNotesOpen));

    public static readonly StyledProperty<bool> IsCodeOpenProperty = AvaloniaProperty.Register<SampleSection, bool>(nameof(IsCodeOpen));

    public static readonly StyledProperty<bool> UsesSkslProperty = AvaloniaProperty.Register<SampleSection, bool>(nameof(UsesSksl));

    public static readonly AttachedProperty<bool> ShowAllCodeProperty =
        AvaloniaProperty.RegisterAttached<SampleSection, Control, bool>("ShowAllCode", inherits: true);

    private bool _startsOpen;

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string? Summary
    {
        get => GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    public object? Notes
    {
        get => GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    /// <summary>Everything the sample prints: a <see cref="CodePanel"/>, a <see cref="CodeTabs"/> or a panel of several.</summary>
    public object? Code
    {
        get => GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    public bool IsNotesOpen
    {
        get => GetValue(IsNotesOpenProperty);
        set => SetValue(IsNotesOpenProperty, value);
    }

    public bool IsCodeOpen
    {
        get => GetValue(IsCodeOpenProperty);
        set => SetValue(IsCodeOpenProperty, value);
    }

    /// <summary>Whether the sample needs an SkSL shader, its own or one inside a control such as <c>Glass</c>, which shows a tag beside its name.</summary>
    public bool UsesSksl
    {
        get => GetValue(UsesSkslProperty);
        set => SetValue(UsesSkslProperty, value);
    }

    public static bool GetShowAllCode(Control control) => control.GetValue(ShowAllCodeProperty);

    /// <summary>Opens the code of every section under <paramref name="control"/>, or returns each to how it starts.</summary>
    public static void SetShowAllCode(Control control, bool value) => control.SetValue(ShowAllCodeProperty, value);

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _startsOpen = IsCodeOpen;
        IsCodeOpen |= GetShowAllCode(this);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NotesProperty || change.Property == CodeProperty)
        {
            if (change.OldValue is ILogical old)
                LogicalChildren.Remove(old);
            if (change.NewValue is ILogical added)
                LogicalChildren.Add(added);
        }
        else if (change.Property == ShowAllCodeProperty && IsInitialized)
        {
            IsCodeOpen = _startsOpen || GetShowAllCode(this);
        }
    }

    // A registered presenter shares this control's logical children, so it does not add the notes and code a second time.
    protected override bool RegisterContentPresenter(ContentPresenter presenter) =>
        base.RegisterContentPresenter(presenter) || presenter.Name is "PART_Notes" or "PART_Code";
}
