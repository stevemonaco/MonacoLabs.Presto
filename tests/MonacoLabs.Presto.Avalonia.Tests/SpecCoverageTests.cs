using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.DevTools;
using MonacoLabs.Presto.Lottie;

namespace MonacoLabs.Presto.Tests;

public sealed class SpecCoverageTests
{
    [Fact]
    public void EveryPublicBridgeTypeIsOwnedByExactlyOneSpec()
    {
        SpecCatalog.AssertNone(SpecCatalog.OwnershipErrors("avalonia-bridge", typeof(PrestoAvalonia).Assembly, typeof(Sheet).Assembly));
    }

    [Fact]
    public void EveryPublicLottieTypeIsOwnedByExactlyOneSpec()
    {
        SpecCatalog.AssertNone(SpecCatalog.OwnershipErrors("lottie", typeof(LottieView).Assembly));
    }

    [Fact]
    public void EveryPublicDevToolsTypeIsOwnedByExactlyOneSpec()
    {
        SpecCatalog.AssertNone(SpecCatalog.OwnershipErrors("devtools", typeof(PrestoDevTools).Assembly));
    }
}
