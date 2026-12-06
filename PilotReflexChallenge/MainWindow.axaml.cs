
using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.Json;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

using PilotReflexChallenge.Models;
using PilotReflexChallenge.Services;

namespace PilotReflexChallenge;

public partial class MainWindow : Window
{
    // SISTEM SABITLERI

    private const int HeartbeatIntervalMs = 2000;
    private const int ConnectionTimeoutMs = 6000;
    private const int MeasurementTimeoutMs = 12000;
    private const int ResetTimeoutMs = 3000;
    private const int MaxLogLength = 20000;

    // SERVISLER

    private readonly SerialService _serial = new();
    private readonly ExcelService _excel = new();
    private readonly DispatcherTimer _heartbeatTimer;

    // YARISMACI VERILERI

    private readonly List<Participant> _participants;

    private Participant? _activeParticipant;
    private LeaderboardWindow? _leaderboardWindow;
    private RecordsWindow? _recordsWindow;

    // Skor ekranindaki "Son yarismaci" karti icin.
    private Participant? _lastSaved;

    // Skor ekrani logo / QR ayarlari.
    private AppSettings _settings = SettingsService.Load();

    private uint _sessionId;

    // BAGLANTI VE TEST DURUMLARI

    private bool _connected;
    private bool _deviceReady;
    private bool _testRunning;

    private long _lastResponse;
    private long _lastPing;
    private long _measurementStart;
    private long _resetStart;

    private ResetMode _resetMode;

    private enum ResetMode : byte
    {
        None,
        Synchronize,
        Recover,
        Cancel
    }

    public MainWindow()
    {
        InitializeComponent();

        _participants = LoadParticipants();

        // Yarisma boyunca bilgisayar uyumasin, skor ekrani kararmasin.
        PlatformHelper.KeepAwake(true);

        _sessionId = _participants.Count == 0
            ? 0
            : _participants.Max(p => p.SessionId);

        _serial.MessageReceived += (connectionId, message) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (connectionId != _serial.ConnectionId)
                    return;

                HandleSerialMessage(message);
            });
        };

        _heartbeatTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };

        _heartbeatTimer.Tick += HeartbeatTick;
        _heartbeatTimer.Start();

        // Ad -> Enter -> Soyad -> Enter -> denemeyi baslat
        FirstNameInput.AddHandler(KeyDownEvent,
            FirstNameInput_KeyDown, RoutingStrategies.Tunnel);

        LastNameInput.AddHandler(KeyDownEvent,
            LastNameInput_KeyDown, RoutingStrategies.Tunnel);

        RefreshPorts();
        UpdateLeaderboard();
        UpdateControls();

        Closing += (_, e) =>
        {
            if (_activeParticipant?.IsCompleted == true)
            {
                e.Cancel = true;

                TestStatus.Text =
                    "Önce bekleyen Excel kaydını tamamlayın.";
            }
        };

        Closed += (_, _) =>
        {
            _heartbeatTimer.Stop();
            _leaderboardWindow?.Close();
            _recordsWindow?.Close();

            PlatformHelper.KeepAwake(false);

            try
            {
                _serial.Dispose();
            }
            catch
            {
                // Uygulama kapanirken kaynak temizligi.
            }
        };
    }

    // ========================================
    // ACILISTA EXCEL YUKLEME
    // ========================================

    private List<Participant> LoadParticipants()
    {
        try
        {
            var loaded = _excel.Load();

            if (_excel.SkippedRows > 0)
            {
                Log($"Uyarı: Excel'de okunamayan " +
                    $"{_excel.SkippedRows} satır atlandı.");
            }

            if (loaded.Count > 0)
            {
                Log($"Bugünkü kayıtlar yüklendi: " +
                    $"{loaded.Count} kayıt.");
            }

            return loaded;
        }
        catch (Exception ex)
        {
            PlatformHelper.WriteErrorLog(
                "Excel dosyası okunamadı", ex);

            Log($"Excel okunamadı: {ex.Message}");

            try
            {
                string backup = _excel.QuarantineFile();

                Log("Okunamayan dosya yedeklendi: " +
                    System.IO.Path.GetFileName(backup));

                TestStatus.Text =
                    "Excel dosyası okunamadı, yedeklendi. " +
                    "Yeni kayıtlar temiz dosyaya yazılacak.";
            }
            catch (Exception moveEx)
            {
                Log($"Dosya yedeklenemedi: {moveEx.Message}");

                TestStatus.Text =
                    "Excel dosyası okunamadı! " +
                    "Dosya başka bir programda açıksa kapatın.";
            }

            return new List<Participant>();
        }
    }

    // ========================================
    // SERI PORT HABERLESMESI
    // ========================================

    private const int PortScanIntervalMs = 2000;
    private const int ReconnectIntervalMs = 3000;

    private string[] _knownPorts = Array.Empty<string>();
    private List<PortInfo> _ports = new();
    private long _lastPortScan;

    // Otomatik yeniden baglanma: ESP32'nin READY ile dogruladigi
    // son port. Kullanici "Baglantiyi Kes" derse null olur.
    private string? _connectedPort;
    private string? _reconnectPort;
    private long _lastReconnectAttempt;
    private int _reconnectAttempts;

    private void RefreshPorts()
    {
        string? previous =
            (PortComboBox.SelectedItem as PortInfo)?.Name;

        string[] oldNames = _knownPorts;
        string[] names = PortDiscovery.GetPortNames();

        _knownPorts = names;
        _lastPortScan = Stopwatch.GetTimestamp();

        var ports = PortDiscovery.Describe(names);

        _ports = ports;
        PortComboBox.ItemsSource = ports;

        // Oncelik: yeni takilan USB kart > onceki secim >
        // herhangi bir USB-seri kart > ilk port.
        var selected =
            ports.FirstOrDefault(p =>
                p.IsUsbSerial &&
                oldNames.Length > 0 &&
                !oldNames.Contains(p.Name)) ??
            ports.FirstOrDefault(p => p.Name == previous) ??
            ports.FirstOrDefault(p => p.IsUsbSerial) ??
            ports.FirstOrDefault();

        PortComboBox.SelectedItem = selected;
    }

    // Kart takilip cikarildiginda listeyi kendiliginden yeniler.
    private void ScanPorts()
    {
        if (ElapsedMs(_lastPortScan) < PortScanIntervalMs)
            return;

        _lastPortScan = Stopwatch.GetTimestamp();

        string[] names;

        try
        {
            names = PortDiscovery.GetPortNames();
        }
        catch
        {
            return;
        }

        if (names.SequenceEqual(_knownPorts))
            return;

        var added = names.Except(_knownPorts).ToList();
        var removed = _knownPorts.Except(names).ToList();

        RefreshPorts();

        if (added.Count > 0)
            Log($"Port takıldı: {string.Join(", ", added)}");

        if (removed.Count > 0)
            Log($"Port çıkarıldı: {string.Join(", ", removed)}");

        // Kart baska bir USB girisine takilirsa Windows ona yeni
        // bir COM numarasi verebilir; yeni takilan USB-seri karta gec.
        if (_reconnectPort != null &&
            !names.Contains(_reconnectPort))
        {
            var replugged = _ports.FirstOrDefault(p =>
                p.IsUsbSerial && added.Contains(p.Name));

            if (replugged != null)
            {
                Log($"Kart yeni portta bulundu: " +
                    $"{_reconnectPort} → {replugged.Name}");

                _reconnectPort = replugged.Name;
                _lastReconnectAttempt = 0;
            }
        }
    }

    // Kablo cikip takildiginda / cihaz yeniden basladiginda
    // ayni porta kendiliginden baglanir. Haberlesme ayarlari
    // degismez; "Baglan" butonuna basilmis gibi davranir.
    private void TryAutoReconnect()
    {
        if (_connected || _reconnectPort == null)
            return;

        if (ElapsedMs(_lastReconnectAttempt) <
            ReconnectIntervalMs)
        {
            return;
        }

        // Kart takili degilse takilmasini bekle.
        if (!_knownPorts.Contains(_reconnectPort))
            return;

        _lastReconnectAttempt = Stopwatch.GetTimestamp();
        _reconnectAttempts++;

        Log($"Otomatik yeniden bağlanma: {_reconnectPort} " +
            $"({_reconnectAttempts}. deneme)");

        var port = _ports.FirstOrDefault(
            p => p.Name == _reconnectPort);

        if (port != null)
            PortComboBox.SelectedItem = port;

        OpenPort(_reconnectPort);
    }

    private void RefreshPorts_Click(
        object? sender, RoutedEventArgs e)
    {
        RefreshPorts();

        Log(_knownPorts.Length == 0
            ? "Seri port bulunamadı. Kart takılı mı, " +
              "USB sürücüsü (CH340/CP210x) kurulu mu?"
            : $"Portlar: {string.Join(", ", _knownPorts)}");
    }

    private void Connect_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_connected)
            return;

        if (PortComboBox.SelectedItem is not PortInfo selectedPort)
        {
            Log("Seri port seçiniz.");
            return;
        }

        OpenPort(selectedPort.Name);
    }

    private void OpenPort(string port)
    {
        try
        {
            _serial.Connect(port);

            _connectedPort = port;
            _connected = true;
            _deviceReady = false;
            _testRunning = false;
            _resetMode = ResetMode.None;

            _lastResponse = Stopwatch.GetTimestamp();
            _lastPing = _lastResponse;

            ConnectionStatus.Text = "ESP32 bekleniyor...";
            ConnectionStatus.Foreground = Brushes.Orange;

            TestStatus.Text = "Bağlantı doğrulanıyor...";

            Log($"Port açıldı: {port}");

            if (!SendCommand("PING"))
                return;
        }
        catch (Exception ex)
        {
            HandleConnectionLoss(
                $"Bağlantı hatası: {ex.Message}");
        }

        UpdateControls();
    }

    private void Disconnect_Click(
        object? sender, RoutedEventArgs e)
    {
        // Bilerek kesildi; otomatik yeniden baglanma yapma.
        _reconnectPort = null;

        HandleConnectionLoss(
            "Bağlantı kullanıcı tarafından kesildi.");
    }

    private bool SendCommand(
        string command,
        bool showLog = true)
    {
        try
        {
            _serial.Send(command);

            if (showLog)
                Log($"TX: {command}");

            return true;
        }
        catch (Exception ex)
        {
            HandleConnectionLoss(
                $"Gönderme hatası: {ex.Message}");

            return false;
        }
    }

    // ========================================
    // HEARTBEAT VE ZAMAN ASIMI
    // ========================================

    private static double ElapsedMs(long timestamp)
    {
        return Stopwatch.GetElapsedTime(timestamp)
            .TotalMilliseconds;
    }

    private void HeartbeatTick(
        object? sender, EventArgs e)
    {
        if (!_connected)
        {
            ScanPorts();
            TryAutoReconnect();
            return;
        }

        if (!_serial.IsConnected)
        {
            HandleConnectionLoss("Seri port kapandı.");
            return;
        }

        if (ElapsedMs(_lastResponse) >= ConnectionTimeoutMs)
        {
            HandleConnectionLoss(
                "ESP32 heartbeat zaman aşımı.");

            return;
        }

        if (_resetMode != ResetMode.None &&
            ElapsedMs(_resetStart) >= ResetTimeoutMs)
        {
            HandleConnectionLoss(
                "RESET komutuna yanıt alınamadı.");

            return;
        }

        if (_testRunning &&
            ElapsedMs(_measurementStart) >= MeasurementTimeoutMs)
        {
            _testRunning = false;

            Log("Ölçüm zaman aşımı.");

            TestStatus.Text =
                "Ölçüm yanıtı alınamadı. Cihaz sıfırlanıyor.";

            RequestReset(ResetMode.Recover);

            return;
        }

        if (ElapsedMs(_lastPing) >= HeartbeatIntervalMs)
        {
            _lastPing = Stopwatch.GetTimestamp();

            SendCommand("PING", false);
        }
    }

    private void HandleConnectionLoss(string reason)
    {
        _connected = false;
        _deviceReady = false;
        _testRunning = false;
        _resetMode = ResetMode.None;

        try
        {
            _serial.Disconnect();
        }
        catch (Exception ex)
        {
            Log($"Port kapatma hatası: {ex.Message}");
        }

        // Ilk otomatik deneme icin Windows'a portu birakma
        // suresi tani.
        _lastReconnectAttempt = Stopwatch.GetTimestamp();

        ConnectionStatus.Text = _reconnectPort == null
            ? "Bağlantı yok"
            : $"Bağlantı koptu — {_reconnectPort} için " +
              "otomatik yeniden bağlanılacak";

        ConnectionStatus.Foreground = Brushes.OrangeRed;

        TestStatus.Text =
            _activeParticipant?.IsCompleted == true
                ? "Excel kaydı bekliyor."
                : _activeParticipant != null
                    ? "Bağlantı kesildi. Denemeler korundu."
                    : "ESP32 bağlantısı kesildi.";

        Log(reason);

        UpdateControls();
    }

    // ========================================
    // YARISMACI VE DENEME YONETIMI
    // ========================================

    private void Start_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_activeParticipant?.IsCompleted == true)
        {
            SaveParticipant();
            return;
        }

        if (!_connected ||
            !_deviceReady ||
            _testRunning ||
            _resetMode != ResetMode.None)
        {
            return;
        }

        if (_activeParticipant == null)
        {
            string firstName =
                FirstNameInput.Text?.Trim() ?? "";

            string lastName =
                LastNameInput.Text?.Trim() ?? "";

            if (firstName.Length == 0 ||
                lastName.Length == 0)
            {
                TestStatus.Text = "Ad ve soyad giriniz.";
                return;
            }

            _activeParticipant = new Participant
            {
                FirstName = firstName,
                LastName = lastName
            };

            UpdateAttemptDisplay();
        }

        StartAttempt();
    }

    private void StartAttempt()
    {
        if (_activeParticipant == null)
            return;

        _activeParticipant.SessionId = ++_sessionId;

        _testRunning = true;
        _measurementStart = Stopwatch.GetTimestamp();

        TestStatus.Text =
            $"{_activeParticipant.AttemptCount + 1}. deneme başlatılıyor...";

        UpdateControls();

        SendCommand($"START {_sessionId}");
    }

    private void Reset_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_activeParticipant?.IsCompleted == true)
        {
            TestStatus.Text =
                "Önce bekleyen Excel kaydını tamamlayın.";

            return;
        }

        if (!_connected)
        {
            CancelParticipant();
            return;
        }

        if (_resetMode != ResetMode.None)
            return;

        RequestReset(ResetMode.Cancel);
    }

    private void RequestReset(ResetMode mode)
    {
        _deviceReady = false;
        _testRunning = false;

        _resetMode = mode;
        _resetStart = Stopwatch.GetTimestamp();

        if (mode == ResetMode.Cancel)
        {
            TestStatus.Text = "Katılım iptal ediliyor...";
        }
        else if (mode == ResetMode.Synchronize)
        {
            TestStatus.Text = "ESP32 eşitleniyor...";
        }

        UpdateControls();

        SendCommand("RESET");
    }

    private void CancelParticipant()
    {
        _activeParticipant = null;
        _testRunning = false;

        FirstNameInput.Text = "";
        LastNameInput.Text = "";

        UpdateAttemptDisplay();

        TestStatus.Text = "Katılım iptal edildi.";

        UpdateControls();
    }

    private void UpdateControls()
    {
        bool hasParticipant = _activeParticipant != null;

        bool pendingSave =
            _activeParticipant?.IsCompleted == true;

        FirstNameInput.IsEnabled = !hasParticipant;
        LastNameInput.IsEnabled = !hasParticipant;

        StartButton.IsEnabled =
            pendingSave ||
            (_connected &&
             _deviceReady &&
             _serial.IsConnected &&
             !_testRunning &&
             _resetMode == ResetMode.None);

        int attempt =
            (_activeParticipant?.AttemptCount ?? 0) + 1;

        StartButton.Content = pendingSave
            ? "KAYDI TEKRAR DENE"
            : _testRunning
                ? "ÖLÇÜM YAPILIYOR"
                : $"{attempt}. DENEMEYİ BAŞLAT";
    }

    // ========================================
    // JSON VERI ISLEME
    // ========================================

    private void HandleSerialMessage(string message)
    {
        if (!_connected)
            return;

        if (message.StartsWith("SERIAL ERROR:"))
        {
            HandleConnectionLoss(message);
            return;
        }

        if (!message.StartsWith("{"))
        {
            Log($"RX: {message}");
            return;
        }

        try
        {
            var response =
                JsonSerializer.Deserialize<EspResponse>(message);

            if (response == null)
                return;

            // Heartbeat mesajlari konsolu doldurmasin.
            if (response.Event != "PONG")
                Log($"RX: {message}");

            switch (response.Event)
            {
                case "READY":
                    _lastResponse = Stopwatch.GetTimestamp();
                    HandleReady();
                    break;

                case "PONG":
                    _lastResponse = Stopwatch.GetTimestamp();
                    HandlePong();
                    break;

                case "STARTED":

                    if (response.SessionId ==
                        _activeParticipant?.SessionId &&
                        _testRunning &&
                        _resetMode == ResetMode.None)
                    {
                        TestStatus.Text = "LED'leri takip et!";
                    }

                    break;

                case "RESULT":

                    ProcessResult(response);
                    break;

                case "ERROR":

                    HandleDeviceError(response.Code);
                    break;

                case "STATUS":

                    Log($"Cihaz durumu: {response.State}");
                    break;
            }
        }
        catch (JsonException ex)
        {
            Log($"JSON hatası: {ex.Message}");
        }
    }

    private void HandlePong()
    {
        if (_deviceReady ||
            _resetMode != ResetMode.None)
        {
            return;
        }

        // Cihaz acik olabilir ancak eski bir olcum
        // halen devam ediyor olabilir.
        RequestReset(ResetMode.Synchronize);
    }

    private void HandleReady()
    {
        ResetMode previousMode = _resetMode;

        bool interrupted = _testRunning;

        _deviceReady = true;
        _testRunning = false;
        _resetMode = ResetMode.None;

        // ESP32 bu portta dogrulandi; koparsa buraya
        // otomatik yeniden baglanilir.
        if (_reconnectAttempts > 0)
        {
            Log($"Otomatik yeniden bağlanma başarılı: " +
                $"{_connectedPort}");
        }

        _reconnectPort = _connectedPort;
        _reconnectAttempts = 0;

        ConnectionStatus.Text = $"ESP32 bağlı ({_connectedPort})";
        ConnectionStatus.Foreground = Brushes.LimeGreen;

        if (previousMode == ResetMode.Cancel)
        {
            CancelParticipant();
            return;
        }

        if (_activeParticipant?.IsCompleted == true)
        {
            TestStatus.Text = "Excel kaydı bekliyor.";
        }
        else if (interrupted ||
                 previousMode == ResetMode.Recover)
        {
            TestStatus.Text =
                "Ölçüm kesildi. Denemeyi tekrar başlatın.";
        }
        else if (_activeParticipant != null)
        {
            TestStatus.Text =
                "ESP32 hazır. Kaldığınız yerden devam edin.";
        }
        else
        {
            TestStatus.Text = "Sistem hazır.";
        }

        UpdateControls();
    }

    private void HandleDeviceError(string? code)
    {
        if (_resetMode != ResetMode.None ||
            !_testRunning)
        {
            return;
        }

        _testRunning = false;

        if (code == "BUTTON_HELD")
        {
            TestStatus.Text =
                "Butonu serbest bırakıp tekrar deneyin.";

            UpdateControls();

            return;
        }

        TestStatus.Text =
            $"Cihaz hatası: {code}. Cihaz sıfırlanıyor.";

        RequestReset(ResetMode.Recover);
    }

    private void ProcessResult(EspResponse response)
    {
        var participant = _activeParticipant;

        if (participant == null ||
            !_deviceReady ||
            !_testRunning ||
            _resetMode != ResetMode.None ||
            response.SessionId != participant.SessionId)
        {
            Log("Eşleşmeyen sonuç yok sayıldı.");
            return;
        }

        _testRunning = false;

        if (response.Status == "VALID" &&
            response.ReactionUs is uint reaction &&
            reaction < 2000000)
        {
            participant.AddAttempt(reaction);

            UpdateAttemptDisplay();

            if (participant.IsCompleted)
            {
                SaveParticipant();
            }
            else
            {
                TestStatus.Text =
                    $"{participant.AttemptCount}. deneme tamamlandı.";
            }
        }
        else
        {
            TestStatus.Text = response.Status switch
            {
                "FALSE_START" =>
                    "Erken basış! Denemeyi tekrarla.",

                "TIMEOUT" =>
                    "Süre aşımı! Denemeyi tekrarla.",

                _ =>
                    "Geçersiz test! Tekrar dene."
            };
        }

        UpdateControls();
    }

    // ========================================
    // DENEME EKRANI
    // ========================================

    private void UpdateAttemptDisplay()
    {
        TextBlock[] displays =
        {
            Attempt1Text,
            Attempt2Text,
            Attempt3Text
        };

        var participant = _activeParticipant;

        for (int i = 0; i < displays.Length; i++)
        {
            if (participant != null &&
                i < participant.AttemptCount)
            {
                uint value = participant.Attempts[i];

                displays[i].Text =
                    $"{value / 1000m:F3} ms";

                displays[i].Foreground =
                    value == participant.ReactionUs
                        ? Brushes.LightGreen
                        : Brushes.White;
            }
            else
            {
                displays[i].Text = "--- ms";
                displays[i].Foreground = Brushes.White;
            }
        }

        AttemptCountText.Text =
            $"{participant?.AttemptCount ?? 0}/3 geçerli deneme";

        ResultText.Text =
            participant != null &&
            participant.AttemptCount > 0
                ? $"{participant.ReactionMs:F3} ms"
                : "--- ms";
    }

    // ========================================
    // EXCEL KAYIT YONETIMI
    // ========================================

    private void SaveParticipant()
    {
        var participant = _activeParticipant;

        if (participant == null ||
            !participant.IsCompleted)
        {
            return;
        }

        try
        {
            _excel.Save(participant);
        }
        catch (Exception ex)
        {
            TestStatus.Text =
                "Excel kayıt hatası! Dosya Excel'de açıksa kapatıp kaydı tekrar deneyin.";

            Log($"Excel hatası: {ex.Message}");

            UpdateControls();

            return;
        }

        var previousLeader = GetRanking().FirstOrDefault();

        _participants.Add(participant);

        _activeParticipant = null;
        _lastSaved = participant;

        FirstNameInput.Text = "";
        LastNameInput.Text = "";

        var ranking = GetRanking();
        var latest = GetLatest(ranking);

        // Onceki lideri gecen yeni bir 1. varsa kutlama yapilir.
        // Gunun ilk yarismacisi otomatik rekor sayilmaz.
        bool newRecord =
            previousLeader != null &&
            ranking.Count > 0 &&
            ReferenceEquals(ranking[0], participant) &&
            participant.ReactionUs < previousLeader.ReactionUs;

        string rankText = latest == null
            ? ""
            : $" Sıralama: {latest.Rank} / {latest.Total}.";

        TestStatus.Text = newRecord
            ? $"YENİ REKOR! {participant.ReactionMs:F3} ms. " +
              "Excel kaydedildi."
            : "Yarışma tamamlandı. Excel kaydedildi." + rankText;

        Log($"Kaydedildi: {participant.FullName} " +
            $"({participant.ReactionMs:F3} ms)." + rankText);

        if (newRecord)
        {
            Log($"YENİ REKOR: {participant.FullName} — " +
                $"{participant.ReactionMs:F3} ms " +
                $"(önceki: {previousLeader!.ReactionMs:F3} ms)");
        }

        UpdateLeaderboard();
        UpdateControls();

        if (newRecord)
        {
            _leaderboardWindow?.ShowNewRecord(
                participant, previousLeader);
        }
    }

    // ========================================
    // KAYIT DUZELTME / SILME
    // ========================================

    private void OpenRecords_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_recordsWindow != null)
        {
            _recordsWindow.Activate();
            return;
        }

        _recordsWindow = new RecordsWindow(
            () => _participants,
            RenameParticipant,
            DeleteParticipant);

        _recordsWindow.Closed += (_, _) =>
        {
            _recordsWindow = null;
        };

        _recordsWindow.Show(this);
    }

    private string? RenameParticipant(
        Participant participant,
        string firstName,
        string lastName)
    {
        firstName = NormalizeName(firstName);
        lastName = NormalizeName(lastName);

        if (firstName.Length == 0 || lastName.Length == 0)
            return "Ad ve soyad boş olamaz.";

        if (firstName == participant.FirstName &&
            lastName == participant.LastName)
        {
            return "İsim zaten bu şekilde kayıtlı.";
        }

        try
        {
            _excel.UpdateName(
                participant.SessionId, firstName, lastName);
        }
        catch (Exception ex)
        {
            Log($"İsim düzeltme hatası: {ex.Message}");
            return ExcelErrorMessage(ex);
        }

        string oldName = participant.FullName;

        participant.FirstName = firstName;
        participant.LastName = lastName;

        Log($"Kayıt düzeltildi: {oldName} → {participant.FullName}");

        UpdateLeaderboard();

        return null;
    }

    private string? DeleteParticipant(Participant participant)
    {
        try
        {
            _excel.Delete(participant.SessionId);
        }
        catch (Exception ex)
        {
            Log($"Kayıt silme hatası: {ex.Message}");
            return ExcelErrorMessage(ex);
        }

        _participants.Remove(participant);

        if (ReferenceEquals(_lastSaved, participant))
            _lastSaved = null;

        Log($"Kayıt silindi: {participant.FullName} " +
            $"({participant.ReactionMs:F3} ms) — " +
            "Excel'de 'Silinenler' sayfasına taşındı.");

        UpdateLeaderboard();

        return null;
    }

    private static string ExcelErrorMessage(Exception ex)
    {
        return ex is System.IO.IOException or
            UnauthorizedAccessException
            ? "Excel dosyası açık olabilir. Excel'i kapatıp tekrar deneyin."
            : $"İşlem yapılamadı: {ex.Message}";
    }

    // ========================================
    // AYARLAR (LOGO / QR)
    // ========================================

    private async void OpenSettings_Click(
        object? sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SettingsWindow(_settings);

            bool saved = await dialog.ShowDialog<bool>(this);

            if (!saved)
                return;

            _settings = SettingsService.Load();

            ApplyBranding();

            Log("Skor ekranı ayarları kaydedildi.");
        }
        catch (Exception ex)
        {
            Log($"Ayarlar açılamadı: {ex.Message}");
        }
    }

    private void ApplyBranding()
    {
        _leaderboardWindow?.ApplyBranding(
            SettingsService.LoadLogo(_settings),
            SettingsService.CreateQr(_settings.QrLink),
            _settings.QrCaption);
    }

    // ========================================
    // TOP 10 SKOR TABLOSU
    // ========================================

    private static string NormalizeName(string name)
    {
        return string.Join(" ", name.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries));
    }

    private static readonly StringComparer NameComparer =
        StringComparer.Create(
            CultureInfo.GetCultureInfo("tr-TR"), true);

    // Her kisinin en iyi derecesi, hizliden yavasa.
    private List<Participant> GetRanking()
    {
        return _participants
            .Where(p => p.IsCompleted)
            .GroupBy(
                p => NormalizeName(p.FullName),
                NameComparer)
            .Select(group => group
                .OrderBy(p => p.ReactionUs)
                .ThenBy(p => p.TestDate)
                .First())
            .OrderBy(p => p.ReactionUs)
            .ThenBy(p => p.TestDate)
            .ToList();
    }

    // Son kaydedilen yarismacinin genel siralamadaki yeri
    // (kisi daha once de yarismissa en iyi derecesine gore).
    private LatestResult? GetLatest(List<Participant> ranking)
    {
        var last = _lastSaved;

        if (last == null)
            return null;

        string key = NormalizeName(last.FullName);

        int index = ranking.FindIndex(p =>
            NameComparer.Equals(
                NormalizeName(p.FullName), key));

        if (index < 0)
            return null;

        return new LatestResult(
            last,
            index + 1,
            ranking.Count,
            index < 10 ? index : -1);
    }

    private void UpdateLeaderboard()
    {
        var bestParticipants = GetRanking();

        var topTen = bestParticipants
            .Take(10)
            .ToList();

        Leaderboard.ItemsSource = topTen
            .Select((p, i) =>
                $"{i + 1}.  {p.FullName} — {p.ReactionMs:F3} ms")
            .ToList();

        ParticipantCount.Text =
            $"Yarışmacı: {bestParticipants.Count}";

        _leaderboardWindow?.UpdateScores(
            topTen, GetLatest(bestParticipants));

        _recordsWindow?.Refresh();
    }

    // ========================================
    // CANLI SKOR PENCERESI
    // ========================================

    private void OpenLeaderboard_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_leaderboardWindow != null)
        {
            _leaderboardWindow.Activate();
            return;
        }

        _leaderboardWindow = new LeaderboardWindow();

        _leaderboardWindow.Closed += (_, _) =>
        {
            _leaderboardWindow = null;
        };

        ApplyBranding();
        UpdateLeaderboard();

        // Ikinci ekran (projektor/TV) bagliysa skor tablosu
        // oraya tam ekran acilir; operator ekrani serbest kalir.
        var current = Screens.ScreenFromWindow(this);

        var external = Screens.All.FirstOrDefault(
            s => current == null
                ? !s.IsPrimary
                : !s.Equals(current));

        if (external != null)
        {
            var area = external.WorkingArea;

            _leaderboardWindow.WindowStartupLocation =
                WindowStartupLocation.Manual;

            _leaderboardWindow.Position = new PixelPoint(
                area.X + 40, area.Y + 40);

            _leaderboardWindow.Show();

            _leaderboardWindow.WindowState =
                WindowState.FullScreen;

            Log("Canlı skor ikinci ekranda açıldı " +
                "(F11: tam ekran aç/kapat).");
        }
        else
        {
            _leaderboardWindow.Show();
        }
    }

    // ========================================
    // EXCEL KLASORU VE KISAYOLLAR
    // ========================================

    private void OpenExcelFolder_Click(
        object? sender, RoutedEventArgs e)
    {
        try
        {
            PlatformHelper.OpenFolder(_excel.Folder);
        }
        catch (Exception ex)
        {
            Log($"Klasör açılamadı: {ex.Message}");
        }
    }

    private void FirstNameInput_KeyDown(
        object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        LastNameInput.Focus();
        e.Handled = true;
    }

    private void LastNameInput_KeyDown(
        object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        if (StartButton.IsEnabled)
            Start_Click(StartButton, new RoutedEventArgs());

        e.Handled = true;
    }

    // ========================================
    // HABERLESME KONSOLU
    // ========================================

    private void Log(string message)
    {
        string text =
            ConsoleOutput.Text +
            $"[{DateTime.Now:HH:mm:ss}] {message}\n";

        if (text.Length > MaxLogLength)
        {
            int cut = text.IndexOf(
                '\n', text.Length - MaxLogLength);

            text = cut >= 0
                ? text.Substring(cut + 1)
                : text.Substring(
                    text.Length - MaxLogLength);
        }

        ConsoleOutput.Text = text;
        ConsoleOutput.CaretIndex = text.Length;
    }
}
