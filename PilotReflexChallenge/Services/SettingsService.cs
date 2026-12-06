using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Media.Imaging;
using QRCoder;

namespace PilotReflexChallenge.Services;

// Canli skor ekrani gorunum ayarlari.
// Belgeler\PilotReflexChallenge\ayarlar.json dosyasinda saklanir.
public sealed class AppSettings
{
    // QR koda donusturulecek baglanti (Instagram, web sitesi...).
    public string? QrLink { get; set; }

    public string QrCaption { get; set; } = "Bizi takip edin!";

    // Veri klasorune kopyalanmis logo dosyasinin adi.
    public string? LogoFile { get; set; }
}

public static class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions =
        new() { WriteIndented = true };

    public static string SettingsPath => Path.Combine(
        PlatformHelper.DataFolder, "ayarlar.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                return JsonSerializer.Deserialize<AppSettings>(
                           File.ReadAllText(SettingsPath))
                       ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            PlatformHelper.WriteErrorLog(
                "Ayarlar okunamadı", ex);
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(PlatformHelper.DataFolder);

        // Once gecici dosyaya yazilir; yarim kalan kayit
        // ayar dosyasini bozmaz.
        string temp = SettingsPath + ".tmp";

        File.WriteAllText(temp,
            JsonSerializer.Serialize(settings, JsonOptions));

        File.Move(temp, SettingsPath, true);
    }

    // Secilen logoyu veri klasorune kopyalar; boylece orijinal
    // dosya tasinsa/silinse de skor ekraninda gorunmeye devam eder.
    public static string StoreLogo(
        byte[] data, string extension)
    {
        Directory.CreateDirectory(PlatformHelper.DataFolder);

        RemoveLogo();

        string name = "logo" + extension.ToLowerInvariant();

        File.WriteAllBytes(Path.Combine(
            PlatformHelper.DataFolder, name), data);

        return name;
    }

    public static void RemoveLogo()
    {
        if (!Directory.Exists(PlatformHelper.DataFolder))
            return;

        foreach (string file in Directory.GetFiles(
                     PlatformHelper.DataFolder, "logo.*"))
        {
            File.Delete(file);
        }
    }

    // ========================================
    // GORSELLER
    // ========================================

    public static Bitmap? LoadLogo(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.LogoFile))
            return null;

        string path = Path.Combine(
            PlatformHelper.DataFolder, settings.LogoFile);

        return LoadBitmap(path);
    }

    public static Bitmap? LoadBitmap(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;

            // Bellege alinir; dosya kilitli kalmaz.
            using var stream = new MemoryStream(
                File.ReadAllBytes(path));

            return new Bitmap(stream);
        }
        catch (Exception ex)
        {
            PlatformHelper.WriteErrorLog(
                "Görsel yüklenemedi: " + path, ex);

            return null;
        }
    }

    public static Bitmap? LoadBitmap(byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data);
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    public static Bitmap? CreateQr(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            using var generator = new QRCodeGenerator();

            using var data = generator.CreateQrCode(
                text.Trim(), QRCodeGenerator.ECCLevel.Q);

            byte[] png = new PngByteQRCode(data)
                .GetGraphic(16);

            return LoadBitmap(png);
        }
        catch (Exception ex)
        {
            PlatformHelper.WriteErrorLog(
                "QR kod oluşturulamadı", ex);

            return null;
        }
    }

    public static readonly string[] LogoExtensions =
        { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };

    public static bool IsSupportedLogo(string fileName) =>
        LogoExtensions.Contains(
            Path.GetExtension(fileName).ToLowerInvariant());
}
