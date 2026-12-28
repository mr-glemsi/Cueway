using Cueway.Config;
using Cueway.Input;
using Cueway.Interop;
using Cueway.Localization;
using Cueway.Routing;
using Cueway.Startup;

namespace Cueway.UI;

internal sealed unsafe class TrayController : IDisposable
{
    public const uint WM_TRAYICON = Win32.WM_APP + 101;
    private const uint TRAY_ICON_ID = 1001;

    private const uint MENU_SHOW = 1;
    private const uint MENU_TOGGLE_LOCK = 2;
    private const uint MENU_SETTINGS = 4;
    private const uint MENU_EXIT = 5;
    private const uint MENU_UPDATE = 6;
    private const uint MENU_SLEEP_15 = 10;
    private const uint MENU_SLEEP_30 = 11;
    private const uint MENU_SLEEP_45 = 12;
    private const uint MENU_SLEEP_60 = 13;
    private const uint MENU_SLEEP_CANCEL = 14;

    private readonly nint _hwndHost;
    private readonly DynamicIconRenderer _iconRenderer;
    private readonly StateStore _stateStore;
    private readonly AppUpdateService _updateService;
    private readonly Func<TimeSpan?>? _getSleepRemaining;
    private nint _currentTrayIcon;
    private bool _ownsTrayIcon;
    private bool _added;
    private bool _disposed;
    private string? _lastAppKey;
    private string? _lastExePath;
    private string? _lastDisplayName;
    private bool _lastIsPlaying;
    private bool _lastIsMuted;
    private bool _lastIsLocked;
    private int _lastSleepMins;
    private string? _lastTip;
    private string? _lastThemeId;
    private bool _forceRefresh;

    public event Action? ToggleFlyoutRequested;
    public event Action? ShowMainWindowRequested;
    public event Action? OpenSettingsRequested;
    public event Action? OpenUpdateRequested;
    public event Action? ToggleManualLockRequested;
    public event Action<int>? SleepTimerSelected;
    public event Action? SleepTimerCancelRequested;
    public event Action? ExitRequested;

    public TrayController(
        nint hwndHost,
        DynamicIconRenderer iconRenderer,
        StateStore stateStore,
        AppUpdateService updateService,
        Func<TimeSpan?>? getSleepRemaining = null)
    {
        _hwndHost = hwndHost;
        _iconRenderer = iconRenderer;
        _stateStore = stateStore;
        _updateService = updateService;
        _getSleepRemaining = getSleepRemaining;
    }

    public void AddOrRestore(RouterStateSnapshot snapshot)
    {
        if (_disposed) return;
        _added = false;
        _lastTip = null;
        Update(snapshot);
    }

    public void ForceRefresh(RouterStateSnapshot snapshot)
    {
        if (_disposed) return;
        _forceRefresh = true;
        _lastAppKey = null;
        Update(snapshot);
    }

    public void Update(RouterStateSnapshot snapshot)
    {
        if (_disposed) return;

        var target = snapshot.ActiveTarget;
        string? appKey = target?.AppKey;
        string? exePath = target?.ExePath;
        string? displayName = target?.DisplayName;
        bool isPlaying = target?.IsEffectivelyPlaying ?? false;
        bool isMuted = target?.IsMuted ?? false;
        bool isLocked = snapshot.IsManualLock;
        var sleepRem = _getSleepRemaining?.Invoke();
        int sleepMins = sleepRem.HasValue ? Math.Max(1, (int)Math.Ceiling(sleepRem.Value.TotalMinutes)) : 0;
        string themeId = Theme.CurrentId;

        string tip = target == null
            ? Strings.TrayTipEmpty
            : $"Cueway — {target.DisplayName} ({(target.IsEffectivelyPlaying ? Strings.StatusPlaying : target.IsMuted ? Strings.StatusMuted : Strings.StatusPaused)})";
        if (sleepMins > 0)
            tip += $" [{Strings.FlyoutSleepMinutes(sleepMins)}]";

        if (tip.Length > 127)
            tip = tip[..127];

        bool force = _forceRefresh;
        _forceRefresh = false;

        bool iconDirty = force ||
                         !_added ||
                         _currentTrayIcon == 0 ||
                         _lastIsPlaying != isPlaying ||
                         _lastIsMuted != isMuted ||
                         _lastIsLocked != isLocked ||
                         !string.Equals(_lastAppKey, appKey, StringComparison.OrdinalIgnoreCase) ||
                         !string.Equals(_lastExePath, exePath, StringComparison.OrdinalIgnoreCase) ||
                         !string.Equals(_lastThemeId, themeId, StringComparison.OrdinalIgnoreCase);

        bool tipDirty = force ||
                        !_added ||
                        _lastSleepMins != sleepMins ||
                        !string.Equals(_lastDisplayName, displayName, StringComparison.Ordinal) ||
                        !string.Equals(_lastTip, tip, StringComparison.Ordinal);

        if (!iconDirty && !tipDirty)
            return;

        // Fast path: tooltip/sleep-minute change only — skip GDI+ HICON composition completely
        if (!iconDirty && _added)
        {
            var tipNid = new Win32.NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(Win32.NOTIFYICONDATAW),
                hWnd = _hwndHost,
                uID = TRAY_ICON_ID,
                uFlags = Win32.NIF_TIP | Win32.NIF_SHOWTIP,
                uTimeoutOrVersion = Win32.NOTIFYICON_VERSION_4
            };
            for (int i = 0; i < tip.Length && i < 127; i++)
                tipNid.szTip[i] = tip[i];
            tipNid.szTip[Math.Min(tip.Length, 127)] = '\0';

            Win32.Shell_NotifyIconW(Win32.NIM_MODIFY, &tipNid);
            _lastDisplayName = displayName;
            _lastSleepMins = sleepMins;
            _lastTip = tip;
            return;
        }

        nint newIcon;
        bool ownsIcon;
        if (string.IsNullOrWhiteSpace(appKey))
        {
            newIcon = _iconRenderer.GetBrandIcon(32);
            ownsIcon = false;
            if (newIcon == 0)
            {
                newIcon = _iconRenderer.CreateCompositeIcon(null, null, null, false, false, false, size: 32);
                ownsIcon = newIcon != 0;
            }
        }
        else
        {
            newIcon = _iconRenderer.CreateCompositeIcon(
                appKey,
                exePath,
                displayName,
                isPlaying,
                isMuted,
                isLocked,
                size: 32);
            ownsIcon = newIcon != 0;
        }

        if (newIcon == 0)
            newIcon = Win32.LoadIconW(0, Win32.IDI_APPLICATION);

        var nid = new Win32.NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(Win32.NOTIFYICONDATAW),
            hWnd = _hwndHost,
            uID = TRAY_ICON_ID,
            uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP | Win32.NIF_SHOWTIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = newIcon,
            uTimeoutOrVersion = Win32.NOTIFYICON_VERSION_4
        };

        for (int i = 0; i < tip.Length && i < 127; i++)
            nid.szTip[i] = tip[i];
        nid.szTip[Math.Min(tip.Length, 127)] = '\0';

        if (!_added)
        {
            if (Win32.Shell_NotifyIconW(Win32.NIM_ADD, &nid))
            {
                Win32.Shell_NotifyIconW(Win32.NIM_SETVERSION, &nid);
                _added = true;
            }
        }
        else
        {
            if (!Win32.Shell_NotifyIconW(Win32.NIM_MODIFY, &nid))
            {
                if (Win32.Shell_NotifyIconW(Win32.NIM_ADD, &nid))
                    Win32.Shell_NotifyIconW(Win32.NIM_SETVERSION, &nid);
            }
        }

        nint oldIcon = _currentTrayIcon;
        bool oldOwned = _ownsTrayIcon;
        _currentTrayIcon = newIcon;
        _ownsTrayIcon = ownsIcon;
        _lastAppKey = appKey;
        _lastExePath = exePath;
        _lastDisplayName = displayName;
        _lastIsPlaying = isPlaying;
        _lastIsMuted = isMuted;
        _lastIsLocked = isLocked;
        _lastSleepMins = sleepMins;
        _lastTip = tip;
        _lastThemeId = themeId;

        if (oldIcon != 0 && oldOwned)
            Win32.DestroyIcon(oldIcon);
    }

    public Win32.RECT? TryGetIconRect()
    {
        if (!_added || _disposed) return null;

        var id = new Win32.NOTIFYICONIDENTIFIER
        {
            cbSize = (uint)sizeof(Win32.NOTIFYICONIDENTIFIER),
            hWnd = _hwndHost,
            uID = TRAY_ICON_ID
        };

        int hr = Win32.Shell_NotifyIconGetRect(&id, out var rect);
        return hr == 0 ? rect : null;
    }

    public void HandleTrayMessage(nuint wParam, nint lParam, RouterStateSnapshot snapshot)
    {
        const uint NIN_SELECT = 0x0400;
        const uint NIN_KEYSELECT = 0x0401;
        const uint WM_CONTEXTMENU = 0x007B;

        uint evt = (uint)(lParam & 0xFFFF);
        switch (evt)
        {
            case NIN_SELECT:
            case NIN_KEYSELECT:
                ToggleFlyoutRequested?.Invoke();
                break;

            case Win32.WM_LBUTTONDBLCLK:
                ShowMainWindowRequested?.Invoke();
                break;

            case WM_CONTEXTMENU:
                ShowContextMenu(snapshot);
                break;
        }
    }

    private void ShowContextMenu(RouterStateSnapshot snapshot)
    {
        Win32.SyncWin32DarkMenus(!Theme.IsLight);
        nint hMenu = Win32.CreatePopupMenu();
        if (hMenu == 0) return;

        nint hSleepMenu = 0;
        try
        {
            var settings = _stateStore.GetSettingsSnapshot();
            var updateSnap = _updateService.GetSnapshot();
            if (!DistributionInfo.IsRustyFiles &&
                updateSnap.Phase is UpdatePhase.Available or UpdatePhase.ReadyToInstall &&
                (updateSnap.IsStoreUpdate || !string.IsNullOrEmpty(updateSnap.LatestVersion)))
            {
                string updateVer = updateSnap.IsStoreUpdate ? string.Empty : updateSnap.LatestVersion;
                Win32.AppendMenuW(hMenu, Win32.MF_STRING, MENU_UPDATE, Strings.TrayMenuUpdateAvailable(updateVer));
                Win32.AppendMenuW(hMenu, Win32.MF_SEPARATOR, 0, null);
            }

            string openLabel = FormatMenuHotkey(Strings.TrayMenuOpen, settings.HotkeyToggleWindow);
            string lockLabel = FormatMenuHotkey(Strings.TrayMenuLockBase, settings.HotkeyManualLock);

            Win32.AppendMenuW(hMenu, Win32.MF_STRING, MENU_SHOW, openLabel);
            Win32.AppendMenuW(hMenu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(
                hMenu,
                Win32.MF_STRING | (snapshot.IsManualLock ? Win32.MF_CHECKED : Win32.MF_UNCHECKED),
                MENU_TOGGLE_LOCK,
                lockLabel);

            hSleepMenu = Win32.CreatePopupMenu();
            if (hSleepMenu != 0)
            {
                var rem = _getSleepRemaining?.Invoke();
                if (rem.HasValue)
                {
                    string mmss = $"{(int)rem.Value.TotalMinutes:D2}:{rem.Value.Seconds:D2}";
                    Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING | Win32.MF_CHECKED | Win32.MF_GRAYED, 0, Strings.TrayMenuSleepRemaining(mmss));
                    Win32.AppendMenuW(hSleepMenu, Win32.MF_SEPARATOR, 0, null);
                }
                Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING, MENU_SLEEP_15, Strings.TrayMenuSleepMinutes(15));
                Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING, MENU_SLEEP_30, Strings.TrayMenuSleepMinutes(30));
                Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING, MENU_SLEEP_45, Strings.TrayMenuSleepMinutes(45));
                Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING, MENU_SLEEP_60, Strings.TrayMenuSleepMinutes(60));
                if (rem.HasValue)
                {
                    Win32.AppendMenuW(hSleepMenu, Win32.MF_SEPARATOR, 0, null);
                    Win32.AppendMenuW(hSleepMenu, Win32.MF_STRING, MENU_SLEEP_CANCEL, Strings.TrayMenuSleepCancel);
                }
                if (Win32.AppendMenuW(hMenu, Win32.MF_POPUP, (nuint)hSleepMenu, Strings.TrayMenuSleepTimer))
                    hSleepMenu = 0; // Owned by hMenu once attached; DestroyMenu(hMenu) destroys submenus
            }

            Win32.AppendMenuW(hMenu, Win32.MF_STRING, MENU_SETTINGS, Strings.TrayMenuSettings);
            Win32.AppendMenuW(hMenu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(hMenu, Win32.MF_STRING, MENU_EXIT, Strings.TrayMenuExit);

            Win32.GetCursorPos(out var pt);
            Win32.SetForegroundWindow(_hwndHost);
            int cmd = Win32.TrackPopupMenuEx(
                hMenu,
                Win32.TPM_RIGHTBUTTON | Win32.TPM_RETURNCMD | Win32.TPM_NONOTIFY,
                pt.X,
                pt.Y,
                _hwndHost,
                0);
            Win32.PostMessageW(_hwndHost, 0, 0, 0);

            switch ((uint)cmd)
            {
                case MENU_UPDATE:
                    OpenUpdateRequested?.Invoke();
                    break;
                case MENU_SHOW:
                    ShowMainWindowRequested?.Invoke();
                    break;
                case MENU_TOGGLE_LOCK:
                    ToggleManualLockRequested?.Invoke();
                    break;
                case MENU_SLEEP_15:
                    SleepTimerSelected?.Invoke(15);
                    break;
                case MENU_SLEEP_30:
                    SleepTimerSelected?.Invoke(30);
                    break;
                case MENU_SLEEP_45:
                    SleepTimerSelected?.Invoke(45);
                    break;
                case MENU_SLEEP_60:
                    SleepTimerSelected?.Invoke(60);
                    break;
                case MENU_SLEEP_CANCEL:
                    SleepTimerCancelRequested?.Invoke();
                    break;
                case MENU_SETTINGS:
                    OpenSettingsRequested?.Invoke();
                    break;
                case MENU_EXIT:
                    ExitRequested?.Invoke();
                    break;
            }
        }
        finally
        {
            if (hSleepMenu != 0) Win32.DestroyMenu(hSleepMenu);
            Win32.DestroyMenu(hMenu);
        }
    }

    private static string FormatMenuHotkey(string label, string hotkey)
    {
        string formatted = HotkeyHelper.FormatDisplay(hotkey);
        return string.IsNullOrEmpty(formatted) ? label : $"{label} ({formatted})";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_added)
        {
            var nid = new Win32.NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(Win32.NOTIFYICONDATAW),
                hWnd = _hwndHost,
                uID = TRAY_ICON_ID
            };
            Win32.Shell_NotifyIconW(Win32.NIM_DELETE, &nid);
            _added = false;
        }

        if (_currentTrayIcon != 0)
        {
            if (_ownsTrayIcon)
                Win32.DestroyIcon(_currentTrayIcon);
            _currentTrayIcon = 0;
            _ownsTrayIcon = false;
        }
    }
}
