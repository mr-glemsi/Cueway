# Privacy Policy

**Effective Date:** November 24, 2026  
**Applies to:** Cueway (Windows Desktop Application) and Cueway Companion (Browser Extension for Chromium and Firefox)

---

## English

### 1. Zero Personal Data Collection
Cueway and Cueway Companion do not send browsing history, media titles, analytics, crash telemetry, cookies, or tracking identifiers to the developer or third parties.

If you open a video tutorial, the desktop player downloads the selected lesson from GitHub and caches it locally. GitHub receives the requested file path and your IP address. Skipping the tour makes no video request. Your choice is saved on your device.

### 2. Local-Only Communication (`127.0.0.1`)
Cueway Companion communicates **exclusively on your own computer** over a loopback-only WebSocket connection (`ws://127.0.0.1:47621`) directly with the local Cueway desktop application:
- Incoming WebSocket handshakes from arbitrary websites are strictly rejected (`403 Forbidden`); only browser-extension origins (`chrome-extension://`, `moz-extension://`, `extension://`) are accepted.
- Cueway makes **no outbound internet connections** from the browser extension.

### 3. Minimal In-Memory Media Metadata
To let you control individual media tabs from desktop media keys and Cueway's dashboard, Cueway Companion reads the following information **only in volatile memory** and forwards it solely to local Cueway:
- Active media state (`playing`, `paused`, `muted`, `volume`, audio/video presence)
- Media title and artist/channel name (if exposed by the player)
- Tab origin and pathname (**query parameters `?v=...`, tokens, and URL `#fragments` are stripped** before leaving the tab)

None of your browsing history, form inputs, passwords, or non-media pages are logged or persisted to disk by the extension.

### 4. Local Settings Storage
The Cueway desktop app stores only your local application preferences (theme, language, hotkeys, and discovered media player priority order) locally on your own PC:
- **Standalone / GitHub edition:** `%LocalAppData%\Cueway\cueway_state.json`
- **RustyFiles Add-on edition:** `%AppData%\Cueway\cueway_state.json`

### 5. RustyFiles Add-on Edition Privacy Notes
In the RustyFiles Add-on edition:
- Self-update checks and downloads are completely disabled; updates are managed solely by RustyFiles.
- The optional first-run video tutorial downloader is not included, so no video files are fetched from GitHub.
- When RustyFiles' HyperGlass window material is enabled, the local `rf-glass` renderer reads pixels behind the Cueway window strictly in memory to render the glass effect; screen content is never saved to disk or transmitted over the network.
- External browser links are opened only when you click a Cueway Companion browser store button in Settings.

### 6. No Remote Code
All scripts in Cueway Companion are static and bundled inside the extension package. No remote JavaScript or external code is fetched or executed.

---

## Türkçe

### 1. Kişisel Veri Toplanmaz
Cueway ve Cueway Companion tarama geçmişini, medya başlıklarını, analiz verilerini, çökme raporlarını, çerezleri veya takip kimliklerini geliştiriciye ya da üçüncü taraflara göndermez.

Bir tanıtım videosu açtığınızda masaüstü oynatıcısı seçtiğiniz bölümü GitHub’dan indirir ve bilgisayarınızda saklar. GitHub istenen dosyanın yolunu ve IP adresinizi görür. Turu atlarsanız video isteği gönderilmez. Tercihiniz cihazınızda saklanır.

### 2. Yalnızca Yerel Bilgisayar İçi İletişim (`127.0.0.1`)
Cueway Companion yalnızca kendi bilgisayarınızdaki yerel WebSocket köprüsü (`ws://127.0.0.1:47621`) üzerinden yerel Cueway masaüstü uygulamasıyla konuşur:
- Dış web sitelerinden gelen bağlantılar `403 Forbidden` ile reddedilir; yalnızca tarayıcı eklenti kökenleri (`chrome-extension://`, `moz-extension://`, `extension://`) kabul edilir.
- Eklenti internete hiçbir ağ isteği göndermez.

### 3. Yalnızca Bellek İçi Asgari Medya Bilgisi
Medya tuşlarıyla tarayıcı sekmelerini bağımsız kontrol edebilmeniz için eklenti yalnızca medya durumu, başlık/kanal bilgisi ve sorgu parametreleri temizlenmiş (`origin + pathname`, `?` ve `#` olmadan) adres bilgisini geçici olarak yerel uygulamaya iletir; hiçbir tarama geçmişi diske yazılmaz.

### 4. RustyFiles Eklenti Sürümü Gizlilik Notları
RustyFiles Eklenti sürümünde:
- Kendi kendine güncelleme kontrolleri ve indirmeleri tamamen devre dışıdır; güncellemeler yalnızca RustyFiles tarafından yönetilir.
- İsteğe bağlı ilk kullanım video rehberi indiricisi dahil değildir; GitHub'dan video dosyası indirilmez.
- RustyFiles HyperGlass pencere materyali etkin olduğunda yerel `rf-glass` motoru yalnızca pencere arkasındaki cam efektini çizmek için ekran piksellerini bellekte okur; hiçbir ekran görüntüsü diske kaydedilmez veya ağa gönderilmez.
- Harici tarayıcı bağlantıları yalnızca Ayarlar'da ilgili Cueway Companion mağaza düğmesine tıkladığınızda açılır.

### 5. Uzak Kod Yoktur
Eklenti içindeki tüm kodlar yerel ve açık kaynaklıdır; dışarıdan kod indirilip çalıştırılmaz.
