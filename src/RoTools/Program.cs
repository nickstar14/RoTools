using Avalonia;

namespace RoTools;

internal static class Program
{
    // Avalonia needs to be initialised before any Avalonia type is touched, so
    // keep this method free of anything that could pull one in early.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
