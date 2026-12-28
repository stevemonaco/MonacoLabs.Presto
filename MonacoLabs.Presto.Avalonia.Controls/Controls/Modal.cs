using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Effects;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A dialog over a scrim that covers its host: <see cref="Open(Visual?)"/> reveals its content in a circle grown from an
/// element's center, and Escape, a tap on the scrim or <see cref="Close"/> closes it and gives focus back to the opener.
/// </summary>
/// <remarks>
/// <para>
/// It fills its host, such as a page's panel over the view it covers, and draws its content over the scrim; the content's
/// own alignment places it. While it is open, the scrim stops input to the host, and focus moves into it. The scrim fades
/// in with <see cref="Recipes.Fade"/> and out with <see cref="Recipes.FadeOut"/>; <see cref="BackdropBlur"/> blurs whatever
/// lies behind it, and <see cref="Backdrop"/> one named element. Opened from an origin, the content grows from there with <c>ClipCircle</c> and shrinks back into it on
/// close. Opened without one, it shows at once, for content that animates in by itself, such as a shared element or the
/// entrances <see cref="Presence.EnterOnShowProperty"/> replays inside it, and fades out on close.
/// Opening it closes the light-dismiss popups on its window, such as the flyout holding the button that opened it.
/// </para>
/// <para>
/// Closing hides the scrim and the content through <see cref="Presence"/>'s held hide
/// (<see cref="PresenceHideMode.Hold"/>), so they take no input while their exits play, and opening again before those
/// end plays the exits back from where they stand. <see cref="Presence.ExitOnHideProperty"/> on <see cref="Content"/> also
/// plays the exits inside it, timed against the modal's own by <see cref="Presence.HideOrderProperty"/>.
/// </para>
/// <para>
/// Under <see cref="PrestoDefaults.ReducedMotion"/>, read at each open and close, the content shows and hides at once
/// while the scrim still fades.
/// </para>
/// </remarks>
public sealed class Modal : Control
{
    /// <summary>The dialog; it gives the modal its look and places itself through its alignment.</summary>
    public static readonly StyledProperty<Control?> ContentProperty =
        AvaloniaProperty.Register<Modal, Control?>(nameof(Content));

    /// <summary>
    /// Whether the modal is open. Setting it true opens it from the pending <see cref="IsOriginProperty"/> origin, or
    /// without one.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Modal, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>The scrim over the host; null shows none and leaves a tap there to the host.</summary>
    public static readonly StyledProperty<IBrush?> ScrimProperty =
        AvaloniaProperty.Register<Modal, IBrush?>(nameof(Scrim), Dismissal.Scrim);

    /// <summary>
    /// The element under the modal that blurs while it is open, such as the view it covers. Replaced while open, the old one
    /// unblurs and the new one blurs.
    /// </summary>
    public static readonly StyledProperty<Control?> BackdropProperty =
        AvaloniaProperty.Register<Modal, Control?>(nameof(Backdrop));

    /// <summary>
    /// The blur radius of whatever lies behind the scrim while the modal is open, animated in on open and out on close; 0,
    /// the default, blurs nothing. Changed while open, the blur animates to the new radius.
    /// </summary>
    public static readonly StyledProperty<double> BackdropBlurProperty =
        AvaloniaProperty.Register<Modal, double>(nameof(BackdropBlur));

    /// <summary>Whether the user can dismiss the modal; false refuses without raising <see cref="Dismissing"/>. Defaults to true.</summary>
    public static readonly StyledProperty<bool> CanDismissProperty =
        AvaloniaProperty.Register<Modal, bool>(nameof(CanDismiss), true);

    /// <summary>Plays on <see cref="Content"/> each time a dismissal is refused, restarting if it still plays, and reverts when it completes; null plays nothing.</summary>
    public static readonly StyledProperty<AnimationBuilder?> RefusalProperty =
        AvaloniaProperty.Register<Modal, AnimationBuilder?>(nameof(Refusal));

    /// <summary>
    /// Makes the element's <see cref="Button.Click"/> (a <see cref="Button"/>) or <see cref="InputElement.Tapped"/> (any
    /// other element) the origin of a modal that opens without one before the dispatcher's next job, such as through a
    /// bound <see cref="IsOpen"/> the element's command sets.
    /// </summary>
    public static readonly AttachedProperty<bool> IsOriginProperty =
        AvaloniaProperty.RegisterAttached<Modal, InputElement, bool>("IsOrigin");

    /// <summary>
    /// Makes the element, inside the content, take focus as the modal opens: the first such element in tree order that is
    /// focusable, enabled and effectively visible, or else the content's panel.
    /// </summary>
    public static readonly AttachedProperty<bool> IsInitialFocusProperty =
        AvaloniaProperty.RegisterAttached<Modal, InputElement, bool>("IsInitialFocus");

    private const double BackdropRadius = 6;

    private static Visual? s_pendingOrigin;

    private readonly Border _scrim = new() { IsVisible = false, IsHitTestVisible = false };
    private readonly Decorator _panel = new() { IsVisible = false, IsHitTestVisible = false, Focusable = true };
    private readonly VisualLayerManager _layers = Dismissal.CreateLayers();
    private Point? _origin;
    private IInputElement? _opener;
    private IInputElement? _lastFocused;
    private bool _present;

    static Modal()
    {
        KeyboardNavigation.TabNavigationProperty.OverrideDefaultValue<Modal>(KeyboardNavigationMode.Cycle);
        Button.ClickEvent.AddClassHandler<Button>((button, _) => Pend(button));
        TappedEvent.AddClassHandler<InputElement>((element, _) =>
        {
            if (element is not Button)
                Pend(element);
        });
    }

    /// <summary>Creates a closed modal.</summary>
    public Modal()
    {
        _scrim.Bind(Border.BackgroundProperty, this.GetObservable(ScrimProperty));
        _scrim.Tapped += (_, e) =>
        {
            e.Handled = true;
            AskToDismiss(DismissReason.Scrim);
        };
        Dismissal.Attach(this, IsOpenProperty, AskToDismiss);
        _panel.Child = _layers;
        Presence.SetEnterOnShow(_panel, true);
        _panel.LostFocus += (_, e) => _lastFocused = IsOpen ? e.OldFocusedElement : null;
        VisualChildren.Add(_scrim);
        VisualChildren.Add(_panel);
        LogicalChildren.Add(_scrim);
        LogicalChildren.Add(_panel);
    }

    /// <summary>Raised when the modal starts to close, however it was closed.</summary>
    public event EventHandler? Closed;

    /// <summary>Raised when the user asks to dismiss the modal, before it closes; canceling it keeps the modal open.</summary>
    public event EventHandler<DismissingEventArgs>? Dismissing;

    /// <inheritdoc cref="ContentProperty"/>
    [Content]
    public Control? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <inheritdoc cref="IsOpenProperty"/>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <inheritdoc cref="ScrimProperty"/>
    public IBrush? Scrim
    {
        get => GetValue(ScrimProperty);
        set => SetValue(ScrimProperty, value);
    }

    /// <inheritdoc cref="BackdropProperty"/>
    public Control? Backdrop
    {
        get => GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    /// <inheritdoc cref="BackdropBlurProperty"/>
    public double BackdropBlur
    {
        get => GetValue(BackdropBlurProperty);
        set => SetValue(BackdropBlurProperty, value);
    }

    /// <inheritdoc cref="CanDismissProperty"/>
    public bool CanDismiss
    {
        get => GetValue(CanDismissProperty);
        set => SetValue(CanDismissProperty, value);
    }

    /// <inheritdoc cref="RefusalProperty"/>
    public AnimationBuilder? Refusal
    {
        get => GetValue(RefusalProperty);
        set => SetValue(RefusalProperty, value);
    }

    /// <summary>
    /// Opens the modal, revealing its content from the center of <paramref name="from"/>, mapped through screen coordinates
    /// when it is under another visual root; without one, from the pending <see cref="IsOriginProperty"/> origin or at once.
    /// Called while open, it only replaces the origin the close shrinks into.
    /// </summary>
    public void Open(Visual? from = null) => Reveal(from is null ? null : CenterOf(from));

    /// <summary>
    /// Opens the modal, revealing its content from <paramref name="origin"/>, in the modal's coordinates. Called while open,
    /// it only replaces the origin the close shrinks into.
    /// </summary>
    public void Open(Point origin) => Reveal(origin);

    /// <summary>Closes the modal, shrinking its content back into the origin it opened from, whatever <see cref="CanDismiss"/> says.</summary>
    public void Close() => IsOpen = false;

    /// <summary>Gets whether <paramref name="element"/>'s activation is the origin of a modal opening without one.</summary>
    public static bool GetIsOrigin(InputElement element) => element.GetValue(IsOriginProperty);

    /// <summary>Sets whether <paramref name="element"/>'s activation is the origin of a modal opening without one.</summary>
    public static void SetIsOrigin(InputElement element, bool value) => element.SetValue(IsOriginProperty, value);

    /// <summary>Gets whether <paramref name="element"/> takes focus as the modal it is in opens.</summary>
    public static bool GetIsInitialFocus(InputElement element) => element.GetValue(IsInitialFocusProperty);

    /// <summary>Sets whether <paramref name="element"/> takes focus as the modal it is in opens.</summary>
    public static void SetIsInitialFocus(InputElement element, bool value) => element.SetValue(IsInitialFocusProperty, value);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsOpenProperty)
        {
            Toggle(IsOpen);
        }
        else if (change.Property == ContentProperty)
        {
            _layers.Child = Content;
            _lastFocused = null;
        }
        else if (change.Property == BackdropProperty && IsOpen && _present)
        {
            BlurBackdrop(change.GetOldValue<Control?>(), 0, Recipes.Tokens.Medium);
            BlurBackdrop(Backdrop, BackdropRadius, Recipes.Tokens.Medium);
        }
        else if (change.Property == BackdropBlurProperty && IsOpen)
        {
            BlurBehind(BackdropBlur);
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Animate.AddVisibilityHandler(this, HandleVisibilityChanged);
        Follow(IsShown());
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Animate.RemoveVisibilityHandler(this, HandleVisibilityChanged);
        Follow(false);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new OverlayPeer(this, _panel, () => IsOpen, () => AutomationControlType.Window);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _scrim.Measure(availableSize);
        _panel.Measure(availableSize);
        // Measured even while the panel is hidden, so opening and closing never change the host's layout.
        _layers.Measure(availableSize);
        return _layers.DesiredSize;
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _scrim.Arrange(new Rect(finalSize));
        _panel.Arrange(new Rect(finalSize));
        return finalSize;
    }

    private static void Pend(InputElement element)
    {
        if (!GetIsOrigin(element))
            return;
        s_pendingOrigin = element;
        Dispatcher.UIThread.Post(() =>
        {
            if (s_pendingOrigin == element)
                s_pendingOrigin = null;
        });
    }

    private Point? CenterOf(Visual from)
    {
        var center = new Point(from.Bounds.Width / 2, from.Bounds.Height / 2);
        if (OverlayLayers.Between(from, this) is { } toModal)
            return center * toModal;
        return TopLevel.GetTopLevel(from) is null || TopLevel.GetTopLevel(this) is null ? null : this.PointToClient(from.PointToScreen(center));
    }

    private void Reveal(Point? origin)
    {
        _origin = origin;
        IsOpen = true;
    }

    private void AskToDismiss(DismissReason reason)
    {
        // A press held while the modal closes still taps the scrim.
        if (!IsOpen)
            return;
        if (Dismissal.Allows(this, CanDismiss, Dismissing, reason))
            Close();
        else if (IsOpen)
            Animate.Refuse(Content, Refusal);
    }

    private void HandleVisibilityChanged(object? sender, EventArgs e) => Follow(IsShown());

    // While a subtree is cut off, Avalonia reports a hidden modal in it as effectively visible, so the ancestors tell.
    private bool IsShown() => TopLevel.GetTopLevel(this) is not null && this.GetSelfAndVisualAncestors().All(visual => visual.IsVisible);

    private void Follow(bool present)
    {
        if (present == _present)
            return;
        _present = present;
        if (!IsOpen)
            return;
        BlurBackdrop(Backdrop, present ? BackdropRadius : 0, 0);
        if (!present)
            return;
        _opener ??= FocusedElement();
        // Posted: the content attaches after the modal.
        Dispatcher.UIThread.Post(() =>
        {
            if (IsOpen && _present && !_panel.IsKeyboardFocusWithin)
                FocusInitial();
        });
    }

    private IInputElement? FocusedElement() => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

    private void Toggle(bool open)
    {
        var reduced = Engine.Current.Defaults.ReducedMotion;
        if (open)
        {
            if (_present)
                _opener = FocusedElement();
            if (_origin is null && s_pendingOrigin is { } pending)
                _origin = CenterOf(pending);
            Presence.SetEnter(_scrim, Recipes.Fade());
            Presence.SetEnter(_panel, reduced || _origin is not { } at ? null : Recipes.CircularReveal(new RelativePoint(at, RelativeUnit.Absolute)));
        }
        else
        {
            Presence.SetExit(_scrim, Recipes.FadeOut());
            Presence.SetExit(_panel, reduced ? null : _origin is { } at ? Shrink(at) : Recipes.FadeOut());
            _origin = null;
            if (Content is { } content)
            {
                Animate.Refuse(content, null);
                Presence.SetExitOnHide(_panel, !reduced && Presence.GetExitOnHide(content));
                Presence.SetHideOrder(_panel, Presence.GetHideOrder(content));
            }
        }
        _scrim.IsHitTestVisible = _panel.IsHitTestVisible = open;
        _scrim.IsVisible = _panel.IsVisible = open;
        OverlayPeer.Refresh(this);
        if (_present)
            BlurBackdrop(Backdrop, open ? BackdropRadius : 0, Recipes.Tokens.Medium);
        BlurBehind(open ? BackdropBlur : 0);
        if (open)
        {
            if (!_present)
                return;
            FocusInitial();
            // Last, since a closing popup can move focus or run code that closes the modal again.
            OpenPopups.CloseFor(this, KeepFocus);
            KeepFocus();
            return;
        }
        if (_present)
            _opener?.Focus();
        _opener = null;
        _lastFocused = null;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    // A popup can hand focus to its target as it closes.
    private void KeepFocus()
    {
        if (IsOpen && !_panel.IsKeyboardFocusWithin && _lastFocused?.Focus() != true)
            FocusInitial();
    }

    private void FocusInitial()
    {
        if (Content is { } content)
        {
            foreach (var visual in content.GetSelfAndVisualDescendants())
            {
                if (visual is InputElement element && GetIsInitialFocus(element) && element.Focus())
                    return;
            }
        }

        _panel.Focus();
    }

    private static void BlurBackdrop(Control? backdrop, double radius, double duration) =>
        backdrop?.Animate(b => b.Blur(radius).Duration(duration).Ease(Recipes.Tokens.Ease));

    private void BlurBehind(double radius)
    {
        if (radius <= 0 && BackdropComposer.Get(_scrim) <= 0)
            return;
        _scrim.Animate(b => b.BackdropBlur(radius).Duration(Recipes.Tokens.Medium).Ease(Recipes.Tokens.Ease));
    }

    private static AnimationBuilder Shrink(Point at)
    {
        var center = TweenValue.Of(new RelativePoint(at, RelativeUnit.Absolute));
        return Presto.Build().ClipCircle(0).ClipCircleCenter(from: center, to: center).Duration(Recipes.Tokens.Medium).Ease(Recipes.Tokens.Ease);
    }
}
