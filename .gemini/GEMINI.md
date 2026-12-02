# Cueway Codebase Map

## Mimari Özet
- .NET 10 WinExe (`win-x64`, Native AOT, `AllowUnsafeBlocks`), WinForms/WPF yok; saf Win32 mesaj döngüsü + GPU Direct2D/DirectWrite (`D2DRenderer`) ve OSD/ikon için GDI+.
- `Program.cs` (`Main`) tek-örnek Mutex, STA COM, GDI+ ve tüm servisleri başlatır; timer/tray/hook/event köprülerini kurar (`EnsureSingleInstanceCleanly`, `UpdatePollTimer`, `ShutdownApp`).
- Akış: `BrowserBridgeServer` (WS) + `CoreAudioService` (WASAPI) + SMTC + `MpvIpcClient` -> `MediaSessionManager` -> `MediaRouterEngine` (öncelik/kilit/ducking/OSD) -> `MainWindow` / `TrayFlyoutWindow` / `TrayController` / `OsdOverlayWindow`.

## Klasör & Sınıf Haritası
- **Root:** `Program.cs` (giriş, yaşam döngüsü, polling/sleep timer), `Cueway.csproj` (AOT/GC/sürüm), `Cueway.iss` (Inno Setup 7), `BrowserExtension/` (Chromium/Firefox eklentisi).
- **Audio:** `CoreAudioService` — WASAPI çıkış cihazı listesi/varsayılan değiştirme/döngü, per-app ses yönlendirme, oturum hacmi/mikrofon izleme (`GetOutputDevices`, `SetDefaultOutputDevice`, `CycleDefaultOutputDevice`, `GetAppOutputDeviceIds`).
- **Config:** `AppState` (kalıcı modeller), `AppJsonContext` (`System.Text.Json` source-gen, camelCase), `StateStore` (atomic `.tmp` + 800ms debounce kayıt, öncelik/ayar cache: `GetSettingsSnapshot`, `UpdateSettings`, `RecordDiscoveredApp`, `MovePriorityApp`).
- **Input:** `HotkeyHelper` (`TryParse`, `Normalize`, `FormatDisplay`), `KeyboardHookService` (global `WH_KEYBOARD_LL` medya/kısayol/uzun-basış + yakalama: `BeginHotkeyCapture`, `ForceRefreshHook`), `TrayWheelHookService` (`WH_MOUSE_LL` tepsi tekerlek ses kontrolü).
- **Interop:** `Win32` (P/Invoke, HWND/timer/tray/DPI), `Direct2D` (vtable COM, `D2D1CreateFactory`/`DWriteCreateFactory`, struct/matris), `CoreAudio` (COM vtable + `NotificationClientCcw`), `GdiPlus` (ikon/OSD), `UiAutomation` (`GetTabNamesForWindows`, `TrySelectBrowserTab`).
- **Localization:** `Strings` (13 dil, `SetLanguage`, `ResolveDirectWriteFontFamily`, `ResolveDirectWriteLocale`, `ResolveFont`), `WhatsNewCatalog` (`GetForVersion`).
- **Media:** `MediaSessionManager` (SMTC/WASAPI/Bridge/MPV birleştirme ve kontrol: `RefreshAsync`, `TogglePlayPauseAsync`, `NextAsync`), `MediaSessionInfo` (model), `BrowserBridgeServer`/`BrowserBridgeModels` (WS sunucu), `BrowserSiteScanner` (site çözümleme), `MpvIpcClient` (named-pipe), `ProcessResolver` (PID/exe/tarayıcı eşleme).
- **Routing:** `MediaRouterEngine` (hedef seçimi, manuel kilit, auto-pause/auto-ducking/mic-ducking/headphone-guard/sleep-timer, aksiyon dağıtımı: `Reevaluate`, `DispatchMediaActionAsync`, `PromoteAppToTop`), `FullscreenGameDetector` (`IsFullscreenGameActive`).
- **Startup:** `AppUpdateService` (GitHub releases kontrol/indirme/kurulum: `CheckForUpdatesAsync`, `StartDownload`, `TryLaunchInstaller`), `StartupService` (Registry + Task Scheduler), `ExtensionSetupService` (eklenti klasör/yol yardımcıları).
- **UI:** `D2DRenderer` (`BeginFrame`, `EndFrame`, `Resize`, `ReleaseDeviceResources`, `ClearIconCache`), `MainWindow` (`ShowAndFocus`, `BeginInvoke`, `RefreshVisuals`), `TrayFlyoutWindow` (`Toggle`, `RefreshAudioDevices`), `TrayController`, `OsdOverlayWindow` (`ShowMessage`), `DynamicIconRenderer` (`GetIconForAppNonBlocking`, `WarmupIconsAsync`, `CacheSiteIconFromDataUrl`), `Theme` (`ThemePalette`), `ThemeEditorWindow`, `ExtensionGuideWindow`, `AudioDeviceColors`.

## `cueway_state.json` Şema Özeti
- Konum: `%LOCALAPPDATA%\Cueway\cueway_state.json` (camelCase JSON, `AppJsonContext` ile atomic `.tmp` + `File.Move`; parse hatasında `.corrupt` yedeklenir).
- Kök (`AppState`): `settings` (`AppSettings`), `priorityApps` (`DiscoveredApp[]`: `appKey`, `displayName`, `exePath`, `hotkey`, `lastSeenUtc`).
- `settings` Genel/UI: `language`, `theme`, `startMinimized`, `minimizeToTrayOnClose`, `alwaysOnTop`, `autoCheckUpdates`, `lastSeenVersion`, `reducedAnimations`, `suppressBrowserOutputNotice`.
- `settings` Medya/Ses: `mediaHookEnabled`, `trayWheelVolumeEnabled`, `volumeStepPercent` (1–20), `osdEnabled`, `autoPauseEnabled`, `autoDuckingEnabled`, `micDuckingEnabled`, `duckVolumePercent` (5–80), `rememberSiteVolumeEnabled`, `headphoneGuardEnabled`, `gameFullscreenGuardEnabled`, `timelineScrubbingEnabled`, `seekSeconds` (1–120), `longPressThresholdMs` (150–1500), `mpvPipeName`.
- `settings` Kısayollar: `hotkeyToggleWindow`, `hotkeyManualLock`, `hotkeyPlayPause`, `hotkeyPromotePlaying`, `hotkeyVolumeUp`, `hotkeyVolumeDown`, `hotkeyVolumeMute`, `hotkeyCycleAudioDevice`.
- `settings` Koleksiyonlar: `gameBlacklistExes` (`string[]`), `ignoredApps` (`{appKey, displayName, exePath}[]`), `savedSiteVolumes` (`{appKey, displayName, volumePercent}[]`), `customThemes` (`{id, name, bgHex, cardHex, accentHex}[]`).

## Direct2D & Native AOT Kritik Kurallar
- **JSON Reflection Yasak:** `JsonSerializerIsReflectionEnabledByDefault=false`; her yeni JSON DTO'su `Config/AppJsonContext.cs` içine `[JsonSerializable]` olarak eklenmeli.
- **Native AOT & P/Invoke:** `PublishAot=true`, `InvariantGlobalization=true`, `ServerGarbageCollection=false`, `ConcurrentGarbageCollection=false`; yeni native çağrılarda `[LibraryImport]` ve blittable struct (`StructLayout.Sequential`) kullan, reflection/dynamic emit ekleme.
- **COM Vtable & Bellek:** Direct2D/DirectWrite/CoreAudio saf `unsafe` vtable çağrılarıyla çalışır (RCW yok); oluşturulan her `nint` COM/brush/geometry/bitmap kaynağını `Release()` ile serbest bırak.
- **D2D Thread & Device Lost:** `D2D1_FACTORY_TYPE_SINGLE_THREADED` — tüm `D2DRenderer` çağrıları UI thread'inde (`MainWindow.BeginInvoke`) olmalı. `EndFrame(out bool deviceLost)` `D2DERR_RECREATE_TARGET` (0x8899000C) dönerse `ReleaseDeviceResources()` çağır.
- **D2D Cache & İkonlar:** TextFormat, TextWidth, IconBitmap, gradient brush ve ArcGeometry önbelleklenir; tepsiye küçülünce render target sıcak kalır; ikon yükleme UI thread'ini bloklamadan `DynamicIconRenderer.GetIconForAppNonBlocking` / `WarmupIconsAsync` ile yapılır.
- **DPI & 13 Dil Fontu:** DirectWrite font/locale daima `Strings.ResolveDirectWriteFontFamily()` / `ResolveDirectWriteLocale()` üzerinden çözülmeli; metin/geometri çizimlerinde güncel pencere DPI'ı kullanılmalı.
- **Build & Paket:** Debug `dotnet build -c Debug`, Release AOT `dotnet publish -c Release -r win-x64`, kurulum `ISCC.exe /Q /DMyAppVersion=<ver> Cueway.iss`.
- **Sürümleme:** Her sürümde patch +1 artırılır (1.6.1 -> 1.6.2 -> ... -> 1.6.9 -> 1.7.0); kullanıcı onaylamadan minor/major atlanmaz.
- **Release Notları:** Her sürümde hem GitHub Release notları (parantez içi teknik detay, sınıf/dosya adı olmadan sade) hem de `Localization/WhatsNewCatalog.cs` (`CatalogVersion` ve 13 dil çevirisi) güncellenir.