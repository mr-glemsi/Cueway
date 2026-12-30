# Cueway — RustyFiles Add-on Edition

This document explains how Cueway builds, runs, themes, packages, and publishes its **RustyFiles Community Add-on Edition** from the same C# / .NET 10 Native AOT codebase as the Standalone and Microsoft Store editions.

---

## 1. What Is the RustyFiles Edition?

Cueway supports three distribution channels compiled from a single codebase (`Config/DistributionInfo.cs`):

| Aspect | Standalone (GitHub / Inno Setup) | Microsoft Store (MSIX) | RustyFiles Add-on Edition |
| --- | --- | --- | --- |
| Build flag | Default (`Standalone`) | Default + MSIX identity | `-p:CuewayDistribution=RustyFiles` (`CUEWAY_RUSTYFILES`) |
| Output binary | `Cueway.exe` | `Cueway.exe` (inside MSIX) | `cueway.exe` + `cueway_rf_glass.dll` |
| Persistent settings | `%LOCALAPPDATA%\Cueway\cueway_state.json` | MSIX AppData container | `%APPDATA%\Cueway\cueway_state.json` |
| Temporary / cache files | `%LOCALAPPDATA%\Cueway\` | MSIX LocalFolder | `%LOCALAPPDATA%\Cueway\RustyFiles\` |
| Update mechanism | In-app GitHub Releases updater | Microsoft Store (`StoreContext`) | Managed exclusively by RustyFiles (self-updater disabled) |
| Windows startup | Opt-in (`Run\Cueway` / Task `Cueway`) | MSIX `StartupTask` | Opt-in (`Run\CuewayRustyFiles` / Task `Cueway (RustyFiles)` via `current\cueway.exe`) |
| Appearance & look.json | Cueway presets & Theme Studio | Cueway presets & Theme Studio | Live `look.json` sync + Mica/Mica Alt/Acrylic/Solid/HyperGlass (opt-out to Cueway themes) |
| First-run video tour | Bundled `Guide\CuewayGuide.exe` | Bundled `Guide\CuewayGuide.exe` | Excluded (zero background GitHub video downloads) |
| Uninstall hook | Inno Setup uninstaller | Windows AppX uninstall | `cueway.exe --uninstall` (headless cleanup) |

The edition identity is baked at compile time (`CUEWAY_RUSTYFILES`), so running `cueway.exe` directly from Explorer, a shortcut, or Windows sign-in behaves identically to launching it via RustyFiles' **Open** button.

---

## 2. Build Commands

Prerequisites:
- [.NET 10 SDK](https://dotnet.microsoft.com/) with Visual Studio **Desktop development with C++** (for Native AOT)
- [Rust stable toolchain](https://rustup.rs/) (`x86_64-pc-windows-msvc`) to build the official `rf-glass` C-ABI wrapper

```powershell
# 1. Build the pinned rf-glass C-ABI native library (only needed for RustyFiles Edition)
cargo build --manifest-path native\cueway-rf-glass\Cargo.toml --release --locked

# 2. Build Debug (RustyFiles Edition)
dotnet build Cueway.csproj -c Debug -p:CuewayDistribution=RustyFiles

# 3. Publish Native AOT x64 (RustyFiles Edition)
dotnet publish Cueway.csproj -c Release -r win-x64 -p:CuewayDistribution=RustyFiles
```

Default Standalone and Microsoft Store commands remain unchanged:

```powershell
dotnet build Cueway.csproj -c Debug
dotnet publish Cueway.csproj -c Release -r win-x64
```

---

## 3. Packaging & Manifest Generation

Use the reusable packaging script to build, verify, and archive the flat x64 package:

```powershell
.\packaging\rustyfiles\Package-RustyFilesAddon.ps1
```

Outputs in `SetupOutput\RustyFiles\`:
- `cueway-<version>-x64.zip` — flat archive containing `cueway.exe`, `cueway_rf_glass.dll`, `LICENSE`, and `THIRD-PARTY-NOTICES.txt` at the ZIP root (no extra top-level folder, no `.pdb`, no debug artifacts).
- `cueway-<version>-x64.zip.sha256` — lowercase SHA-256 checksum.
- `cueway-addon.generated.json` — populated manifest entry with the real SHA-256 and exact byte size.

To generate a minimal patch for `gelenmedya/rustyfiles`'s `addons.json`:

```powershell
.\packaging\rustyfiles\GenerateManifest.ps1 `
    -Version 1.7.8 `
    -ZipPath SetupOutput\RustyFiles\cueway-1.7.8-x64.zip `
    -RustyFilesRepoPath C:\path\to\rustyfiles `
    -PatchOutputPath SetupOutput\RustyFiles\rustyfiles-addons.patch
```

---

## 4. GitHub Actions Release Workflow

`.github/workflows/rustyfiles-release.yml` builds the RustyFiles package from source on `windows-latest`:
- Pull requests and `workflow_dispatch`: build, verify ZIP layout, and upload workflow artifacts with read-only permissions (`contents: read`).
- Tag pushes (`vX.Y.Z`): verifies that the tag matches `<Version>` in `Cueway.csproj`, builds `cueway_rf_glass.dll` with `--locked` and Native AOT `cueway.exe`, creates `cueway-<version>-x64.zip` + `.sha256`, and attaches them to the tag's GitHub Release via `github-actions[bot]` (`gh release upload --clobber` if the release already exists, preserving `Cueway-Setup-x64.exe`).

---

## 5. Appearance, `look.json`, and Window Materials

### Startup Arguments & Discovery
Supported launch arguments (unknown flags are silently ignored):
- `--theme <system|light|dark|black>`
- `--lang <system|en|tr|de|...>`
- `--uninstall`
- Existing Cueway flags: `--minimized`, `--show`, `--show-settings`

`look.json` resolution order (`RustyFiles/RustyFilesLook.cs`):
1. `RUSTYFILES_LOOK` environment variable (exact path).
2. Two directories above `cueway.exe` (`..\..\look.json`, i.e. `<add-ons folder>\look.json` per `docs/addons.md`).
3. `%LOCALAPPDATA%\rustyfiles-addons\look.json` fallback.

If `look.json` is missing or unreadable, Cueway falls back cleanly to CLI `--theme`/`--lang`, Windows' `AppsUseLightTheme` and `DWM\AccentColor`, and Solid material.

### Supported `look.json` Fields
- `theme` (`light`, `dark`, `black`) and `theme_setting`
- `colors` (`window`, `sidebar`, `content`, `card`, `text`, `text_secondary`, `text_tertiary`, `border`, `divider`, `accent`, `accent_text`, `hover`, `pressed`, `selection`, `danger`) with strict `#RRGGBB` and `#RRGGBBAA` (RGBA, not ARGB) parsing and surface alpha compositing
- `accent`
- `font` (DirectWrite + GDI dialogs/OSD)
- `text_percent` (clamped 80–135%, applied across MainWindow, TrayFlyoutWindow, ThemeEditorWindow, and OSD)
- `language` (mapped across Cueway's 13 languages, falling back to English per `docs/addons.md`)
- `material` (`solid`, `mica`, `mica_alt`, `acrylic`, `glass`)
- `glass` (`frost`, `tint`, `refraction`, `saturation`, `surface`)

### Event-Driven Watching
`RustyFiles/RustyFilesLookWatcher.cs` uses `FileSystemWatcher` (`ReadDirectoryChangesW`) with a 65 ms one-shot debounce timer — no periodic polling loop. It handles `Changed`, `Created`, `Renamed` (RustyFiles atomic `look.json.tmp` -> `look.json` writes), `Deleted`, and transient sharing violations, applying updates on the UI thread only when values actually change.

### Non-Destructive Runtime Override & Theme Studio
In the **Themes** tab, the first card in the theme gallery is a live **RustyFiles** tile (selected by default in the RustyFiles Edition) that mirrors RustyFiles' active palette, font, text scale, language, and window material in memory without overwriting saved presets or Theme Studio palettes. Clicking any built-in Cueway preset or custom theme immediately switches back to Cueway's saved appearance; clicking the **RustyFiles** tile re-enables live sync. Below the gallery, a **Window Material** bar (`Auto | Solid | Mica | Mica Alt | Acrylic | HyperGlass`, defaulting to `Auto`) lets users sync material with RustyFiles or apply any supported material across Cueway themes too.

### HyperGlass (`rf-glass`) & Fallbacks
- `native/cueway-rf-glass` is an open-source, MIT-licensed C-ABI `cdylib` pinned to commit `f64254b4266e63ea3f983492613996b239dc37a7` of `gelenmedya/rustyfiles` (`crates/rf-glass`).
- `cueway_rf_glass.dll` is included **only** in the RustyFiles Edition and loaded lazily **only** when `material == "glass"`.
- When translucent materials (`mica`, `mica_alt`, `acrylic`, `glass`) are active, `D2DRenderer` creates a DirectComposition target (`topmost = true`) with a premultiplied-alpha DXGI swap chain so DWM materials and `rf-glass` (`topmost = false`) compose seamlessly underneath Cueway's Direct2D scene.
- On `Solid` / `black` themes (and in Standalone/Store builds), `D2DRenderer` stays on its lightweight `ID2D1HwndRenderTarget` with zero DirectComposition overhead.
- If `cueway_rf_glass.dll` is missing or `rf-glass` reports `Failed` (no compatible GPU, unsupported Windows build, capture failure), Cueway detaches `rf-glass` and falls back to **Acrylic** on Windows 11 22H2+ (build 22621+) or **Solid** on Windows 10.
- Surface washes under HyperGlass follow RustyFiles' `glass_washes` and `glass_bar_wash` formulas from `crates/rf-app/src/theme.rs`.

---

## 6. Updates, Startup, Coexistence, and Uninstall

### Updates
- Both `AppUpdateService` (service level) and `MainWindow` / `TrayController` (UI level) disable GitHub Releases checks, downloads, installer execution, remote release notes fetches, and Store API calls in the RustyFiles Edition.
- Settings displays `"Updates are managed by RustyFiles."` alongside the offline **What's New** viewer.

### Windows Startup & Elevation
- Disabled by default; never writes Run keys or Scheduled Tasks unless explicitly toggled by the user.
- Uses dedicated names (`HKCU\...\Run\CuewayRustyFiles` and Scheduled Task `Cueway (RustyFiles)`) so Standalone Cueway registrations are never modified or hijacked.
- Prefers RustyFiles' stable junction `<add-ons>\cueway\current\cueway.exe` so opt-in startup survives version upgrades without stale paths.
- `app.manifest` remains `asInvoker`; UAC is requested only if the user explicitly restarts elevated or creates/deletes an elevated scheduled task.

### Multi-Edition Coexistence
- Launching the same RustyFiles version brings its existing window to front (`WM_APP_SHOW_INSTANCE`).
- Launching a newer version inside the same RustyFiles add-on folder gracefully closes the older RustyFiles version (`WM_APP_SHUTDOWN_INSTANCE`) and takes over.
- If a Standalone or Microsoft Store Cueway instance is already running, RustyFiles Cueway never kills it, never binds a conflicting WebSocket port or duplicate media hooks, displays a localized notice, and exits cleanly.

### Uninstall (`--uninstall`)
`cueway.exe --uninstall` runs headlessly before UI creation or mutex acquisition (`Startup/UninstallService.cs`):
1. Signals only running Cueway processes inside the RustyFiles add-on directory to exit cleanly.
2. Removes `HKCU\...\Run\CuewayRustyFiles`, `StartupApproved\Run\CuewayRustyFiles`, and Scheduled Task `Cueway (RustyFiles)` (only if present).
3. Cleans temporary cache files under `%LOCALAPPDATA%\Cueway\RustyFiles\`.
4. Preserves user preferences in `%APPDATA%\Cueway\cueway_state.json`, Standalone/Store installations, and browser extensions.
5. Idempotent and returns exit code `0`.

---

## 7. Network & Privacy Behavior (RustyFiles Edition)

- **Zero** self-update requests (GitHub API / Releases / Microsoft Store).
- **Zero** telemetry, analytics, or crash uploads.
- **Zero** automatic video tutorial downloads (`Guide\CuewayGuide.exe` is excluded).
- **Localhost-only WebSocket**: binds `127.0.0.1:47621` strictly for local browser extensions (`chrome-extension://`, `moz-extension://`, `extension://` origin validation).
- **Optional local browser session scanning**: to detect supported open media tabs when Cueway Companion is not installed, Cueway can read local Chromium (`Sessions`) and Firefox/Gecko (`recovery.jsonlz4`) session files strictly in memory (nothing is logged or transmitted). This option (`EnableBrowserSessionScanning`) is enabled by default across all editions and can be disabled anytime in **Settings → Browser Extension Bridge → Scan browser sessions**. Turning it off immediately stops profile directory/session file reads and clears in-memory session-scan caches while Cueway Companion (`127.0.0.1:47621`), Windows media sessions, and desktop audio controls continue working normally.
- **User-initiated links only**: clicking Chrome Web Store / Edge Add-ons / Firefox Add-ons buttons in Settings opens the respective store page in the user's browser.

---

## 8. Testing Locally with RustyFiles

Test against an isolated RustyFiles environment without touching your real RustyFiles configuration:

```powershell
# 1. Run official RustyFiles manifest tests
cargo test -p rf-app --lib addons_page

# 2. Create an isolated manifest pointing at your locally built ZIP
$testDir = "$env:TEMP\rf-cueway-test"
New-Item -ItemType Directory -Force -Path $testDir | Out-Null
.\packaging\rustyfiles\GenerateManifest.ps1 `
    -Version 1.7.8 `
    -ZipPath SetupOutput\RustyFiles\cueway-1.7.8-x64.zip `
    -UrlOverride (Resolve-Path SetupOutput\RustyFiles\cueway-1.7.8-x64.zip).Path `
    -WrapAsManifest `
    -OutputPath "$testDir\addons.json"

# 3. Launch an isolated RustyFiles instance
$env:RUSTYFILES_ADDONS_MANIFEST = "$testDir\addons.json"
$env:RUSTYFILES_CONFIG_DIR = "$testDir\config"
$env:RUSTYFILES_MULTI_INSTANCE = "1"
& "$env:LOCALAPPDATA\rustyfiles\current\rustyfiles.exe"
```

---

## 9. Releasing a New Version for RustyFiles

1. Bump `<Version>` in `Cueway.csproj` (and `Cueway.iss` / `WhatsNewCatalog.cs`) on `main`.
2. Push tag `vX.Y.Z` -> `.github/workflows/rustyfiles-release.yml` builds and attaches `cueway-X.Y.Z-x64.zip` + `.sha256` via `github-actions[bot]`.
3. Download `cueway-addon.generated.json` (or run `GenerateManifest.ps1` against the CI-built ZIP).
4. Submit a pull request to `gelenmedya/rustyfiles` updating only Cueway's entry in `addons.json` after verifying `cargo test -p rf-app --lib addons_page`.
