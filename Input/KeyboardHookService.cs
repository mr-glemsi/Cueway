using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cueway.Config;
using Cueway.Interop;
using Cueway.Routing;

namespace Cueway.Input;

internal sealed unsafe class KeyboardHookService : IDisposable
{
    private sealed record AppHotkeyEntry(HotkeyBinding Binding, string AppKey);

    private sealed class HotkeySnapshot
    {
        public readonly HotkeyBinding ToggleWindow;
        public readonly HotkeyBinding ManualLock;
        public readonly HotkeyBinding PlayPause;
        public readonly HotkeyBinding NextTrack;
        public readonly HotkeyBinding PreviousTrack;
        public readonly HotkeyBinding PromotePlaying;
        public readonly HotkeyBinding SeekForward;
        public readonly HotkeyBinding SeekBackward;
        public readonly HotkeyBinding VolumeUp;
        public readonly HotkeyBinding VolumeDown;
        public readonly HotkeyBinding VolumeMute;
        public readonly HotkeyBinding CycleAudioDevice;
        public readonly AppHotkeyEntry[] AppHotkeys;
        public readonly bool HasAnyHotkeys;
        private readonly ulong _vkMask0, _vkMask1, _vkMask2, _vkMask3;
        private readonly ulong _injMask0, _injMask1, _injMask2, _injMask3;

        public HotkeySnapshot(
            HotkeyBinding toggleWindow,
            HotkeyBinding manualLock,
            HotkeyBinding playPause,
            HotkeyBinding nextTrack,
            HotkeyBinding previousTrack,
            HotkeyBinding promotePlaying,
            HotkeyBinding seekForward,
            HotkeyBinding seekBackward,
            HotkeyBinding volumeUp,
            HotkeyBinding volumeDown,
            HotkeyBinding volumeMute,
            HotkeyBinding cycleAudioDevice,
            AppHotkeyEntry[] appHotkeys)
        {
            ToggleWindow = toggleWindow;
            ManualLock = manualLock;
            PlayPause = playPause;
            NextTrack = nextTrack;
            PreviousTrack = previousTrack;
            PromotePlaying = promotePlaying;
            SeekForward = seekForward;
            SeekBackward = seekBackward;
            VolumeUp = volumeUp;
            VolumeDown = volumeDown;
            VolumeMute = volumeMute;
            CycleAudioDevice = cycleAudioDevice;
            AppHotkeys = appHotkeys;

            bool any = false;
            AddVk(toggleWindow, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(manualLock, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(playPause, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(nextTrack, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(previousTrack, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(promotePlaying, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(seekForward, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(seekBackward, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(volumeUp, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(volumeDown, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(volumeMute, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            AddVk(cycleAudioDevice, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);
            for (int i = 0; i < appHotkeys.Length; i++)
                AddVk(appHotkeys[i].Binding, ref _vkMask0, ref _vkMask1, ref _vkMask2, ref _vkMask3, ref any);

            bool dummy = false;
            AddVk(playPause, ref _injMask0, ref _injMask1, ref _injMask2, ref _injMask3, ref dummy);
            AddVk(nextTrack, ref _injMask0, ref _injMask1, ref _injMask2, ref _injMask3, ref dummy);
            AddVk(previousTrack, ref _injMask0, ref _injMask1, ref _injMask2, ref _injMask3, ref dummy);
            AddVk(promotePlaying, ref _injMask0, ref _injMask1, ref _injMask2, ref _injMask3, ref dummy);
            HasAnyHotkeys = any;
        }

        private static void AddVk(HotkeyBinding b, ref ulong m0, ref ulong m1, ref ulong m2, ref ulong m3, ref bool any)
        {
            if (b.IsEmpty) return;
            any = true;
            uint vk = b.VkCode;
            if (vk < 64) m0 |= 1UL << (int)vk;
            else if (vk < 128) m1 |= 1UL << (int)(vk - 64);
            else if (vk < 192) m2 |= 1UL << (int)(vk - 128);
            else if (vk < 256) m3 |= 1UL << (int)(vk - 192);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsVkBound(uint vk) => vk switch
        {
            < 64 => (_vkMask0 & (1UL << (int)vk)) != 0,
            < 128 => (_vkMask1 & (1UL << (int)(vk - 64))) != 0,
            < 192 => (_vkMask2 & (1UL << (int)(vk - 128))) != 0,
            < 256 => (_vkMask3 & (1UL << (int)(vk - 192))) != 0,
            _ => true
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsInjectedVkAllowed(uint vk) => vk switch
        {
            < 64 => (_injMask0 & (1UL << (int)vk)) != 0,
            < 128 => (_injMask1 & (1UL << (int)(vk - 64))) != 0,
            < 192 => (_injMask2 & (1UL << (int)(vk - 128))) != 0,
            < 256 => (_injMask3 & (1UL << (int)(vk - 192))) != 0,
            _ => false
        };
    }

    private const nuint TIMER_WATCHDOG = 9001;
    private const nuint TIMER_LONG_PRESS = 9002;
    private const nuint TIMER_DOUBLE_TAP = 9003;
    private const uint DOUBLE_TAP_WINDOW_MS = 260;

    private static KeyboardHookService? _instance;

    private readonly nint _hwndHost;
    private readonly StateStore _stateStore;
    private readonly MediaRouterEngine _engine;

    private nint _hookHandle;
    private long _lastHookRefreshTick;
    private long _lastMediaKeyActivityTick;

    // Key hold & double-tap scrubbing state (accessed only on UI message loop thread)
    private uint _heldMediaVk;
    private bool _heldIsSecondary;
    private bool _heldIsVideo;
    private long _heldStartTick;
    private bool _longPressTriggered;

    private uint _pendingTapVk;
    private bool _pendingTapSecondary;
    private long _pendingTapTick;

    private bool _playPauseHeld;
    private long _lastPlayPauseDownTick;
    private bool _stopHeld;
    private long _lastStopDownTick;
    private readonly Dictionary<uint, long> _heldCustomVks = [];
    private readonly HashSet<uint> _swallowedCaptureVks = [];
    private Action<string?>? _onCaptureResult;
    private Action<string>? _onCapturePreview;
    private Action? _onCaptureNeedsModifier;
    private bool _captureAllowAnySingleKey;
    private bool _disposed;

    private volatile bool _mediaHookEnabled = true;
    private volatile bool _timelineScrubbingEnabled = true;
    private volatile int _longPressThresholdMs = 400;
    private volatile int _volumeStepPercent = 5;
    private long _lastVolHotkeyTick;
    private long _lastSeekHotkeyTick;
    private volatile HotkeySnapshot _hotkeys = new(default, default, default, default, default, default, default, default, default, default, default, default, []);

    public event Action? ToggleWindowRequested;
    public bool IsCapturingHotkey => _onCaptureResult != null;

    public KeyboardHookService(nint hwndHost, StateStore stateStore, MediaRouterEngine engine)
    {
        _hwndHost = hwndHost;
        _stateStore = stateStore;
        _engine = engine;
        _instance = this;
        SyncCachedSettings();
        _stateStore.StateChanged += SyncCachedSettings;
    }

    private void SyncCachedSettings()
    {
        var s = _stateStore.GetSettingsSnapshot();
        var apps = _stateStore.GetPriorityAppsSnapshot();

        _mediaHookEnabled = s.MediaHookEnabled;
        _timelineScrubbingEnabled = s.TimelineScrubbingEnabled;
        _longPressThresholdMs = s.LongPressThresholdMs;
        _volumeStepPercent = s.VolumeStepPercent;

        HotkeyHelper.TryParse(s.HotkeyToggleWindow, out var toggleWin);
        HotkeyHelper.TryParse(s.HotkeyManualLock, out var manualLock);
        HotkeyHelper.TryParse(s.HotkeyPlayPause, out var playPause, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeyNextTrack, out var nextTrack, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeyPreviousTrack, out var prevTrack, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeyPromotePlaying, out var promotePlaying, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeySeekForward, out var seekForward, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeySeekBackward, out var seekBackward, allowAnySingleKey: true);
        HotkeyHelper.TryParse(s.HotkeyVolumeUp, out var volUp);
        HotkeyHelper.TryParse(s.HotkeyVolumeDown, out var volDown);
        HotkeyHelper.TryParse(s.HotkeyVolumeMute, out var volMute);
        HotkeyHelper.TryParse(s.HotkeyCycleAudioDevice, out var cycleAudioDevice);

        var appEntries = new List<AppHotkeyEntry>();
        foreach (var app in apps)
        {
            if (HotkeyHelper.TryParse(app.Hotkey, out var appBinding))
                appEntries.Add(new AppHotkeyEntry(appBinding, app.AppKey));
        }

        _hotkeys = new HotkeySnapshot(toggleWin, manualLock, playPause, nextTrack, prevTrack, promotePlaying, seekForward, seekBackward, volUp, volDown, volMute, cycleAudioDevice, [.. appEntries]);
    }

    public void BeginHotkeyCapture(
        Action<string?> onResult,
        Action<string>? onPreview = null,
        Action? onNeedsModifier = null,
        bool allowAnySingleKey = false)
    {
        _onCaptureResult = onResult;
        _onCapturePreview = onPreview;
        _onCaptureNeedsModifier = onNeedsModifier;
        _captureAllowAnySingleKey = allowAnySingleKey;
        _heldCustomVks.Clear();
    }

    public void CancelHotkeyCapture()
    {
        _onCaptureResult = null;
        _onCapturePreview = null;
        _onCaptureNeedsModifier = null;
        _captureAllowAnySingleKey = false;
    }

    private void FinishHotkeyCapture(string? result)
    {
        var cb = _onCaptureResult;
        _onCaptureResult = null;
        _onCapturePreview = null;
        _onCaptureNeedsModifier = null;
        _captureAllowAnySingleKey = false;
        cb?.Invoke(result);
    }

    public void ForceRefreshHook() => EnsureHookInstalled(forceSwap: true);

    public void Start()
    {
        EnsureHookInstalled(forceSwap: false);
        Win32.SetTimer(_hwndHost, TIMER_WATCHDOG, 60_000, 0);
    }

    public void OnSystemWakeOrUnlock()
    {
        _heldCustomVks.Clear();
        _swallowedCaptureVks.Clear();
        _heldMediaVk = 0;
        _playPauseHeld = false;
        _stopHeld = false;
        EnsureHookInstalled(forceSwap: true);
    }

    private bool TryMarkCustomKeyDown(uint vkCode, long now)
    {
        if (_heldCustomVks.TryGetValue(vkCode, out long downTick) && now - downTick < 2500)
            return false;
        _heldCustomVks[vkCode] = now;
        return true;
    }

    public void HandleTimer(nuint timerId)
    {
        if (_disposed) return;

        switch (timerId)
        {
            case TIMER_WATCHDOG:
                long now = Environment.TickCount64;
                // Periodically refresh hook cleanly when idle (>180s since last refresh)
                if (_hookHandle == 0 ||
                    (now - _lastHookRefreshTick >= 180_000 && now - _lastMediaKeyActivityTick >= 3_000 && _heldMediaVk == 0))
                {
                    EnsureHookInstalled(forceSwap: true);
                }
                break;

            case TIMER_LONG_PRESS:
                Win32.KillTimer(_hwndHost, TIMER_LONG_PRESS);
                if (_heldMediaVk != 0 && _heldIsVideo && !_heldIsSecondary)
                {
                    _longPressTriggered = true;
                    ClearPendingTap();
                    var action = _heldMediaVk == Win32.VK_MEDIA_NEXT_TRACK
                        ? MediaActionKind.SeekForward
                        : MediaActionKind.SeekBackward;
                    _ = Task.Run(() => _engine.DispatchMediaActionAsync(action, secondary: false));
                }
                break;

            case TIMER_DOUBLE_TAP:
                Win32.KillTimer(_hwndHost, TIMER_DOUBLE_TAP);
                if (_pendingTapVk != 0)
                {
                    uint vk = _pendingTapVk;
                    bool sec = _pendingTapSecondary;
                    _pendingTapVk = 0;
                    var action = vk == Win32.VK_MEDIA_NEXT_TRACK
                        ? MediaActionKind.Next
                        : MediaActionKind.Previous;
                    _ = Task.Run(() => _engine.DispatchMediaActionAsync(action, sec));
                }
                break;
        }
    }

    private void ClearPendingTap()
    {
        _pendingTapVk = 0;
        Win32.KillTimer(_hwndHost, TIMER_DOUBLE_TAP);
    }

    private void EnsureHookInstalled(bool forceSwap)
    {
        if (_disposed) return;
        if (_hookHandle != 0 && !forceSwap) return;

        nint hMod = Win32.GetModuleHandleW(null);
        // Install the replacement hook BEFORE removing the old one so no keypress falls through
        nint newHook = Win32.SetWindowsHookExW(Win32.WH_KEYBOARD_LL, &LowLevelKeyboardProc, hMod, 0);
        if (newHook != 0)
        {
            nint oldHook = _hookHandle;
            _hookHandle = newHook;
            _lastHookRefreshTick = Environment.TickCount64;
            if (oldHook != 0)
                Win32.UnhookWindowsHookEx(oldHook);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint LowLevelKeyboardProc(int nCode, nuint wParam, nint lParam)
    {
        var inst = _instance;
        try
        {
            if (nCode >= 0 && inst != null && !inst._disposed)
            {
                var kb = *(Win32.KBDLLHOOKSTRUCT*)lParam;
                bool isInjected = (kb.flags & Win32.LLKHF_INJECTED) != 0;
                bool allowed = !isInjected;
                if (!allowed)
                {
                    bool isMediaKey = kb.vkCode is Win32.VK_MEDIA_PLAY_PAUSE
                        or Win32.VK_MEDIA_NEXT_TRACK
                        or Win32.VK_MEDIA_PREV_TRACK
                        or Win32.VK_MEDIA_STOP;
                    allowed = isMediaKey ||
                              inst.IsCapturingHotkey ||
                              inst._hotkeys.IsInjectedVkAllowed(kb.vkCode);
                }

                if (allowed)
                {
                    bool isDown = wParam == Win32.WM_KEYDOWN || wParam == Win32.WM_SYSKEYDOWN;
                    bool isUp = wParam == Win32.WM_KEYUP || wParam == Win32.WM_SYSKEYUP;

                    if (inst.ProcessKey(kb.vkCode, isDown, isUp, isInjected))
                        return 1; // Swallow event so Windows default handler never runs
                }
            }
        }
        catch { }
        return Win32.CallNextHookEx(inst?._hookHandle ?? 0, nCode, wParam, lParam);
    }

    private bool ProcessKey(uint vkCode, bool isDown, bool isUp, bool isInjected)
    {
        if (isUp && _swallowedCaptureVks.Count > 0 && _swallowedCaptureVks.Remove(vkCode))
            return true;

        if (_onCaptureResult != null && !HotkeyHelper.IsMediaVk(vkCode))
        {
            if (HotkeyHelper.IsModifierVk(vkCode))
            {
                HotkeyModifiers liveMods = GetModifiersForTransition(vkCode, isDown);
                _onCapturePreview?.Invoke(HotkeyHelper.FormatModifierPreview(liveMods));
                return false;
            }

            if (isDown)
            {
                HotkeyModifiers mods = GetCurrentModifiers();
                if (mods == HotkeyModifiers.Alt && (vkCode == Win32.VK_TAB || vkCode == Win32.VK_F1 + 3))
                    return false;

                _swallowedCaptureVks.Add(vkCode);

                if (vkCode == Win32.VK_ESCAPE && mods == HotkeyModifiers.None)
                {
                    FinishHotkeyCapture(null);
                    return true;
                }

                if ((vkCode == Win32.VK_BACK || vkCode == Win32.VK_DELETE) && mods == HotkeyModifiers.None)
                {
                    FinishHotkeyCapture(string.Empty);
                    return true;
                }

                if (HotkeyHelper.TryCreate(mods, vkCode, out var captured, out bool needsModifier, _captureAllowAnySingleKey))
                {
                    FinishHotkeyCapture(captured.NormalizedText);
                }
                else if (needsModifier)
                {
                    _onCaptureNeedsModifier?.Invoke();
                }
                return true;
            }

            return false;
        }

        if (!HotkeyHelper.IsMediaVk(vkCode))
        {
            if (isUp && _heldCustomVks.Count > 0 && _heldCustomVks.Remove(vkCode))
                return true;

            if (isDown)
            {
                var snap = _hotkeys;
                if (!snap.HasAnyHotkeys || !snap.IsVkBound(vkCode))
                    return false;

                HotkeyModifiers mods = GetCurrentModifiers();
                long nowTick = Environment.TickCount64;

                if (!snap.PlayPause.IsEmpty && snap.PlayPause.VkCode == vkCode && snap.PlayPause.Modifiers == mods)
                {
                    if (TryMarkCustomKeyDown(vkCode, nowTick))
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(MediaActionKind.PlayPause, secondary: false));
                    return true;
                }

                if (!snap.NextTrack.IsEmpty && snap.NextTrack.VkCode == vkCode && snap.NextTrack.Modifiers == mods)
                {
                    if (TryMarkCustomKeyDown(vkCode, nowTick))
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(MediaActionKind.Next, secondary: false));
                    return true;
                }

                if (!snap.PreviousTrack.IsEmpty && snap.PreviousTrack.VkCode == vkCode && snap.PreviousTrack.Modifiers == mods)
                {
                    if (TryMarkCustomKeyDown(vkCode, nowTick))
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(MediaActionKind.Previous, secondary: false));
                    return true;
                }

                if (!snap.PromotePlaying.IsEmpty && snap.PromotePlaying.VkCode == vkCode && snap.PromotePlaying.Modifiers == mods)
                {
                    if (TryMarkCustomKeyDown(vkCode, nowTick))
                        _ = Task.Run(() => _engine.PromoteNowPlayingToTop());
                    return true;
                }

                if (!snap.SeekForward.IsEmpty && snap.SeekForward.VkCode == vkCode && snap.SeekForward.Modifiers == mods)
                {
                    bool firstPress = TryMarkCustomKeyDown(vkCode, nowTick);
                    if (firstPress || nowTick - _lastSeekHotkeyTick >= 220)
                    {
                        _lastSeekHotkeyTick = nowTick;
                        _ = Task.Run(() => _engine.DispatchSeekHotkeyAsync(forward: true));
                    }
                    return true;
                }

                if (!snap.SeekBackward.IsEmpty && snap.SeekBackward.VkCode == vkCode && snap.SeekBackward.Modifiers == mods)
                {
                    bool firstPress = TryMarkCustomKeyDown(vkCode, nowTick);
                    if (firstPress || nowTick - _lastSeekHotkeyTick >= 220)
                    {
                        _lastSeekHotkeyTick = nowTick;
                        _ = Task.Run(() => _engine.DispatchSeekHotkeyAsync(forward: false));
                    }
                    return true;
                }

                if (!isInjected)
                {
                    if (!snap.ToggleWindow.IsEmpty && snap.ToggleWindow.VkCode == vkCode && snap.ToggleWindow.Modifiers == mods)
                    {
                        if (TryMarkCustomKeyDown(vkCode, nowTick))
                            ToggleWindowRequested?.Invoke();
                        return true;
                    }

                    if (!snap.ManualLock.IsEmpty && snap.ManualLock.VkCode == vkCode && snap.ManualLock.Modifiers == mods)
                    {
                        if (TryMarkCustomKeyDown(vkCode, nowTick))
                            _ = Task.Run(() => _engine.ToggleManualLockOnActiveOrSelected());
                        return true;
                    }

                    if (!snap.VolumeUp.IsEmpty && snap.VolumeUp.VkCode == vkCode && snap.VolumeUp.Modifiers == mods)
                    {
                        bool firstPress = TryMarkCustomKeyDown(vkCode, nowTick);
                        if (firstPress || nowTick - _lastVolHotkeyTick >= 110)
                        {
                            _lastVolHotkeyTick = nowTick;
                            float step = _volumeStepPercent / 100f;
                            _ = Task.Run(() => _engine.AdjustActiveTargetVolume(step));
                        }
                        return true;
                    }

                    if (!snap.VolumeDown.IsEmpty && snap.VolumeDown.VkCode == vkCode && snap.VolumeDown.Modifiers == mods)
                    {
                        bool firstPress = TryMarkCustomKeyDown(vkCode, nowTick);
                        if (firstPress || nowTick - _lastVolHotkeyTick >= 110)
                        {
                            _lastVolHotkeyTick = nowTick;
                            float step = -(_volumeStepPercent / 100f);
                            _ = Task.Run(() => _engine.AdjustActiveTargetVolume(step));
                        }
                        return true;
                    }

                    if (!snap.VolumeMute.IsEmpty && snap.VolumeMute.VkCode == vkCode && snap.VolumeMute.Modifiers == mods)
                    {
                        if (TryMarkCustomKeyDown(vkCode, nowTick))
                            _ = Task.Run(() => _engine.ToggleActiveTargetMute());
                        return true;
                    }

                    if (!snap.CycleAudioDevice.IsEmpty && snap.CycleAudioDevice.VkCode == vkCode && snap.CycleAudioDevice.Modifiers == mods)
                    {
                        if (TryMarkCustomKeyDown(vkCode, nowTick))
                            _ = Task.Run(() => _engine.CycleOutputDevice());
                        return true;
                    }

                    foreach (var entry in snap.AppHotkeys)
                    {
                        if (!entry.Binding.IsEmpty && entry.Binding.VkCode == vkCode && entry.Binding.Modifiers == mods)
                        {
                            if (TryMarkCustomKeyDown(vkCode, nowTick))
                            {
                                string promotedKey = entry.AppKey;
                                _ = Task.Run(() => _engine.PromoteAppToTop(promotedKey));
                            }
                            return true;
                        }
                    }
                }
            }
        }

        if (vkCode == Win32.VK_MEDIA_PLAY_PAUSE)
        {
            if (!_mediaHookEnabled) return false;
            long now = Environment.TickCount64;
            _lastMediaKeyActivityTick = now;
            if (isDown)
            {
                // Recover quickly if a wireless/BT headset HID bridge omits KEYUP while preventing hardware auto-repeat double toggles
                long resetMs = isInjected ? 350 : 1200;
                if (_playPauseHeld && now - _lastPlayPauseDownTick >= resetMs)
                    _playPauseHeld = false;

                if (!_playPauseHeld)
                {
                    _playPauseHeld = true;
                    _lastPlayPauseDownTick = now;
                    bool secondary = IsKeyDown(Win32.VK_CONTROL) || IsKeyDown(Win32.VK_SHIFT);
                    _ = Task.Run(() => _engine.DispatchMediaActionAsync(MediaActionKind.PlayPause, secondary));
                }
            }
            else if (isUp)
            {
                _playPauseHeld = false;
            }
            return true;
        }

        if (vkCode == Win32.VK_MEDIA_STOP)
        {
            if (!_mediaHookEnabled) return false;
            long now = Environment.TickCount64;
            _lastMediaKeyActivityTick = now;
            if (isDown)
            {
                long resetMs = isInjected ? 350 : 1200;
                if (_stopHeld && now - _lastStopDownTick >= resetMs)
                    _stopHeld = false;

                if (!_stopHeld)
                {
                    _stopHeld = true;
                    _lastStopDownTick = now;
                    var snap = _engine.GetSnapshot();
                    bool anyPlaying = false;
                    var list = snap.Sessions;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].IsPlaying || list[i].IsEffectivelyPlaying)
                        {
                            anyPlaying = true;
                            break;
                        }
                    }
                    if (anyPlaying)
                    {
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(MediaActionKind.PlayPause, secondary: false));
                    }
                }
            }
            else if (isUp)
            {
                _stopHeld = false;
            }
            return true;
        }

        if (vkCode == Win32.VK_MEDIA_NEXT_TRACK || vkCode == Win32.VK_MEDIA_PREV_TRACK)
        {
            if (!_mediaHookEnabled) return false;
            long now = Environment.TickCount64;
            _lastMediaKeyActivityTick = now;

            if (isDown)
            {
                // Recover cleanly if a previous injected HID event lacked a matching KEYUP
                if (_heldMediaVk == vkCode && isInjected && now - _heldStartTick >= 1500 && !_longPressTriggered)
                    _heldMediaVk = 0;

                if (_heldMediaVk != vkCode)
                {
                    _heldMediaVk = vkCode;
                    _heldIsSecondary = IsKeyDown(Win32.VK_CONTROL) || IsKeyDown(Win32.VK_SHIFT);
                    _heldIsVideo = !_heldIsSecondary && _timelineScrubbingEnabled && _engine.IsActiveTargetVideoCapable();
                    _heldStartTick = now;
                    _longPressTriggered = false;

                    if (_heldIsSecondary || !_heldIsVideo)
                    {
                        var action = vkCode == Win32.VK_MEDIA_NEXT_TRACK
                            ? MediaActionKind.Next
                            : MediaActionKind.Previous;
                        bool sec = _heldIsSecondary;
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(action, sec));
                    }
                    else
                    {
                        uint threshold = (uint)_longPressThresholdMs;
                        Win32.SetTimer(_hwndHost, TIMER_LONG_PRESS, threshold, 0);
                    }
                }
                else if (_longPressTriggered && _heldIsVideo && !_heldIsSecondary && now - _heldStartTick >= 350)
                {
                    // Repeat seek smoothly while holding down on a video timeline
                    _heldStartTick = now;
                    var action = vkCode == Win32.VK_MEDIA_NEXT_TRACK
                        ? MediaActionKind.SeekForward
                        : MediaActionKind.SeekBackward;
                    _ = Task.Run(() => _engine.DispatchMediaActionAsync(action, secondary: false));
                }
                return true;
            }

            if (isUp && _heldMediaVk == vkCode)
            {
                Win32.KillTimer(_hwndHost, TIMER_LONG_PRESS);
                bool wasLong = _longPressTriggered;
                bool wasSecondary = _heldIsSecondary;
                bool wasVideo = _heldIsVideo;

                _heldMediaVk = 0;
                _longPressTriggered = false;

                if (!wasLong && !wasSecondary && wasVideo)
                {
                    if (_pendingTapVk == vkCode && now - _pendingTapTick <= DOUBLE_TAP_WINDOW_MS)
                    {
                        // Double-tap -> Timeline scrub
                        ClearPendingTap();
                        var seekAction = vkCode == Win32.VK_MEDIA_NEXT_TRACK
                            ? MediaActionKind.SeekForward
                            : MediaActionKind.SeekBackward;
                        _ = Task.Run(() => _engine.DispatchMediaActionAsync(seekAction, secondary: false));
                    }
                    else
                    {
                        // First tap -> Wait briefly to distinguish double-tap vs single-tap
                        _pendingTapVk = vkCode;
                        _pendingTapSecondary = false;
                        _pendingTapTick = now;
                        Win32.SetTimer(_hwndHost, TIMER_DOUBLE_TAP, DOUBLE_TAP_WINDOW_MS, 0);
                    }
                }
                return true;
            }
        }

        return false;
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        HotkeyModifiers mods = HotkeyModifiers.None;
        if (IsKeyDown(Win32.VK_CONTROL)) mods |= HotkeyModifiers.Ctrl;
        if (IsKeyDown(Win32.VK_MENU)) mods |= HotkeyModifiers.Alt;
        if (IsKeyDown(Win32.VK_SHIFT)) mods |= HotkeyModifiers.Shift;
        if (IsKeyDown(Win32.VK_LWIN) || IsKeyDown(Win32.VK_RWIN)) mods |= HotkeyModifiers.Win;
        return mods;
    }

    private static HotkeyModifiers GetModifiersForTransition(uint vkCode, bool isDown)
    {
        bool ctrl = (vkCode == Win32.VK_LCONTROL || vkCode == Win32.VK_CONTROL ? isDown : IsKeyDown(Win32.VK_LCONTROL)) ||
                    (vkCode == Win32.VK_RCONTROL ? isDown : IsKeyDown(Win32.VK_RCONTROL));
        bool alt = (vkCode == Win32.VK_LMENU || vkCode == Win32.VK_MENU ? isDown : IsKeyDown(Win32.VK_LMENU)) ||
                   (vkCode == Win32.VK_RMENU ? isDown : IsKeyDown(Win32.VK_RMENU));
        bool shift = (vkCode == Win32.VK_LSHIFT || vkCode == Win32.VK_SHIFT ? isDown : IsKeyDown(Win32.VK_LSHIFT)) ||
                     (vkCode == Win32.VK_RSHIFT ? isDown : IsKeyDown(Win32.VK_RSHIFT));
        bool win = (vkCode == Win32.VK_LWIN ? isDown : IsKeyDown(Win32.VK_LWIN)) ||
                   (vkCode == Win32.VK_RWIN ? isDown : IsKeyDown(Win32.VK_RWIN));

        HotkeyModifiers mods = HotkeyModifiers.None;
        if (ctrl) mods |= HotkeyModifiers.Ctrl;
        if (alt) mods |= HotkeyModifiers.Alt;
        if (shift) mods |= HotkeyModifiers.Shift;
        if (win) mods |= HotkeyModifiers.Win;
        return mods;
    }

    private static bool IsKeyDown(int vKey) => (Win32.GetAsyncKeyState(vKey) & 0x8000) != 0;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stateStore.StateChanged -= SyncCachedSettings;
        Win32.KillTimer(_hwndHost, TIMER_WATCHDOG);
        Win32.KillTimer(_hwndHost, TIMER_LONG_PRESS);
        Win32.KillTimer(_hwndHost, TIMER_DOUBLE_TAP);

        if (_hookHandle != 0)
        {
            Win32.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }
}
