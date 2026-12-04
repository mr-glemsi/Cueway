<div align="center">

<img src="Assets/logo.png" alt="Cueway Logo" width="88" height="88" />

# Cueway

Lightweight native media & audio controller for Windows — priority media key routing, per-tab volume control, and instant tray controls.

<p>
  <a href="https://github.com/mr-glemsi/Cueway/releases/latest"><img src="https://img.shields.io/github/v/release/mr-glemsi/Cueway?style=flat-square&label=Download&color=2563EB" alt="Latest Release" /></a>
  <a href="https://apps.microsoft.com/detail/9P6C20S6SF2Z"><img src="https://img.shields.io/badge/Microsoft%20Store-Available-0067B8?style=flat-square" alt="Microsoft Store" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows-111827?style=flat-square" alt="Windows" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-374151?style=flat-square" alt="MIT License" /></a>
  <br />
  <a href="https://chromewebstore.google.com/detail/cueway-companion/bhhfgcpibjhakikpbceelhadjflpofni"><img src="https://img.shields.io/badge/Chrome%20Web%20Store-Available-4285F4?style=flat-square" alt="Chrome Web Store" /></a>
  <a href="https://microsoftedge.microsoft.com/addons/detail/cueway-companion/cebckhofejojabmcfeinkdclglibafmk"><img src="https://img.shields.io/badge/Edge%20Add--ons-Available-0078D7?style=flat-square" alt="Edge Add-ons" /></a>
  <a href="https://addons.mozilla.org/firefox/addon/cueway-companion/"><img src="https://img.shields.io/badge/Firefox%20Add--ons-Available-FF7139?style=flat-square" alt="Firefox Add-ons" /></a>
</p>

<br />

<img src="Assets/preview.png" alt="Cueway Dashboard" width="820" />

</div>

Cueway routes hardware media keys to the highest-priority active player on your system. It works with desktop applications (including players without native Windows media session support) and individual browser tabs through a local companion extension.

## Install

Download from [Releases](https://github.com/mr-glemsi/Cueway/releases/latest).

<a href="https://apps.microsoft.com/detail/9P6C20S6SF2Z"><img src="https://get.microsoft.com/images/en-us%20dark.svg" alt="Download from the Microsoft Store" width="200" /></a>

Or with WinGet:

```powershell
winget install 9P6C20S6SF2Z
```

## Features

**Media Routing & Browser Control**
- Priority-based routing for hardware media keys across desktop apps and individual browser tabs (Chrome, Edge, Brave, Opera, Firefox, Zen)
- Automatic detection of desktop audio sources (with or without Windows SMTC) and embedded iframe web players
- Manual target lock, solo mode, and fullscreen game guard

**Tray & Smart Audio**
- Compact tray quick-control flyout with per-session playback controls, Quick Priority ordering, volume sliders, and an instant audio output switcher (headphones ↔ speakers)
- Per-site volume memory for browser tabs so noisy websites stay at your preferred level
- Smart audio ducking for new media and active voice calls / microphone sessions, plus a 10-second fade-out sleep timer

**Native & Customizable**
- Fast Native AOT Windows build with low idle footprint and native in-app updates for both GitHub and Microsoft Store editions
- Optional global hotkeys (playback, target volume, mute, output device cycle, per-app priority) and a one-click ignore list
- Custom Theme Studio and 13 interface languages

## Interface & Customization

### Application Priority & Ignore List

<div align="center">
  <img src="Assets/preview-apps.png" alt="Cueway Application Priority Order" width="820" />
</div>

### Themes & Appearance

<div align="center">
  <img src="Assets/preview-themes.png" alt="Cueway Color Themes" width="820" />
</div>

### System & Extension Settings

<div align="center">
  <img src="Assets/preview-settings.png" alt="Cueway System Settings" width="820" />
</div>

## Browser Extensions

The companion extensions talk to the desktop app over a local loopback WebSocket (`127.0.0.1:47621`) and make no external network requests. You can install them in one click from your browser's official store (or directly from Cueway Settings):

- **Chrome / Brave / Opera / Vivaldi:** [Cueway Companion on Chrome Web Store](https://chromewebstore.google.com/detail/cueway-companion/bhhfgcpibjhakikpbceelhadjflpofni)
- **Microsoft Edge:** [Cueway Companion on Edge Add-ons](https://microsoftedge.microsoft.com/addons/detail/cueway-companion/cebckhofejojabmcfeinkdclglibafmk)
- **Firefox / Zen:** [Cueway Companion on Firefox Add-ons](https://addons.mozilla.org/firefox/addon/cueway-companion/)

## Building from Source

Requires the .NET 10 SDK (with the C++ desktop workload for Native AOT). Inno Setup 7 is optional for packaging the installer.

```powershell
# Debug build
dotnet build Cueway.csproj -c Debug

# Release build (Native AOT)
dotnet publish Cueway.csproj -c Release -r win-x64

# Installer (optional)
& "C:\Program Files\Inno Setup 7\ISCC.exe" Cueway.iss
```

## Privacy

Cueway runs entirely locally and does not collect or send user data. See [PRIVACY.md](PRIVACY.md) for details.

## License

[MIT](LICENSE)
