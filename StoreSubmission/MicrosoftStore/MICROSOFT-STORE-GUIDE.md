# Cueway — Microsoft Store (MSIX) Yükleme Rehberi

Microsoft Store üzerinden dağıtılan **MSIX** paketi Microsoft tarafından otomatik olarak imzalandığı için Windows 11 **Akıllı Uygulama Denetimi (Smart App Control)** ve SmartScreen engeline takılmaz.

Bu rehber sıfırdan **Microsoft Partner Center** hesabından mağaza onayına kadar gereken her adımı ve kopyala-yapıştır metinlerini içerir.

---

## Adım 1 — Partner Center Hesabı ve Uygulama Adı Rezervasyonu

1. **Microsoft Partner Center** geliştirici paneline gir: `https://partner.microsoft.com/dashboard/apps-and-games/overview`
2. **Windows & Xbox** → **Individual** (bireysel) geliştirici olarak kaydol *(tek seferlik ~\$19 kayıt ücreti)* ve kimlik/hesap doğrulamasını tamamla.
3. Dashboard'dan **Create a new app** seç ve **Cueway** (boşsa `Cueway` veya `Cueway Media Router`) uygulama adını rezerve et.

---

## Adım 2 — `msix-identity.json` Kimlik Bilgilerini Doldurma

1. Partner Center sol menüde **Product management → Product Identity** sayfasını aç.
2. Oradaki şu 3 değeri kopyalayıp `StoreSubmission\MicrosoftStore\msix-identity.json` içine yapıştır:

```json
{
  "identityName": "<Package/Identity/Name buraya>",
  "publisher": "<Package/Identity/Publisher buraya — örn: CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX>",
  "publisherDisplayName": "<Package/Properties/PublisherDisplayName buraya>",
  "appDisplayName": "Cueway"
}
```

---

## Adım 3 — `.msix` Paketini Üretme

PowerShell'de repo kökünden tek komut çalıştır:

```powershell
powershell -ExecutionPolicy Bypass -File "StoreSubmission\MicrosoftStore\Build-Msix.ps1"
```

- Script önce `Release Native AOT` (`Cueway.exe`) derlemesini alır, ardından Windows SDK `makeappx.exe` ile `SetupOutput\Cueway-x64-1.6.1.msix` paketini üretir.
- **Not:** Microsoft Store yüklenen `.msix` paketini sertifikasyon sırasında Microsoft kendi mağaza sertifikasıyla otomatik imzalar; ticari kod imzalama sertifikası gerekmez. *(Sadece kendi bilgisayarında sideload testi yapmak istersen `-SignTest` parametresini ekleyebilirsin.)*

---

## Adım 4 — Partner Center Paket ve Görsel Yükleme

1. **Packages** bölümüne `SetupOutput\Cueway-x64-1.6.1.msix` dosyasını yükle (`x64` otomatik algılanır).
2. **Store listings → English (United States)** *(ve istersen **Turkish**)* açıp **StoreListingAssets** klasöründeki görselleri yükle:
   - **Desktop Screenshots (en az 1920x1080):** `StoreSubmission\MicrosoftStore\StoreListingAssets\Screenshot-1..4-1920x1080.png`
   - **Store Logo / App Icon (300x300):** `StoreSubmission\MicrosoftStore\StoreListingAssets\AppIcon-300x300.png`
   - **Poster Art (720x1080):** `StoreSubmission\MicrosoftStore\StoreListingAssets\PosterArt-720x1080.png`
   - **Hero / Screenshot Art (1920x1080):** `StoreSubmission\MicrosoftStore\StoreListingAssets\HeroArt-1920x1080.png`

---

## Adım 5 — Mağaza Metinleri (Kopyala-Yapıştır)

### English (United States)

**Short description:**
```
Priority media key router and per-tab audio controller for Windows desktop apps and browser tabs.
```

**Description:**
```
Cueway is a lightweight native Windows tool for managing media playback and audio controls from one predictable place.

Normally, when you are listening to Spotify or another player and open a video in your browser, hardware media keys jump to random tabs or applications. Cueway routes Play/Pause, Next/Previous, and Seek hotkeys based on your own priority order across both desktop applications and individual browser tabs.

Key Features:
• Priority Media Key Routing: Always target the right desktop player or browser tab automatically, or lock onto a session with one click.
• Individual Browser Tab Control: Pair with Cueway Companion (Edge / Chrome / Firefox) over a local loopback bridge to control playback, seek, and volume per tab without stealing browser focus.
• One-Click Audio Output Switching: Switch the system default output (headphones ↔ speakers) or assign individual apps to specific audio devices straight from the tray flyout or dashboard.
• Smart Audio Ducking & Voice Call Protection: Automatically lowers background music when higher-priority media plays or a microphone voice call is active, and restores cleanly when finished.
• Per-Site Volume Memory & Sleep Timer: Remember preferred volume levels per website and fade out audio smoothly with a built-in sleep timer.
• Customizable Themes & Shortcuts: Choose from built-in AMOLED and eye-comfort themes, customize volume bar styles, create custom palettes, and map global shortcuts across 13 supported languages.
```

**Product features (bullet list, max 20 fields):**
```
Priority-based media key routing for desktop apps and browser tabs
Global Play/Pause, Next/Previous, and Seek Forward/Backward hotkeys
One-click headphone/speaker and per-app audio output switching
Per-tab volume sliders with per-site volume memory
Automatic Smart Ducking for overlapping media and active voice calls
Native AOT direct GPU (Direct2D) UI with AMOLED and Custom Theme Studio
```

**Search terms (max 7):**
```
media keys, audio router, volume mixer, sound switcher, spotify control, smart ducking, tray controller
```

---

### Türkçe

**Kısa açıklama:**
```
Masaüstü uygulamaları ve tarayıcı sekmeleri için öncelik tabanlı medya tuşu ve ses yönlendirici.
```

**Açıklama:**
```
Cueway, Windows'taki medya ve ses kontrolünü tek yerden düzenli yönetmeni sağlayan hafif bir araçtır.

Normalde Spotify vb. uygulamaları kullanırken tarayıcıda bir video açınca medya tuşları rastgele sekme ve uygulamalara kayabilir; Cueway, belirlediğin öncelik sırasına göre klavyedeki oynat/duraklat ve ileri/geri sarma tuşlarını her zaman doğru uygulamaya ya da tarayıcı sekmesine gönderir.

Öne Çıkan Özellikler:
• Öncelik Tabanlı Medya Tuşu Yönlendirme: Donanımsal medya tuşlarını her zaman en yüksek öncelikli oynatıcıya veya seçili/kilitli sekmeye yönlendirir.
• Tarayıcı Sekmesi Bazlı Kontrol: Cueway Companion eklentisi (Edge / Chrome / Firefox) ile yerel köprü üzerinden sekmelerin oynatma, sarma, ses ve odak kontrolünü sağlar.
• Tek Tıkla Ses Çıkışı Değiştirme: Sistem tepsisinden veya ana ekrandan kulaklık–hoparlör geçişini ve uygulama bazlı ses çıkışı atamasını anında yapar.
• Akıllı Ses Kısma ve Çağrı Koruması: Öncelikli medya veya mikrofon görüşmesi başladığında arka plandaki sesi yumuşakça kısar, bittiğinde otomatik geri açar.
• Site Bazlı Ses Hafızası ve Uyku Zamanlayıcısı: Web sitelerinin tercih edilen ses seviyesini hatırlar, 10 sn kademeli kısılma ile kapanan uyku zamanlayıcısı sunar.
• Özelleştirilebilir AMOLED Temalar ve 13 Dil: Yerleşik AMOLED temalar, dinamik ses barı stilleri, Tema Stüdyosu ve global kısayollar.
```

---

## Adım 6 — Gizlilik Politikası, Kategori ve Yaş Derecelendirmesi

- **Category:** `Utilities & tools` (veya `Music`)
- **Privacy Policy URL:** `https://github.com/mr-glemsi/Cueway/blob/main/PRIVACY.md`
- **Age Ratings:** Tüm şiddet/kumar/yetişkin içerik sorularına **No** yanıtı ver (sonuç: **3+ / Everyone**).
- **System Requirements / Hardware:** Windows 10 version 19041.0 or higher, `x64`.

---

## Adım 7 — `Notes for certification` (Zorunlu `runFullTrust` Açıklaması)

Partner Center → **Submission options → Notes for certification** alanına aşağıdakini birebir yapıştır:

```text
1. Justification for the restricted capability (runFullTrust):
Cueway is a Windows desktop media routing and audio utility built natively with Win32, Direct2D, WASAPI/CoreAudio, and low-level keyboard/mouse hooks. Full trust is required for:
- Registering global keyboard hotkeys (WH_KEYBOARD_LL) and tray wheel scrolling (WH_MOUSE_LL) to route media keys, seek, volume, and audio output switching across background windows without stealing focus.
- Accessing Windows CoreAudio/WASAPI endpoints, per-application audio session meters/volumes, and IPolicyConfig/AudioPolicyConfig APIs to switch system/per-app audio output devices and perform Smart Audio Ducking.
- Enumerating running media player processes/window handles to match Windows SMTC sessions with audio sessions and optionally bring a player window to the foreground when clicked.
- Binding a localhost-only WebSocket/HTTP server (127.0.0.1:47621) to communicate with the user's optional Cueway Companion browser extension. Zero remote/external network connections are made for media control or telemetry.

2. Updates compliance (Policy 10.2.2):
When running as an MSIX Store package (detected automatically via GetCurrentPackageFullName), all GitHub self-update downloading and installer execution paths are disabled; updates are managed exclusively through Microsoft Store.

3. Testing steps (no login required):
- Launch Cueway from the Start menu; the window opens immediately without requiring any account or login.
- Open any Windows media app (e.g., Spotify, VLC, Windows Media Player) or a browser playing video; Cueway displays the live session in Control, lets you switch output devices, adjust per-app volume, customize themes/shortcuts, and test Smart Ducking.
```
