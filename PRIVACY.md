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

### 4. Local Browser Session Scanning (Without Companion)
When the optional Cueway Companion browser extension is not installed for a running browser, Cueway's desktop `BrowserSiteScanner` can identify which media site is playing in that browser so priority-based media routing and per-site display can still work:
- **Chromium-based browsers (Edge, Chrome, Brave, Vivaldi, Thorium, Opera, Opera GX):** Cueway first checks live browser tab titles via Windows UI Automation. If no tabs are returned (for example, when a browser window is minimized), Cueway reads the latest local `Tabs_*` and `Session_*` files in the browser profile's `Sessions` folder (read-only).
- **Firefox / Gecko-based browsers (Firefox, Zen, Waterfox, Floorp, LibreWolf):** Cueway reads the most recent local `sessionstore-backups\recovery.jsonlz4` file in the browser profile directory (read-only, decompressed in memory).
- **Data accessed & filtering:** These local session files contain the URLs and titles of open tabs. Cueway filters entries strictly in memory and retains only tabs matching its built-in list of supported media sites (or, in Firefox/Gecko browsers, tabs flagged by the browser as actively playing audio, using only the site hostname). All other tabs are discarded immediately.
- **No persistence or transmission:** Tab URLs and page titles read from session files are kept only in short-lived volatile memory, never logged or saved to disk, and never leave your computer. Only the discovered media player/site key (such as `firefox:youtube`) is saved in your local priority list (`cueway_state.json`).
- **Opt-out control (all editions):** Local browser session scanning is **enabled by default** to preserve existing behavior for users without Companion, and can be turned off at any time in **Settings → Browser Extension Bridge → Scan browser sessions** across Standalone, Microsoft Store, and RustyFiles editions. When turned off, Cueway immediately stops scanning browser profile directories and reading local session files (`Sessions` and `recovery.jsonlz4`), cancels any in-flight scan, clears in-memory session-scan caches, and leaves your saved priorities, site volume preferences, and browser files untouched. **Cueway Companion continues to work independently** over `ws://127.0.0.1:47621`, along with Windows media sessions (SMTC) and desktop audio controls.
- **Difference from Cueway Companion:** Without the extension, Cueway relies on window titles and (when enabled) local session files only to identify the playing site. When Cueway Companion is installed for a browser, Cueway receives active media tab state directly over `ws://127.0.0.1:47621` (with query parameters and `#fragments` stripped) without scanning session files, enabling independent per-tab playback and volume control.

### 5. Local Settings Storage
The Cueway desktop app stores only your local application preferences (theme, language, hotkeys, and discovered media player priority order) locally on your own PC:
- **Standalone / GitHub edition:** `%LocalAppData%\Cueway\cueway_state.json`
- **RustyFiles Add-on edition:** `%AppData%\Cueway\cueway_state.json`

### 6. RustyFiles Add-on Edition Privacy Notes
In the RustyFiles Add-on edition:
- Self-update checks and downloads are completely disabled; updates are managed solely by RustyFiles.
- The optional first-run video tutorial downloader is not included, so no video files are fetched from GitHub.
- When RustyFiles' HyperGlass window material is enabled, the local `rf-glass` renderer reads pixels behind the Cueway window strictly in memory to render the glass effect; screen content is never saved to disk or transmitted over the network.
- External browser links are opened only when you click a Cueway Companion browser store button in Settings.

### 7. No Remote Code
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

### 4. Yerel Tarayıcı Oturumu Taraması (Eklentisiz Mod)
İsteğe bağlı Cueway Companion tarayıcı eklentisi kurulu olmayan bir tarayıcıda medya oynatılırken, masaüstü uygulamasındaki `BrowserSiteScanner` bileşeni öncelik tabanlı medya yönlendirmesini ve site bazlı gösterimi sağlayabilmek için oynatılan medya sitesini yerel olarak algılayabilir:
- **Chromium tabanlı tarayıcılar (Edge, Chrome, Brave, Vivaldi, Thorium, Opera, Opera GX):** Öncelikle Windows UI Automation ile açık sekme başlıkları okunur. Sekme bilgisi alınamazsa (örneğin pencere simge durumundayken) tarayıcı profilinin yerel `Sessions` klasöründeki en güncel `Tabs_*` ve `Session_*` dosyaları salt okunur şekilde incelenir.
- **Firefox / Gecko tabanlı tarayıcılar (Firefox, Zen, Waterfox, Floorp, LibreWolf):** Tarayıcı profilindeki en güncel yerel `sessionstore-backups\recovery.jsonlz4` dosyası salt okunur şekilde açılıp bellek içinde çözülür.
- **Erişilen veriler ve filtreleme:** Bu yerel oturum dosyaları açık sekmelerin adreslerini (URL) ve başlıklarını içerir. Cueway yalnızca yerleşik olarak desteklenen medya sitelerine ait sekmeleri (veya Firefox/Gecko tarayıcılarında tarayıcının aktif ses çaldığını bildirdiği sekmelerin yalnızca alan adını) bellek içinde tutar; diğer tüm sekmeler anında elenir.
- **Kalıcı kayıt ve ağ aktarımı yoktur:** Oturum dosyalarından okunan sekme adresleri ve sayfa başlıkları yalnızca kısa ömürlü geçici bellekte tutulur, diske kaydedilmez ve hiçbir tarama verisi bilgisayarınızdan dışarı gönderilmez. Yerel ayar dosyasına (`cueway_state.json`) yalnızca keşfedilen oynatıcı/site anahtarı (ör. `firefox:youtube`) öncelik sırası için yazılır.
- **Kapatma seçeneği (tüm dağıtımlarda):** Yerel tarayıcı oturumu taraması mevcut kullanıcı davranışını korumak için **varsayılan olarak açıktır** ve Standalone, Microsoft Store ve RustyFiles sürümlerinin tamamında **Ayarlar → Tarayıcı Eklenti Köprüsü → Tarayıcı oturumlarını tara** seçeneğinden istenildiği zaman kapatılabilir. Kapatıldığında tarayıcı profil dizinlerinin taranması ve yerel oturum dosyalarının (`Sessions` ve `recovery.jsonlz4`) okunması anında durdurulur, devam eden taramalar iptal edilir ve bellek içi tarama önbellekleri temizlenir; kayıtlı öncelik listeniz, ses tercihleriniz ve tarayıcı dosyalarınız korunur. **Cueway Companion eklentisi** (`ws://127.0.0.1:47621`), Windows medya oturumları ve masaüstü ses kontrolleri bağımsız olarak çalışmaya devam eder.
- **Cueway Companion ile farkı:** Eklenti olmadan Cueway yalnızca oynatılan siteyi tanımak için pencere başlıkları ve (açıksa) yerel oturum dosyalarından yararlanır. Cueway Companion kurulu olduğunda ise oturum dosyaları taranmaz; eklenti aktif medya sekmelerini sorgu parametreleri (`?`) ve `#` parçaları temizlenmiş olarak doğrudan yerel `ws://127.0.0.1:47621` üzerinden iletir ve tekil sekme bazlı oynatma/ses kontrolü sağlar.

### 5. RustyFiles Eklenti Sürümü Gizlilik Notları
RustyFiles Eklenti sürümünde:
- Kendi kendine güncelleme kontrolleri ve indirmeleri tamamen devre dışıdır; güncellemeler yalnızca RustyFiles tarafından yönetilir.
- İsteğe bağlı ilk kullanım video rehberi indiricisi dahil değildir; GitHub'dan video dosyası indirilmez.
- RustyFiles HyperGlass pencere materyali etkin olduğunda yerel `rf-glass` motoru yalnızca pencere arkasındaki cam efektini çizmek için ekran piksellerini bellekte okur; hiçbir ekran görüntüsü diske kaydedilmez veya ağa gönderilmez.
- Harici tarayıcı bağlantıları yalnızca Ayarlar'da ilgili Cueway Companion mağaza düğmesine tıkladığınızda açılır.

### 6. Uzak Kod Yoktur
Eklenti içindeki tüm kodlar yerel ve açık kaynaklıdır; dışarıdan kod indirilip çalıştırılmaz.
