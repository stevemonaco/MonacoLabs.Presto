# Load Lottie files off the UI thread and share them

## Why

`LottieComposition.Load(Uri)` reads, unzips, parses and validates on the caller's thread, and validating builds a whole Skottie animation. An item template with `Composition="avares://…"` does all of that once per row, on the UI thread, as the row is realized.

A composition is immutable and made to be shared by any number of views, but nothing shares one that XAML names by URI.

Backlog: "Load compositions off the UI thread and share them".

## What

1. **`LottieComposition.LoadAsync(Uri, CancellationToken)`** does what `Load` does on a thread pool thread and throws the same exceptions.
2. **The XAML converter shares compositions.** While any view or other code still holds the composition of an `avares://` URI, the converter returns that instance instead of loading it again.

So a list of rows naming one asset loads it once, on the UI thread, when the first row is realized. An app that wants no load there calls `LoadAsync` ahead of time and binds the result.

**What does not change:** `Load`, `FromStream`, `FromJson` and `FromDotLottie` return a new composition on every call. Each view still builds a Skottie player of its own, as players are not thread-safe.

In the browser there is one thread, so `LoadAsync` there still blocks while it parses.

## Decisions

**The cache holds weak references and only the converter uses it.** Reason: it needs no size limit, eviction or API to clear it, and it never keeps a file's JSON alive that nobody shows. Rejected: a strong cache with a limit, which needs settings; caching in `Load`, whose callers may expect to read a file again.

**Only `avares://` URIs are shared.** Reason: an embedded asset cannot change while the app runs, and a file can. Rejected: watching a file's timestamp.

**A list scrolled until no row shows the asset loads it again.** Accepted: an app that minds keeps the composition in a resource or a field, which the guide will say.

**No asynchronous load from XAML yet.** A converter has to return a value at once, so this would need a second property on `LottieView` that takes a `Uri`, with rules for what shows meanwhile and how a failure is reported. Rejected for now, as `LoadAsync` with a binding covers it.

## Spec changes

- **LOTTIE-PLAYBACK**:
  - Added: `LoadAsync` loads off the calling thread where the platform has threads, with `Load`'s results and exceptions; a canceled token ends it with `OperationCanceledException`.
  - Added: two conversions of the same `avares://` URI return the same composition while it is alive.
  - Added: a load that fails is not remembered, so the next conversion tries again.
  - Changed: LOTTIE-PLAYBACK-006, which says the converter goes through `Load`.
  - Decisions: the first three above.

## Tasks

1. **Measure first.** Time `Load` for the gallery's smallest and largest files in Release, split into reading, parsing and building the animation. Record the numbers in the spec. If the largest takes well under a frame, `LoadAsync` still earns its place on phones, but say so.
2. **`LoadAsync`.** Tests: same result as `Load` for JSON and dotLottie, the same exceptions, cancellation before and during, and an `avares://` asset opened from another thread.
3. **The converter's cache.** Tests: two conversions share, a file path does not, a collected composition is loaded again, and a failure is retried. `Builds` shows that sharing validates once.
4. **The gallery's Lottie page** loads its picked file with `LoadAsync`. Look at it on Desktop, switching files quickly: the last one picked is the one that shows.
5. **Docs**: GUIDE's Lottie section with the two ways to use it in a list, CHANGELOG, public API file. The AOT probe's `.lottie` case also loads asynchronously.

## Open questions

None.
