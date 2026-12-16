using Avalonia.Controls;
using MonacoLabs.Presto.Lottie;

namespace MonacoLabs.Presto.Tests.Lottie;

/// <summary>A <c>{presto:PlayLottie}</c> on <see cref="Animate"/> and a <c>{presto:LottiePlayback}</c> on <see cref="LottieView.Playback"/>.</summary>
public sealed partial class LottieXamlView : UserControl
{
    public LottieXamlView() => InitializeComponent();
}
