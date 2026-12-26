# lottie-assets

Generates the CC0 Lottie JSON and dotLottie (`.lottie`) assets in `samples/PrestoGallery/PrestoGallery/Assets/Lottie/`.

```powershell
dotnet run tools/lottie-assets/generate.cs
```

Each asset is built from standard Lottie v5.7 primitives Skottie renders cleanly (parented layer rigs, linear and radial
gradients, trim paths, repeaters, dashed strokes, Bezier path morphing, circular masks, named markers and dotLottie packaging).
