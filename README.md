<div align="center">

<img src="Assets/logo.png" alt="" width="84" height="84" />

# Cueway

**Your media keys. Your priorities.**

Choose which Windows app or browser tab responds when you press Play/Pause.

<a href="https://apps.microsoft.com/detail/9P6C20S6SF2Z"><img src="https://get.microsoft.com/images/en-us%20dark.svg" alt="Download Cueway from the Microsoft Store" width="200" /></a>

[**Download for Windows x64**](https://github.com/mr-glemsi/Cueway/releases/latest/download/Cueway-Setup-x64.exe) · [Release notes](https://github.com/mr-glemsi/Cueway/releases/latest)

</div>

https://github.com/user-attachments/assets/e6845597-ff60-4351-82ec-4711bfad8a53

## Get started

Cueway offers a five-part video tour the first time you open it after installing or updating to 1.7.6. You can skip it and open **Settings → Video tutorials** later. Each lesson downloads from GitHub when you open it and stays available offline. Click **CC** or press **C** to choose from 13 subtitle languages or turn captions off. Captions start in the app language and the player remembers your selection.

Want to pause Spotify while a YouTube video keeps playing? Set the order once and use the same media key every time.

1. **Install Cueway** on Windows 10 (build 19041 or later) or Windows 11. Use the x64 installer above, the Microsoft Store, or WinGet.
2. **Start playback** in the apps you use. For individual browser tabs, install [Cueway Companion](#browser-extensions) first.
3. **Open Cueway from the system tray** and drag Spotify above YouTube. Press Play/Pause to control the highest-priority active player. Use **Lock** to keep the key tied to a particular session.

```powershell
winget install --id 9P6C20S6SF2Z --source msstore
```

<p align="center">
  <img src="Assets/preview.png" alt="Cueway Control panel with a live player, individual volume sliders and the quick priority order" width="820" />
</p>

## Browser extensions

Cueway works with desktop players on its own. Add the companion to pause one tab, lock another or remember a volume level for each site.

| Browser | Install Cueway Companion |
| --- | --- |
| Chrome, Brave, Opera, Vivaldi | [Chrome Web Store](https://chromewebstore.google.com/detail/cueway-companion/bhhfgcpibjhakikpbceelhadjflpofni) |
| Edge | [Microsoft Edge Add-ons](https://microsoftedge.microsoft.com/addons/detail/cueway-companion/cebckhofejojabmcfeinkdclglibafmk) |
| Firefox, Zen | [Firefox Add-ons](https://addons.mozilla.org/firefox/addon/cueway-companion/) |

The extension talks to Cueway on your PC over `127.0.0.1:47621` and follows your browser language across all 13 supported languages. It makes no external network requests.

Without the extension, Cueway can read local browser session files (containing open tab addresses and titles) in memory to recognize supported media sites; nothing leaves your PC. This is enabled by default and can be turned off anytime in **Settings → Scan browser sessions** without affecting Cueway Companion or desktop media controls. [Read the privacy policy](PRIVACY.md).

## What you can control

### Playback and media keys

| Feature | What you can do |
| --- | --- |
| **App and site priorities** | Drag a player to the top of the tray list for quick access. Open **Apps** to reorder the full list or ignore a site. |
| **Session lock** | Keep your media keys on a specific player or tab even when another app starts playing. Unlock it to return to your priority order. |
| **Browser tabs** | With Cueway Companion, pause one video and adjust another’s volume, even when both tabs are on the same site. |
| **Video seeking** | Hold or double-tap Next or Previous to jump through supported videos. Choose how many seconds to skip. |
| **Fullscreen Game Guard** | Let media keys skip browsers and favor music players while a fullscreen game is active. |

### Volume and audio output

| Feature | What you can do |
| --- | --- |
| **Tray controls** | Play, pause or skip tracks from the system tray. Scroll over the tray icon to change only the active player’s volume. |
| **Per-site volume** | Turn down a loud website once. Cueway remembers the level for your next visit. |
| **Audio ducking** | Lower background audio when another player starts or your microphone becomes active during a call. Choose how quiet it gets. |
| **Auto-Pause & Resume** | Pause a lower-priority player when a higher-priority one starts, then resume it when the other stops. |
| **Output switching** | Switch between headphones and speakers from the tray, or choose a different output for a specific app. |
| **Headphone Disconnect Guard** | Pause playing sessions when the default output disconnects or changes, so audio doesn’t spill through your speakers. |
| **Sleep timer** | Set a timer from the tray and let playback fade out over the final 10 seconds. |

### Shortcuts and appearance

- **Global hotkeys** — Bind keys to lock the current player, move it to the top of the list, seek, mute or cycle through audio outputs.
- **On-screen feedback** — Show a compact notification when you change tracks or adjust volume.
- **Themes and accessibility** — Pick a preset, create a palette in Theme Studio, reduce animations or switch between 13 interface languages.

<details>
<summary><strong>See the priority list and ignored apps</strong></summary>

<img src="Assets/preview-apps.png" alt="Apps tab showing numbered priorities, reorder buttons and ignored sites" width="820" />

</details>

<details>
<summary><strong>Explore themes and appearance</strong></summary>

<img src="Assets/preview-themes.png" alt="Cueway theme presets and appearance settings" width="820" />

</details>

## Build from source

Cueway is a native Windows app written in C# with .NET 10 and Native AOT. The interface supports 13 languages.

Install the .NET 10 SDK. For Native AOT publishing, install the **Desktop development with C++** workload in Visual Studio. Run these commands from the repository root.

```powershell
# Debug build
dotnet build Cueway.csproj -c Debug

# Publish the native Windows x64 executable
dotnet publish Cueway.csproj -c Release -r win-x64

# Package the RustyFiles Community Add-on Edition (requires Rust toolchain for rf-glass)
.\packaging\rustyfiles\Package-RustyFilesAddon.ps1
```

See [docs/rustyfiles.md](docs/rustyfiles.md) for RustyFiles Add-on Edition details, appearance sync (`look.json`), and packaging workflow.

To package the published executable, install Inno Setup 7 and run the following command.

```powershell
& "C:\Program Files\Inno Setup 7\ISCC.exe" Cueway.iss
```

The installer is written to `SetupOutput\Cueway-Setup-x64.exe`.

## License

Cueway is free and open source under the [MIT License](LICENSE).
