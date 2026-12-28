using System.ComponentModel;
using System.Globalization;

namespace MonacoLabs.Presto.Lottie;

/// <summary>
/// Converts a URI string to a <see cref="LottieComposition"/>: an <c>avares://</c> URI to one instance shared for as long as
/// something holds it, and any other through <see cref="LottieComposition.Load"/>.
/// </summary>
public sealed class LottieCompositionConverter : TypeConverter
{
    private static readonly Dictionary<Uri, WeakReference<LottieComposition>> s_shared = [];

    /// <inheritdoc/>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc/>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
        value is string uri ? Convert(new Uri(uri, UriKind.RelativeOrAbsolute)) : base.ConvertFrom(context, culture, value);

    private static LottieComposition Convert(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme != "avares")
            return LottieComposition.Load(uri);
        lock (s_shared)
        {
            if (s_shared.TryGetValue(uri, out var reference) && reference.TryGetTarget(out var shared))
                return shared;
            var composition = LottieComposition.Load(uri);
            s_shared[uri] = new(composition);
            return composition;
        }
    }
}
