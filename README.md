<div align="center">

<img src="docs/images/logo.png" width="112" alt="Pilot Reflex Challenge simgesi">

# Pilot Reflex Challenge

**ESP32 tabanlı refleks ölçüm cihazı için Windows masaüstü uygulaması**

Mikrosaniye hassasiyetinde ölçüm · Canlı skor ekranı · Otomatik Excel kaydı

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12-8B44AC)
[![Sürüm](https://img.shields.io/github/v/release/Cavitbatusoylu/PilotReflex?label=s%C3%BCr%C3%BCm&color=38BDF8)](../../releases/latest)

**Dijital Ahi Topluluğu**

[![Windows için indir](https://img.shields.io/badge/Windows%20i%C3%A7in%20indir-PilotReflexChallenge.exe-0078D6?style=for-the-badge&logo=windows)](https://github.com/Cavitbatusoylu/PilotReflex/releases/latest/download/PilotReflexChallenge.exe)

<sub>Tek dosya, kurulum gerekmez · Yeni bir bilgisayara kuruyorsanız <a href="BENİ%20OKU.txt">BENİ OKU</a> kılavuzuna bakın</sub>

[Kurulum](#kurulum) · [Kullanım](#etkinlik-günü-kullanımı) · [Sorun Giderme](#sorun-giderme) · [Haberleşme Protokolü](#donanım-ve-haberleşme) · [Geliştirme](#geliştirme)

</div>

---

## Nedir?

Pilot Reflex Challenge, katılımcıların ışık sinyaline ne kadar hızlı tepki verdiğini ölçen bir refleks yarışmasıdır. Ölçümü ESP32 tabanlı bir cihaz yapar: LED'ler yanar, yarışmacı butona basar, cihaz geçen süreyi mikrosaniye cinsinden ölçer.

Bu uygulama cihazı USB üzerinden yönetir, sonuçları otomatik olarak Excel'e kaydeder ve günün en iyi 10 skorunu projektör veya TV üzerinde canlı olarak gösterir.

- Her yarışmacının **3 geçerli denemesi** vardır; sıralamaya **en iyi süresi** girer.
- **Erken basış** ve **süre aşımı** geçersiz sayılır, deneme tekrarlanır.
- Aynı kişi gün içinde tekrar yarışırsa sıralamada en iyi derecesi kullanılır.

## Ekran Görüntüleri

| Canlı skor ekranı | Yeni rekor kutlaması |
| :---: | :---: |
| ![Canlı skor ekranı](docs/images/skor-ekrani.png) | ![Yeni rekor kutlaması](docs/images/yeni-rekor.png) |

<p align="center">
  <img src="docs/images/ana-pencere.png" width="720" alt="Operatör ekranı"><br>
  <sub>Operatör ekranı</sub>
</p>

| Kayıt düzeltme ve silme | Skor ekranı ayarları |
| :---: | :---: |
| ![Kayıtlar penceresi](docs/images/kayitlar.png) | ![Ayarlar penceresi](docs/images/ayarlar.png) |

<sub>Görüntülerdeki isimler ve süreler örnektir.</sub>

## Özellikler

**Yarışma**
- Mikrosaniye hassasiyetinde ölçüm, milisaniye cinsinden üç ondalık basamakla gösterim
- Yarışmacı başına 3 geçerli deneme; geçersiz denemeler hak saymaz
- Klavyeden hızlı kayıt: ad → <kbd>Enter</kbd> → soyad → <kbd>Enter</kbd> ile deneme başlar
- Türkçe karakter uyumlu isim eşleştirme (büyük/küçük harf ve fazla boşluklar fark etmez)

**Canlı skor ekranı**
- İlk üç için podyum, 4–10. sıralar için liste
- **Son yarışmacı kartı:** İlk 10'a giremeyen yarışmacı da kaçıncı olduğunu görür (ör. *14. sıra / 37*)
- **"YENİ REKOR!" kutlaması:** Liderliği alan yarışmacı tam ekran bir animasyonla duyurulur
- Topluluk logosu ve takip bağlantısı için QR kod
- İkinci ekran bağlıysa skor tablosu otomatik olarak orada tam ekran açılır

**Donanım bağlantısı**
- Portlar cihaz adıyla listelenir (ör. *COM5 — USB-SERIAL CH340*)
- ESP32 kartı otomatik seçilir (CH340, CP210x, FTDI ve Espressif yongaları tanınır)
- Kart takılıp çıkarıldığında port listesi kendiliğinden yenilenir
- Bağlantı koparsa **otomatik yeniden bağlanma**; yarışmacının denemeleri korunur
- Sürekli bağlantı denetimi (heartbeat) ve zaman aşımı yönetimi

**Veri güvenliği**
- Her gün için ayrı Excel dosyası; kayıt yarıda kesilse bile dosya bozulmaz
- Excel dosyası açıkken okunabilir; kayıt yapılamazsa veri kaybolmaz, tekrar denenebilir
- Silinen kayıtlar yok olmaz, aynı dosyada **"Silinenler"** sayfasına taşınır
- Bozuk satırlar atlanır; hiç açılamayan dosya silinmez, yedek adıyla kenara alınır
- Beklenmeyen hatalar bir hata kaydı dosyasına yazılır

**Windows**
- Kurulum gerektirmeyen tek dosya; .NET yüklü olması gerekmez
- Uygulama açıkken bilgisayar uykuya geçmez, ekran kararmaz
- Aynı anda yalnızca bir kopya çalışır (port ve Excel çakışmalarını önler)

## Kurulum

1. [**PilotReflexChallenge.exe**](https://github.com/Cavitbatusoylu/PilotReflex/releases/latest/download/PilotReflexChallenge.exe) dosyasını indirin (yaklaşık 50 MB). Önceki sürümler [Releases](../../releases) sayfasındadır.
2. Dosyayı istediğiniz bir klasöre koyup çift tıklayın. Kurulum adımı yoktur.
3. Windows *"Windows bilgisayarınızı korudu"* uyarısı gösterirse **Ek bilgi → Yine de çalıştır** seçin. Bu uyarı, uygulama dijital olarak imzalanmadığı için çıkar.
4. ESP32 kartı port listesinde görünmüyorsa kartınızdaki USB-seri yongasının sürücüsünü kurun:
   - **CH340 / CH9102** → WCH sürücüsü
   - **CP2102 / CP210x** → Silicon Labs sürücüsü

Uygulamayı başka bir bilgisayarda kuracak kişiler için adım adım kılavuz: [`BENİ OKU.txt`](BENİ%20OKU.txt)

**Sistem gereksinimleri:** Windows 10 veya 11 (64 bit) · boş bir USB girişi · isteğe bağlı olarak ikinci ekran veya projektör

## Etkinlik Günü Kullanımı

### Hazırlık

1. Ölçüm cihazını USB ile bağlayın ve uygulamayı açın. Kart listede otomatik seçilir.
2. **Bağlan**'a basın. Durum satırında yeşil renkte **"ESP32 bağlı (COMx)"** yazısını bekleyin.
3. İlk kullanımda **Ayarlar**'dan topluluk logosunu seçin ve QR kod bağlantısını girin. Ayarlar kalıcıdır, sonraki açılışlarda tekrar girmeniz gerekmez.
4. Projektörü veya TV'yi bağlayıp **Canlı Skor Ekranı**'na basın. Skor tablosu ikinci ekranda tam ekran açılır.

### Her yarışmacı için

1. Adı yazıp <kbd>Enter</kbd>'a, soyadı yazıp <kbd>Enter</kbd>'a basın. İlk deneme başlar.
2. Yarışmacı LED'leri takip eder ve butona basar. Süre ekrana düşer.
3. Sonraki denemeleri **DENEMEYİ BAŞLAT** ile başlatın.
4. Üçüncü geçerli denemeden sonra sonuç otomatik olarak Excel'e kaydedilir ve skor ekranı güncellenir.

**İptal Et** yarışmacının katılımını iptal eder; o yarışmacı için kayıt oluşturulmaz.

### Yanlış girilen bilgiler

**Kayıtlar** penceresinden isimle arama yapabilir, yanlış yazılmış bir ismi düzeltebilir veya bir kaydı silebilirsiniz. Değişiklikler Excel'e ve skor ekranlarına anında yansır.

### Klavye kısayolları

| Tuş | Nerede | İşlev |
| --- | --- | --- |
| <kbd>Enter</kbd> | Ad kutusu | Soyad kutusuna geçer |
| <kbd>Enter</kbd> | Soyad kutusu | Denemeyi başlatır |
| <kbd>F11</kbd> | Skor ekranı | Tam ekranı açar/kapatır |
| <kbd>Esc</kbd> | Skor ekranı | Rekor kutlamasını kapatır, sonra tam ekrandan çıkar |

## Veriler Nerede Saklanır?

Tüm veriler `Belgeler\PilotReflexChallenge\` klasöründedir. Ana penceredeki **Excel Klasörü** butonu bu klasörü açar.

| Dosya | İçerik |
| --- | --- |
| `Reflex_YYYY-AA-GG.xlsx` | O günün sonuçları. **Sonuclar** sayfası skorları, **Silinenler** sayfası silinen kayıtları tutar. |
| `ayarlar.json` | Skor ekranı logo ve QR kod ayarları |
| `logo.*` | Seçilen logonun kopyası; asıl dosya taşınsa bile logo görünmeye devam eder |
| `hata-kaydi.txt` | Beklenmeyen hataların ayrıntıları (yalnızca hata oluşursa oluşturulur) |

Her gün yeni bir Excel dosyası açılır. Skor tablosu yalnızca o günün sonuçlarını gösterir.

<details>
<summary><b>Excel sütunları</b></summary>

| Sütun | Açıklama |
| --- | --- |
| Oturum ID | Yarışmacının benzersiz numarası |
| Ad, Soyad | Yarışmacının adı ve soyadı |
| En Iyi Sure (us) | En iyi süre, mikrosaniye |
| En Iyi Sure (ms) | En iyi süre, milisaniye (3 ondalık) |
| En Iyi Skor Tarihi | En iyi denemenin yapıldığı tarih ve saat |
| Deneme 1–3 (ms) | Üç geçerli denemenin süreleri |
| Silinme Tarihi | Yalnızca **Silinenler** sayfasında |

</details>

## Sorun Giderme

| Belirti | Çözüm |
| --- | --- |
| Port listesi boş | Kablonun veri kablosu olduğundan emin olun (yalnızca şarj kablosu çalışmaz). USB-seri sürücüsünün kurulu olduğunu kontrol edin. |
| Listede yanlış port seçili | Açıklamasında *CH340*, *CP210x* veya *USB* geçen portu seçin. Aygıt Yöneticisi → *Bağlantı Noktaları (COM ve LPT)* bölümünden de kontrol edebilirsiniz. |
| "ESP32 bekleniyor..." yazısı kalıyor | Doğru portun seçildiğini ve cihaz yazılımının yüklü olduğunu kontrol edin. Arduino IDE seri monitörü gibi portu kullanan başka bir program açıksa kapatın. |
| "Excel kayıt hatası" | Günün Excel dosyası Excel'de açık olabilir. Dosyayı kapatıp **KAYDI TEKRAR DENE**'ye basın. Sonuçlar bu sırada kaybolmaz. |
| "Uygulama zaten açık" uyarısı | Uygulama arka planda açık. Görev çubuğundaki pencereyi kullanın. |
| Skor ekranı yanlış ekranda açıldı | Pencereyi istediğiniz ekrana sürükleyip <kbd>F11</kbd>'e basın. |
| Uygulama beklenmedik şekilde kapandı | `Belgeler\PilotReflexChallenge\hata-kaydi.txt` dosyasındaki ayrıntılara bakın. |

## Donanım ve Haberleşme

```mermaid
flowchart LR
    PC["Windows uygulaması"] <-->|"USB seri · 115200 baud"| ESP["ESP32 ölçüm cihazı"]
    ESP --> LED["LED'ler"]
    BTN["Buton"] --> ESP
    PC -->|"HDMI"| TV["Projektör / TV<br>canlı skor ekranı"]
```

Bu depo bilgisayar uygulamasını içerir. ESP32 cihaz yazılımı ayrı tutulur.

> [!WARNING]
> Seri haberleşme ayarları ESP32 yazılımıyla birebir eşleşir. `PilotReflexChallenge/Services/SerialService.cs` içindeki ayarlar (hız, satır sonu, DTR/RTS) değiştirilirse cihaz çalışmaz.

### Seri port ayarları

| Ayar | Değer |
| --- | --- |
| Hız | 115200 baud |
| Veri formatı | 8 veri biti, eşlik yok, 1 durma biti (8N1) |
| Satır sonu | `\n` |
| DTR / RTS | Kapalı |

### Komutlar (Uygulama → ESP32)

Her komut tek satır düz metindir.

| Komut | Açıklama |
| --- | --- |
| `PING` | Bağlantı denetimi; 2 saniyede bir gönderilir |
| `START <oturum_id>` | Yeni bir ölçüm başlatır |
| `RESET` | Cihazı hazır durumuna döndürür |

### Olaylar (ESP32 → Uygulama)

Her olay tek satır JSON'dur.

| Olay | Örnek | Açıklama |
| --- | --- | --- |
| `READY` | `{"event":"READY"}` | Cihaz yeni ölçüme hazır |
| `PONG` | `{"event":"PONG"}` | `PING` yanıtı |
| `STARTED` | `{"event":"STARTED","session_id":12}` | Ölçüm başladı |
| `RESULT` | `{"event":"RESULT","session_id":12,"status":"VALID","reaction_us":171205}` | Ölçüm sonucu. `status`: `VALID`, `FALSE_START` veya `TIMEOUT` |
| `ERROR` | `{"event":"ERROR","code":"BUTTON_HELD"}` | Cihaz hatası. `BUTTON_HELD`: buton basılı tutuluyor |
| `STATUS` | `{"event":"STATUS","state":"..."}` | Cihaz durum bilgisi (yalnızca konsola yazılır) |

### Bağlantı akışı ve zaman aşımları

1. Port açılınca `PING` gönderilir. `PONG` gelince cihazı temiz bir duruma almak için `RESET` gönderilir, `READY` beklenir.
2. Bağlantı süresince 2 saniyede bir `PING` gönderilir.
3. Cihazdan **6 saniye** yanıt gelmezse bağlantı kopmuş sayılır ve otomatik yeniden bağlanma devreye girer.
4. Bir ölçüm **12 saniye** içinde sonuçlanmazsa cihaz `RESET` ile kurtarılır.
5. `RESET` komutuna **3 saniye** içinde `READY` gelmezse bağlantı kopmuş sayılır.
6. 2 saniyeden uzun tepki süreleri (`reaction_us` ≥ 2.000.000) geçersiz sayılır.

## Geliştirme

### Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Visual Studio 2022, JetBrains Rider veya C# Dev Kit eklentili VS Code

### Çalıştırma ve derleme

```powershell
# Geliştirme modunda çalıştır
dotnet run --project PilotReflexChallenge

# Tek dosyalık Windows sürümünü üret (çıktı: Windows-Surumu\PilotReflexChallenge.exe)
.\Windows-Derle.bat
```

`Windows-Derle.bat` aşağıdaki komutu çalıştırır. Tek dosya ve .NET gerektirmeme ayarları `PilotReflexChallenge.csproj` içindedir:

```powershell
dotnet publish PilotReflexChallenge/PilotReflexChallenge.csproj -c Release -o Windows-Surumu
```

Uygulama yalnızca Windows içindir (`net10.0-windows`, `win-x64`). Arayüz Avalonia'nın Windows altyapısıyla (Win32 + Skia) çalışır; Mac ve Linux bileşenleri pakete girmez.

> [!TIP]
> `PILOTREFLEX_DATA_DIR` ortam değişkeni verilirse uygulama verilerini `Belgeler` yerine o klasöre yazar. Gerçek yarışma kayıtlarına dokunmadan deneme yapmak için kullanışlıdır.

### Proje yapısı

```
PilotReflexChallenge/
├── Program.cs                 Giriş noktası, tek kopya denetimi, hata yakalama
├── App.axaml                  Uygulama teması
├── MainWindow.axaml(.cs)      Operatör ekranı ve yarışma akışı
├── LeaderboardWindow.axaml    Canlı skor ekranı
├── RecordsWindow.axaml        Kayıt düzeltme / silme
├── SettingsWindow.axaml       Logo ve QR kod ayarları
├── Assets/app.ico             Uygulama simgesi
├── Models/
│   ├── Participant.cs         Yarışmacı ve deneme verisi
│   └── EspResponse.cs         ESP32 JSON mesaj modeli
└── Services/
    ├── SerialService.cs       ESP32 seri haberleşmesi
    ├── PortDiscovery.cs       COM port adlarını ve USB yongalarını tanıma
    ├── ExcelService.cs        Excel kayıt, düzeltme ve silme
    ├── SettingsService.cs     Ayarlar, logo ve QR kod üretimi
    └── PlatformHelper.cs      Uyku engelleme, uyarı kutusu, hata kaydı
```

### Kullanılan teknolojiler

| Bileşen | Kullanım amacı |
| --- | --- |
| [Avalonia UI](https://avaloniaui.net/) 12 | Masaüstü arayüzü (Fluent tema) |
| [ClosedXML](https://github.com/ClosedXML/ClosedXML) | Excel dosyaları |
| [System.IO.Ports](https://www.nuget.org/packages/System.IO.Ports) | Seri port haberleşmesi |
| [QRCoder](https://github.com/codebude/QRCoder) | QR kod üretimi |

### Yeni sürüm yayınlama

Hazır exe (yaklaşık 50 MB) depoya eklenmez (`.gitignore`): git her sürümün exe'sini kalıcı olarak saklayacağı için depo hızla büyürdü. Exe, GitHub Releases üzerinden dağıtılır; README'deki indirme bağlantısı her zaman en son sürümü indirir. Yeni bir sürüm için:

1. `PilotReflexChallenge.csproj` içindeki `<Version>` değerini artırın.
2. `Windows-Derle.bat` ile exe'yi üretin.
3. GitHub'da **Releases → Draft a new release** ile yeni bir etiket (ör. `v1.1.0`) oluşturup `Windows-Surumu\PilotReflexChallenge.exe` dosyasını ekleyin.

## Sürüm Geçmişi

**1.2.1**
- Exe sıkıştırıldı: yaklaşık 112 MB yerine 52 MB, açılış süresi değişmedi
- README'ye doğrudan indirme bağlantısı eklendi

**1.2.0**
- Yalnızca Windows: Mac'ten kalan kod ve Mac/Linux arayüz bileşenleri kaldırıldı, exe küçüldü
- COM portları numara sırasıyla listelenir (COM2, COM10 ...)
- Ayar dosyası güvenli yazılır; kayıt yarıda kesilse bile bozulmaz
- Derleme ayarları proje dosyasına taşındı

**1.1.0**
- Windows sürümü: tek dosya exe, uygulama simgesi ve sürüm bilgisi
- Canlı skor ekranına son yarışmacı kartı, "YENİ REKOR!" kutlaması, logo ve QR kod eklendi
- İkinci ekranda otomatik tam ekran skor tablosu
- Açıklamalı port listesi, ESP32 otomatik seçimi ve otomatik yeniden bağlanma
- Kayıt düzeltme ve silme penceresi
- Excel dayanıklılığı: açık dosya desteği, bozuk satır/dosya koruması, "Silinenler" sayfası
- Uyku engelleme, tek kopya çalışma, hata kaydı, sabit koyu tema

**1.0.0**
- İlk sürüm: ESP32 ile refleks ölçümü, 3 deneme hakkı, Excel kaydı ve canlı skor tablosu

---

<div align="center">
<sub>Dijital Ahi Topluluğu · Pilot Reflex Challenge</sub>
</div>
