using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PilotReflexChallenge.Services;

public static partial class PlatformHelper
{
    // PILOTREFLEX_DATA_DIR ortam degiskeni verilirse veriler oraya
    // yazilir (deneme/test icin; gercek kayitlara dokunmadan).
    public static string DataFolder { get; } =
        Environment.GetEnvironmentVariable("PILOTREFLEX_DATA_DIR")
        is { Length: > 0 } custom
            ? custom
            : Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.MyDocuments),
                "PilotReflexChallenge");

    // ========================================
    // UYKU / EKRAN KORUYUCU ENGELLEME
    // ========================================

    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(
        uint esFlags);

    // Yarisma sirasinda bilgisayarin uyumasini ve ekranin
    // (projektordeki skor tablosunun) kararmasini engeller.
    // UI thread uzerinden cagrilmalidir.
    public static void KeepAwake(bool enable)
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            SetThreadExecutionState(enable
                ? EsContinuous | EsSystemRequired |
                  EsDisplayRequired
                : EsContinuous);
        }
        catch
        {
            // Desteklenmiyorsa sessizce gec.
        }
    }

    // ========================================
    // UYARI KUTUSU (Avalonia baslamadan once de calisir)
    // ========================================

    private const uint MbIconWarning = 0x00000030;
    private const uint MbIconError = 0x00000010;

    [LibraryImport("user32.dll",
        EntryPoint = "MessageBoxW",
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(
        IntPtr hWnd, string text, string caption, uint type);

    public static void ShowMessage(
        string text, bool error = false)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine(text);
            return;
        }

        try
        {
            MessageBox(IntPtr.Zero, text,
                "Pilot Reflex Challenge",
                error ? MbIconError : MbIconWarning);
        }
        catch
        {
            // Mesaj kutusu acilamazsa yapacak bir sey yok.
        }
    }

    // ========================================
    // HATA KAYDI
    // ========================================

    public static string ErrorLogPath =>
        Path.Combine(DataFolder, "hata-kaydi.txt");

    public static void WriteErrorLog(
        string context, Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);

            File.AppendAllText(ErrorLogPath,
                $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}] " +
                $"{context}{Environment.NewLine}" +
                $"{ex}{Environment.NewLine}" +
                Environment.NewLine);
        }
        catch
        {
            // Kayit yazilamazsa uygulamayi daha fazla bozma.
        }
    }

    // ========================================
    // KLASOR ACMA
    // ========================================

    public static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);

        Process.Start(new ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true
        });
    }
}
