#:property PublishAot=false
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static L;

// Generates the CC0 Lottie JSON and dotLottie (.lottie) showcase assets in samples/PrestoGallery/PrestoGallery/Assets/Lottie/.
// Run from repo root: dotnet run tools/lottie-assets/generate.cs

var root = Directory.GetCurrentDirectory();
var outDir = Path.Combine(root, "samples", "PrestoGallery", "PrestoGallery", "Assets", "Lottie");
Directory.CreateDirectory(outDir);

var jsonOptions = new JsonSerializerOptions { WriteIndented = false };

WriteJson("spinner.json", BuildSpinner());
WriteJson("toggle.json", BuildToggle());
WriteJson("orrery.json", BuildOrrery());
WriteJson("rocket.json", BuildRocket());
WriteJson("blossom.json", BuildBlossom());
WriteDotLottie("trophy.lottie", "trophy", BuildTrophy());

Console.WriteLine($"Generated 6 Lottie assets in {outDir}");
return;

void WriteJson(string name, JsonObject doc)
{
    var path = Path.Combine(outDir, name);
    File.WriteAllText(path, doc.ToJsonString(jsonOptions), new UTF8Encoding(false));
    Console.WriteLine($"  wrote {name} ({new FileInfo(path).Length:N0} bytes)");
}

void WriteDotLottie(string archiveName, string id, JsonObject animation)
{
    var path = Path.Combine(outDir, archiveName);
    using var stream = File.Create(path);
    using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

    var manifest = new JsonObject
    {
        ["version"] = "1.0",
        ["generator"] = "MonacoLabs.Presto lottie-assets",
        ["activeAnimationId"] = id,
        ["animations"] = new JsonArray
        {
            new JsonObject { ["id"] = id, ["loop"] = true, ["speed"] = 1.0 },
        },
    };
    WriteEntry(zip, "manifest.json", manifest.ToJsonString(jsonOptions));
    WriteEntry(zip, $"animations/{id}.json", animation.ToJsonString(jsonOptions));
    Console.WriteLine($"  wrote {archiveName} ({new FileInfo(path).Length:N0} bytes)");
}

static void WriteEntry(ZipArchive zip, string entryName, string content)
{
    var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
    using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
    writer.Write(content);
}

// ---------------------------------------------------------------------------
// 1. spinner.json — 100x100, 60 fps, 60 frames (1s seamless loop, no markers)
// Orbital Prism Spinner: radial glow, dashed compass ring, counter-rotating
// gradient trimmed arcs, orbiting satellites, and breathing prism core.
// ---------------------------------------------------------------------------
static JsonObject BuildSpinner()
{
    var layers = new JsonArray();
    var ind = 1;

    // Front: Breathing diamond prism core
    layers.Add(ShapeLayer(ind++, "core", 0, 60,
        Transform(
            p: Static2(50, 50),
            s: KeyframesVec(
                (0, [85, 85, 100], EaseInOut),
                (30, [115, 115, 100], EaseInOut),
                (60, [85, 85, 100], null)),
            r: Keyframes1(
                (0, 0, EaseInOut),
                (60, 90, null))),
        Group("prism",
            RectShape(0, 0, 14, 14, 3.5),
            GradFill(1, [-8, -8], [8, 8], (0, "#C3DBFF"), (0.55, "#4C8DFF"), (1, "#A77BFF")))));

    // Orbiting satellite dots (parented to null spinning 360 deg)
    var satNull = ind++;
    layers.Add(NullLayer(satNull, "sat-rig", 0, 60,
        Transform(
            p: Static2(50, 50),
            r: Keyframes1((0, 0, EaseLinear), (60, 360, null)))));

    layers.Add(ShapeLayer(ind++, "sat-a", 0, 60,
        Transform(
            p: Static2(0, -37),
            s: KeyframesVec((0, [75, 75, 100], EaseInOut), (30, [120, 120, 100], EaseInOut), (60, [75, 75, 100], null))),
        parent: satNull,
        shapes: Group("dot", EllipseShape(0, 0, 6.5, 6.5), SolidFill("#C3DBFF"))));

    layers.Add(ShapeLayer(ind++, "sat-b", 0, 60,
        Transform(
            p: Static2(0, 37),
            s: KeyframesVec((0, [115, 115, 100], EaseInOut), (30, [70, 70, 100], EaseInOut), (60, [115, 115, 100], null))),
        parent: satNull,
        shapes: Group("dot", EllipseShape(0, 0, 5.5, 5.5), SolidFill("#2DD4BF"))));

    // Primary outer gradient arc (clockwise, trim breathes 18 -> 74 -> 18)
    layers.Add(ShapeLayer(ind++, "outer-arc", 0, 60,
        Transform(
            p: Static2(50, 50),
            r: Keyframes1((0, 0, EaseLinear), (60, 360, null))),
        Group("ring",
            EllipseShape(0, 0, 74, 74),
            TrimPath(
                s: Static1(0),
                e: Keyframes1((0, 18, EaseInOut), (30, 74, EaseInOut), (60, 18, null)),
                o: Keyframes1((0, 0, EaseInOut), (60, 360, null))),
            GradStroke(1, [-37, -37], [37, 37], 7.5, (0, "#2DD4BF"), (0.5, "#4C8DFF"), (1, "#A77BFF")))));

    // Inner counter-rotating warm-cool gradient arc
    layers.Add(ShapeLayer(ind++, "inner-arc", 0, 60,
        Transform(
            p: Static2(50, 50),
            r: Keyframes1((0, 360, EaseLinear), (60, 0, null))),
        Group("ring",
            EllipseShape(0, 0, 48, 48),
            TrimPath(
                s: Static1(0),
                e: Keyframes1((0, 66, EaseInOut), (30, 22, EaseInOut), (60, 66, null)),
                o: Static1(45)),
            GradStroke(1, [-24, 24], [24, -24], 5.5, (0, "#FFB547"), (0.55, "#F472B6"), (1, "#A77BFF")))));

    // Subtle dashed outer compass track
    layers.Add(ShapeLayer(ind++, "track", 0, 60,
        Transform(
            p: Static2(50, 50),
            r: Keyframes1((0, 0, EaseLinear), (60, 60, null)),
            o: Static1(38)),
        Group("dashes",
            EllipseShape(0, 0, 88, 88),
            SolidStroke("#82B4FF", 1.8, dashes: (4, 8, 0)))));

    // Ambient radial halo behind spinner
    layers.Add(ShapeLayer(ind++, "halo", 0, 60,
        Transform(
            p: Static2(50, 50),
            s: KeyframesVec((0, [92, 92, 100], EaseInOut), (30, [108, 108, 100], EaseInOut), (60, [92, 92, 100], null)),
            o: Static1(28)),
        Group("glow",
            EllipseShape(0, 0, 92, 92),
            GradFillAlpha(2, [0, 0], [46, 0], [(0, "#4C8DFF"), (1, "#16305E")], [(0, 1.0), (1, 0.0)]))));

    return Comp("spinner", 100, 100, 60, 0, 60, layers);
}

// ---------------------------------------------------------------------------
// 2. toggle.json — 100x100, 60 fps, 60 frames
// Markers: hover 0-20, on 20-40, off 40-60 (preserves exact existing contract!)
// Interactive Sparkle Check Badge: hover swells with halo pulse & glint,
// on pops with gradient fill + drawn checkmark + 8-ray radial sparkle burst,
// off retracts cleanly back to idle outline.
// ---------------------------------------------------------------------------
static JsonObject BuildToggle()
{
    var layers = new JsonArray();
    var ind = 1;

    // 8-ray sparkle burst around perimeter during "on" (frames 22..38)
    layers.Add(ShapeLayer(ind++, "sparkles", 0, 60,
        Transform(p: Static2(50, 50), r: Static1(22.5)),
        Group("burst",
            PathShape(OpenPath([(0, -33), (0, -45)])),
            TrimPath(
                s: Keyframes1((0, 0, Hold), (22, 0, Hold), (27, 0, EaseOut), (38, 100, Hold), (60, 100, null)),
                e: Keyframes1((0, 0, Hold), (22, 0, EaseOut), (31, 100, Hold), (60, 100, null)),
                o: Static1(0)),
            SolidStroke("#2DD4BF", 3.5),
            Repeater(8, r: 45))));

    // Crisp white checkmark drawing in (25..37) and retracting out (40..49)
    layers.Add(ShapeLayer(ind++, "check", 0, 60,
        Transform(
            p: Static2(50, 50),
            s: KeyframesVec(
                (0, [100, 100, 100], Hold),
                (25, [80, 80, 100], EaseOvershoot),
                (36, [106, 106, 100], EaseInOut),
                (40, [100, 100, 100], EaseIn),
                (50, [75, 75, 100], Hold),
                (60, [100, 100, 100], null))),
        Group("mark",
            PathShape(OpenPath([(-15, 2), (-4, 13), (17, -11)])),
            TrimPath(
                s: Static1(0),
                e: Keyframes1(
                    (0, 0, Hold),
                    (25, 0, EaseOut),
                    (37, 100, Hold),
                    (40, 100, EaseIn),
                    (49, 0, Hold),
                    (60, 0, null)),
                o: Static1(0)),
            SolidStroke("#FFFFFF", 6.5))));

    // Subtle hover glint arc sweeping around ring during 0..20
    layers.Add(ShapeLayer(ind++, "hover-glint", 0, 60,
        Transform(
            p: Static2(50, 50),
            o: Keyframes1((0, 0, EaseOut), (5, 90, EaseInOut), (18, 0, Hold), (60, 0, null))),
        Group("glint",
            EllipseShape(0, 0, 64, 64),
            TrimPath(
                s: Keyframes1((0, 0, EaseInOut), (20, 75, Hold), (60, 75, null)),
                e: Keyframes1((0, 22, EaseInOut), (20, 100, Hold), (60, 100, null)),
                o: Static1(-45)),
            SolidStroke("#C3DBFF", 3.5))));

    // Main badge disc (ring + blooming gradient fill)
    layers.Add(ShapeLayer(ind++, "badge", 0, 60,
        Transform(
            p: Static2(50, 50),
            s: KeyframesVec(
                // hover: playful swell & settle
                (0, [100, 100, 100], EaseOut),
                (10, [115, 115, 100], EaseInOut),
                (20, [100, 100, 100], EaseIn),
                // on: anticipation squash -> pop overshoot -> settle
                (24, [86, 86, 100], EaseOvershoot),
                (33, [112, 112, 100], EaseInOut),
                (40, [100, 100, 100], EaseInOut),
                // off: slight shrink & recover
                (48, [92, 92, 100], EaseOut),
                (60, [100, 100, 100], null))),
        // Blooming radial fill group
        GroupT("fill-disc", GroupTransform(
                s: KeyframesVec(
                    (0, [0, 0, 100], Hold),
                    (20, [0, 0, 100], EaseOvershoot),
                    (33, [104, 104, 100], EaseInOut),
                    (40, [100, 100, 100], EaseIn),
                    (54, [0, 0, 100], Hold),
                    (60, [0, 0, 100], null)),
                o: Keyframes1(
                    (0, 0, Hold),
                    (20, 0, EaseOut),
                    (28, 100, Hold),
                    (40, 100, Hold),
                    (46, 100, EaseIn),
                    (56, 0, Hold),
                    (60, 0, null))),
            EllipseShape(0, 0, 64, 64),
            GradFill(2, [-10, -12], [32, 32], (0, "#5EEAD4"), (0.55, "#2DD4BF"), (1, "#059669"))),
        // Crisp outer ring stroke
        Group("outer-ring",
            EllipseShape(0, 0, 64, 64),
            GradStroke(1, [-32, -32], [32, 32], 6.5, (0, "#2DD4BF"), (1, "#10B981")))));

    // Expanding hover halo pulse behind the badge (frames 0..20)
    layers.Add(ShapeLayer(ind++, "hover-halo", 0, 60,
        Transform(
            p: Static2(50, 50),
            s: KeyframesVec((0, [96, 96, 100], EaseOut), (20, [132, 132, 100], Hold), (60, [132, 132, 100], null)),
            o: Keyframes1((0, 0, EaseOut), (4, 55, EaseOut), (20, 0, Hold), (60, 0, null))),
        Group("ring", EllipseShape(0, 0, 66, 66), SolidStroke("#2DD4BF", 3))));

    var markers = new JsonArray
    {
        Marker(0, "hover", 20),
        Marker(20, "on", 20),
        Marker(40, "off", 20),
    };
    return Comp("toggle", 100, 100, 60, 0, 60, layers, markers);
}

// ---------------------------------------------------------------------------
// 3. orrery.json — 300x300, 60 fps, 180 frames (3s seamless loop)
// Celestial Clockwork Orrery: layered parenting (sun -> planets -> moon!),
// radial/linear gradients, repeaters, dashed orbits, trim-path comet wake,
// and twinkling polystar starfield.
// ---------------------------------------------------------------------------
static JsonObject BuildOrrery()
{
    var layers = new JsonArray();
    var ind = 1;

    // 1. Central Sun Core + Corona + Rotating Sunburst Repeater
    layers.Add(ShapeLayer(ind++, "sun-core", 0, 180,
        Transform(
            p: Static2(150, 150),
            s: KeyframesVec(
                (0, [96, 96, 100], EaseInOut),
                (45, [106, 106, 100], EaseInOut),
                (90, [96, 96, 100], EaseInOut),
                (135, [106, 106, 100], EaseInOut),
                (180, [96, 96, 100], null))),
        Group("disc",
            EllipseShape(0, 0, 44, 44),
            GradFill(2, [-6, -6], [24, 24], (0, "#FFFBEB"), (0.45, "#FFB547"), (1, "#F97316"))),
        Group("spec",
            EllipseShape(-6, -6, 12, 12),
            SolidFill("#FFFFFF", opacity: 55))));

    layers.Add(ShapeLayer(ind++, "sun-rays", 0, 180,
        Transform(
            p: Static2(150, 150),
            r: Keyframes1((0, 0, EaseLinear), (180, 120, null)),
            o: Static1(75)),
        Group("rays",
            PathShape(OpenPath([(0, -27), (0, -35)])),
            SolidStroke("#FFD580", 2.5),
            Repeater(12, r: 30))));

    layers.Add(ShapeLayer(ind++, "sun-corona", 0, 180,
        Transform(
            p: Static2(150, 150),
            s: KeyframesVec((0, [88, 88, 100], EaseInOut), (90, [118, 118, 100], EaseInOut), (180, [88, 88, 100], null)),
            o: Static1(55)),
        Group("glow",
            EllipseShape(0, 0, 96, 96),
            GradFillAlpha(2, [0, 0], [48, 0], [(0, "#FFB547"), (0.6, "#FF6B7A"), (1, "#16305E")], [(0, 0.9), (0.6, 0.25), (1, 0.0)]))));

    // 2. Inner Planet (Coral, 3x orbit = 1080 deg) + glowing trimmed wake
    var innerRig = ind++;
    layers.Add(NullLayer(innerRig, "inner-orbit-rig", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 0, EaseLinear), (180, 1080, null)))));

    layers.Add(ShapeLayer(ind++, "inner-planet", 0, 180,
        Transform(p: Static2(0, -54)),
        parent: innerRig,
        shapes:
        [
            Group("body",
                EllipseShape(0, 0, 14, 14),
                GradFill(2, [-3, -3], [8, 8], (0, "#FFD1D6"), (0.5, "#FF6B7A"), (1, "#9F1239"))),
        ]));

    layers.Add(ShapeLayer(ind++, "inner-wake", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 0, EaseLinear), (180, 1080, null))),
        Group("arc",
            EllipseShape(0, 0, 108, 108),
            TrimPath(Static1(0), Static1(20), Static1(-72)),
            GradStroke(1, [-54, -54], [54, 0], 3.5, (0, "#FF6B7A"), (1, "#FFB547"), opacity: 70))));

    // 3. Middle Planet (Aqua Earth, 2x orbit = 720 deg) + NESTED ORBITING MOON (6x = 2160 deg)
    var midRig = ind++;
    layers.Add(NullLayer(midRig, "mid-orbit-rig", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 45, EaseLinear), (180, 765, null)))));

    var moonRig = ind++;
    layers.Add(NullLayer(moonRig, "moon-rig", 0, 180,
        Transform(p: Static2(0, -86), r: Keyframes1((0, 0, EaseLinear), (180, 1440, null))),
        parent: midRig));

    layers.Add(ShapeLayer(ind++, "moon", 0, 180,
        Transform(p: Static2(0, -20)),
        parent: moonRig,
        shapes: Group("sphere", EllipseShape(0, 0, 7, 7), SolidFill("#E6ECF5"))));

    layers.Add(ShapeLayer(ind++, "moon-track", 0, 180,
        Transform(p: Static2(0, -86), o: Static1(32)),
        parent: midRig,
        shapes: Group("ring", EllipseShape(0, 0, 40, 40), SolidStroke("#82B4FF", 1.2, dashes: (2, 4, 0)))));

    layers.Add(ShapeLayer(ind++, "mid-planet", 0, 180,
        Transform(p: Static2(0, -86)),
        parent: midRig,
        shapes:
        [
            Group("glow",
                EllipseShape(0, 0, 32, 32),
                GradFillAlpha(2, [0, 0], [16, 0], [(0, "#2DD4BF"), (1, "#2DD4BF")], [(0, 0.55), (1, 0.0)])),
            Group("sphere",
                EllipseShape(0, 0, 20, 20),
                GradFill(2, [-4, -4], [11, 11], (0, "#99F6E4"), (0.5, "#2DD4BF"), (1, "#1D4ED8"))),
        ]));

    // 4. Outer Planet (Ringed Violet Saturn, 1x orbit = 360 deg)
    var outerRig = ind++;
    layers.Add(NullLayer(outerRig, "outer-orbit-rig", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 210, EaseLinear), (180, 570, null)))));

    layers.Add(ShapeLayer(ind++, "saturn", 0, 180,
        Transform(p: Static2(0, -118), r: Keyframes1((0, -210, EaseLinear), (180, -570, null))),
        parent: outerRig,
        shapes:
        [
            GroupT("ring-front", GroupTransform(r: Static1(-22)),
                EllipseShape(0, 0, 44, 14),
                TrimPath(Static1(0), Static1(55), Static1(85)),
                SolidStroke("#F472B6", 3.0)),
            Group("sphere",
                EllipseShape(0, 0, 24, 24),
                GradFill(2, [-5, -5], [13, 13], (0, "#E9D5FF"), (0.5, "#A77BFF"), (1, "#4C1D95"))),
            GroupT("ring-back", GroupTransform(r: Static1(-22)),
                EllipseShape(0, 0, 44, 14),
                SolidStroke("#C4B5FD", 2.8, opacity: 65)),
        ]));

    // 5. Sweeping Perimeter Comet (1x counter-clockwise orbit)
    var cometRig = ind++;
    layers.Add(NullLayer(cometRig, "comet-rig", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 360, EaseLinear), (180, 0, null)))));

    layers.Add(ShapeLayer(ind++, "comet-head", 0, 180,
        Transform(p: Static2(0, -134)),
        parent: cometRig,
        shapes:
        [
            Group("halo", EllipseShape(0, 0, 16, 16), GradFillAlpha(2, [0, 0], [8, 0], [(0, "#C3DBFF"), (1, "#4C8DFF")], [(0, 0.9), (1, 0.0)])),
            Group("core", EllipseShape(0, 0, 6.5, 6.5), SolidFill("#FFFFFF")),
        ]));

    layers.Add(ShapeLayer(ind++, "comet-tail", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 360, EaseLinear), (180, 0, null))),
        Group("tail",
            EllipseShape(0, 0, 268, 268),
            TrimPath(Static1(0), Static1(16), Static1(0)),
            GradStroke(1, [0, -134], [115, -60], 3.2, (0, "#C3DBFF"), (0.5, "#4C8DFF"), (1, "#16305E"), opacity: 75))));

    // 6. Concentric Orbital Tracks
    layers.Add(ShapeLayer(ind++, "tracks", 0, 180,
        Transform(p: Static2(150, 150), r: Keyframes1((0, 0, EaseLinear), (180, 30, null))),
        Group("outer-track", EllipseShape(0, 0, 236, 236), SolidStroke("#4C8DFF", 1.4, opacity: 32, dashes: (6, 8, 0))),
        Group("mid-track", EllipseShape(0, 0, 172, 172), SolidStroke("#2DD4BF", 1.2, opacity: 28)),
        Group("inner-track", EllipseShape(0, 0, 108, 108), SolidStroke("#FFB547", 1.2, opacity: 26))));

    // 7. Twinkling Starfield (10 polystars with staggered phase loops)
    (double X, double Y, double Size, double Phase, string Color)[] stars =
    [
        (56, 74, 6.5, 0, "#C3DBFF"), (242, 68, 5.5, 30, "#FFE4B5"), (258, 198, 7.0, 60, "#A77BFF"),
        (72, 234, 6.0, 90, "#2DD4BF"), (196, 44, 4.8, 120, "#FFFFFF"), (44, 156, 5.0, 150, "#C3DBFF"),
        (222, 248, 5.2, 45, "#F472B6"), (116, 48, 4.5, 105, "#FFFFFF"), (252, 128, 4.6, 15, "#82B4FF"),
        (134, 256, 5.5, 75, "#FFE4B5"),
    ];
    foreach (var (sx, sy, sz, phase, col) in stars)
    {
        var mid = (phase + 90) % 180;
        var a = phase;
        var b = mid;
        var (t1, v1, t2, v2) = a < b ? (a, 35.0, b, 100.0) : (b, 100.0, a, 35.0);
        layers.Add(ShapeLayer(ind++, "star", 0, 180,
            Transform(
                p: Static2(sx, sy),
                o: t1 == 0
                    ? Keyframes1((0, v1, EaseInOut), (t2, v2, EaseInOut), (180, v1, null))
                    : Keyframes1((0, 65, EaseInOut), (t1, v1, EaseInOut), (t2, v2, EaseInOut), (180, 65, null)),
                s: t1 == 0
                    ? KeyframesVec((0, [65, 65, 100], EaseInOut), (t2, [115, 115, 100], EaseInOut), (180, [65, 65, 100], null))
                    : KeyframesVec((0, [90, 90, 100], EaseInOut), (t1, [65, 65, 100], EaseInOut), (t2, [115, 115, 100], EaseInOut), (180, [90, 90, 100], null))),
            Group("spark", PolystarShape(1, 4, 0, 0, sz * 0.25, sz), SolidFill(col))));
    }

    // 8. Deep Space Medallion Backdrop
    layers.Add(ShapeLayer(ind++, "backdrop", 0, 180,
        Transform(p: Static2(150, 150)),
        Group("disc",
            EllipseShape(0, 0, 286, 286),
            GradFill(2, [0, 0], [143, 0], (0, "#1A2542"), (0.65, "#0F1524"), (1, "#090C12")),
            SolidStroke("#2A3442", 2.0))));

    return Comp("orrery", 300, 300, 60, 0, 180, layers);
}

// ---------------------------------------------------------------------------
// 4. rocket.json — 300x300, 60 fps, 120 frames (2s seamless loop)
// Retro-Modern Orbital Rocket Launch: circular mask, diagonal parallax star
// streaks, morphing Bezier exhaust flame, cycling smoke puffs, and parented
// multi-part rocket assembly banking gently.
// ---------------------------------------------------------------------------
static JsonObject BuildRocket()
{
    var layers = new JsonArray();
    var ind = 1;

    var circleMask = CircleMask(150, 150, 138);

    // Subtle specular rim on top of the circular porthole medallion
    layers.Add(ShapeLayer(ind++, "rim", 0, 120,
        Transform(p: Static2(150, 150)),
        Group("border",
            EllipseShape(0, 0, 276, 276),
            GradStroke(1, [-138, -138], [138, 138], 3.0, (0, "#4C8DFF"), (0.5, "#2A3442"), (1, "#A77BFF"), opacity: 75))));

    // Rocket Parent Rig (tilted 45 deg flying toward top-right, gently bobbing & micro-banking)
    var rocketRig = ind++;
    layers.Add(NullLayer(rocketRig, "rocket-rig", 0, 120,
        Transform(
            p: KeyframesVec(
                (0, [158, 142, 0], EaseInOut),
                (30, [164, 136, 0], EaseInOut),
                (60, [156, 144, 0], EaseInOut),
                (90, [162, 138, 0], EaseInOut),
                (120, [158, 142, 0], null)),
            r: Keyframes1(
                (0, 45, EaseInOut),
                (40, 42, EaseInOut),
                (80, 48, EaseInOut),
                (120, 45, null)))));

    // Rocket Fuselage, Nose Cone, Porthole Window, Fins & Nozzle (local coords: nose up -Y, exhaust down +Y)
    layers.Add(ShapeLayer(ind++, "rocket-body", 0, 120,
        Transform(p: Static2(0, 0)),
        parent: rocketRig,
        shapes:
        [
            // Porthole specular glint
            GroupT("window-glint", GroupTransform(r: Static1(-30)),
                EllipseShape(-5, -18, 7, 5),
                SolidFill("#FFFFFF", opacity: 70)),
            // Porthole glass
            Group("window",
                EllipseShape(0, -14, 24, 24),
                GradFill(2, [-5, -5], [14, 14], (0, "#99F6E4"), (0.55, "#2DD4BF"), (1, "#1D4ED8")),
                SolidStroke("#2A3442", 4.5)),
            // Accent stripe
            Group("stripe",
                RectShape(0, 24, 34, 8, 2),
                SolidFill("#4C8DFF")),
            // Nose cone (coral gradient)
            Group("nose",
                PathShape(ClosedPath(
                    [(0, -68), (19, -36), (-19, -36)],
                    [(0, 0), (-4, -14), (10, 0)],
                    [(0, 0), (-10, 0), (4, -14)])),
                GradFill(1, [-18, -50], [18, -36], (0, "#FF8FA0"), (0.5, "#FF6B7A"), (1, "#DC2626"))),
            // Fuselage sleek body
            Group("fuselage",
                PathShape(ClosedPath(
                    [(0, -68), (24, -12), (17, 42), (-17, 42), (-24, -12)],
                    [(-10, 0), (0, -24), (5, -16), (0, 0), (0, 20)],
                    [(10, 0), (0, 20), (0, 0), (-5, -16), (0, -24)])),
                GradFill(1, [-24, 0], [24, 0], (0, "#F8FAFC"), (0.65, "#CBD5E1"), (1, "#94A3B8"))),
            // Left aerodynamic fin
            Group("fin-left",
                PathShape(ClosedPath(
                    [(-20, 8), (-44, 42), (-38, 54), (-16, 38)],
                    [(0, 0), (4, -14), (0, 0), (0, 0)],
                    [(-14, 6), (0, 0), (8, -6), (0, 0)])),
                GradFill(1, [-44, 20], [-16, 48], (0, "#FF6B7A"), (1, "#BE123C"))),
            // Right aerodynamic fin
            Group("fin-right",
                PathShape(ClosedPath(
                    [(20, 8), (44, 42), (38, 54), (16, 38)],
                    [(0, 0), (-4, -14), (0, 0), (0, 0)],
                    [(14, 6), (0, 0), (-8, -6), (0, 0)])),
                GradFill(1, [16, 20], [44, 48], (0, "#FF6B7A"), (1, "#BE123C"))),
            // Center tail fin
            Group("fin-center",
                RectShape(0, 44, 7, 22, 3.5),
                SolidFill("#F43F5E")),
            // Nozzle bell
            Group("nozzle",
                PathShape(ClosedPath([(-13, 42), (13, 42), (17, 54), (-17, 54)])),
                GradFill(1, [-16, 48], [16, 48], (0, "#475569"), (0.5, "#1E293B"), (1, "#0F172A"))),
        ]));

    // Animated Morphing Exhaust Flame (Bezier path keyframes!) parented to rocket
    var flameA = FlamePath(16, 54, 108);
    var flameB = FlamePath(20, 54, 128);
    var flameC = FlamePath(14, 54, 96);
    var flameD = FlamePath(19, 54, 120);
    var coreA = FlamePath(9, 54, 86);
    var coreB = FlamePath(12, 54, 98);
    var coreC = FlamePath(8, 54, 78);
    var coreD = FlamePath(11, 54, 92);

    layers.Add(ShapeLayer(ind++, "flame", 0, 120,
        Transform(p: Static2(0, 0)),
        parent: rocketRig,
        shapes:
        [
            Group("inner-core",
                MorphPath(
                    (0, coreA), (15, coreB), (30, coreC), (45, coreD),
                    (60, coreA), (75, coreB), (90, coreC), (105, coreD), (120, coreA)),
                GradFill(1, [0, 54], [0, 96], (0, "#FFFFFF"), (0.6, "#FEF08A"), (1, "#FFB547"))),
            Group("outer-flame",
                MorphPath(
                    (0, flameA), (15, flameB), (30, flameC), (45, flameD),
                    (60, flameA), (75, flameB), (90, flameC), (105, flameD), (120, flameA)),
                GradFill(1, [0, 54], [0, 125], (0, "#FFB547"), (0.55, "#FF6B7A"), (1, "#DC2626"))),
        ]));

    // Exhaust Smoke Puffs cycling diagonally down-left, clipped cleanly by circular porthole mask (layer at origin so mask is in comp coords)
    for (var i = 0; i < 4; i++)
    {
        var offset = i * 30;
        var driftX = (i % 2 == 0 ? -12 : 12);
        layers.Add(ShapeLayer(ind++, $"puff-{i}", 0, 120,
            Transform(p: Static2(0, 0)),
            masks: circleMask,
            shapes: GroupT("cloud", GroupTransform(
                    p: CyclingLine2(114 + driftX * 0.4, 186 + driftX * 0.4, 18 + driftX, 282 + driftX, 120, offset),
                    s: CyclingScale(36, 138, 120, offset),
                    o: CyclingPulseOpacity(0, 42, 0, 120, offset)),
                EllipseShape(0, 0, 40, 40), SolidFill("#94A3B8"))));
    }

    // Diagonal Speed Star Streaks streaming past the rocket inside the circular porthole mask
    (double StartX, double StartY, double Len, double Phase, string Col, double Width)[] streaks =
    [
        (250, 20, 46, 0, "#C3DBFF", 2.8),
        (300, 90, 62, 24, "#82B4FF", 3.2),
        (170, 0, 38, 48, "#2DD4BF", 2.4),
        (310, 170, 50, 72, "#A77BFF", 2.6),
        (220, 50, 32, 96, "#FFFFFF", 2.0),
        (285, 130, 42, 12, "#FFB547", 2.2),
    ];
    foreach (var (sx, sy, len, phase, col, w) in streaks)
    {
        layers.Add(ShapeLayer(ind++, "streak", 0, 120,
            Transform(p: Static2(0, 0), o: Static1(78)),
            masks: circleMask,
            shapes: GroupT("line", GroupTransform(p: CyclingLine2(sx, sy, sx - 280, sy + 280, 120, phase)),
                PathShape(OpenPath([(0, 0), (len * 0.707, -len * 0.707)])), SolidStroke(col, w))));
    }

    // Distant passing moon silhouette inside porthole mask
    layers.Add(ShapeLayer(ind++, "distant-moon", 0, 120,
        Transform(p: Static2(0, 0), o: Static1(46)),
        masks: circleMask,
        shapes: GroupT("moon", GroupTransform(p: KeyframesVec((0, [118, 52, 0], EaseLinear), (120, [56, 114, 0], null))),
            EllipseShape(0, 0, 36, 36), GradFill(2, [-6, -6], [18, 18], (0, "#4C8DFF"), (1, "#16305E")))));

    // Circular Space Medallion Backdrop
    layers.Add(ShapeLayer(ind++, "sky", 0, 120,
        Transform(p: Static2(150, 150)),
        Group("disc",
            EllipseShape(0, 0, 276, 276),
            GradFill(2, [45, -45], [160, 160], (0, "#1E294A"), (0.6, "#101728"), (1, "#090C14")))));

    return Comp("rocket", 300, 300, 60, 0, 120, layers);

    static JsonObject FlamePath(double halfW, double topY, double tipY)
    {
        var midY = topY + ((tipY - topY) * 0.42);
        return ClosedPath(
            [(-halfW, topY), (halfW, topY), (halfW * 0.85, midY), (0, tipY), (-halfW * 0.85, midY)],
            [(0, 0), (0, 0), (4, -10), (8, -14), (0, 12)],
            [(0, 0), (0, 0), (0, 12), (-8, -14), (-4, -10)]);
    }
}

// ---------------------------------------------------------------------------
// 5. blossom.json — 300x300, 60 fps, 180 frames (3s seamless loop)
// Kinetic Geometric Mandala / Kaleidoscope: nested repeaters (24, 12, 8, 6),
// gradient fills & strokes, breathing polystar morph, trim-path lotus weave.
// ---------------------------------------------------------------------------
static JsonObject BuildBlossom()
{
    var layers = new JsonArray();
    var ind = 1;

    // Center glowing pearl & pulsing iris ring
    layers.Add(ShapeLayer(ind++, "center-gem", 0, 180,
        Transform(
            p: Static2(150, 150),
            s: KeyframesVec((0, [85, 85, 100], EaseInOut), (90, [118, 118, 100], EaseInOut), (180, [85, 85, 100], null))),
        Group("pearl",
            EllipseShape(0, 0, 24, 24),
            GradFill(2, [-4, -4], [14, 14], (0, "#FFFFFF"), (0.5, "#C3DBFF"), (1, "#4C8DFF"))),
        Group("halo-ring",
            EllipseShape(0, 0, 42, 42),
            TrimPath(Static1(0), Keyframes1((0, 35, EaseInOut), (90, 92, EaseInOut), (180, 35, null)), Keyframes1((0, 0, EaseLinear), (180, 360, null))),
            SolidStroke("#2DD4BF", 2.5))));

    // 6-fold inner morphing star-flower (polystar with animated inner radius & roundness!)
    layers.Add(ShapeLayer(ind++, "inner-flower", 0, 180,
        Transform(
            p: Static2(150, 150),
            r: Keyframes1((0, 0, EaseLinear), (180, 120, null))),
        Group("star",
            new JsonObject
            {
                ["ty"] = "sr", ["nm"] = "polystar", ["sy"] = 1, ["d"] = 1,
                ["pt"] = Static1(6),
                ["p"] = Static2(0, 0),
                ["r"] = Static1(0),
                ["ir"] = Keyframes1((0, 22, EaseInOut), (90, 42, EaseInOut), (180, 22, null)),
                ["is"] = Keyframes1((0, 10, EaseInOut), (90, 55, EaseInOut), (180, 10, null)),
                ["or"] = Keyframes1((0, 58, EaseInOut), (90, 74, EaseInOut), (180, 58, null)),
                ["os"] = Keyframes1((0, 20, EaseInOut), (90, 60, EaseInOut), (180, 20, null)),
            },
            GradFill(2, [0, 0], [70, 0], (0, "#FFB547"), (0.55, "#F472B6"), (1, "#A77BFF")),
            SolidStroke("#FFFBEB", 1.8, opacity: 65))));

    // 8-fold counter-rotating trimmed lotus arches
    layers.Add(ShapeLayer(ind++, "lotus-weave", 0, 180,
        Transform(
            p: Static2(150, 150),
            r: Keyframes1((0, 90, EaseLinear), (180, 0, null))),
        GroupT("petals", GroupTransform(
                s: KeyframesVec((0, [86, 86, 100], EaseInOut), (90, [108, 108, 100], EaseInOut), (180, [86, 86, 100], null))),
            PathShape(ClosedPath(
                [(0, -40), (22, -74), (0, -108), (-22, -74)],
                [(-10, 0), (0, 14), (10, 0), (0, -14)],
                [(10, 0), (0, -14), (-10, 0), (0, 14)])),
            TrimPath(
                s: Keyframes1((0, 0, EaseInOut), (90, 35, EaseInOut), (180, 0, null)),
                e: Keyframes1((0, 55, EaseInOut), (90, 100, EaseInOut), (180, 55, null)),
                o: Keyframes1((0, 0, EaseLinear), (180, 360, null))),
            GradStroke(1, [0, -40], [0, -108], 3.2, (0, "#2DD4BF"), (0.55, "#4C8DFF"), (1, "#C3DBFF")),
            Repeater(8, r: 45))));

    // 12-fold outer breathing petals (gradient fill, translucent overlap)
    layers.Add(ShapeLayer(ind++, "outer-petals", 0, 180,
        Transform(
            p: Static2(150, 150),
            r: Keyframes1((0, 0, EaseLinear), (180, 60, null)),
            o: Static1(78)),
        GroupT("petals", GroupTransform(
                s: KeyframesVec((0, [104, 104, 100], EaseInOut), (90, [88, 88, 100], EaseInOut), (180, [104, 104, 100], null))),
            PathShape(ClosedPath(
                [(0, -56), (16, -92), (0, -124), (-16, -92)],
                [(-6, 0), (0, 16), (4, 0), (0, -16)],
                [(6, 0), (0, -16), (-4, 0), (0, 16)])),
            GradFill(1, [0, -56], [0, -124], (0, "#4C8DFF"), (0.55, "#A77BFF"), (1, "#F472B6")),
            Repeater(12, r: 30))));

    // 24-tick delicate outer compass ring
    layers.Add(ShapeLayer(ind++, "compass-ticks", 0, 180,
        Transform(
            p: Static2(150, 150),
            r: Keyframes1((0, 30, EaseLinear), (180, 0, null)),
            o: Static1(48)),
        Group("ticks",
            PathShape(OpenPath([(0, -130), (0, -138)])),
            SolidStroke("#82B4FF", 2.0),
            Repeater(24, r: 15))));

    // Backdrop disc
    layers.Add(ShapeLayer(ind++, "backdrop", 0, 180,
        Transform(p: Static2(150, 150)),
        Group("disc",
            EllipseShape(0, 0, 286, 286),
            GradFill(2, [0, 0], [143, 0], (0, "#1E1B3A"), (0.7, "#101422"), (1, "#0A0D14")),
            SolidStroke("#2A3442", 2.0))));

    return Comp("blossom", 300, 300, 60, 0, 180, layers);
}

// ---------------------------------------------------------------------------
// 6. trophy.lottie — 240x240, 60 fps, 120 frames (dotLottie archive!)
// Markers: intro 0-50, celebrate 50-120
// Golden Award Trophy: bouncy arrival, gleaming star chalice, diagonal shine,
// 12-ray golden starburst, and colorful radial confetti burst.
// ---------------------------------------------------------------------------
static JsonObject BuildTrophy()
{
    var layers = new JsonArray();
    var ind = 1;

    // 8 colorful confetti dots/diamonds popping outward on arrival (frames 18..90)
    (double AngleDeg, double Dist, string Col, bool Diamond)[] confetti =
    [
        (-155, 86, "#2DD4BF", false), (-125, 96, "#FF6B7A", true), (-88, 92, "#FFB547", false),
        (-52, 96, "#A77BFF", true), (-25, 84, "#4C8DFF", false), (15, 76, "#F472B6", true),
        (165, 76, "#A3D95B", true), (-105, 78, "#C3DBFF", false),
    ];
    foreach (var (ang, dist, col, diamond) in confetti)
    {
        var rad = ang * Math.PI / 180.0;
        var tx = 120 + (Math.Cos(rad) * dist);
        var ty = 112 + (Math.Sin(rad) * dist);
        layers.Add(ShapeLayer(ind++, "confetti", 0, 120,
            Transform(
                p: KeyframesVec(
                    (0, [120, 112, 0], Hold),
                    (18, [120, 112, 0], EaseOut),
                    (52, [tx, ty, 0], EaseInOut),
                    (96, [tx, ty + 24, 0], Hold),
                    (120, [120, 112, 0], null)),
                r: Keyframes1((18, 0, EaseOut), (96, 240, null)),
                s: KeyframesVec(
                    (0, [0, 0, 100], Hold),
                    (18, [0, 0, 100], EaseOvershoot),
                    (32, [115, 115, 100], EaseInOut),
                    (86, [100, 100, 100], EaseIn),
                    (104, [0, 0, 100], Hold),
                    (120, [0, 0, 100], null)),
                o: Keyframes1((0, 0, Hold), (18, 100, Hold), (78, 100, EaseIn), (102, 0, Hold), (120, 0, null))),
            Group("piece",
                diamond ? RectShape(0, 0, 9, 9, 2) : EllipseShape(0, 0, 9, 9),
                SolidFill(col))));
    }

    // Trophy Parent Rig: bounces in 0..32, floats serenely 32..120
    var trophyRig = ind++;
    layers.Add(NullLayer(trophyRig, "trophy-rig", 0, 120,
        Transform(
            p: KeyframesVec(
                (0, [120, 170, 0], EaseOvershoot),
                (26, [120, 116, 0], EaseInOut),
                (38, [120, 124, 0], EaseInOut),
                (78, [120, 118, 0], EaseInOut),
                (120, [120, 124, 0], null)),
            s: KeyframesVec(
                (0, [30, 30, 100], EaseOvershoot),
                (24, [112, 112, 100], EaseInOut),
                (36, [100, 100, 100], Hold),
                (120, [100, 100, 100], null)),
            o: Keyframes1((0, 0, EaseOut), (12, 100, Hold), (120, 100, null)))));

    // Sweeping glint over the chalice (frames 50..82)
    layers.Add(ShapeLayer(ind++, "cup-glint", 0, 120,
        Transform(
            p: KeyframesVec(
                (0, [-42, -22, 0], Hold),
                (52, [-42, -22, 0], EaseInOut),
                (82, [42, -22, 0], Hold),
                (120, [42, -22, 0], null)),
            r: Static1(22),
            o: Keyframes1((0, 0, Hold), (52, 0, EaseOut), (66, 70, EaseIn), (82, 0, Hold), (120, 0, null))),
        parent: trophyRig,
        shapes: Group("band", RectShape(0, 0, 12, 56, 6), SolidFill("#FFFFFF"))));

    // Embossed 5-pointed star on cup
    layers.Add(ShapeLayer(ind++, "cup-star", 0, 120,
        Transform(
            p: Static2(0, -24),
            s: KeyframesVec(
                (0, [0, 0, 100], Hold),
                (22, [0, 0, 100], EaseOvershoot),
                (38, [115, 115, 100], EaseInOut),
                (48, [100, 100, 100], Hold),
                (120, [100, 100, 100], null)),
            r: Keyframes1((22, -40, EaseOut), (42, 0, Hold), (120, 0, null))),
        parent: trophyRig,
        shapes: Group("star", PolystarShape(1, 5, 0, 0, 8, 17), SolidFill("#FFFBEB"))));

    // Main Golden Trophy Cup, Handles, Stem & Stepped Base
    layers.Add(ShapeLayer(ind++, "trophy-body", 0, 120,
        Transform(p: Static2(0, 0)),
        parent: trophyRig,
        shapes:
        [
            // Top rim highlight
            Group("rim",
                RectShape(0, -56, 78, 8, 4),
                GradFill(1, [-39, 0], [39, 0], (0, "#FEF08A"), (0.5, "#FFB547"), (1, "#D97706"))),
            // Chalice cup body
            Group("cup",
                PathShape(ClosedPath(
                    [(-36, -54), (36, -54), (24, 2), (0, 14), (-24, 2)],
                    [(0, 0), (0, 0), (8, -16), (12, 0), (-4, 10)],
                    [(0, 0), (0, 26), (-4, 10), (-12, 0), (-8, -16)])),
                GradFill(1, [-36, -30], [36, 10], (0, "#FDE68A"), (0.45, "#FFB547"), (1, "#B45309"))),
            // Left & right handles
            Group("handle-left",
                PathShape(OpenPath([(-33, -44), (-54, -34), (-48, -8), (-24, -4)])),
                SolidStroke("#F59E0B", 6.5)),
            Group("handle-right",
                PathShape(OpenPath([(33, -44), (54, -34), (48, -8), (24, -4)])),
                SolidStroke("#D97706", 6.5)),
            // Stem
            Group("stem",
                RectShape(0, 26, 14, 28, 4),
                GradFill(1, [-7, 0], [7, 0], (0, "#FCD34D"), (1, "#B45309"))),
            // Gold collar
            Group("collar",
                RectShape(0, 38, 36, 10, 5),
                GradFill(1, [-18, 0], [18, 0], (0, "#FDE68A"), (1, "#D97706"))),
            // Nameplate plaque on pedestal (before base so it renders on top)
            Group("plaque",
                RectShape(0, 52, 34, 8, 2.5),
                SolidFill("#FBBF24")),
            // Pedestal base
            Group("base",
                RectShape(0, 52, 62, 20, 6),
                GradFill(1, [-31, 0], [31, 0], (0, "#334155"), (0.5, "#1E293B"), (1, "#0F172A")),
                SolidStroke("#475569", 2.0)),
        ]));

    // 12-ray Golden Starburst behind trophy (fires on impact 20..56, gently pulses 60..120)
    layers.Add(ShapeLayer(ind++, "rays", 0, 120,
        Transform(
            p: Static2(120, 106),
            r: Keyframes1((0, 0, EaseLinear), (120, 60, null)),
            o: Keyframes1((0, 0, Hold), (18, 0, EaseOut), (30, 85, EaseInOut), (60, 45, EaseInOut), (120, 45, null))),
        Group("burst",
            PathShape(OpenPath([(0, -64), (0, -92)])),
            TrimPath(
                s: Keyframes1((0, 0, Hold), (20, 0, EaseOut), (50, 45, EaseInOut), (120, 45, null)),
                e: Keyframes1((0, 0, Hold), (20, 0, EaseOut), (42, 100, Hold), (120, 100, null)),
                o: Static1(0)),
            SolidStroke("#FDE68A", 3.2),
            Repeater(12, r: 30))));

    // Warm Golden Aura Backdrop
    layers.Add(ShapeLayer(ind++, "aura", 0, 120,
        Transform(
            p: Static2(120, 118),
            s: KeyframesVec((0, [50, 50, 100], EaseOut), (34, [105, 105, 100], EaseInOut), (80, [94, 94, 100], EaseInOut), (120, [105, 105, 100], null))),
        Group("glow",
            EllipseShape(0, 0, 210, 210),
            GradFillAlpha(2, [0, 0], [105, 0], [(0, "#FFB547"), (0.55, "#F97316"), (1, "#16305E")], [(0, 0.45), (0.55, 0.16), (1, 0.0)]))));

    var markers = new JsonArray
    {
        Marker(0, "intro", 50),
        Marker(50, "celebrate", 70),
    };
    return Comp("trophy", 240, 240, 60, 0, 120, layers, markers);
}

// ===========================================================================
// Lottie JSON Builder Helpers
// ===========================================================================
static class L
{
    public static readonly (double Ox, double Oy, double Ix, double Iy) EaseLinear = (0.0, 0.0, 1.0, 1.0);
    public static readonly (double Ox, double Oy, double Ix, double Iy) EaseInOut = (0.42, 0.0, 0.58, 1.0);
    public static readonly (double Ox, double Oy, double Ix, double Iy) EaseOut = (0.16, 1.0, 0.3, 1.0);
    public static readonly (double Ox, double Oy, double Ix, double Iy) EaseIn = (0.7, 0.0, 0.84, 0.0);
    public static readonly (double Ox, double Oy, double Ix, double Iy) EaseOvershoot = (0.34, 1.45, 0.64, 1.0);
    public static readonly (double Ox, double Oy, double Ix, double Iy) Hold = (double.NaN, double.NaN, double.NaN, double.NaN);

    public static double[] Hex(string hex)
    {
        hex = hex.TrimStart('#');
        return
        [
            Math.Round(Convert.ToInt32(hex[0..2], 16) / 255.0, 4),
            Math.Round(Convert.ToInt32(hex[2..4], 16) / 255.0, 4),
            Math.Round(Convert.ToInt32(hex[4..6], 16) / 255.0, 4),
            1.0,
        ];
    }

    public static JsonObject Comp(string name, int w, int h, int fr, int ip, int op, JsonArray layers, JsonArray? markers = null)
    {
        var obj = new JsonObject
        {
            ["v"] = "5.7.0",
            ["nm"] = name,
            ["fr"] = fr,
            ["ip"] = ip,
            ["op"] = op,
            ["w"] = w,
            ["h"] = h,
            ["ddd"] = 0,
            ["assets"] = new JsonArray(),
        };
        if (markers is not null)
            obj["markers"] = markers;
        obj["layers"] = layers;
        return obj;
    }

    public static JsonObject Marker(double tm, string cm, double dr) => new() { ["tm"] = tm, ["cm"] = cm, ["dr"] = dr };

    public static JsonObject NullLayer(int ind, string name, int ip, int op, JsonObject ks, int? parent = null)
    {
        var layer = new JsonObject
        {
            ["ddd"] = 0, ["ind"] = ind, ["ty"] = 3, ["nm"] = name, ["sr"] = 1,
            ["ao"] = 0, ["ip"] = ip, ["op"] = op, ["st"] = 0, ["bm"] = 0,
            ["ks"] = ks,
        };
        if (parent is int p)
            layer["parent"] = p;
        return layer;
    }

    public static JsonObject ShapeLayer(int ind, string name, int ip, int op, JsonObject ks, params JsonObject[] shapes) =>
        ShapeLayer(ind, name, ip, op, ks, parent: null, masks: null, shapes: shapes);

    public static JsonObject ShapeLayer(int ind, string name, int ip, int op, JsonObject ks, int? parent = null, JsonArray? masks = null, params JsonObject[] shapes)
    {
        var arr = new JsonArray();
        foreach (var s in shapes)
            arr.Add(s);
        var layer = new JsonObject
        {
            ["ddd"] = 0, ["ind"] = ind, ["ty"] = 4, ["nm"] = name, ["sr"] = 1,
            ["ao"] = 0, ["ip"] = ip, ["op"] = op, ["st"] = 0, ["bm"] = 0,
            ["ks"] = ks,
            ["shapes"] = arr,
        };
        if (parent is int p)
            layer["parent"] = p;
        if (masks is not null)
        {
            layer["hasMask"] = true;
            layer["masksProperties"] = masks.DeepClone();
        }
        return layer;
    }

    public static JsonObject Transform(JsonObject? p = null, JsonObject? a = null, JsonObject? s = null, JsonObject? r = null, JsonObject? o = null) => new()
    {
        ["o"] = o ?? Static1(100),
        ["r"] = r ?? Static1(0),
        ["p"] = p ?? Static2(0, 0),
        ["a"] = a ?? Static2(0, 0),
        ["s"] = s ?? Static3(100, 100, 100),
    };

    public static JsonObject GroupTransform(JsonObject? p = null, JsonObject? a = null, JsonObject? s = null, JsonObject? r = null, JsonObject? o = null) => new()
    {
        ["ty"] = "tr",
        ["p"] = p ?? Static2(0, 0),
        ["a"] = a ?? Static2(0, 0),
        ["s"] = s ?? Static2(100, 100),
        ["r"] = r ?? Static1(0),
        ["o"] = o ?? Static1(100),
    };

    public static JsonObject Group(string name, params JsonObject[] items) => GroupT(name, GroupTransform(), items);

    public static JsonObject GroupT(string name, JsonObject transform, params JsonObject[] items)
    {
        var arr = new JsonArray();
        foreach (var it in items)
            arr.Add(it);
        arr.Add(transform);
        return new JsonObject { ["ty"] = "gr", ["nm"] = name, ["it"] = arr };
    }

    public static JsonObject Static1(double v) => new() { ["a"] = 0, ["k"] = R(v) };
    public static JsonObject Static2(double x, double y) => new() { ["a"] = 0, ["k"] = new JsonArray(R(x), R(y)) };
    public static JsonObject Static3(double x, double y, double z) => new() { ["a"] = 0, ["k"] = new JsonArray(R(x), R(y), R(z)) };

    public static JsonObject Keyframes1(params (double T, double V, (double Ox, double Oy, double Ix, double Iy)? Ease)[] keys)
    {
        var arr = new JsonArray();
        for (var idx = 0; idx < keys.Length; idx++)
        {
            var (t, v, ease) = keys[idx];
            var kf = new JsonObject { ["t"] = R(t), ["s"] = new JsonArray(R(v)) };
            if (idx < keys.Length - 1 && ease is var (ox, oy, ix, iy))
            {
                if (double.IsNaN(ox))
                    kf["h"] = 1;
                else
                {
                    kf["o"] = new JsonObject { ["x"] = new JsonArray(R(ox)), ["y"] = new JsonArray(R(oy)) };
                    kf["i"] = new JsonObject { ["x"] = new JsonArray(R(ix)), ["y"] = new JsonArray(R(iy)) };
                }
            }
            arr.Add(kf);
        }
        return new JsonObject { ["a"] = 1, ["k"] = arr };
    }

    public static JsonObject KeyframesVec(params (double T, double[] V, (double Ox, double Oy, double Ix, double Iy)? Ease)[] keys)
    {
        var arr = new JsonArray();
        for (var idx = 0; idx < keys.Length; idx++)
        {
            var (t, v, ease) = keys[idx];
            var sArr = new JsonArray();
            foreach (var n in v)
                sArr.Add(R(n));
            var kf = new JsonObject { ["t"] = R(t), ["s"] = sArr };
            if (idx < keys.Length - 1 && ease is var (ox, oy, ix, iy))
            {
                if (double.IsNaN(ox))
                    kf["h"] = 1;
                else
                {
                    var oxA = new JsonArray();
                    var oyA = new JsonArray();
                    var ixA = new JsonArray();
                    var iyA = new JsonArray();
                    for (var k = 0; k < v.Length; k++)
                    {
                        oxA.Add(R(ox));
                        oyA.Add(R(oy));
                        ixA.Add(R(ix));
                        iyA.Add(R(iy));
                    }
                    kf["o"] = new JsonObject { ["x"] = oxA, ["y"] = oyA };
                    kf["i"] = new JsonObject { ["x"] = ixA, ["y"] = iyA };
                }
            }
            arr.Add(kf);
        }
        return new JsonObject { ["a"] = 1, ["k"] = arr };
    }

    public static JsonObject CyclingLine2(double x0, double y0, double x1, double y1, double period, double offset)
    {
        var wrap = (period - offset) % period;
        if (wrap <= 1 || wrap >= period - 1)
            return KeyframesVec((0, [x0, y0, 0], EaseLinear), (period, [x1, y1, 0], null));
        var f = offset / period;
        var xm = x0 + ((x1 - x0) * f);
        var ym = y0 + ((y1 - y0) * f);
        return KeyframesVec(
            (0, [xm, ym, 0], EaseLinear),
            (wrap, [x1, y1, 0], Hold),
            (wrap + 0.01, [x0, y0, 0], EaseLinear),
            (period, [xm, ym, 0], null));
    }

    public static JsonObject CyclingScale(double s0, double s1, double period, double offset)
    {
        var wrap = (period - offset) % period;
        if (wrap <= 1 || wrap >= period - 1)
            return KeyframesVec((0, [s0, s0, 100], EaseLinear), (period, [s1, s1, 100], null));
        var sm = s0 + ((s1 - s0) * (offset / period));
        return KeyframesVec(
            (0, [sm, sm, 100], EaseLinear),
            (wrap, [s1, s1, 100], Hold),
            (wrap + 0.01, [s0, s0, 100], EaseLinear),
            (period, [sm, sm, 100], null));
    }

    public static JsonObject CyclingPulseOpacity(double oStart, double oPeak, double oEnd, double period, double offset)
    {
        var pts = new List<(double T, double V)> { (0, Eval(0)), (period, Eval(period)) };
        foreach (var phase in new[] { 0.0, 0.22, 0.99 })
        {
            var t = (phase * period - offset + period) % period;
            if (t > 0.5 && t < period - 0.5)
                pts.Add((t, Eval(t)));
        }
        pts.Sort((a, b) => a.T.CompareTo(b.T));
        var keys = new (double, double, (double, double, double, double)?)[pts.Count];
        for (var i = 0; i < pts.Count; i++)
            keys[i] = (pts[i].T, pts[i].V, i < pts.Count - 1 ? EaseLinear : null);
        return Keyframes1(keys);

        double Eval(double t)
        {
            var p = ((t + offset) % period) / period;
            return p < 0.22 ? oStart + ((oPeak - oStart) * (p / 0.22)) : oPeak + ((oEnd - oPeak) * ((p - 0.22) / 0.78));
        }
    }

    public static JsonObject EllipseShape(double cx, double cy, double w, double h) => new()
    {
        ["ty"] = "el", ["nm"] = "ellipse", ["d"] = 1,
        ["p"] = Static2(cx, cy), ["s"] = Static2(w, h),
    };

    public static JsonObject RectShape(double cx, double cy, double w, double h, double r) => new()
    {
        ["ty"] = "rc", ["nm"] = "rect", ["d"] = 1,
        ["p"] = Static2(cx, cy), ["s"] = Static2(w, h), ["r"] = Static1(r),
    };

    public static JsonObject PolystarShape(int sy, int points, double cx, double cy, double ir, double or) => new()
    {
        ["ty"] = "sr", ["nm"] = "star", ["sy"] = sy, ["d"] = 1,
        ["pt"] = Static1(points), ["p"] = Static2(cx, cy), ["r"] = Static1(0),
        ["ir"] = Static1(ir), ["is"] = Static1(0), ["or"] = Static1(or), ["os"] = Static1(0),
    };

    public static JsonObject PathShape(JsonObject bezier) => new()
    {
        ["ty"] = "sh", ["nm"] = "path", ["d"] = 1,
        ["ks"] = new JsonObject { ["a"] = 0, ["k"] = bezier },
    };

    public static JsonObject MorphPath(params (double T, JsonObject Shape)[] keys)
    {
        var arr = new JsonArray();
        for (var idx = 0; idx < keys.Length; idx++)
        {
            var (t, shape) = keys[idx];
            var kf = new JsonObject { ["t"] = R(t), ["s"] = new JsonArray(shape.DeepClone()) };
            if (idx < keys.Length - 1)
            {
                kf["o"] = new JsonObject { ["x"] = new JsonArray(0.42), ["y"] = new JsonArray(0.0) };
                kf["i"] = new JsonObject { ["x"] = new JsonArray(0.58), ["y"] = new JsonArray(1.0) };
            }
            arr.Add(kf);
        }
        return new JsonObject { ["ty"] = "sh", ["nm"] = "morph", ["d"] = 1, ["ks"] = new JsonObject { ["a"] = 1, ["k"] = arr } };
    }

    public static JsonObject OpenPath((double X, double Y)[] pts)
    {
        var zeros = Enumerable.Repeat((0.0, 0.0), pts.Length).ToArray();
        return Bezier(false, pts, zeros, zeros);
    }

    public static JsonObject ClosedPath((double X, double Y)[] pts, (double X, double Y)[]? ins = null, (double X, double Y)[]? outs = null)
    {
        var zeros = Enumerable.Repeat((0.0, 0.0), pts.Length).ToArray();
        return Bezier(true, pts, ins ?? zeros, outs ?? zeros);
    }

    public static JsonObject Bezier(bool closed, (double X, double Y)[] v, (double X, double Y)[] i, (double X, double Y)[] o)
    {
        static JsonArray Pairs((double X, double Y)[] list)
        {
            var a = new JsonArray();
            foreach (var (x, y) in list)
                a.Add(new JsonArray(R(x), R(y)));
            return a;
        }
        return new JsonObject { ["c"] = closed, ["v"] = Pairs(v), ["i"] = Pairs(i), ["o"] = Pairs(o) };
    }

    public static JsonArray CircleMask(double cx, double cy, double r)
    {
        const double k = 0.55228475;
        var kr = r * k;
        var shape = Bezier(true,
            [(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)],
            [(-kr, 0), (0, -kr), (kr, 0), (0, kr)],
            [(kr, 0), (0, kr), (-kr, 0), (0, -kr)]);
        return new JsonArray
        {
            new JsonObject
            {
                ["inv"] = false,
                ["mode"] = "a",
                ["pt"] = new JsonObject { ["a"] = 0, ["k"] = shape },
                ["o"] = Static1(100),
                ["x"] = Static1(0),
            },
        };
    }

    public static JsonObject TrimPath(JsonObject s, JsonObject e, JsonObject o, int mode = 1) => new()
    {
        ["ty"] = "tm", ["nm"] = "trim", ["m"] = mode, ["s"] = s, ["e"] = e, ["o"] = o,
    };

    public static JsonObject Repeater(int copies, double r = 0, double px = 0, double py = 0, double sx = 100, double sy = 100) => new()
    {
        ["ty"] = "rp", ["nm"] = "repeater", ["c"] = Static1(copies), ["o"] = Static1(0), ["m"] = 1,
        ["tr"] = new JsonObject
        {
            ["ty"] = "tr",
            ["p"] = Static2(px, py), ["a"] = Static2(0, 0), ["s"] = Static2(sx, sy), ["r"] = Static1(r),
            ["so"] = Static1(100), ["eo"] = Static1(100),
        },
    };

    public static JsonObject SolidFill(string hex, double opacity = 100)
    {
        var c = Hex(hex);
        return new JsonObject
        {
            ["ty"] = "fl", ["nm"] = "fill",
            ["c"] = new JsonObject { ["a"] = 0, ["k"] = new JsonArray(c[0], c[1], c[2], c[3]) },
            ["o"] = Static1(opacity), ["r"] = 1,
        };
    }

    public static JsonObject SolidStroke(string hex, double width, double opacity = 100, (double Dash, double Gap, double Offset)? dashes = null)
    {
        var c = Hex(hex);
        var st = new JsonObject
        {
            ["ty"] = "st", ["nm"] = "stroke",
            ["c"] = new JsonObject { ["a"] = 0, ["k"] = new JsonArray(c[0], c[1], c[2], c[3]) },
            ["o"] = Static1(opacity), ["w"] = Static1(width), ["lc"] = 2, ["lj"] = 2,
        };
        if (dashes is var (d, g, o))
        {
            st["d"] = new JsonArray
            {
                new JsonObject { ["n"] = "d", ["v"] = Static1(d) },
                new JsonObject { ["n"] = "g", ["v"] = Static1(g) },
                new JsonObject { ["n"] = "o", ["v"] = Static1(o) },
            };
        }
        return st;
    }

    public static JsonObject GradFill(int type, double[] start, double[] end, params (double Stop, string Hex)[] stops) =>
        GradFillAlpha(type, start, end, stops, null);

    public static JsonObject GradFillAlpha(int type, double[] start, double[] end, (double Stop, string Hex)[] stops, (double Stop, double Alpha)[]? alphas, double opacity = 100)
    {
        var flat = new JsonArray();
        foreach (var (stop, hex) in stops)
        {
            var c = Hex(hex);
            flat.Add(R(stop));
            flat.Add(c[0]);
            flat.Add(c[1]);
            flat.Add(c[2]);
        }
        if (alphas is not null)
        {
            foreach (var (stop, alpha) in alphas)
            { flat.Add(R(stop)); flat.Add(R(alpha)); }
        }
        return new JsonObject
        {
            ["ty"] = "gf", ["nm"] = "grad-fill", ["t"] = type, ["r"] = 1,
            ["o"] = Static1(opacity),
            ["s"] = Static2(start[0], start[1]),
            ["e"] = Static2(end[0], end[1]),
            ["g"] = new JsonObject { ["p"] = stops.Length, ["k"] = new JsonObject { ["a"] = 0, ["k"] = flat } },
        };
    }

    public static JsonObject GradStroke(int type, double[] start, double[] end, double width, params (double Stop, string Hex)[] stops) =>
        GradStrokeWithOpacity(type, start, end, width, 100, stops);

    public static JsonObject GradStroke(int type, double[] start, double[] end, double width, (double Stop, string Hex) s0, (double Stop, string Hex) s1, double opacity) =>
        GradStrokeWithOpacity(type, start, end, width, opacity, s0, s1);

    public static JsonObject GradStroke(int type, double[] start, double[] end, double width, (double Stop, string Hex) s0, (double Stop, string Hex) s1, (double Stop, string Hex) s2, double opacity) =>
        GradStrokeWithOpacity(type, start, end, width, opacity, s0, s1, s2);

    private static JsonObject GradStrokeWithOpacity(int type, double[] start, double[] end, double width, double opacity, params (double Stop, string Hex)[] stops)
    {
        var flat = new JsonArray();
        foreach (var (stop, hex) in stops)
        {
            var c = Hex(hex);
            flat.Add(R(stop));
            flat.Add(c[0]);
            flat.Add(c[1]);
            flat.Add(c[2]);
        }
        return new JsonObject
        {
            ["ty"] = "gs", ["nm"] = "grad-stroke", ["t"] = type,
            ["o"] = Static1(opacity), ["w"] = Static1(width), ["lc"] = 2, ["lj"] = 2,
            ["s"] = Static2(start[0], start[1]),
            ["e"] = Static2(end[0], end[1]),
            ["g"] = new JsonObject { ["p"] = stops.Length, ["k"] = new JsonObject { ["a"] = 0, ["k"] = flat } },
        };
    }

    public static double R(double value) => Math.Round(value, 3);
}
