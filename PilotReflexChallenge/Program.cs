using Avalonia;
using System;
using System.Threading;
using System.Threading.Tasks;
using PilotReflexChallenge.Services;

namespace PilotReflexChallenge;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static int Main(string[] args)
    {
        // Iki ayri pencere ayni COM portu ve ayni Excel dosyasi
        // icin yarismasin diye uygulama tek kopya calisir.
        using var instanceLock = new Mutex(
            true,
            @"Local\PilotReflexChallenge.SingleInstance",
            out bool firstInstance);

        if (!firstInstance)
        {
            PlatformHelper.ShowMessage(
                "Pilot Reflex Challenge zaten açık.\n\n" +
                "Görev çubuğundaki pencereyi kullanın.");

            return 1;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            PlatformHelper.WriteErrorLog(
                "Beklenmeyen hata",
                e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            PlatformHelper.WriteErrorLog(
                "Gözlemlenmeyen görev hatası", e.Exception);

            e.SetObserved();
        };

        try
        {
            return BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            PlatformHelper.WriteErrorLog(
                "Uygulama çöktü", ex);

            PlatformHelper.ShowMessage(
                "Uygulama beklenmeyen bir hata nedeniyle kapandı.\n\n" +
                $"{ex.Message}\n\n" +
                $"Ayrıntılar: {PlatformHelper.ErrorLogPath}",
                error: true);

            return 1;
        }
        finally
        {
            PlatformHelper.KeepAwake(false);
        }
    }

    // Avalonia yapilandirmasi; gorsel tasarimci da kullanir, silmeyin.
    // Yalnizca Windows altyapisi: Win32 pencere + Skia cizim.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
