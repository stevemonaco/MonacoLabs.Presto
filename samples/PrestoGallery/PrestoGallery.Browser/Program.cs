using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using MonacoLabs.Presto;
using PrestoGallery;

internal sealed partial class Program
{
    private static Task Main(string[] args)
    {
        App.Launch = new LaunchOptions(SoftwareRendering: args.Contains("--software-rendering"));
        return BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePresto()
            .With(App.Skia);
}
