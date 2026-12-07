using JPSoftworks.CommandPalette.Extensions.Toolkit;

namespace DockExtension;

/// <summary>
/// COM server for the Dock providers. Command Palette activates each provider by its own
/// class ID (Package.appxmanifest); all four are served from this one process.
/// </summary>
internal static class Program
{
    [MTAThread]
    public static async Task Main(string[] args)
    {
        // The toolkit runner registers every factory's extension with one COM server, sets
        // up logging for Media Controls, and exits when Command Palette disposes an extension
        // (which it does for all of them on reload or exit) or the app is asked to close.
        await ExtensionHostRunner.RunAsync(args, new()
        {
            PublisherMoniker = "Dziad",
            ProductMoniker = "DockExtension",
            EnableEfficiencyMode = true,
            ExtensionFactories =
            [
                new DelegateExtensionFactory(disposed => new global::ActionCenterExtension.ActionCenterExtension(disposed)),
                new DelegateExtensionFactory(disposed => new global::TimeDateDockExtension.TimeDateDockExtension(disposed)),
                new DelegateExtensionFactory(disposed => new global::SimpleAnalyticsExtension.SimpleAnalyticsExtension(disposed)),
                new DelegateExtensionFactory(disposed => new global::JPSoftworks.MediaControlsExtension.MediaControlsExtension(disposed)),
            ],
        });
    }
}
