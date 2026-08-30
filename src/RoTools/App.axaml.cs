using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RoTools.ViewModels;
using RoTools.Views;

namespace RoTools;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = AppServices.Current;
            AboutViewModel.ApplyTheme(services.Settings.Theme);

            var model = new MainViewModel(services);
            desktop.MainWindow = new MainWindow { DataContext = model };

            services.Log.Info($"RoTools {AppServices.Version} - {services.Input.Name}");
            if (!services.Input.IsFunctional)
                services.Log.Error("No input backend for this platform; the tools are disabled.");

            var permission = services.Input.CheckPermissions();
            if (!permission.Granted && permission.Message is { } message) services.Log.Warn(message);

            services.StartHotkey();

            desktop.ShutdownRequested += (_, _) =>
            {
                model.Dispose();
                services.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
