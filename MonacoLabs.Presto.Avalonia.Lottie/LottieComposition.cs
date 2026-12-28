using System.Buffers;
using System.ComponentModel;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using SkiaSharp;
using SkiaSharp.Resources;
using SkiaSharp.Skottie;
using SkottieAnimation = SkiaSharp.Skottie.Animation;

namespace MonacoLabs.Presto.Lottie;

/// <summary>
/// A parsed Lottie file: its size, timing and markers, plus the JSON each view builds its own Skottie animation from, so one
/// composition can be shared by any number of views.
/// </summary>
/// <remarks>
/// As an <see cref="IImage"/> it only reports its <see cref="Size"/> for layout and draws nothing, because Skottie animations are
/// not thread-safe and are drawn by the view on the render thread. dotLottie themes and state machines are not supported.
/// </remarks>
[TypeConverter(typeof(LottieCompositionConverter))]
public sealed class LottieComposition : IImage
{
    /// <summary>How long the animation that validated the JSON waits for a first player before it is released.</summary>
    internal static readonly TimeSpan UnclaimedLifetime = TimeSpan.FromSeconds(5);

    /// <summary>The most bytes read from the entries of one dotLottie archive, an image counting once per asset that uses it.</summary>
    internal const int ArchiveLimit = 64 * 1024 * 1024;

    private readonly byte[] _json;
    private SkottieAnimation? _initial;
    private int _builds;

    private LottieComposition(byte[] json, IReadOnlyList<string>? animationIds = null)
    {
        _json = json;
        AnimationIds = animationIds ?? [];
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            Width = Number(root, "w");
            if (!(Width > 0))
                throw new FormatException($"Lottie JSON 'w' must be above 0, not {Width}.");
            Height = Number(root, "h");
            if (!(Height > 0))
                throw new FormatException($"Lottie JSON 'h' must be above 0, not {Height}.");
            FrameRate = Number(root, "fr");
            if (!(FrameRate > 0))
                throw new FormatException($"Lottie JSON 'fr' must be above 0, not {FrameRate}.");
            InPoint = Number(root, "ip");
            OutPoint = Number(root, "op");
            if (!(OutPoint >= InPoint))
                throw new FormatException($"Lottie JSON 'op' ({OutPoint}) must not be below 'ip' ({InPoint}).");
            var markers = root.TryGetProperty("markers", out var array) && array.ValueKind == JsonValueKind.Array
                ? array.EnumerateArray().ToArray()
                : [];
            var starts = markers.Select(Start).ToArray();
            Segments = markers.Select(m => Segment(m, starts)).ToArray();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            throw new FormatException($"Invalid Lottie JSON: {e.Message}", e);
        }
        _initial = CreateAnimation();
        Task.Delay(UnclaimedLifetime).ContinueWith(static (_, composition) => ((LottieComposition)composition!).ReleaseUnclaimed(), this, TaskScheduler.Default);
    }

    /// <summary>Skottie animations built from this composition so far, the one that validated it included.</summary>
    internal int Builds => Volatile.Read(ref _builds);

    /// <summary>The composition width (<c>w</c>).</summary>
    public double Width { get; }

    /// <summary>The composition height (<c>h</c>).</summary>
    public double Height { get; }

    /// <summary>Frames per second (<c>fr</c>).</summary>
    public double FrameRate { get; }

    /// <summary>The first frame (<c>ip</c>).</summary>
    public double InPoint { get; }

    /// <summary>The frame the composition ends at (<c>op</c>), exclusive.</summary>
    public double OutPoint { get; }

    /// <summary>The playing time from <see cref="InPoint"/> to <see cref="OutPoint"/>, in milliseconds.</summary>
    public double Duration => (OutPoint - InPoint) / FrameRate * 1000;

    /// <summary>
    /// The JSON's <c>markers</c> as named frame ranges, in file order: a marker with a duration runs from <c>tm</c> to
    /// <c>tm + dr</c>, and one without runs to the next marker's start or <see cref="OutPoint"/>.
    /// </summary>
    public IReadOnlyList<LottieSegment> Segments { get; }

    /// <summary>The ids in the manifest of the dotLottie file this came from, in manifest order; empty for plain Lottie JSON.</summary>
    public IReadOnlyList<string> AnimationIds { get; }

    /// <summary><see cref="Width"/> by <see cref="Height"/>.</summary>
    public Size Size => new(Width, Height);

    /// <summary>Parses Lottie JSON.</summary>
    /// <exception cref="FormatException"><paramref name="json"/> is not a Lottie animation Skottie can play.</exception>
    public static LottieComposition FromJson(string json) => new(Encoding.UTF8.GetBytes(json));

    /// <summary>
    /// Reads and parses Lottie JSON from <paramref name="stream"/>, or a dotLottie archive's default animation when the stream
    /// starts with a zip signature.
    /// </summary>
    /// <exception cref="FormatException">The stream does not hold a Lottie animation Skottie can play, or is an archive <see cref="FromDotLottie"/> cannot read.</exception>
    public static LottieComposition FromStream(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        if (buffer.GetBuffer().AsSpan(0, (int)buffer.Length).StartsWith("PK\x03\x04"u8))
        {
            buffer.Position = 0;
            return FromDotLottie(buffer);
        }
        var json = buffer.ToArray();
        return new(json.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? json[3..] : json);
    }

    /// <summary>
    /// Reads one animation from a dotLottie (<c>.lottie</c>) archive, with the images it references from the archive embedded.
    /// Themes and state machines in the archive are ignored.
    /// </summary>
    /// <param name="stream">The archive.</param>
    /// <param name="animationId">The manifest id to read; by default the manifest's initial animation, or else its first.</param>
    /// <exception cref="FormatException">The archive is malformed, what is read from it unpacks to more than 64 MB, or the animation is not Lottie Skottie can play.</exception>
    /// <exception cref="ArgumentException">The manifest lists no animation <paramref name="animationId"/>.</exception>
    public static LottieComposition FromDotLottie(Stream stream, string? animationId = null)
    {
        try
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var budget = ArchiveLimit;
            var manifest = Parse(zip.GetEntry("manifest.json") ?? throw new FormatException("dotLottie archive has no manifest.json."), ref budget);
            var ids = manifest["animations"]?.AsArray().Select(Id).ToArray() ?? [];
            var id = animationId ?? (string?)manifest["initial"]?["animation"] ?? (string?)manifest["activeAnimationId"] ?? ids.FirstOrDefault()
                ?? throw new FormatException("dotLottie manifest lists no animations.");
            if (!ids.Contains(id))
            {
                var message = $"dotLottie has no animation '{id}'. Available: {string.Join(", ", ids)}.";
                throw animationId is null ? new FormatException(message) : new ArgumentException(message, nameof(animationId));
            }
            var animation = Parse(zip.GetEntry($"animations/{id}.json") ?? zip.GetEntry($"a/{id}.json")
                ?? throw new FormatException($"dotLottie archive has no JSON for animation '{id}'."), ref budget);
            if (animation["assets"] is JsonArray assets)
            {
                foreach (var asset in assets.OfType<JsonNode>())
                    EmbedImage(zip, asset, ref budget);
            }

            var json = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(json))
                animation.WriteTo(writer);
            return new(json.WrittenSpan.ToArray(), ids);
        }
        // JsonNode reports a repeated key as an ArgumentException for its own "key" parameter.
        catch (Exception e) when (e is JsonException or InvalidOperationException or InvalidDataException or ArgumentException { ParamName: "key" })
        {
            throw new FormatException($"Invalid dotLottie archive: {e.Message}", e);
        }
    }

    /// <summary>
    /// Loads Lottie JSON, or a dotLottie archive's default animation, from an <c>avares://</c> asset, a <c>file://</c> URI or a
    /// plain file path.
    /// </summary>
    /// <exception cref="FormatException">The file is not a Lottie animation Skottie can play.</exception>
    public static LottieComposition Load(Uri uri)
    {
        using var stream = !uri.IsAbsoluteUri ? File.OpenRead(uri.OriginalString)
            : uri.IsFile ? File.OpenRead(uri.LocalPath)
            : AssetLoader.Open(uri);
        return FromStream(stream);
    }

    /// <summary>
    /// Does what <see cref="Load"/> does on a thread pool thread, with the same results and exceptions. In the browser, which has
    /// one thread, it still blocks while it parses.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled; a load already running finishes first, and its result is dropped.</exception>
    public static Task<LottieComposition> LoadAsync(Uri uri, CancellationToken cancellationToken = default) => Task.Run(
        () =>
        {
            try
            {
                return Load(uri);
            }
            finally
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        },
        cancellationToken);

    /// <summary>Finds the first segment called <paramref name="name"/>, ignoring case.</summary>
    public bool TryGetSegment(string name, out LottieSegment segment)
    {
        foreach (var candidate in Segments)
        {
            if (!string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                continue;
            segment = candidate;
            return true;
        }
        segment = default;
        return false;
    }

    /// <summary>True until a player takes the animation that validated the JSON or <see cref="ReleaseUnclaimed"/> disposes it.</summary>
    internal bool HoldsAnimation => Volatile.Read(ref _initial) is not null;

    /// <summary>
    /// Hands the first caller the animation that validated the JSON, while it is still held, and builds a new one for every
    /// other caller; either belongs to the caller, on the one thread that seeks and renders it.
    /// </summary>
    internal SkottieAnimation TakeAnimation() => Interlocked.Exchange(ref _initial, null) ?? CreateAnimation();

    /// <summary>Disposes the validating animation no player took, so a composition loaded ahead of use holds only its JSON.</summary>
    internal void ReleaseUnclaimed() => Interlocked.Exchange(ref _initial, null)?.Dispose();

    private SkottieAnimation CreateAnimation()
    {
        Interlocked.Increment(ref _builds);
        using var data = SKData.CreateCopy(_json);
        using var resources = new DataUriResourceProvider(preDecode: true);
        using var builder = SkottieAnimation.CreateBuilder(AnimationBuilderFlags.None).SetResourceProvider(resources);
        return builder.Build(data) ?? throw new FormatException("Skottie cannot parse this Lottie JSON.");
    }

    void IImage.Draw(DrawingContext context, Rect sourceRect, Rect destRect) { }

    private static string Id(JsonNode? animation) =>
        (string)(animation ?? throw new FormatException("dotLottie manifest lists a null animation."))["id"]!;

    private static JsonNode Parse(ZipArchiveEntry entry, ref int budget)
    {
        using var content = Read(entry, ref budget);
        return JsonNode.Parse(content) ?? throw new FormatException($"dotLottie entry '{entry.FullName}' is null.");
    }

    // Counts what is unpacked, since an entry's declared length comes from the archive.
    private static MemoryStream Read(ZipArchiveEntry entry, ref int budget)
    {
        var content = new MemoryStream();
        using var stream = entry.Open();
        var buffer = new byte[81920];
        while (stream.Read(buffer) is > 0 and var read)
        {
            budget -= read;
            if (budget < 0)
                throw new FormatException($"dotLottie archive unpacks to more than {ArchiveLimit >> 20} MB.");
            content.Write(buffer, 0, read);
        }
        content.Position = 0;
        return content;
    }

    // Skottie's ResourceProvider cannot be subclassed from C#, so archive images are inlined as data URIs.
    private static void EmbedImage(ZipArchive zip, JsonNode asset, ref int budget)
    {
        if ((string?)asset["p"] is not { } file || file.StartsWith("data:", StringComparison.Ordinal))
            return;
        var folder = ((string?)asset["u"] ?? "").TrimStart('/');
        if ((zip.GetEntry(folder + file) ?? zip.GetEntry("images/" + file) ?? zip.GetEntry("i/" + file)) is not { } entry)
            return;
        using var image = Read(entry, ref budget);
        asset["u"] = "";
        asset["p"] = $"data:image/{Path.GetExtension(file).TrimStart('.')};base64,{Convert.ToBase64String(image.GetBuffer(), 0, (int)image.Length)}";
        asset["e"] = 1;
    }

    private static double Number(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && double.IsFinite(value.GetDouble())
            ? value.GetDouble()
            : throw new FormatException($"Lottie JSON has no finite number '{name}'.");

    private static double Start(JsonElement marker) => marker.TryGetProperty("tm", out var start) ? start.GetDouble() : 0;

    private LottieSegment Segment(JsonElement marker, double[] starts)
    {
        var start = Start(marker);
        var duration = marker.TryGetProperty("dr", out var dr) ? dr.GetDouble() : 0;
        return new(
            marker.TryGetProperty("cm", out var comment) ? MarkerName(comment.GetString() ?? "") : "",
            start,
            duration > 0 ? start + duration : starts.Where(s => s > start).DefaultIfEmpty(OutPoint).Min());
    }

    // Some exporters write the comment as a JSON object string, {"name":"hover"}.
    private static string MarkerName(string comment)
    {
        if (!comment.TrimStart().StartsWith('{'))
            return comment;
        try
        {
            using var document = JsonDocument.Parse(comment);
            return document.RootElement.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                ? name.GetString()!
                : comment;
        }
        catch (JsonException)
        {
            return comment;
        }
    }
}
