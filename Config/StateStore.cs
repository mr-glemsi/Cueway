using System.Collections.Concurrent;
using System.Text.Json;
using Cueway.Input;
using Cueway.Localization;

namespace Cueway.Config;

internal enum GlobalHotkeySlot
{
    ToggleWindow = 0,
    ManualLock = 1,
    PlayPause = 3,
    PromotePlaying = 4,
    VolumeUp = 5,
    VolumeDown = 6,
    VolumeMute = 7,
    CycleAudioDevice = 8,
    SeekForward = 9,
    SeekBackward = 10,
    NextTrack = 11,
    PreviousTrack = 12
}

internal sealed class StateStore : IDisposable
{
    private const int DEFERRED_SAVE_DELAY_MS = 350;

    private readonly object _lock = new();
    private readonly object _diskWriteLock = new();
    private readonly string _filePath;
    private AppState _state;
    private volatile AppSettings _cachedSettingsSnapshot = new();
    private volatile Dictionary<string, int> _priorityIndexCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string DisplayName, string ExePath, long LastSeenTick)> _discoveredFastCache = new(StringComparer.OrdinalIgnoreCase);
    private volatile HashSet<string> _ignoredAppKeysCache = new(StringComparer.OrdinalIgnoreCase);
    private volatile Dictionary<string, int> _savedSiteVolumesCache = new(StringComparer.OrdinalIgnoreCase);
    private volatile HashSet<string> _gameBlacklistCache = new(StringComparer.OrdinalIgnoreCase);
    private System.Threading.Timer? _deferredSaveTimer;
    private bool _deferredSavePending;
    private bool _disposed;

    public event Action? StateChanged;

    public string FilePath => _filePath;

    public StateStore(string? configDirOverride = null)
    {
        string baseDir = !string.IsNullOrWhiteSpace(configDirOverride)
            ? configDirOverride
            : DistributionInfo.GetPersistentConfigDirectory();
        Directory.CreateDirectory(baseDir);
        _filePath = Path.Combine(baseDir, "cueway_state.json");

        if (!DistributionInfo.IsRustyFiles && string.IsNullOrWhiteSpace(configDirOverride) && !File.Exists(_filePath))
        {
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string legacyPath = Path.Combine(localApp, "WinMediaRouter", "mediarouter_state.json");
                if (File.Exists(legacyPath))
                {
                    File.Copy(legacyPath, _filePath, overwrite: false);
                }
            }
            catch
            {
                // Ignore legacy state migration errors and fall back to defaults
            }
        }

        _state = LoadInternal();
        bool sessionScanEnabled;
        lock (_lock)
        {
            RebuildCachesLocked();
            sessionScanEnabled = _state.Settings.EnableBrowserSessionScanning;
        }
        Media.BrowserSiteScanner.SetSessionScanningEnabled(sessionScanEnabled);
        Strings.SetLanguage(_state.Settings.Language);
        UI.Theme.SetCustomThemes(_state.Settings.CustomThemes);
        UI.Theme.SetTheme(_state.Settings.Theme);
        UI.Theme.SetUseWindowsAccent(_state.Settings.UseWindowsAccent);
    }

    private AppState LoadInternal()
    {
        bool fileExists = File.Exists(_filePath);
        bool parseFailed = false;
        if (fileExists)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    using var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var sr = new StreamReader(fs);
                    string json = sr.ReadToEnd();
                    var loaded = JsonSerializer.Deserialize(json, AppJsonContext.Default.AppState);
                    if (loaded != null)
                    {
                        loaded.Settings ??= new AppSettings();
                        loaded.PriorityApps ??= [];
                        loaded.Settings.GameBlacklistExes ??= [];
                        loaded.Settings.IgnoredApps ??= [];
                        loaded.Settings.SavedSiteVolumes ??= [];
                        loaded.Settings.CustomThemes ??= [];
                        NormalizeSettings(loaded.Settings);
                        foreach (var app in loaded.PriorityApps)
                        {
                            app.Hotkey = HotkeyHelper.Normalize(app.Hotkey);
                        }
                        return loaded;
                    }
                    parseFailed = true;
                    break;
                }
                catch (IOException) when (attempt < 3)
                {
                    Thread.Sleep(50);
                }
                catch (IOException)
                {
                    // File is temporarily locked (e.g. during instance swap); do NOT overwrite user settings on disk
                    var memFallback = new AppState();
                    NormalizeSettings(memFallback.Settings);
                    return memFallback;
                }
                catch
                {
                    parseFailed = true;
                    break;
                }
            }
        }

        if (parseFailed)
        {
            try
            {
                string backupPath = $"{_filePath}.corrupt";
                File.Copy(_filePath, backupPath, overwrite: true);
            }
            catch { }
        }

        var fresh = new AppState();
        fresh.Settings.LastSeenVersion = Startup.AppUpdateService.GetCurrentAppVersion();
        NormalizeSettings(fresh.Settings);
        WriteUtf8BytesToDisk(SerializeLockedForDisk(fresh));
        return fresh;
    }

    private static void NormalizeSettings(AppSettings s)
    {
        s.Language = Strings.NormalizeCode(s.Language);
        s.LastSeenVersion = (s.LastSeenVersion ?? string.Empty).Trim();
        s.CustomThemes ??= [];
        SanitizeCustomThemes(s.CustomThemes);
        UI.Theme.SetCustomThemes(s.CustomThemes);
        s.Theme = UI.Theme.NormalizeId(s.Theme);
        s.WindowMaterial = RustyFiles.RustyFilesLookResolver.NormalizeMaterialPreference(s.WindowMaterial);
        s.VolumeBarStyle = UI.Theme.NormalizeVolumeBarStyle(s.VolumeBarStyle);
        if (s.VolumeBarStyle != "custom")
        {
            s.VolumeBarFillHex = string.Empty;
            s.VolumeBarTrackHex = string.Empty;
            s.VolumeBarThumbHex = string.Empty;
        }
        else
        {
            s.VolumeBarFillHex = UI.Theme.NormalizeOptionalHex(s.VolumeBarFillHex);
            s.VolumeBarTrackHex = UI.Theme.NormalizeOptionalHex(s.VolumeBarTrackHex);
            s.VolumeBarThumbHex = UI.Theme.NormalizeOptionalHex(s.VolumeBarThumbHex);
        }
        UI.Theme.SetVolumeBarStyle(s.VolumeBarStyle, s.VolumeBarFillHex, s.VolumeBarTrackHex, s.VolumeBarThumbHex);
        UI.Theme.SetUseWindowsAccent(s.UseWindowsAccent);
        s.VolumeStepPercent = Math.Clamp(s.VolumeStepPercent, 1, 20);
        s.DuckVolumePercent = Math.Clamp(s.DuckVolumePercent, 5, 80);
        s.SeekSeconds = Math.Clamp(s.SeekSeconds, 1, 120);
        s.LongPressThresholdMs = Math.Clamp(s.LongPressThresholdMs, 150, 1500);
        s.HotkeyToggleWindow = HotkeyHelper.Normalize(s.HotkeyToggleWindow);
        s.HotkeyManualLock = HotkeyHelper.Normalize(s.HotkeyManualLock);
        s.HotkeyPlayPause = HotkeyHelper.Normalize(s.HotkeyPlayPause, allowAnySingleKey: true);
        s.HotkeyNextTrack = HotkeyHelper.Normalize(s.HotkeyNextTrack, allowAnySingleKey: true);
        s.HotkeyPreviousTrack = HotkeyHelper.Normalize(s.HotkeyPreviousTrack, allowAnySingleKey: true);
        s.HotkeyPromotePlaying = HotkeyHelper.Normalize(s.HotkeyPromotePlaying, allowAnySingleKey: true);
        s.HotkeySeekForward = HotkeyHelper.Normalize(s.HotkeySeekForward, allowAnySingleKey: true);
        s.HotkeySeekBackward = HotkeyHelper.Normalize(s.HotkeySeekBackward, allowAnySingleKey: true);
        s.HotkeyVolumeUp = HotkeyHelper.Normalize(s.HotkeyVolumeUp);
        s.HotkeyVolumeDown = HotkeyHelper.Normalize(s.HotkeyVolumeDown);
        s.HotkeyVolumeMute = HotkeyHelper.Normalize(s.HotkeyVolumeMute);
        s.HotkeyCycleAudioDevice = HotkeyHelper.Normalize(s.HotkeyCycleAudioDevice);
        s.IgnoredApps ??= [];
        SanitizeIgnoredApps(s.IgnoredApps);
        s.SavedSiteVolumes ??= [];
        SanitizeSavedSiteVolumes(s.SavedSiteVolumes);
        if (string.IsNullOrWhiteSpace(s.MpvPipeName))
            s.MpvPipeName = "mpvsocket";
    }

    private byte[]? SerializeLockedForDisk(AppState state)
    {
        _deferredSavePending = false;
        try
        {
            _deferredSaveTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        }
        catch (ObjectDisposedException)
        {
        }

        try
        {
            return JsonSerializer.SerializeToUtf8Bytes(state, AppJsonContext.Default.AppState);
        }
        catch
        {
            return null;
        }
    }

    private void WriteUtf8BytesToDisk(byte[]? utf8)
    {
        if (utf8 == null || utf8.Length == 0)
            return;

        lock (_diskWriteLock)
        {
            string tempPath = $"{_filePath}.{Environment.ProcessId}.tmp";
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(utf8, 0, utf8.Length);
                        fs.Flush(flushToDisk: true);
                    }
                    File.Move(tempPath, _filePath, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 3)
                {
                    Thread.Sleep(25);
                }
                catch
                {
                    break;
                }
            }
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
                // Ignore cleanup failure
            }
        }
    }

    private void ScheduleDeferredSaveLocked()
    {
        _deferredSavePending = true;
        if (_disposed)
            return;

        _deferredSaveTimer ??= new System.Threading.Timer(OnDeferredSaveTimer, null, Timeout.Infinite, Timeout.Infinite);
        try
        {
            _deferredSaveTimer.Change(DEFERRED_SAVE_DELAY_MS, Timeout.Infinite);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void OnDeferredSaveTimer(object? _) => FlushPendingSave();

    public void FlushPendingSave()
    {
        byte[]? utf8;
        lock (_lock)
        {
            if (!_deferredSavePending)
                return;
            utf8 = SerializeLockedForDisk(_state);
        }
        WriteUtf8BytesToDisk(utf8);
    }

    private void RebuildCachesLocked()
    {
        var s = _state.Settings;
        _cachedSettingsSnapshot = new AppSettings
        {
            Language = s.Language,
            Theme = s.Theme,
            UseWindowsAccent = s.UseWindowsAccent,
            FollowRustyFilesAppearance = s.FollowRustyFilesAppearance,
            WindowMaterial = s.WindowMaterial,
            VolumeBarStyle = s.VolumeBarStyle,
            VolumeBarFillHex = s.VolumeBarFillHex,
            VolumeBarTrackHex = s.VolumeBarTrackHex,
            VolumeBarThumbHex = s.VolumeBarThumbHex,
            StartMinimized = s.StartMinimized,
            MinimizeToTrayOnClose = s.MinimizeToTrayOnClose,
            AlwaysOnTop = s.AlwaysOnTop,
            AutoCheckUpdates = s.AutoCheckUpdates,
            LastSeenVersion = s.LastSeenVersion,
            StoreDesktopShortcutCreated = s.StoreDesktopShortcutCreated,
            MediaHookEnabled = s.MediaHookEnabled,
            TrayWheelVolumeEnabled = s.TrayWheelVolumeEnabled,
            VolumeStepPercent = s.VolumeStepPercent,
            OsdEnabled = s.OsdEnabled,
            AutoPauseEnabled = s.AutoPauseEnabled,
            AutoDuckingEnabled = s.AutoDuckingEnabled,
            MicDuckingEnabled = s.MicDuckingEnabled,
            DuckVolumePercent = s.DuckVolumePercent,
            RememberSiteVolumeEnabled = s.RememberSiteVolumeEnabled,
            EnableBrowserSessionScanning = s.EnableBrowserSessionScanning,
            SuppressBrowserOutputNotice = s.SuppressBrowserOutputNotice,
            ReducedAnimations = s.ReducedAnimations,
            HeadphoneGuardEnabled = s.HeadphoneGuardEnabled,
            GameFullscreenGuardEnabled = s.GameFullscreenGuardEnabled,
            TimelineScrubbingEnabled = s.TimelineScrubbingEnabled,
            SeekSeconds = s.SeekSeconds,
            LongPressThresholdMs = s.LongPressThresholdMs,
            HotkeyToggleWindow = s.HotkeyToggleWindow,
            HotkeyManualLock = s.HotkeyManualLock,
            HotkeyPlayPause = s.HotkeyPlayPause,
            HotkeyNextTrack = s.HotkeyNextTrack,
            HotkeyPreviousTrack = s.HotkeyPreviousTrack,
            HotkeyPromotePlaying = s.HotkeyPromotePlaying,
            HotkeySeekForward = s.HotkeySeekForward,
            HotkeySeekBackward = s.HotkeySeekBackward,
            HotkeyVolumeUp = s.HotkeyVolumeUp,
            HotkeyVolumeDown = s.HotkeyVolumeDown,
            HotkeyVolumeMute = s.HotkeyVolumeMute,
            HotkeyCycleAudioDevice = s.HotkeyCycleAudioDevice,
            MpvPipeName = s.MpvPipeName,
            GameBlacklistExes = [.. s.GameBlacklistExes],
            IgnoredApps = [.. s.IgnoredApps.Select(CloneIgnoredApp)],
            SavedSiteVolumes = [.. s.SavedSiteVolumes.Select(CloneSavedSiteVolume)],
            CustomThemes = [.. s.CustomThemes.Select(CloneCustomTheme)]
        };

        var savedVolMap = new Dictionary<string, int>(s.SavedSiteVolumes.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in s.SavedSiteVolumes)
        {
            if (!string.IsNullOrWhiteSpace(entry.AppKey))
                savedVolMap[entry.AppKey] = Math.Clamp(entry.VolumePercent, 1, 100);
        }
        _savedSiteVolumesCache = savedVolMap;

        var ignoredSet = new HashSet<string>(s.IgnoredApps.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in s.IgnoredApps)
        {
            if (!string.IsNullOrWhiteSpace(entry.AppKey))
                ignoredSet.Add(entry.AppKey);
        }
        _ignoredAppKeysCache = ignoredSet;

        var blacklistSet = new HashSet<string>(s.GameBlacklistExes.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var rawBlack in s.GameBlacklistExes)
        {
            if (string.IsNullOrWhiteSpace(rawBlack))
                continue;
            string norm = Path.GetFileNameWithoutExtension(rawBlack.Trim());
            if (!string.IsNullOrEmpty(norm))
                blacklistSet.Add(norm);
        }
        _gameBlacklistCache = blacklistSet;

        RebuildPriorityCachesLocked();
    }

    private void RebuildPriorityCachesLocked()
    {
        long nowTick = Environment.TickCount64;
        var prio = new Dictionary<string, int>(_state.PriorityApps.Count, StringComparer.OrdinalIgnoreCase);
        _discoveredFastCache.Clear();
        for (int i = 0; i < _state.PriorityApps.Count; i++)
        {
            var app = _state.PriorityApps[i];
            if (!prio.ContainsKey(app.AppKey))
                prio[app.AppKey] = i;
            _discoveredFastCache[app.AppKey] = (app.DisplayName, app.ExePath, nowTick);
        }
        _priorityIndexCache = prio;
    }

    public bool IsGameBlacklisted(string? normalizedProcessName)
        => !string.IsNullOrEmpty(normalizedProcessName) && _gameBlacklistCache.Contains(normalizedProcessName);

    public AppSettings GetSettingsSnapshot() => _cachedSettingsSnapshot;

    public List<DiscoveredApp> GetPriorityAppsSnapshot()
    {
        lock (_lock)
        {
            var list = new List<DiscoveredApp>(_state.PriorityApps.Count);
            foreach (var app in _state.PriorityApps)
            {
                list.Add(new DiscoveredApp
                {
                    AppKey = app.AppKey,
                    DisplayName = app.DisplayName,
                    ExePath = app.ExePath,
                    Hotkey = app.Hotkey,
                    LastSeenUtc = app.LastSeenUtc
                });
            }
            return list;
        }
    }

    public void UpdateSettings(Action<AppSettings> mutator)
    {
        bool sessionScanEnabled;
        lock (_lock)
        {
            mutator(_state.Settings);
            NormalizeSettings(_state.Settings);
            Strings.SetLanguage(_state.Settings.Language);
            UI.Theme.SetCustomThemes(_state.Settings.CustomThemes);
            UI.Theme.SetTheme(_state.Settings.Theme);
            UI.Theme.SetUseWindowsAccent(_state.Settings.UseWindowsAccent);
            RebuildCachesLocked();
            sessionScanEnabled = _state.Settings.EnableBrowserSessionScanning;
            ScheduleDeferredSaveLocked();
        }
        Media.BrowserSiteScanner.SetSessionScanningEnabled(sessionScanEnabled);
        StateChanged?.Invoke();
    }

    public void ResetSettingsToDefaults()
    {
        bool sessionScanEnabled;
        lock (_lock)
        {
            string currentLang = _state.Settings.Language;
            string currentTheme = _state.Settings.Theme;
            bool followRf = _state.Settings.FollowRustyFilesAppearance;
            var customThemes = _state.Settings.CustomThemes.Select(CloneCustomTheme).ToList();
            var ignoredApps = _state.Settings.IgnoredApps.Select(CloneIgnoredApp).ToList();
            var savedVols = _state.Settings.SavedSiteVolumes.Select(CloneSavedSiteVolume).ToList();
            _state.Settings = new AppSettings
            {
                Language = Strings.NormalizeCode(currentLang),
                FollowRustyFilesAppearance = followRf,
                LastSeenVersion = _state.Settings.LastSeenVersion,
                StoreDesktopShortcutCreated = _state.Settings.StoreDesktopShortcutCreated,
                CustomThemes = customThemes,
                IgnoredApps = ignoredApps,
                SavedSiteVolumes = savedVols,
                Theme = currentTheme
            };
            NormalizeSettings(_state.Settings);
            ClearDuplicateHotkeyLocked(_state.Settings.HotkeyToggleWindow, exceptGlobalSlot: GlobalHotkeySlot.ToggleWindow);
            ClearDuplicateHotkeyLocked(_state.Settings.HotkeyManualLock, exceptGlobalSlot: GlobalHotkeySlot.ManualLock);
            ClearDuplicateHotkeyLocked(_state.Settings.HotkeyPromotePlaying, exceptGlobalSlot: GlobalHotkeySlot.PromotePlaying);
            UI.Theme.SetCustomThemes(_state.Settings.CustomThemes);
            UI.Theme.SetTheme(_state.Settings.Theme);
            UI.Theme.SetUseWindowsAccent(_state.Settings.UseWindowsAccent);
            RebuildCachesLocked();
            sessionScanEnabled = _state.Settings.EnableBrowserSessionScanning;
            ScheduleDeferredSaveLocked();
        }
        Media.BrowserSiteScanner.SetSessionScanningEnabled(sessionScanEnabled);
        StateChanged?.Invoke();
    }

    public void ResetGlobalHotkeysToDefaults()
    {
        lock (_lock)
        {
            var s = _state.Settings;
            s.HotkeyToggleWindow = string.Empty;
            s.HotkeyManualLock = string.Empty;
            s.HotkeyPlayPause = string.Empty;
            s.HotkeyNextTrack = string.Empty;
            s.HotkeyPreviousTrack = string.Empty;
            s.HotkeyPromotePlaying = string.Empty;
            s.HotkeySeekForward = string.Empty;
            s.HotkeySeekBackward = string.Empty;
            s.HotkeyVolumeUp = string.Empty;
            s.HotkeyVolumeDown = string.Empty;
            s.HotkeyVolumeMute = string.Empty;
            s.HotkeyCycleAudioDevice = string.Empty;
            RebuildCachesLocked();
            ScheduleDeferredSaveLocked();
        }
        StateChanged?.Invoke();
    }

    public bool RecordDiscoveredApp(string appKey, string displayName, string exePath)
    {
        if (string.IsNullOrWhiteSpace(appKey) || IsAppIgnored(appKey))
            return false;

        if (_discoveredFastCache.TryGetValue(appKey, out var cached) &&
            (string.IsNullOrWhiteSpace(exePath) || string.Equals(cached.ExePath, exePath, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(displayName) || string.Equals(cached.DisplayName, displayName, StringComparison.Ordinal)) &&
            Environment.TickCount64 - cached.LastSeenTick < 60_000)
        {
            return false;
        }

        bool changed = false;
        lock (_lock)
        {
            var existing = _state.PriorityApps.Find(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(exePath) &&
                    !string.Equals(existing.ExePath, exePath, StringComparison.OrdinalIgnoreCase))
                {
                    existing.ExePath = exePath;
                    changed = true;
                }
                if (!string.IsNullOrWhiteSpace(displayName) &&
                    !string.Equals(existing.DisplayName, displayName, StringComparison.Ordinal))
                {
                    existing.DisplayName = displayName;
                    changed = true;
                }
                existing.LastSeenUtc = DateTimeOffset.UtcNow;
                if (changed)
                {
                    RebuildPriorityCachesLocked();
                    ScheduleDeferredSaveLocked();
                }
                else
                {
                    _discoveredFastCache[appKey] = (existing.DisplayName, existing.ExePath, Environment.TickCount64);
                }
            }
            else
            {
                _state.PriorityApps.Add(new DiscoveredApp
                {
                    AppKey = appKey,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? appKey : displayName,
                    ExePath = exePath,
                    LastSeenUtc = DateTimeOffset.UtcNow
                });
                RebuildPriorityCachesLocked();
                ScheduleDeferredSaveLocked();
                changed = true;
            }
        }

        if (changed)
            StateChanged?.Invoke();
        return changed;
    }

    public int GetPriorityIndex(string appKey)
        => _priorityIndexCache.TryGetValue(appKey, out int idx) ? idx : int.MaxValue;

    public bool MovePriorityApp(string appKey, int delta)
    {
        bool moved = false;
        lock (_lock)
        {
            int idx = _state.PriorityApps.FindIndex(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                int target = idx + delta;
                if (target >= 0 && target < _state.PriorityApps.Count && target != idx)
                {
                    var item = _state.PriorityApps[idx];
                    _state.PriorityApps.RemoveAt(idx);
                    _state.PriorityApps.Insert(target, item);
                    RebuildPriorityCachesLocked();
                    ScheduleDeferredSaveLocked();
                    moved = true;
                }
            }
        }
        if (moved)
            StateChanged?.Invoke();
        return moved;
    }

    public bool MovePriorityAppToTop(string appKey)
    {
        bool moved = false;
        lock (_lock)
        {
            int idx = _state.PriorityApps.FindIndex(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            if (idx > 0)
            {
                var item = _state.PriorityApps[idx];
                _state.PriorityApps.RemoveAt(idx);
                _state.PriorityApps.Insert(0, item);
                RebuildPriorityCachesLocked();
                ScheduleDeferredSaveLocked();
                moved = true;
            }
        }
        if (moved)
            StateChanged?.Invoke();
        return moved;
    }

    public bool MovePriorityAppRelativeTo(string appKey, string anchorAppKey, bool placeBefore)
    {
        if (string.IsNullOrWhiteSpace(appKey) ||
            string.IsNullOrWhiteSpace(anchorAppKey) ||
            string.Equals(appKey, anchorAppKey, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        bool moved = false;
        lock (_lock)
        {
            int srcIdx = _state.PriorityApps.FindIndex(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            int anchorIdx = _state.PriorityApps.FindIndex(a =>
                string.Equals(a.AppKey, anchorAppKey, StringComparison.OrdinalIgnoreCase));
            if (srcIdx >= 0 && anchorIdx >= 0)
            {
                var item = _state.PriorityApps[srcIdx];
                _state.PriorityApps.RemoveAt(srcIdx);
                int newAnchorIdx = _state.PriorityApps.FindIndex(a =>
                    string.Equals(a.AppKey, anchorAppKey, StringComparison.OrdinalIgnoreCase));
                int insertIdx = placeBefore ? newAnchorIdx : newAnchorIdx + 1;
                insertIdx = Math.Clamp(insertIdx, 0, _state.PriorityApps.Count);
                if (insertIdx == srcIdx)
                {
                    _state.PriorityApps.Insert(srcIdx, item);
                }
                else
                {
                    _state.PriorityApps.Insert(insertIdx, item);
                    RebuildPriorityCachesLocked();
                    ScheduleDeferredSaveLocked();
                    moved = true;
                }
            }
        }
        if (moved)
            StateChanged?.Invoke();
        return moved;
    }

    public bool SetGlobalHotkey(GlobalHotkeySlot slot, string hotkey)
    {
        string normalized = HotkeyHelper.Normalize(
            hotkey,
            allowAnySingleKey: slot is GlobalHotkeySlot.PlayPause or GlobalHotkeySlot.NextTrack or GlobalHotkeySlot.PreviousTrack or GlobalHotkeySlot.PromotePlaying or GlobalHotkeySlot.SeekForward or GlobalHotkeySlot.SeekBackward);
        lock (_lock)
        {
            ClearDuplicateHotkeyLocked(normalized, exceptGlobalSlot: slot);
            switch (slot)
            {
                case GlobalHotkeySlot.ToggleWindow:
                    _state.Settings.HotkeyToggleWindow = normalized;
                    break;
                case GlobalHotkeySlot.ManualLock:
                    _state.Settings.HotkeyManualLock = normalized;
                    break;
                case GlobalHotkeySlot.PlayPause:
                    _state.Settings.HotkeyPlayPause = normalized;
                    break;
                case GlobalHotkeySlot.NextTrack:
                    _state.Settings.HotkeyNextTrack = normalized;
                    break;
                case GlobalHotkeySlot.PreviousTrack:
                    _state.Settings.HotkeyPreviousTrack = normalized;
                    break;
                case GlobalHotkeySlot.PromotePlaying:
                    _state.Settings.HotkeyPromotePlaying = normalized;
                    break;
                case GlobalHotkeySlot.SeekForward:
                    _state.Settings.HotkeySeekForward = normalized;
                    break;
                case GlobalHotkeySlot.SeekBackward:
                    _state.Settings.HotkeySeekBackward = normalized;
                    break;
                case GlobalHotkeySlot.VolumeUp:
                    _state.Settings.HotkeyVolumeUp = normalized;
                    break;
                case GlobalHotkeySlot.VolumeDown:
                    _state.Settings.HotkeyVolumeDown = normalized;
                    break;
                case GlobalHotkeySlot.VolumeMute:
                    _state.Settings.HotkeyVolumeMute = normalized;
                    break;
                case GlobalHotkeySlot.CycleAudioDevice:
                    _state.Settings.HotkeyCycleAudioDevice = normalized;
                    break;
            }
            RebuildCachesLocked();
            ScheduleDeferredSaveLocked();
        }
        StateChanged?.Invoke();
        return true;
    }

    public bool SetPriorityAppHotkey(string appKey, string hotkey)
    {
        if (string.IsNullOrWhiteSpace(appKey))
            return false;

        string normalized = HotkeyHelper.Normalize(hotkey);
        bool updated = false;
        lock (_lock)
        {
            var app = _state.PriorityApps.Find(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            if (app != null)
            {
                ClearDuplicateHotkeyLocked(normalized, exceptAppKey: appKey);
                app.Hotkey = normalized;
                RebuildCachesLocked();
                ScheduleDeferredSaveLocked();
                updated = true;
            }
        }
        if (updated)
            StateChanged?.Invoke();
        return updated;
    }

    public (string DisplayName, string ExePath)? GetPriorityAppInfo(string appKey)
    {
        lock (_lock)
        {
            var app = _state.PriorityApps.Find(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            return app != null ? (app.DisplayName, app.ExePath) : null;
        }
    }

    private void ClearDuplicateHotkeyLocked(
        string normalizedHotkey,
        GlobalHotkeySlot? exceptGlobalSlot = null,
        string? exceptAppKey = null)
    {
        if (string.IsNullOrEmpty(normalizedHotkey))
            return;

        if (exceptGlobalSlot != GlobalHotkeySlot.ToggleWindow &&
            string.Equals(_state.Settings.HotkeyToggleWindow, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyToggleWindow = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.ManualLock &&
            string.Equals(_state.Settings.HotkeyManualLock, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyManualLock = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.PlayPause &&
            string.Equals(_state.Settings.HotkeyPlayPause, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyPlayPause = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.NextTrack &&
            string.Equals(_state.Settings.HotkeyNextTrack, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyNextTrack = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.PreviousTrack &&
            string.Equals(_state.Settings.HotkeyPreviousTrack, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyPreviousTrack = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.PromotePlaying &&
            string.Equals(_state.Settings.HotkeyPromotePlaying, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyPromotePlaying = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.SeekForward &&
            string.Equals(_state.Settings.HotkeySeekForward, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeySeekForward = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.SeekBackward &&
            string.Equals(_state.Settings.HotkeySeekBackward, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeySeekBackward = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.VolumeUp &&
            string.Equals(_state.Settings.HotkeyVolumeUp, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyVolumeUp = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.VolumeDown &&
            string.Equals(_state.Settings.HotkeyVolumeDown, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyVolumeDown = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.VolumeMute &&
            string.Equals(_state.Settings.HotkeyVolumeMute, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyVolumeMute = string.Empty;

        if (exceptGlobalSlot != GlobalHotkeySlot.CycleAudioDevice &&
            string.Equals(_state.Settings.HotkeyCycleAudioDevice, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
            _state.Settings.HotkeyCycleAudioDevice = string.Empty;

        foreach (var other in _state.PriorityApps)
        {
            if (exceptAppKey != null &&
                string.Equals(other.AppKey, exceptAppKey, StringComparison.OrdinalIgnoreCase))
                continue;

            if (string.Equals(other.Hotkey, normalizedHotkey, StringComparison.OrdinalIgnoreCase))
                other.Hotkey = string.Empty;
        }
    }

    public bool RemovePriorityApp(string appKey)
    {
        bool removed = false;
        lock (_lock)
        {
            int count = _state.PriorityApps.RemoveAll(a =>
                string.Equals(a.AppKey, appKey, StringComparison.OrdinalIgnoreCase));
            if (count > 0)
            {
                RebuildPriorityCachesLocked();
                ScheduleDeferredSaveLocked();
                removed = true;
            }
        }
        if (removed)
            StateChanged?.Invoke();
        return removed;
    }

    public void ClearPriorityHistory()
    {
        lock (_lock)
        {
            if (_state.PriorityApps.Count == 0)
                return;
            _state.PriorityApps.Clear();
            RebuildPriorityCachesLocked();
            ScheduleDeferredSaveLocked();
        }
        StateChanged?.Invoke();
    }

    public CustomThemePreset SaveCustomTheme(
        string? existingId,
        string name,
        uint bgRgb,
        uint cardRgb,
        uint accentRgb,
        bool activate = true,
        uint? borderRgb = null,
        uint? cardElevatedRgb = null,
        uint? sliderFillRgb = null,
        uint? sliderTrackRgb = null,
        uint? sliderThumbRgb = null)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? Strings.ThemeDefaultCustomName : name.Trim();
        if (cleanName.Length > 28)
            cleanName = cleanName[..28].Trim();
        if (string.IsNullOrWhiteSpace(cleanName))
            cleanName = Strings.ThemeDefaultCustomName;

        string bgHex = UI.Theme.FormatHex(bgRgb);
        string cardHex = UI.Theme.FormatHex(cardRgb);
        string accentHex = UI.Theme.FormatHex(accentRgb);
        string borderHex = borderRgb.HasValue ? UI.Theme.FormatHex(borderRgb.Value) : string.Empty;
        string cardElevatedHex = cardElevatedRgb.HasValue ? UI.Theme.FormatHex(cardElevatedRgb.Value) : string.Empty;
        string sliderFillHex = sliderFillRgb.HasValue ? UI.Theme.FormatHex(sliderFillRgb.Value) : string.Empty;
        string sliderTrackHex = sliderTrackRgb.HasValue ? UI.Theme.FormatHex(sliderTrackRgb.Value) : string.Empty;
        string sliderThumbHex = sliderThumbRgb.HasValue ? UI.Theme.FormatHex(sliderThumbRgb.Value) : string.Empty;

        CustomThemePreset saved;
        lock (_lock)
        {
            _state.Settings.CustomThemes ??= [];
            CustomThemePreset? target = null;
            if (!string.IsNullOrWhiteSpace(existingId))
            {
                target = _state.Settings.CustomThemes.Find(c =>
                    string.Equals(c.Id, existingId, StringComparison.OrdinalIgnoreCase));
            }

            if (target != null)
            {
                target.Name = cleanName;
                target.BgHex = bgHex;
                target.CardHex = cardHex;
                target.AccentHex = accentHex;
                target.BorderHex = borderHex;
                target.CardElevatedHex = cardElevatedHex;
                target.SliderFillHex = sliderFillHex;
                target.SliderTrackHex = sliderTrackHex;
                target.SliderThumbHex = sliderThumbHex;
                saved = CloneCustomTheme(target);
            }
            else
            {
                string id = $"custom:{Guid.NewGuid().ToString("N")[..8]}";
                var entry = new CustomThemePreset
                {
                    Id = id,
                    Name = cleanName,
                    BgHex = bgHex,
                    CardHex = cardHex,
                    AccentHex = accentHex,
                    BorderHex = borderHex,
                    CardElevatedHex = cardElevatedHex,
                    SliderFillHex = sliderFillHex,
                    SliderTrackHex = sliderTrackHex,
                    SliderThumbHex = sliderThumbHex
                };
                if (_state.Settings.CustomThemes.Count >= 20)
                    _state.Settings.CustomThemes.RemoveAt(0);
                _state.Settings.CustomThemes.Add(entry);
                saved = CloneCustomTheme(entry);
            }

            if (activate)
            {
                _state.Settings.Theme = saved.Id;
                if (string.Equals(_state.Settings.VolumeBarStyle, "custom", StringComparison.OrdinalIgnoreCase))
                {
                    _state.Settings.VolumeBarStyle = "accent";
                    _state.Settings.VolumeBarFillHex = string.Empty;
                    _state.Settings.VolumeBarTrackHex = string.Empty;
                    _state.Settings.VolumeBarThumbHex = string.Empty;
                }
            }

            NormalizeSettings(_state.Settings);
            UI.Theme.SetCustomThemes(_state.Settings.CustomThemes);
            UI.Theme.SetTheme(_state.Settings.Theme);
            RebuildCachesLocked();
            ScheduleDeferredSaveLocked();
        }

        StateChanged?.Invoke();
        return saved;
    }

    public bool DeleteCustomTheme(string themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId))
            return false;

        bool deleted = false;
        lock (_lock)
        {
            _state.Settings.CustomThemes ??= [];
            int count = _state.Settings.CustomThemes.RemoveAll(c =>
                string.Equals(c.Id, themeId, StringComparison.OrdinalIgnoreCase));
            if (count > 0)
            {
                deleted = true;
                if (string.Equals(_state.Settings.Theme, themeId, StringComparison.OrdinalIgnoreCase))
                    _state.Settings.Theme = "dark";

                NormalizeSettings(_state.Settings);
                UI.Theme.SetCustomThemes(_state.Settings.CustomThemes);
                UI.Theme.SetTheme(_state.Settings.Theme);
                RebuildCachesLocked();
                ScheduleDeferredSaveLocked();
            }
        }

        if (deleted)
            StateChanged?.Invoke();
        return deleted;
    }

    public bool IsAppIgnored(string? appKey)
        => !string.IsNullOrWhiteSpace(appKey) && _ignoredAppKeysCache.Contains(appKey);

    public bool IgnoreApp(string appKey, string displayName, string exePath)
    {
        if (string.IsNullOrWhiteSpace(appKey))
            return false;

        string cleanKey = appKey.Trim();
        bool changed = false;
        lock (_lock)
        {
            _state.Settings.IgnoredApps ??= [];
            bool exists = _state.Settings.IgnoredApps.Exists(e =>
                string.Equals(e.AppKey, cleanKey, StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                _state.Settings.IgnoredApps.Add(new IgnoredAppEntry
                {
                    AppKey = cleanKey,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? cleanKey : displayName.Trim(),
                    ExePath = exePath ?? string.Empty
                });
                changed = true;
            }

            if (_state.PriorityApps.RemoveAll(a =>
                    string.Equals(a.AppKey, cleanKey, StringComparison.OrdinalIgnoreCase)) > 0)
            {
                changed = true;
            }

            if (changed)
            {
                RebuildCachesLocked();
                ScheduleDeferredSaveLocked();
            }
        }

        if (changed)
            StateChanged?.Invoke();
        return changed;
    }

    public bool UnignoreApp(string appKey)
    {
        if (string.IsNullOrWhiteSpace(appKey))
            return false;

        bool removed = false;
        lock (_lock)
        {
            _state.Settings.IgnoredApps ??= [];
            if (_state.Settings.IgnoredApps.RemoveAll(e =>
                    string.Equals(e.AppKey, appKey.Trim(), StringComparison.OrdinalIgnoreCase)) > 0)
            {
                removed = true;
                RebuildCachesLocked();
                ScheduleDeferredSaveLocked();
            }
        }

        if (removed)
            StateChanged?.Invoke();
        return removed;
    }

    private static IgnoredAppEntry CloneIgnoredApp(IgnoredAppEntry src) => new()
    {
        AppKey = src.AppKey,
        DisplayName = src.DisplayName,
        ExePath = src.ExePath
    };

    public bool TryGetSavedSiteVolume(string? appKey, out int volumePercent)
    {
        if (string.IsNullOrWhiteSpace(appKey))
        {
            volumePercent = 100;
            return false;
        }
        return _savedSiteVolumesCache.TryGetValue(appKey.Trim(), out volumePercent);
    }

    public void SaveSiteVolume(string appKey, string displayName, int volumePercent)
    {
        if (string.IsNullOrWhiteSpace(appKey))
            return;

        string cleanKey = appKey.Trim();
        int clamped = Math.Clamp(volumePercent, 1, 100);
        if (_savedSiteVolumesCache.TryGetValue(cleanKey, out int cachedVol) && cachedVol == clamped)
            return;

        bool countChanged = false;
        lock (_lock)
        {
            _state.Settings.SavedSiteVolumes ??= [];
            int prevCount = _state.Settings.SavedSiteVolumes.Count;
            var existing = _state.Settings.SavedSiteVolumes.Find(e =>
                string.Equals(e.AppKey, cleanKey, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (existing.VolumePercent == clamped)
                    return;
                existing.VolumePercent = clamped;
                if (!string.IsNullOrWhiteSpace(displayName))
                    existing.DisplayName = displayName.Trim();
            }
            else
            {
                if (_state.Settings.SavedSiteVolumes.Count >= 100)
                    _state.Settings.SavedSiteVolumes.RemoveAt(0);
                _state.Settings.SavedSiteVolumes.Add(new SavedSiteVolumeEntry
                {
                    AppKey = cleanKey,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? cleanKey : displayName.Trim(),
                    VolumePercent = clamped
                });
            }

            countChanged = _state.Settings.SavedSiteVolumes.Count != prevCount;
            var nextMap = new Dictionary<string, int>(_state.Settings.SavedSiteVolumes.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in _state.Settings.SavedSiteVolumes)
            {
                if (!string.IsNullOrWhiteSpace(entry.AppKey))
                    nextMap[entry.AppKey] = Math.Clamp(entry.VolumePercent, 1, 100);
            }
            _savedSiteVolumesCache = nextMap;

            if (countChanged)
                RebuildCachesLocked();
            ScheduleDeferredSaveLocked();
        }

        if (countChanged)
            StateChanged?.Invoke();
    }

    public void ClearSavedSiteVolumes()
    {
        bool hadAny;
        lock (_lock)
        {
            _state.Settings.SavedSiteVolumes ??= [];
            hadAny = _state.Settings.SavedSiteVolumes.Count > 0;
            if (!hadAny)
                return;
            _state.Settings.SavedSiteVolumes.Clear();
            RebuildCachesLocked();
            ScheduleDeferredSaveLocked();
        }
        StateChanged?.Invoke();
    }

    private static SavedSiteVolumeEntry CloneSavedSiteVolume(SavedSiteVolumeEntry src) => new()
    {
        AppKey = src.AppKey,
        DisplayName = src.DisplayName,
        VolumePercent = src.VolumePercent
    };

    private static void SanitizeSavedSiteVolumes(List<SavedSiteVolumeEntry> list)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var item = list[i];
            if (item == null || string.IsNullOrWhiteSpace(item.AppKey))
            {
                list.RemoveAt(i);
                continue;
            }
            item.AppKey = item.AppKey.Trim();
            if (!seen.Add(item.AppKey))
            {
                list.RemoveAt(i);
                continue;
            }
            item.DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.AppKey : item.DisplayName.Trim();
            item.VolumePercent = Math.Clamp(item.VolumePercent, 1, 100);
        }
        if (list.Count > 100)
            list.RemoveRange(0, list.Count - 100);
    }

    private static void SanitizeIgnoredApps(List<IgnoredAppEntry> list)
    {
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var item = list[i];
            if (item == null || string.IsNullOrWhiteSpace(item.AppKey))
            {
                list.RemoveAt(i);
                continue;
            }
            item.AppKey = item.AppKey.Trim();
            if (!seenKeys.Add(item.AppKey))
            {
                list.RemoveAt(i);
                continue;
            }
            item.DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.AppKey : item.DisplayName.Trim();
            item.ExePath ??= string.Empty;
        }
    }

    private static CustomThemePreset CloneCustomTheme(CustomThemePreset src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        BgHex = src.BgHex,
        CardHex = src.CardHex,
        AccentHex = src.AccentHex,
        BorderHex = src.BorderHex,
        CardElevatedHex = src.CardElevatedHex,
        SliderFillHex = src.SliderFillHex,
        SliderTrackHex = src.SliderTrackHex,
        SliderThumbHex = src.SliderThumbHex
    };

    private static void SanitizeCustomThemes(List<CustomThemePreset> list)
    {
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var item = list[i];
            if (item == null || string.IsNullOrWhiteSpace(item.Id))
            {
                list.RemoveAt(i);
                continue;
            }
            string id = item.Id.Trim();
            if (!id.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                id = "custom:" + id;
            if (!seenIds.Add(id))
            {
                list.RemoveAt(i);
                continue;
            }
            item.Id = id;
            string name = string.IsNullOrWhiteSpace(item.Name) ? "Custom" : item.Name.Trim();
            item.Name = name.Length > 28 ? name[..28].Trim() : name;
            uint bg = UI.Theme.TryParseHex(item.BgHex, out uint b) ? b : 0x13161Fu;
            uint card = UI.Theme.TryParseHex(item.CardHex, out uint c) ? c : UI.Theme.SuggestCardColor(bg);
            uint accent = UI.Theme.TryParseHex(item.AccentHex, out uint a) ? a : 0x6366F1u;
            item.BgHex = UI.Theme.FormatHex(bg);
            item.CardHex = UI.Theme.FormatHex(card);
            item.AccentHex = UI.Theme.FormatHex(accent);
            item.BorderHex = UI.Theme.NormalizeOptionalHex(item.BorderHex);
            item.CardElevatedHex = UI.Theme.NormalizeOptionalHex(item.CardElevatedHex);
            item.SliderFillHex = UI.Theme.NormalizeOptionalHex(item.SliderFillHex);
            item.SliderTrackHex = UI.Theme.NormalizeOptionalHex(item.SliderTrackHex);
            item.SliderThumbHex = UI.Theme.NormalizeOptionalHex(item.SliderThumbHex);
        }
        if (list.Count > 20)
            list.RemoveRange(0, list.Count - 20);
    }

    public void Dispose()
    {
        byte[]? utf8 = null;
        lock (_lock)
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_deferredSavePending)
                utf8 = SerializeLockedForDisk(_state);
            _deferredSaveTimer?.Dispose();
            _deferredSaveTimer = null;
        }
        WriteUtf8BytesToDisk(utf8);
    }
}
