using System.IO.Compression;
using System.Text;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Lottie;
using SkiaSharp;

namespace MonacoLabs.Presto.Tests.Lottie;

/// <summary>A <see cref="LottieComposition"/> read from a dotLottie archive, or from JSON with embedded images.</summary>
public sealed class DotLottieTests : CompositorTestBase
{
    private const string Manifest = """{"version":"1","animations":[{"id":"badge"},{"id":"blank"}]}""";
    private const string Blank = """{"v":"5.7.0","fr":30,"ip":0,"op":60,"w":50,"h":50,"layers":[]}""";
    private const string RedAsset = """{"id":"img","w":40,"h":40,"u":"/images/","p":"red.png","e":0}""";

    // A 100x100 composition showing a 40x40 image asset at (10, 10).
    private static string Badge(string asset) => $$$"""
        {"v":"5.7.0","fr":30,"ip":0,"op":30,"w":100,"h":100,"assets":[{{{asset}}}],"layers":[
        {"ty":2,"ind":1,"refId":"img","ip":0,"op":30,"st":0,
        "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[10,10]},"a":{"a":0,"k":[0,0]},"s":{"a":0,"k":[100,100]}}
        }]}
        """;

    private static byte[] RedPng()
    {
        using var bitmap = new SKBitmap(40, 40);
        bitmap.Erase(SKColors.Red);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    internal static MemoryStream Archive(string? manifest = Manifest, string? badge = null, byte[]? image = null, params (string Name, string Content)[] extra)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, byte[] content)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(content);
            }

            if (manifest is not null)
                Add("manifest.json", Encoding.UTF8.GetBytes(manifest));
            Add("animations/badge.json", Encoding.UTF8.GetBytes(badge ?? Badge(RedAsset)));
            Add("animations/blank.json", Encoding.UTF8.GetBytes(Blank));
            Add("images/red.png", image ?? RedPng());
            foreach (var (name, content) in extra)
                Add(name, Encoding.UTF8.GetBytes(content));
        }
        stream.Position = 0;
        return stream;
    }

    [AvaloniaFact]
    public void TheFirstAnimationIsReadByDefaultAndTheManifestIdsAreListed()
    {
        var composition = LottieComposition.FromDotLottie(Archive());

        Assert.Equal(100, composition.Width);
        Assert.Equal(["badge", "blank"], composition.AnimationIds);
        Assert.Empty(LottieComposition.FromJson(Blank).AnimationIds);
    }

    [AvaloniaFact]
    public void TheManifestsInitialAnimationIsReadByDefault()
    {
        var manifest = """{"animations":[{"id":"badge"},{"id":"blank"}],"initial":{"animation":"blank"}}""";

        Assert.Equal(50, LottieComposition.FromDotLottie(Archive(manifest)).Width);
    }

    [AvaloniaFact]
    public void AnAnimationIsReadById() =>
        Assert.Equal(60, LottieComposition.FromDotLottie(Archive(), "blank").OutPoint);

    [AvaloniaFact]
    public void FromStreamDetectsTheZipSignature() =>
        Assert.Equal(["badge", "blank"], LottieComposition.FromStream(Archive()).AnimationIds);

    [AvaloniaFact]
    public void AnArchiveImageIsDrawnWhereItsLayerSits()
    {
        var view = LottieViewTests.Place(new LottieView { Composition = LottieComposition.FromDotLottie(Archive()) });

        Assert.Equal(Colors.Black, Row(view, 30)[5]);
        Assert.Equal(Colors.Red, Row(view, 30)[10]);
        Assert.Equal(Colors.Red, Row(view, 30)[49]);
        Assert.Equal(Colors.Black, Row(view, 30)[50]);
        Assert.Equal(Colors.Black, Row(view, 60)[30]);
    }

    [AvaloniaFact]
    public void ADataUriImageInPlainJsonIsDrawn()
    {
        var uri = "data:image/png;base64," + Convert.ToBase64String(RedPng());
        var composition = LottieComposition.FromJson(Badge($$"""{"id":"img","w":40,"h":40,"u":"","p":"{{uri}}","e":1}"""));
        var view = LottieViewTests.Place(new LottieView { Composition = composition });

        Assert.Equal(Colors.Red, Row(view, 30)[30]);
        Assert.Equal(Colors.Black, Row(view, 60)[30]);
    }

    [AvaloniaFact]
    public void ThemesAndStateMachinesAreIgnored()
    {
        var manifest = """
            {"animations":[{"id":"badge"}],"themes":[{"id":"dark"}],"stateMachines":[{"id":"toggle"}],
            "initial":{"animation":"badge","themeId":"dark","stateMachine":"toggle"}}
            """;
        var archive = Archive(manifest, extra: [("themes/dark.json", "not json"), ("s/toggle.json", "not json"), ("states/toggle.json", "not json")]);

        var view = LottieViewTests.Place(new LottieView { Composition = LottieComposition.FromDotLottie(archive) });

        Assert.Equal(Colors.Red, Row(view, 30)[30]);
        Assert.Equal(Colors.Black, Row(view, 60)[30]);
    }

    [AvaloniaFact]
    public void AMissingManifestThrowsFormatException()
    {
        var error = Assert.Throws<FormatException>(() => LottieComposition.FromDotLottie(Archive(manifest: null)));

        Assert.Contains("manifest.json", error.Message);
    }

    [AvaloniaTheory]
    [InlineData(""" "initial":{"animation":"missing"} """)]
    [InlineData(""" "activeAnimationId":"missing" """)]
    public void ADefaultAnimationTheManifestDoesNotListThrowsFormatException(string chosen)
    {
        var manifest = $$"""{"animations":[{"id":"badge"},{"id":"blank"}],{{chosen}}}""";

        var error = Assert.Throws<FormatException>(() => LottieComposition.FromStream(Archive(manifest)));

        Assert.Contains("'missing'", error.Message);
        Assert.Contains("badge, blank", error.Message);
    }

    [AvaloniaTheory]
    [InlineData("""{"animations":[null]}""", Blank)]
    [InlineData("""{"animations":[null,{"id":"badge"}]}""", Blank)]
    [InlineData("""{"animations":[{"id":"badge"}],"animations":[{"id":"badge"}]}""", Blank)]
    [InlineData(Manifest, """{"fr":30,"ip":0,"op":60,"w":50,"w":50,"h":50,"layers":[]}""")]
    [InlineData(Manifest, """{"fr":30,"ip":0,"op":60,"w":50,"h":50,"layers":[],"assets":[{"id":"img","p":"red.png","p":"red.png"}]}""")]
    public void AMalformedManifestOrAssetListThrowsFormatException(string manifest, string badge) =>
        Assert.Throws<FormatException>(() => LottieComposition.FromDotLottie(Archive(manifest, badge)));

    [AvaloniaFact]
    public void ANullAssetIsSkipped()
    {
        var archive = Archive(badge: Badge("null," + RedAsset));

        var view = LottieViewTests.Place(new LottieView { Composition = LottieComposition.FromDotLottie(archive) });

        Assert.Equal(Colors.Red, Row(view, 30)[30]);
    }

    [AvaloniaFact]
    public void AnArchiveThatUnpacksPastTheLimitThrowsFormatException()
    {
        // Eight uses leave 8 KB of the limit for the JSON.
        var image = RedPng();
        Array.Resize(ref image, LottieComposition.ArchiveLimit / 8 - 1024);
        MemoryStream Using(int uses) => Archive(badge: Badge(string.Join(",", Enumerable.Repeat(RedAsset, uses))), image: image);

        Assert.Equal(100, LottieComposition.FromDotLottie(Using(8)).Width);
        var error = Assert.Throws<FormatException>(() => LottieComposition.FromDotLottie(Using(9)));

        Assert.Contains("64 MB", error.Message);
    }

    [AvaloniaFact]
    public void AnUnknownAnimationIdThrowsListingTheAvailableIds()
    {
        var error = Assert.Throws<ArgumentException>(() => LottieComposition.FromDotLottie(Archive(), "missing"));

        Assert.Contains("'missing'", error.Message);
        Assert.Contains("badge, blank", error.Message);
    }
}
