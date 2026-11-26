using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PilotReflexChallenge.Services;

namespace PilotReflexChallenge;

// Skor ekrani logo ve QR kod ayarlari.
// Kaydedilirse true ile kapanir; MainWindow ayarlari diskten
// yeniden okuyup acik skor ekranina uygular.
public partial class SettingsWindow : Window
{
    private const int MaxLogoBytes = 15 * 1024 * 1024;

    private readonly AppSettings _settings;

    private byte[]? _pendingLogo;
    private string? _pendingExtension;
    private bool _removeLogo;

    public SettingsWindow()
        : this(new AppSettings())
    {
    }

    public SettingsWindow(AppSettings current)
    {
        // Vazgec'te ana ayarlar degismesin diye kopya uzerinde calis.
        _settings = new AppSettings
        {
            QrLink = current.QrLink,
            QrCaption = current.QrCaption,
            LogoFile = current.LogoFile
        };

        InitializeComponent();

        QrLinkInput.Text = _settings.QrLink;
        QrCaptionInput.Text = _settings.QrCaption;

        QrLinkInput.TextChanged += (_, _) => UpdateQrPreview();

        SetLogoPreview(SettingsService.LoadLogo(_settings));
        UpdateQrPreview();
    }

    // ========================================
    // LOGO
    // ========================================

    private async void PickLogo_Click(
        object? sender, RoutedEventArgs e)
    {
        StatusText.Text = "";

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = "Topluluk logosunu seçin",
                    AllowMultiple = false,
                    FileTypeFilter = new[]
                    {
                        new FilePickerFileType("Görseller")
                        {
                            Patterns = SettingsService.LogoExtensions
                                .Select(x => "*" + x)
                                .ToArray()
                        }
                    }
                });

            var file = files.FirstOrDefault();

            if (file == null)
                return;

            if (!SettingsService.IsSupportedLogo(file.Name))
            {
                StatusText.Text =
                    "Bu dosya türü desteklenmiyor.";
                return;
            }

            await using var stream = await file.OpenReadAsync();
            using var memory = new MemoryStream();

            await stream.CopyToAsync(memory);

            if (memory.Length > MaxLogoBytes)
            {
                StatusText.Text =
                    "Logo dosyası çok büyük (en fazla 15 MB).";
                return;
            }

            byte[] data = memory.ToArray();

            var bitmap = SettingsService.LoadBitmap(data);

            if (bitmap == null)
            {
                StatusText.Text = "Görsel açılamadı.";
                return;
            }

            _pendingLogo = data;
            _pendingExtension = Path.GetExtension(file.Name);
            _removeLogo = false;

            SetLogoPreview(bitmap);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Logo seçilemedi: {ex.Message}";
        }
    }

    private void RemoveLogo_Click(
        object? sender, RoutedEventArgs e)
    {
        _pendingLogo = null;
        _pendingExtension = null;
        _removeLogo = true;

        SetLogoPreview(null);
    }

    private void SetLogoPreview(Bitmap? bitmap)
    {
        LogoPreview.Source = bitmap;
        NoLogoText.IsVisible = bitmap == null;
        RemoveLogoButton.IsEnabled = bitmap != null;
    }

    // ========================================
    // QR KOD
    // ========================================

    private void UpdateQrPreview()
    {
        var qr = SettingsService.CreateQr(QrLinkInput.Text);

        QrPreview.Source = qr;
        NoQrText.IsVisible = qr == null;
    }

    // ========================================
    // KAYDET / VAZGEC
    // ========================================

    private void Save_Click(
        object? sender, RoutedEventArgs e)
    {
        try
        {
            if (_pendingLogo != null &&
                _pendingExtension != null)
            {
                _settings.LogoFile = SettingsService.StoreLogo(
                    _pendingLogo, _pendingExtension);
            }
            else if (_removeLogo)
            {
                SettingsService.RemoveLogo();
                _settings.LogoFile = null;
            }

            string link = QrLinkInput.Text?.Trim() ?? "";

            _settings.QrLink = link.Length == 0 ? null : link;
            _settings.QrCaption =
                QrCaptionInput.Text?.Trim() ?? "";

            SettingsService.Save(_settings);

            Close(true);
        }
        catch (Exception ex)
        {
            StatusText.Text =
                $"Ayarlar kaydedilemedi: {ex.Message}";
        }
    }

    private void Cancel_Click(
        object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
