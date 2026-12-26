using System.ComponentModel;
using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindings;

namespace MonacoLabs.Presto.Bindings;

/// <summary>
/// The reduced-motion flags of <see cref="Presto.Engine"/> as one bindable value, listening to the engine only while something listens to it.
/// Bindings listen weakly, so it roots no view.
/// </summary>
internal sealed class ReducedMotionSource : INotifyPropertyChanged
{
    private static readonly ClrPropertyInfo s_reduced = new(nameof(Reduced), static source => ((ReducedMotionSource)source).Reduced, null, typeof(bool));

    public static ReducedMotionSource Shared { get; } = new();

    private PropertyChangedEventHandler? _propertyChanged;

    public event PropertyChangedEventHandler? PropertyChanged
    {
        add
        {
            if (_propertyChanged is null)
                Presto.Engine.ReducedMotionChanged += OnReducedMotionChanged;
            _propertyChanged += value;
        }
        remove
        {
            _propertyChanged -= value;
            if (_propertyChanged is null)
                Presto.Engine.ReducedMotionChanged -= OnReducedMotionChanged;
        }
    }

    public bool Reduced => Presto.Engine.OwnDefaults is { ReducedMotion: true } or { ReduceAll: true };

    public CompiledBinding Bind(bool invert)
    {
        var path = new CompiledBindingPathBuilder().Property(s_reduced, PropertyInfoAccessorFactory.CreateInpcPropertyAccessor);
        return new CompiledBinding((invert ? path.Not() : path).Build()) { Source = this, Mode = BindingMode.OneWay };
    }

    private void OnReducedMotionChanged(Engine engine) => _propertyChanged?.Invoke(this, new(nameof(Reduced)));
}
