using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Metadata;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

public sealed class XmlnsDefinitionTests : BridgeTestBase
{
    [AvaloniaFact]
    public void EveryPublicBridgeNamespaceIsMappedToThePrestoPrefix()
    {
        var bridge = typeof(PrestoAvalonia).Assembly;
        var mapped = bridge.GetCustomAttributes<XmlnsDefinitionAttribute>()
            .Where(definition => definition.XmlNamespace == "https://github.com/stevemonaco/MonacoLabs.Presto")
            .Select(definition => definition.ClrNamespace);

        Assert.Empty(bridge.GetExportedTypes().Select(type => type.Namespace).Except(mapped));
    }

    [AvaloniaFact]
    public void CompiledXamlReadsAShaderEnumThroughThePrestoPrefix()
    {
        Assert.Equal(ShaderTileMode.Decal, new AttachedXamlView().StaticBorder.Tag);
    }

    [AvaloniaFact]
    public void CompiledXamlReachesSwipeThroughThePrestoPrefix()
    {
        Assert.False(Swipe.GetReveal(new AttachedXamlView().ExtensionBorder));
    }

    [AvaloniaFact]
    public void CompiledXamlReadsALayoutModeThroughThePrestoPrefix()
    {
        Assert.Equal(LayoutAnimateMode.PositionAndSize, new AttachedXamlView().ExtensionBorder.Tag);
    }
}
