using System.Diagnostics.CodeAnalysis;

// Overloads that share optional parameters on purpose; a new one fails the build until it is listed (ARCHITECTURE.md §4).
[assembly: SuppressMessage("ApiDesign", "RS0026", Scope = "member", Target = "~M:MonacoLabs.Presto.Lottie.LottieView.Play(System.String,System.Boolean,System.Boolean,System.Double)")]
