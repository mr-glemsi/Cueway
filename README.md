<div align="center">

<img src="Assets/logo.png" alt="" width="84" height="84" />

# Cueway

**Your media keys. Your priorities.**

Choose which Windows app or browser tab responds when you press Play/Pause.

[**Download for Windows x64**](https://github.com/mr-glemsi/Cueway/releases/latest/download/Cueway-Setup-x64.exe) · [**Microsoft Store**](https://apps.microsoft.com/detail/9P6C20S6SF2Z) · [Release notes](https://github.com/mr-glemsi/Cueway/releases/latest)

</div>

https://github.com/user-attachments/assets/795f8898-a3f1-469b-bd70-ded6faceb98c

## Get started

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

The extension talks to Cueway on your PC over `127.0.0.1:47621`. It makes no external network requests. [Read the privacy policy](PRIVACY.md).

## What you can control

| Where | What you can do |
| --- | --- |
| **System tray** | Play, pause, skip tracks, adjust volume, switch outputs and set a sleep timer with a 10-second fade-out. |
| **Control** | See live sessions, adjust each tab separately and lock a target. Cueway also detects desktop audio sources without native Windows media controls. |
| **Apps** | Rank apps and websites, assign priority shortcuts and ignore players you never want to control. |
| **Audio & Rules** | Lower media volume during calls or when new media starts. Enable fullscreen game guard. |
| **Shortcuts** | Set global hotkeys for playback, mute, target volume and output switching. |
| **Themes** | Choose a preset or build your own palette in Theme Studio. |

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
```

To package the published executable, install Inno Setup 7 and run the following command.

```powershell
& "C:\Program Files\Inno Setup 7\ISCC.exe" Cueway.iss
```

The installer is written to `SetupOutput\Cueway-Setup-x64.exe`.

## License

Cueway is free and open source under the [MIT License](LICENSE).
