using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.AwAUI;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            AppLogger.Error("Unhandled domain exception in AwAUI.", e.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLogger.Error("Unobserved task exception in AwAUI.", e.Exception);
            e.SetObserved();
        };

        try
        {
            AppLogger.Info("AwAUI Program.Main entered.");
            var preferGpu = Array.IndexOf(args, "--gpu") >= 0;

            return AwAppBuilder.Create()
                .UsePlatformDetect()
                .UseGpuRenderer(preferGpu)
                .UseDefaultTextEngine()
                .UseStyleSheet(AppStyles.Css, "app.css")
                .ConfigureHost(host => host.UseFluentTheme())
                .Run<SaveManagerAwAuiApplication>(args);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Fatal startup exception in AwAUI.", ex);
            throw;
        }
    }
}

internal sealed class SaveManagerAwAuiApplication : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        if (Lifetime is DesktopApplicationLifetime desktop)
        {
            desktop.MainWindow = new Window(new WindowOptions
            {
                Title = "Eflay Game Save Manager",
                Size = new Size(1280, 860),
                MinWidth = 980,
                MinHeight = 660,
                Resizable = true,
                StartupLocation = WindowStartupLocation.CenterScreen
            })
            {
                Content = new MainView()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
