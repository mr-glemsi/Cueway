using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media;
using Windows.Media.Control;
using Cueway.Audio;
using Cueway.Config;
using Cueway.Interop;

namespace Cueway.Media;

internal sealed class MediaSessionManager : IDisposable
{
    private const int PassiveRefreshDebounceMs = 25;

    private readonly StateStore _stateStore;
    private readonly CoreAudioService _audioService;
    private readonly BrowserBridgeServer _bridgeServer;
    private readonly MpvIpcClient _mpvClient = new();
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly SemaphoreSlim _smtcInitLock = new(1, 1);
    private readonly object _debounceLock = new();
    private readonly System.Threading.Timer _debounceTimer;
    private int _refreshPending;

    private readonly object _sessionsLock = new();
    private GlobalSystemMediaTransportControlsSessionManager? _smtcManager;
    private long _lastSmtcRetryTick;
    private readonly Dictionary<string, (int Length, ulong H1, ulong H2)> _lastSentSiteIcons = new(StringComparer.OrdinalIgnoreCase);
    private sealed class PendingDesktopVolume
    {
        public int[] Pids = [];
        public float Level;
        public long Version;
        public bool WorkerRunning;
    }
    private readonly Dictionary<string, PendingDesktopVolume> _pendingDesktopVolumes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GlobalSystemMediaTransportControlsSession> _smtcSessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string ConnectionId, int TabId)> _bridgeTargets = new(StringComparer.Ordinal);
    private sealed class PendingPlaybackCommand
    {
        public bool DesiredPlaying;
        public long Version;
        public bool WorkerRunning;
    }

    private readonly Dictionary<string, (bool ExpectedPlaying, long MinHoldUntilTick, long MaxUntilTick)> _optimisticPlayback = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PendingPlaybackCommand> _pendingPlayback = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (float Volume, bool IsMuted, long UntilTick)> _optimisticVolume = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long BaseTimelineTicks, long TargetTicks, long RecordedTick, long UntilTick)> _optimisticSeekPos = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _audioLastPeakTick = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _audioLastHeardTick = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _userAttenuatedAudioGroups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (MediaSessionInfo Info, long LastSeenTick)> _recentSmtcBrowserTabs = new(StringComparer.OrdinalIgnoreCase);
    private List<MediaSessionInfo> _currentSessions = [];
    private long _postCommandRefreshSeq;
    private long _sessionsChangeVersion;
    private int _lastSessionScanningEnabled;
    private bool _disposed;

    public long SessionsChangeVersion => Volatile.Read(ref _sessionsChangeVersion);
    public event Action? SessionsUpdated;
    public event Action<string, string>? SiteIconReceived;

    private static readonly HashSet<string> KnownVideoExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "mpv", "mpvnet", "vlc", "stremio", "stremio-shell-ng", "stremio-desktop",
        "mpc-hc64", "mpc-hc", "mpc-be64", "mpc-be",
        "potplayer", "potplayermini64", "potplayermini",
        "kmplayer", "kodi", "jellyfinmediaplayer", "plex", "plexhtpc",
        "smplayer", "gom", "gom64", "bsplayer", "wmplayer"
    };

    public MediaSessionManager(StateStore stateStore, CoreAudioService audioService, BrowserBridgeServer bridgeServer)
    {
        _stateStore = stateStore;
        _audioService = audioService;
        _bridgeServer = bridgeServer;
        bool initialScanEnabled = _stateStore.GetSettingsSnapshot().EnableBrowserSessionScanning;
        _lastSessionScanningEnabled = initialScanEnabled ? 1 : 0;
        BrowserSiteScanner.SetSessionScanningEnabled(initialScanEnabled);
        _debounceTimer = new System.Threading.Timer(OnDebounceTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);
        _bridgeServer.SessionsChanged += OnBridgeSessionsChanged;
        _stateStore.StateChanged += OnStateStoreChanged;
    }

    private void OnStateStoreChanged()
    {
        if (_disposed) return;
        int desired = _stateStore.GetSettingsSnapshot().EnableBrowserSessionScanning ? 1 : 0;
        if (Interlocked.Exchange(ref _lastSessionScanningEnabled, desired) == desired)
            return;

        bool enabled = desired != 0;
        BrowserSiteScanner.SetSessionScanningEnabled(enabled);

        if (!enabled)
        {
            lock (_sessionsLock)
            {
                if (_recentSmtcBrowserTabs.Count > 0)
                {
                    List<string>? toRemove = null;
                    foreach (var kv in _recentSmtcBrowserTabs)
                    {
                        if (kv.Value.Info.ResolvedViaSessionScan)
                            (toRemove ??= []).Add(kv.Key);
                    }
                    if (toRemove != null)
                    {
                        foreach (string k in toRemove)
                            _recentSmtcBrowserTabs.Remove(k);
                    }
                }
            }
        }

        _ = RefreshAsync();
    }

    private void OnDebounceTimerElapsed(object? state)
    {
        if (!_disposed)
            _ = RefreshAsync();
    }

    private void RequestDebouncedRefresh()
    {
        if (_disposed) return;
        lock (_debounceLock)
        {
            if (_disposed) return;
            try
            {
                _debounceTimer.Change(PassiveRefreshDebounceMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException) { }
        }
    }

    private void CancelDebouncedRefresh()
    {
        lock (_debounceLock)
        {
            if (_disposed) return;
            try
            {
                _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);
            }
            catch (ObjectDisposedException) { }
        }
    }

    private void OnBridgeSessionsChanged() => RequestDebouncedRefresh();

    public async Task InitializeAsync()
    {
        await TryEnsureSmtcManagerAsync().ConfigureAwait(false);
        await RefreshAsync();
    }

    private async Task TryEnsureSmtcManagerAsync()
    {
        if (_disposed || _smtcManager != null)
            return;

        bool acquired;
        try
        {
            acquired = await _smtcInitLock.WaitAsync(0).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return;
        }
        if (!acquired)
            return;

        try
        {
            if (_disposed || _smtcManager != null)
                return;

            long now = Environment.TickCount64;
            long prev = Interlocked.Read(ref _lastSmtcRetryTick);
            if (prev != 0 && now - prev < 3000)
                return;
            Interlocked.Exchange(ref _lastSmtcRetryTick, now);

            var mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().ConfigureAwait(false);
            if (mgr != null && !_disposed && _smtcManager == null)
            {
                mgr.SessionsChanged += OnSmtcSessionsChanged;
                mgr.CurrentSessionChanged += OnSmtcCurrentSessionChanged;
                _smtcManager = mgr;
            }
        }
        catch
        {
            // SMTC may fail transiently at early boot or session transition; will retry cleanly
        }
        finally
        {
            try { _smtcInitLock.Release(); }
            catch (ObjectDisposedException) { }
        }
    }

    private void OnSmtcSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        => RequestDebouncedRefresh();

    private void OnSmtcCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        => RequestDebouncedRefresh();

    public List<MediaSessionInfo> GetSessionsSnapshot()
    {
        lock (_sessionsLock)
        {
            return [.. _currentSessions];
        }
    }

    public async Task RefreshAsync()
    {
        if (_disposed) return;
        CancelDebouncedRefresh();

        bool acquired;
        try
        {
            acquired = await _refreshLock.WaitAsync(0).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        if (!acquired)
        {
            Interlocked.Exchange(ref _refreshPending, 1);
            return;
        }

        await Task.Run(async () =>
        {
            bool holdsLock = true;
            try
            {
                do
                {
                    Interlocked.Exchange(ref _refreshPending, 0);
                    try
                    {
                        await RefreshCoreAsync().ConfigureAwait(false);
                    }
                    catch when (_disposed)
                    {
                        break;
                    }
                    finally
                    {
                        if (holdsLock)
                        {
                            try { _refreshLock.Release(); }
                            catch (ObjectDisposedException) { }
                            holdsLock = false;
                        }
                    }

                    if (_disposed || Interlocked.Exchange(ref _refreshPending, 0) != 1)
                        break;

                    try
                    {
                        holdsLock = await _refreshLock.WaitAsync(0).ConfigureAwait(false);
                    }
                    catch (ObjectDisposedException)
                    {
                        holdsLock = false;
                    }
                }
                while (holdsLock);
            }
            finally
            {
                if (holdsLock)
                {
                    try { _refreshLock.Release(); }
                    catch (ObjectDisposedException) { }
                }
            }
        }).ConfigureAwait(false);
    }

    private static bool IsSmtcCoveredByBridge(
        IReadOnlyList<MediaSessionInfo> bSessions,
        string? siteKey,
        string title,
        string artist,
        bool isPlaying,
        bool bridgeConnectedForBrowser)
    {
        if (bridgeConnectedForBrowser && !isPlaying)
            return true;

        foreach (var b in bSessions)
        {
            if (!string.IsNullOrEmpty(siteKey) &&
                string.Equals(b.SiteKey, siteKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(title) &&
                !string.IsNullOrWhiteSpace(b.Title) &&
                (b.Title.Contains(title, StringComparison.OrdinalIgnoreCase) ||
                 title.Contains(b.Title, StringComparison.OrdinalIgnoreCase) ||
                 HasStrongTitleOverlap(title, b.Title)))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(artist) &&
                !string.IsNullOrWhiteSpace(b.Artist) &&
                (b.Artist.Equals(artist, StringComparison.OrdinalIgnoreCase) ||
                 b.Artist.Contains(artist, StringComparison.OrdinalIgnoreCase) ||
                 artist.Contains(b.Artist, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        if (string.IsNullOrEmpty(siteKey))
        {
            if (!isPlaying || string.IsNullOrWhiteSpace(title))
                return true;

            if (bridgeConnectedForBrowser)
            {
                foreach (var b in bSessions)
                {
                    if (b.IsPlaying)
                        return true;
                }
            }
        }

        return false;
    }

    private static bool HasStrongTitleOverlap(string? a, string? b)
    {
        var setA = TokenizeTitleWords(a);
        if (setA.Count < 2)
            return false;

        var setB = TokenizeTitleWords(b);
        if (setB.Count < 2)
            return false;

        int shared = 0;
        foreach (string w in setA)
        {
            if (setB.Contains(w))
                shared++;
        }

        return shared >= 3 || shared * 2 >= Math.Min(setA.Count, setB.Count);
    }

    private static HashSet<string> TokenizeTitleWords(string? text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
            return set;

        int start = -1;
        for (int i = 0; i <= text.Length; i++)
        {
            bool isWordChar = i < text.Length && char.IsLetterOrDigit(text[i]);
            if (isWordChar)
            {
                if (start < 0) start = i;
            }
            else if (start >= 0)
            {
                int len = i - start;
                if (len >= 3)
                    set.Add(text.Substring(start, len));
                start = -1;
            }
        }

        return set;
    }

    private async Task RefreshCoreAsync()
    {
        if (_disposed) return;
        {
            if (_smtcManager == null)
                await TryEnsureSmtcManagerAsync().ConfigureAwait(false);

            var settings = _stateStore.GetSettingsSnapshot();
            bool sessionScanEnabledAtStart = settings.EnableBrowserSessionScanning;
            long sessionScanGenAtStart = BrowserSiteScanner.SessionScanGeneration;
            var audioByPid = _audioService.GetAudioStatesByPid();
            var bridgeTabs = _bridgeServer.GetAllTabsSnapshot();

            IReadOnlyList<GlobalSystemMediaTransportControlsSession>? rawSmtcSessions = null;
            if (_smtcManager != null)
            {
                try
                {
                    rawSmtcSessions = _smtcManager.GetSessions();
                }
                catch (COMException)
                {
                    var oldMgr = _smtcManager;
                    _smtcManager = null;
                    if (oldMgr != null)
                    {
                        try
                        {
                            oldMgr.SessionsChanged -= OnSmtcSessionsChanged;
                            oldMgr.CurrentSessionChanged -= OnSmtcCurrentSessionChanged;
                        }
                        catch { }
                    }
                    rawSmtcSessions = [];
                }
                catch
                {
                    rawSmtcSessions = [];
                }
            }

            bool audioOnlyHarmlessIdle = audioByPid.Count == 0;
            if (!audioOnlyHarmlessIdle &&
                bridgeTabs.Count == 0 &&
                (rawSmtcSessions == null || rawSmtcSessions.Count == 0))
            {
                bool hasTrackingOrCurrent;
                lock (_sessionsLock)
                {
                    hasTrackingOrCurrent = _currentSessions.Count > 0 ||
                                           _recentSmtcBrowserTabs.Count > 0 ||
                                           _audioLastPeakTick.Count > 0 ||
                                           _audioLastHeardTick.Count > 0 ||
                                           _userAttenuatedAudioGroups.Count > 0;
                }
                if (!hasTrackingOrCurrent)
                {
                    bool allInactiveNonMedia = true;
                    foreach (var kv in audioByPid)
                    {
                        var st = kv.Value;
                        if (st.HasActiveSession || st.IsMuted || st.Volume <= 0.005f)
                        {
                            allInactiveNonMedia = false;
                            break;
                        }
                        string? pName = ProcessResolver.TryGetCachedProcessName((int)kv.Key);
                        if (string.IsNullOrEmpty(pName))
                        {
                            string? path = Win32.TryGetProcessImagePath(kv.Key);
                            pName = string.IsNullOrEmpty(path) ? null : Path.GetFileNameWithoutExtension(path);
                        }
                        if (string.IsNullOrEmpty(pName) || ProcessResolver.IsKnownMediaAudioProcess(pName))
                        {
                            allInactiveNonMedia = false;
                            break;
                        }
                    }
                    audioOnlyHarmlessIdle = allInactiveNonMedia;
                }
            }

            if (audioOnlyHarmlessIdle &&
                bridgeTabs.Count == 0 &&
                (rawSmtcSessions == null || rawSmtcSessions.Count == 0))
            {
                bool hasRetainedTabs;
                lock (_sessionsLock)
                    hasRetainedTabs = _recentSmtcBrowserTabs.Count > 0;

                bool mpvMayHavePipe = (ProcessResolver.IsAnyCachedProcessNamed("mpv", "mpvnet") ?? true) &&
                                      MpvIpcClient.IsPipeAvailable(settings.MpvPipeName);

                if (!hasRetainedTabs && !mpvMayHavePipe)
                {
                    bool needNotify = false;
                    lock (_sessionsLock)
                    {
                        if (_currentSessions.Count > 0 || _smtcSessions.Count > 0 || _bridgeTargets.Count > 0)
                        {
                            if (_currentSessions.Count > 0)
                                Interlocked.Increment(ref _sessionsChangeVersion);
                            _smtcSessions.Clear();
                            _bridgeTargets.Clear();
                            _currentSessions = [];
                            needNotify = true;
                        }
                        PruneExpiredOptimistic(_optimisticPlayback);
                        PruneExpiredOptimistic(_optimisticVolume);
                        PruneExpiredSeekPos();
                    }
                    if (needNotify)
                        SessionsUpdated?.Invoke();
                    return;
                }
            }

            var (procSnapshot, procsByName, procFromCache) = ProcessResolver.TakeProcessSnapshotCached(750);
            List<Win32.VisibleWindowInfo>? lazyVisibleWindows = null;
            IReadOnlyList<Win32.VisibleWindowInfo> GetVisibleWindows() => lazyVisibleWindows ??= Win32.SnapshotVisibleWindows();

            var collected = new List<MediaSessionInfo>();
            var liveSmtcMap = new Dictionary<string, GlobalSystemMediaTransportControlsSession>(StringComparer.Ordinal);
            var liveBridgeMap = new Dictionary<string, (string ConnectionId, int TabId)>(StringComparer.Ordinal);
            var bridgeByBrowser = new Dictionary<string, List<MediaSessionInfo>>(StringComparer.OrdinalIgnoreCase);
            bool mpvSeenViaSmtc = false;

            bool hasFirefoxProc = procsByName.ContainsKey("firefox");
            bool hasZenProc = procsByName.ContainsKey("zen");
            var rawConnectedBrowsers = _bridgeServer.GetConnectedBrowsersSnapshot();
            var connectedBridgeBrowsers = new HashSet<string>(rawConnectedBrowsers.Count, StringComparer.OrdinalIgnoreCase);
            foreach (string rawBrowserKey in rawConnectedBrowsers)
            {
                string bk = rawBrowserKey;
                if (bk == "firefox" && !hasFirefoxProc && hasZenProc)
                    bk = "zen";
                else if (bk == "opera" &&
                         !procsByName.ContainsKey("opera") &&
                         procsByName.ContainsKey("opera_gx"))
                    bk = "opera_gx";

                if (procsByName.TryGetValue(bk, out var bProcs) && bProcs.Count > 0)
                    connectedBridgeBrowsers.Add(bk);
            }

            // 1. Companion browser extension sessions (each media tab is an independent live session)
            if (bridgeTabs.Count > 0)
            {
                var seenBridgeIds = new Dictionary<string, int>(StringComparer.Ordinal);

                foreach (var rec in bridgeTabs)
                {
                    var tab = rec.Tab;
                    string browserKey = string.IsNullOrWhiteSpace(rec.BrowserKey)
                        ? "chrome"
                        : rec.BrowserKey.Trim().ToLowerInvariant();
                    if (browserKey == "firefox" && !hasFirefoxProc && hasZenProc)
                        browserKey = "zen";

                    if (!procsByName.TryGetValue(browserKey, out var browserProcs) || browserProcs.Count == 0)
                    {
                        if (browserKey == "opera" &&
                            procsByName.TryGetValue("opera_gx", out var operaGxProcs) &&
                            operaGxProcs.Count > 0)
                        {
                            browserProcs = operaGxProcs;
                            browserKey = "opera_gx";
                        }
                        else
                        {
                            continue;
                        }
                    }

                    var (pids, exePath) = ExtractPidsAndExe(browserProcs);

                    string? siteKey = BrowserSiteScanner.DetectSiteFromUrl(tab.Url) ??
                                      BrowserSiteScanner.DetectSite(tab.Title, allowStandaloneX: true) ??
                                      BrowserSiteScanner.ExtractHostSiteKey(tab.Url);

                    string appKey = !string.IsNullOrEmpty(siteKey) ? $"{browserKey}:{siteKey}" : browserKey;
                    string displayName = !string.IsNullOrEmpty(siteKey)
                        ? BrowserSiteScanner.ResolveSiteDisplayName(siteKey, tab.SiteName, tab.Title, tab.Url)
                        : ProcessResolver.FormatDisplayName(browserKey, exePath);

                    if (!string.IsNullOrEmpty(siteKey) && !string.IsNullOrEmpty(tab.IconDataUrl))
                    {
                        var sig = ComputeIconSignature(tab.IconDataUrl);
                        bool sendIcon;
                        lock (_sessionsLock)
                        {
                            sendIcon = !_lastSentSiteIcons.TryGetValue(siteKey, out var prevSig) || prevSig != sig;
                            if (sendIcon)
                            {
                                if (_lastSentSiteIcons.Count >= 256 && !_lastSentSiteIcons.ContainsKey(siteKey))
                                    _lastSentSiteIcons.Clear();
                                _lastSentSiteIcons[siteKey] = sig;
                            }
                        }
                        if (sendIcon)
                            SiteIconReceived?.Invoke(siteKey, tab.IconDataUrl);
                    }

                    string baseId = $"bridge:{browserKey}:{tab.TabId}";
                    seenBridgeIds.TryGetValue(baseId, out int occ);
                    seenBridgeIds[baseId] = occ + 1;
                    string sessionId = occ == 0 ? baseId : $"{baseId}#{occ + 1}";

                    var (hasAudio, hasActiveAudio, procMuted, procVolume, procPeak) = AggregateAudioState(pids, audioByPid);
                    if (IsLikelyYouTubeInlinePreview(tab, hasAudio, hasActiveAudio, procPeak))
                        continue;

                    float tabVol = Math.Clamp((float)tab.Volume, 0f, 1f);
                    bool tabMuted = tab.IsMuted || tabVol <= 0.005f;
                    ApplyOptimisticVolumeLatch(sessionId, ref tabVol, ref tabMuted);

                    bool isMuted = tabMuted || procMuted;
                    float volume = tabVol;
                    bool isPlaying = tab.IsPlaying;
                    bool isEffectivelyPlaying = isPlaying && !isMuted && volume > 0.005f && (!hasAudio || procVolume > 0.005f);

                    ApplyOptimisticLatch(sessionId, ref isPlaying, ref isEffectivelyPlaying, hasAudio, isMuted, volume);

                    bool isVideoLikely = !BrowserSiteScanner.IsMusicSite(siteKey) && tab.HasVideo;

                    liveBridgeMap[sessionId] = (rec.ConnectionId, tab.TabId);

                    var info = new MediaSessionInfo
                    {
                        SessionId = sessionId,
                        AppKey = appKey,
                        SiteKey = siteKey,
                        DisplayName = displayName,
                        ExePath = exePath,
                        ProcessIds = pids,
                        Title = tab.Title ?? string.Empty,
                        Artist = tab.Artist ?? string.Empty,
                        IsPlaying = isPlaying,
                        IsEffectivelyPlaying = isEffectivelyPlaying,
                        IsBrowser = true,
                        IsVideoLikely = isVideoLikely,
                        IsMuted = isMuted,
                        Volume = volume,
                        Source = SessionSource.BrowserBridge,
                        IsActiveTab = tab.IsActive
                    };

                    collected.Add(info);
                    if (!bridgeByBrowser.TryGetValue(browserKey, out var bList))
                    {
                        bList = [];
                        bridgeByBrowser[browserKey] = bList;
                    }
                    bList.Add(info);

                    _stateStore.RecordDiscoveredApp(info.AppKey, info.DisplayName, info.ExePath);
                }
            }

            if (rawSmtcSessions != null && rawSmtcSessions.Count > 0)
            {
                var seenIds = new Dictionary<string, int>(StringComparer.Ordinal);

                foreach (var session in rawSmtcSessions)
                {
                    try
                    {
                        var playback = session.GetPlaybackInfo();
                        if (playback == null || playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed)
                            continue;

                        string aumid = session.SourceAppUserModelId ?? string.Empty;
                        bool isPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                        // Pre-resolve non-ambiguous AUMIDs BEFORE WinRT TryGetMediaPropertiesAsync(800ms)
                        // so dead ghost sessions and paused bridge-covered browsers pay zero cross-process RPC
                        bool ambiguousGecko = ProcessResolver.IsAmbiguousGeckoAumid(aumid);
                        ResolvedAppInfo preResolved = default;
                        bool hasPreResolved = false;
                        if (!ambiguousGecko)
                        {
                            preResolved = ProcessResolver.ResolveSmtcAumid(aumid, null, procSnapshot, GetVisibleWindows, procsByName);
                            if (!preResolved.IsAlive && procFromCache)
                            {
                                (procSnapshot, procsByName, procFromCache) = ProcessResolver.TakeProcessSnapshotCached(0);
                                preResolved = ProcessResolver.ResolveSmtcAumid(aumid, null, procSnapshot, GetVisibleWindows, procsByName);
                            }
                            if (!preResolved.IsAlive)
                                continue;

                            if (preResolved.IsBrowser &&
                                !isPlaying &&
                                connectedBridgeBrowsers.Contains(preResolved.AppKey) &&
                                (!bridgeByBrowser.TryGetValue(preResolved.AppKey, out var preBridgeList) || preBridgeList.Count == 0))
                            {
                                continue;
                            }
                            hasPreResolved = true;
                        }

                        string title = string.Empty;
                        string artist = string.Empty;
                        string album = string.Empty;
                        MediaPlaybackType? playbackType = playback.PlaybackType;

                        try
                        {
                            var props = await session.TryGetMediaPropertiesAsync().AsTask()
                                .WaitAsync(TimeSpan.FromMilliseconds(800))
                                .ConfigureAwait(false);
                            if (props != null)
                            {
                                title = props.Title ?? string.Empty;
                                artist = props.Artist ?? string.Empty;
                                album = props.AlbumTitle ?? string.Empty;
                                if (playbackType == null || playbackType == MediaPlaybackType.Unknown)
                                    playbackType = props.PlaybackType;
                            }
                        }
                        catch
                        {
                            // Some apps throw transiently while switching tracks
                        }

                        var resolved = hasPreResolved
                            ? preResolved
                            : ProcessResolver.ResolveSmtcAumid(aumid, title, procSnapshot, GetVisibleWindows, procsByName);
                        if (!hasPreResolved && !resolved.IsAlive && procFromCache)
                        {
                            (procSnapshot, procsByName, procFromCache) = ProcessResolver.TakeProcessSnapshotCached(0);
                            resolved = ProcessResolver.ResolveSmtcAumid(aumid, title, procSnapshot, GetVisibleWindows, procsByName);
                        }
                        // Ghost session filter: skip sessions whose process has exited
                        if (!resolved.IsAlive)
                            continue;

                        if (resolved.AppKey.Equals("mpv", StringComparison.OrdinalIgnoreCase))
                            mpvSeenViaSmtc = true;

                        string appKey = resolved.AppKey;
                        string displayName = resolved.DisplayName;
                        string? siteKey = null;
                        bool resolvedViaSessionScan = false;

                        if (resolved.IsBrowser)
                        {
                            bool bridgeConnectedForBrowser = connectedBridgeBrowsers.Contains(resolved.AppKey);

                            // Skip expensive UIA/profile tab scanning when BrowserBridge already covers this browser & tab/site
                            if (bridgeByBrowser.TryGetValue(resolved.AppKey, out var bSessions) && bSessions.Count > 0)
                            {
                                var quickSite = BrowserSiteScanner.TryResolveQuickBrowserSite(resolved.AppKey, aumid, title, artist, album);
                                if (IsSmtcCoveredByBridge(bSessions, quickSite?.SiteKey, title, artist, isPlaying, bridgeConnectedForBrowser))
                                {
                                    continue;
                                }
                            }
                            else if (bridgeConnectedForBrowser && !isPlaying)
                            {
                                // Extension is connected for this browser and reports zero live media tabs; ignore stale paused Windows SMTC entries
                                continue;
                            }

                            IReadOnlyList<RunningProcessInfo> browserProcs = procsByName.TryGetValue(resolved.AppKey, out var bProcsList)
                                ? bProcsList
                                : [];
                            var site = BrowserSiteScanner.ResolveBrowserSite(
                                resolved.AppKey, aumid, title, artist, album, isPlaying, browserProcs, GetVisibleWindows);
                            if (site.HasValue)
                            {
                                if (site.Value.FromSessionFile &&
                                    (!BrowserSiteScanner.IsSessionScanningEnabled || BrowserSiteScanner.SessionScanGeneration != sessionScanGenAtStart))
                                {
                                    site = null;
                                }
                                else
                                {
                                    siteKey = site.Value.SiteKey;
                                    appKey = $"{resolved.AppKey}:{siteKey}";
                                    displayName = site.Value.DisplayName;
                                    resolvedViaSessionScan = site.Value.FromSessionFile;
                                }
                            }

                            // Suppress duplicate SMTC entry ONLY when the browser extension bridge already covers that same tab/site
                            if (bridgeByBrowser.TryGetValue(resolved.AppKey, out bSessions) && bSessions.Count > 0)
                            {
                                if (IsSmtcCoveredByBridge(bSessions, siteKey, title, artist, isPlaying, bridgeConnectedForBrowser))
                                {
                                    continue;
                                }
                            }

                            // Guard against zombie Windows SMTC browser sessions stuck at Playing after a tab closes
                            if (bridgeConnectedForBrowser && isPlaying)
                            {
                                bool anyBridgePlaying = bridgeByBrowser.TryGetValue(resolved.AppKey, out var liveBridgeTabs) &&
                                                        liveBridgeTabs.Any(b => b.IsPlaying);
                                if (!anyBridgePlaying)
                                {
                                    var (bHasAudio, bHasActive, _, _, bMaxPeak) = AggregateAudioState(resolved.ProcessIds, audioByPid);
                                    if (!bHasAudio || !bHasActive || bMaxPeak <= 0.0008f)
                                        continue;
                                }
                            }
                        }

                        var (hasAudio, _, isMuted, volume, _) = AggregateAudioState(resolved.ProcessIds, audioByPid);

                        string baseId = $"smtc:{appKey}";
                        seenIds.TryGetValue(baseId, out int occurrence);
                        seenIds[baseId] = occurrence + 1;
                        string sessionId = occurrence == 0 ? baseId : $"{baseId}#{occurrence + 1}";

                        ApplyOptimisticVolumeLatch(sessionId, ref volume, ref isMuted);

                        // Muted or 0-volume sessions do not count as actively playing
                        bool isEffectivelyPlaying = isPlaying && (!hasAudio || (!isMuted && volume > 0.005f));

                        bool isVideoLikely = !BrowserSiteScanner.IsMusicSite(siteKey) &&
                                             (playbackType == MediaPlaybackType.Video ||
                                              KnownVideoExes.Contains(resolved.AppKey) ||
                                              resolved.IsBrowser);

                        ApplyOptimisticLatch(sessionId, ref isPlaying, ref isEffectivelyPlaying, hasAudio, isMuted, volume);

                        liveSmtcMap[sessionId] = session;

                        var info = new MediaSessionInfo
                        {
                            SessionId = sessionId,
                            AppKey = appKey,
                            SiteKey = siteKey,
                            DisplayName = displayName,
                            ExePath = resolved.ExePath,
                            ProcessIds = resolved.ProcessIds,
                            Title = title,
                            Artist = artist,
                            IsPlaying = isPlaying,
                            IsEffectivelyPlaying = isEffectivelyPlaying,
                            IsBrowser = resolved.IsBrowser,
                            IsVideoLikely = isVideoLikely,
                            IsMuted = isMuted,
                            Volume = volume,
                            Source = SessionSource.Smtc,
                            ResolvedViaSessionScan = resolvedViaSessionScan
                        };

                        collected.Add(info);

                        // Auto-discover live non-ghost apps with valid media so priority order is immediately editable
                        if (isEffectivelyPlaying || isPlaying || !string.IsNullOrWhiteSpace(title))
                        {
                            _stateStore.RecordDiscoveredApp(info.AppKey, info.DisplayName, info.ExePath);
                        }

                        if (resolved.IsBrowser && !string.IsNullOrEmpty(siteKey) && !string.IsNullOrWhiteSpace(title) &&
                            (!resolvedViaSessionScan || (BrowserSiteScanner.IsSessionScanningEnabled && BrowserSiteScanner.SessionScanGeneration == sessionScanGenAtStart)))
                        {
                            lock (_sessionsLock)
                            {
                                _recentSmtcBrowserTabs[info.AppKey] = (info, Environment.TickCount64);
                            }
                        }
                    }
                    catch
                    {
                        // Ignore session that vanished mid-query
                    }
                }
            }

            // Retain recently played multi-site browser tabs when Companion Extension isn't connected for that browser
            AppendRetainedSmtcBrowserTabs(collected, bridgeByBrowser, connectedBridgeBrowsers, procsByName, GetVisibleWindows, audioByPid, sessionScanEnabledAtStart && BrowserSiteScanner.IsSessionScanningEnabled);

            // Optional mpv Named Pipe IPC integration (only query pipe when an mpv/mpvnet process is running)
            if (!mpvSeenViaSmtc)
            {
                procsByName.TryGetValue("mpv", out var mpvList);
                procsByName.TryGetValue("mpvnet", out var mpvnetList);
                if ((mpvList != null && mpvList.Count > 0) || (mpvnetList != null && mpvnetList.Count > 0))
                {
                    var mpvProcs = new List<RunningProcessInfo>((mpvList?.Count ?? 0) + (mpvnetList?.Count ?? 0));
                    if (mpvList != null) mpvProcs.AddRange(mpvList);
                    if (mpvnetList != null) mpvProcs.AddRange(mpvnetList);

                    var mpvState = await _mpvClient.QueryStateAsync(settings.MpvPipeName).ConfigureAwait(false);
                    if (mpvState.IsConnected)
                    {
                        var (mpvPids, mpvExePath) = ExtractPidsAndExe(mpvProcs);

                        var (hasAudio, _, isMuted, volume, _) = AggregateAudioState(mpvPids, audioByPid);
                        ApplyOptimisticVolumeLatch("mpv:ipc", ref volume, ref isMuted);
                        bool isPlaying = !mpvState.IsPaused;
                        bool isEffectivelyPlaying = isPlaying && (!hasAudio || (!isMuted && volume > 0.005f));
                        ApplyOptimisticLatch("mpv:ipc", ref isPlaying, ref isEffectivelyPlaying, hasAudio, isMuted, volume);

                        var mpvInfo = new MediaSessionInfo
                        {
                            SessionId = "mpv:ipc",
                            AppKey = "mpv",
                            DisplayName = "mpv",
                            ExePath = mpvExePath,
                            ProcessIds = mpvPids,
                            Title = mpvState.Title,
                            Artist = string.Empty,
                            IsPlaying = isPlaying,
                            IsEffectivelyPlaying = isEffectivelyPlaying,
                            IsBrowser = false,
                            IsVideoLikely = mpvState.HasVideo,
                            IsMuted = isMuted,
                            Volume = volume,
                            Source = SessionSource.MpvIpc
                        };

                        collected.Add(mpvInfo);

                        if (isEffectivelyPlaying || isPlaying)
                        {
                            _stateStore.RecordDiscoveredApp(mpvInfo.AppKey, mpvInfo.DisplayName, mpvInfo.ExePath);
                        }
                    }
                }
            }

            // 4. Universal WASAPI Audio Session Discovery (catches apps without SMTC such as Stremio, VLC, etc.)
            CollectAudioFallbackSessions(collected, connectedBridgeBrowsers, procSnapshot, GetVisibleWindows, audioByPid);

            // 5. Filter out user-ignored apps/sites
            collected.RemoveAll(s => _stateStore.IsAppIgnored(s.AppKey));

            // Guard against stale async session-scan results if user disabled scanning mid-refresh
            if (!BrowserSiteScanner.IsSessionScanningEnabled && collected.Exists(s => s.ResolvedViaSessionScan))
            {
                Interlocked.Exchange(ref _refreshPending, 1);
                return;
            }

            lock (_sessionsLock)
            {
                if (_recentSmtcBrowserTabs.Count > 0)
                {
                    List<string>? ignoredCached = null;
                    foreach (string k in _recentSmtcBrowserTabs.Keys)
                    {
                        if (_stateStore.IsAppIgnored(k))
                            (ignoredCached ??= []).Add(k);
                    }
                    if (ignoredCached != null)
                    {
                        foreach (string k in ignoredCached)
                            _recentSmtcBrowserTabs.Remove(k);
                    }
                }

                _smtcSessions.Clear();
                foreach (var kv in liveSmtcMap)
                    _smtcSessions[kv.Key] = kv.Value;

                _bridgeTargets.Clear();
                foreach (var kv in liveBridgeMap)
                    _bridgeTargets[kv.Key] = kv.Value;

                PruneExpiredOptimistic(_optimisticPlayback);
                PruneExpiredOptimistic(_optimisticVolume);
                PruneExpiredSeekPos();

                if (!AreSessionListsEquivalent(_currentSessions, collected))
                    Interlocked.Increment(ref _sessionsChangeVersion);

                _currentSessions = collected;
            }

            SessionsUpdated?.Invoke();
        }
    }

    private void AppendRetainedSmtcBrowserTabs(
        List<MediaSessionInfo> collected,
        Dictionary<string, List<MediaSessionInfo>> bridgeByBrowser,
        HashSet<string> connectedBridgeBrowsers,
        Dictionary<string, List<RunningProcessInfo>> procsByName,
        Func<IReadOnlyList<Win32.VisibleWindowInfo>> getVisibleWindows,
        Dictionary<uint, AudioProcessState> audioByPid,
        bool sessionScanAllowed)
    {
        long now = Environment.TickCount64;
        List<(string Key, MediaSessionInfo Info, long LastSeenTick)> candidates;

        lock (_sessionsLock)
        {
            if (_recentSmtcBrowserTabs.Count == 0)
                return;

            // Prune passive tabs sourced from session scanning when disabled, or covered by BrowserBridge
            List<string>? prunedKeys = null;
            foreach (var kv in _recentSmtcBrowserTabs)
            {
                if (!sessionScanAllowed && kv.Value.Info.ResolvedViaSessionScan)
                {
                    (prunedKeys ??= []).Add(kv.Key);
                    continue;
                }
                if (bridgeByBrowser.Count > 0 || connectedBridgeBrowsers.Count > 0)
                {
                    string? bk = BrowserSiteScanner.ExtractBrowserKeyFromAppKey(kv.Key);
                    if (!string.IsNullOrEmpty(bk) &&
                        (bridgeByBrowser.ContainsKey(bk) || connectedBridgeBrowsers.Contains(bk)))
                        (prunedKeys ??= []).Add(kv.Key);
                }
            }
            if (prunedKeys != null)
            {
                foreach (string k in prunedKeys)
                    _recentSmtcBrowserTabs.Remove(k);
            }

            candidates = new List<(string, MediaSessionInfo, long)>(_recentSmtcBrowserTabs.Count);
            foreach (var kv in _recentSmtcBrowserTabs)
                candidates.Add((kv.Key, kv.Value.Info, kv.Value.LastSeenTick));
        }

        var collectedKeys = new HashSet<string>(collected.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var s in collected)
            collectedKeys.Add(s.AppKey);
        List<string>? toRemove = null;

        foreach (var (key, cached, lastSeen) in candidates)
        {
            if (now - lastSeen > 120_000)
            {
                (toRemove ??= []).Add(key);
                continue;
            }

            if (collectedKeys.Contains(cached.AppKey))
                continue;

            string? browserKey = BrowserSiteScanner.ExtractBrowserKeyFromAppKey(cached.AppKey);
            if (string.IsNullOrEmpty(browserKey))
            {
                (toRemove ??= []).Add(key);
                continue;
            }

            if (!procsByName.TryGetValue(browserKey, out var browserProcs) || browserProcs.Count == 0)
            {
                (toRemove ??= []).Add(key);
                continue;
            }

            if (now - lastSeen > 3_000 &&
                !BrowserSiteScanner.IsSiteTabStillOpen(browserKey, cached.SiteKey, browserProcs, getVisibleWindows()))
            {
                (toRemove ??= []).Add(key);
                continue;
            }

            var (pids, _) = ExtractPidsAndExe(browserProcs);
            var (_, _, isMuted, volume, _) = AggregateAudioState(pids, audioByPid);
            string sessionId = $"smtc-tab:{cached.AppKey}";
            ApplyOptimisticVolumeLatch(sessionId, ref volume, ref isMuted);

            collected.Add(new MediaSessionInfo
            {
                SessionId = sessionId,
                AppKey = cached.AppKey,
                SiteKey = cached.SiteKey,
                DisplayName = cached.DisplayName,
                ExePath = cached.ExePath,
                ProcessIds = pids,
                Title = cached.Title,
                Artist = cached.Artist,
                IsPlaying = false,
                IsEffectivelyPlaying = false,
                IsBrowser = true,
                IsVideoLikely = cached.IsVideoLikely,
                IsMuted = isMuted,
                Volume = volume,
                Source = SessionSource.Smtc,
                IsPassiveTab = true,
                ResolvedViaSessionScan = cached.ResolvedViaSessionScan
            });
            collectedKeys.Add(cached.AppKey);
        }

        if (toRemove != null && toRemove.Count > 0)
        {
            lock (_sessionsLock)
            {
                foreach (string k in toRemove)
                    _recentSmtcBrowserTabs.Remove(k);
            }
        }
    }

    private static (int[] Pids, string ExePath) ExtractPidsAndExe(List<RunningProcessInfo> procs)
    {
        var pids = new int[procs.Count];
        string exePath = string.Empty;
        for (int i = 0; i < procs.Count; i++)
        {
            var p = procs[i];
            pids[i] = p.Pid;
            if (exePath.Length == 0 && !string.IsNullOrEmpty(p.ExePath))
                exePath = p.ExePath;
        }
        return (pids, exePath);
    }

    private void CollectAudioFallbackSessions(
        List<MediaSessionInfo> collected,
        HashSet<string> connectedBridgeBrowsers,
        IReadOnlyList<RunningProcessInfo> procSnapshot,
        Func<IReadOnlyList<Win32.VisibleWindowInfo>> getVisibleWindows,
        Dictionary<uint, AudioProcessState> audioByPid)
    {
        bool hasStickyTracking;
        lock (_sessionsLock)
        {
            hasStickyTracking = _audioLastPeakTick.Count > 0 ||
                                _audioLastHeardTick.Count > 0 ||
                                _userAttenuatedAudioGroups.Count > 0;
        }

        if (hasStickyTracking)
        {
            var runningGroups = new HashSet<string>(64, StringComparer.OrdinalIgnoreCase);
            foreach (var p in procSnapshot)
            {
                string gk = ProcessResolver.NormalizeAppGroupKey(p.Name);
                if (!string.IsNullOrEmpty(gk))
                    runningGroups.Add(gk);
            }

            lock (_sessionsLock)
            {
                PruneMissingKeys(_audioLastPeakTick, runningGroups);
                PruneMissingKeys(_audioLastHeardTick, runningGroups);
                PruneMissingKeys(_userAttenuatedAudioGroups, runningGroups);
            }
        }

        if (audioByPid.Count == 0)
            return;

        var coveredPids = new HashSet<int>(collected.Count * 2);
        var coveredKeys = new HashSet<string>(collected.Count * 2 + connectedBridgeBrowsers.Count, StringComparer.OrdinalIgnoreCase);

        foreach (string bridgedBrowser in connectedBridgeBrowsers)
            coveredKeys.Add(bridgedBrowser);

        foreach (var existing in collected)
        {
            foreach (int pid in existing.ProcessIds)
            {
                if (pid > 0) coveredPids.Add(pid);
            }

            if (!string.IsNullOrWhiteSpace(existing.AppKey))
            {
                coveredKeys.Add(existing.AppKey);
                coveredKeys.Add(ProcessResolver.NormalizeAppGroupKey(existing.AppKey));
                string? bKey = BrowserSiteScanner.ExtractBrowserKeyFromAppKey(existing.AppKey);
                if (!string.IsNullOrEmpty(bKey))
                    coveredKeys.Add(bKey);
            }
        }

        // First pass: identify candidate app group keys that actually own an uncovered WASAPI session
        var audioGroupKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in procSnapshot)
        {
            if (p.Pid <= 0 || coveredPids.Contains(p.Pid) || !audioByPid.ContainsKey((uint)p.Pid))
                continue;

            string groupKey = ProcessResolver.NormalizeAppGroupKey(p.Name);
            if (string.IsNullOrEmpty(groupKey) ||
                ProcessResolver.IsIgnoredAudioProcess(groupKey) ||
                coveredKeys.Contains(groupKey))
            {
                continue;
            }

            audioGroupKeys.Add(groupKey);
        }

        if (audioGroupKeys.Count == 0)
            return;

        // Second pass: collect all sibling processes for candidate audio groups only (e.g. stremio + stremio-shell-ng)
        var groups = new Dictionary<string, List<RunningProcessInfo>>(audioGroupKeys.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var p in procSnapshot)
        {
            string groupKey = ProcessResolver.NormalizeAppGroupKey(p.Name);
            if (!audioGroupKeys.Contains(groupKey))
                continue;

            if (!groups.TryGetValue(groupKey, out var list))
            {
                list = [];
                groups[groupKey] = list;
            }
            list.Add(p);
        }

        long now = Environment.TickCount64;
        IReadOnlyList<Win32.VisibleWindowInfo>? visibleWindows = null;

        foreach (var kv in groups)
        {
            string groupKey = kv.Key;
            var groupProcs = kv.Value;

            if (ProcessResolver.IsIgnoredAudioProcess(groupKey) || coveredKeys.Contains(groupKey))
                continue;

            bool anyPidCovered = false;
            var pidList = new List<int>(groupProcs.Count);
            foreach (var p in groupProcs)
            {
                if (coveredPids.Contains(p.Pid))
                {
                    anyPidCovered = true;
                    break;
                }
                pidList.Add(p.Pid);
            }
            if (anyPidCovered || pidList.Count == 0)
                continue;

            int[] groupPids = [.. pidList];
            var (hasAnyWasapiSession, hasActiveSession, isMuted, volume, maxPeak) = AggregateAudioState(groupPids, audioByPid);
            if (!hasAnyWasapiSession)
                continue;

            bool isKnownMedia = ProcessResolver.IsKnownMediaAudioProcess(groupKey);
            bool isSilencedInWasapi = isMuted || volume <= 0.005f;
            bool hasPeakNow = hasActiveSession && maxPeak > 0.0008f && !isSilencedInWasapi;

            long lastPeakTick;
            long lastHeardTick;
            bool userAttenuated;
            lock (_sessionsLock)
            {
                if (hasPeakNow)
                {
                    _audioLastPeakTick[groupKey] = now;
                    _audioLastHeardTick[groupKey] = now;
                }
                _audioLastPeakTick.TryGetValue(groupKey, out lastPeakTick);
                _audioLastHeardTick.TryGetValue(groupKey, out lastHeardTick);
                userAttenuated = _userAttenuatedAudioGroups.Contains(groupKey);
            }

            bool recentlyHeard = lastHeardTick > 0 && (now - lastHeardTick) <= 600_000;
            bool isBrowser = ProcessResolver.IsBrowserProcessName(groupKey);

            // Fast rejection BEFORE calling EnumWindows when group cannot be admitted regardless of mainHwnd
            if (isBrowser)
            {
                if (!(hasPeakNow || userAttenuated || (lastPeakTick > 0 && (now - lastPeakTick) <= 4_000)))
                    continue;
            }
            else if (!isKnownMedia && !userAttenuated && !hasPeakNow && !recentlyHeard && !isSilencedInWasapi)
            {
                continue;
            }

            visibleWindows ??= getVisibleWindows();
            nint mainHwnd = Win32.FindMainWindowInSnapshot(visibleWindows, groupPids, null, out string matchedWinTitle);

            bool shouldAdmit = isBrowser
                ? true
                : (isKnownMedia
                    ? (hasActiveSession || recentlyHeard || mainHwnd != 0 || userAttenuated || isSilencedInWasapi)
                    : (userAttenuated || (mainHwnd != 0 && (hasPeakNow || recentlyHeard || isSilencedInWasapi))));
            if (!shouldAdmit)
                continue;

            bool isPlaying = hasActiveSession && (maxPeak > 0.0008f || (lastPeakTick > 0 && (now - lastPeakTick) <= 2400));
            string sessionId = $"audio:{groupKey}";

            ApplyOptimisticVolumeLatch(sessionId, ref volume, ref isMuted);
            bool isEffectivelyPlaying = isPlaying && !isMuted && volume > 0.005f;
            ApplyOptimisticLatch(sessionId, ref isPlaying, ref isEffectivelyPlaying, true, isMuted, volume);

            string exePath = ResolvePreferredExePath(groupProcs, mainHwnd);
            string displayName = ProcessResolver.FormatDisplayName(groupKey, exePath);
            string rawTitle = !string.IsNullOrWhiteSpace(matchedWinTitle)
                ? matchedWinTitle
                : (groupProcs.Select(p => p.MainWindowTitle).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)) ?? string.Empty);
            string title = CleanAppWindowTitle(rawTitle, displayName);

            bool isVideoLikely = KnownVideoExes.Contains(groupKey) || isBrowser;

            var info = new MediaSessionInfo
            {
                SessionId = sessionId,
                AppKey = groupKey,
                DisplayName = displayName,
                ExePath = exePath,
                ProcessIds = groupPids,
                Title = title,
                Artist = string.Empty,
                IsPlaying = isPlaying,
                IsEffectivelyPlaying = isEffectivelyPlaying,
                IsBrowser = isBrowser,
                IsVideoLikely = isVideoLikely,
                IsMuted = isMuted,
                Volume = volume,
                Source = SessionSource.AudioSession
            };

            collected.Add(info);

            if (isEffectivelyPlaying || isPlaying || isKnownMedia)
            {
                _stateStore.RecordDiscoveredApp(info.AppKey, info.DisplayName, info.ExePath);
            }
        }
    }

    private static void PruneMissingKeys(Dictionary<string, long> dict, HashSet<string> runningGroups)
    {
        if (dict.Count == 0)
            return;
        List<string>? stale = null;
        foreach (string k in dict.Keys)
        {
            if (!runningGroups.Contains(k))
                (stale ??= []).Add(k);
        }
        if (stale != null)
        {
            foreach (string k in stale)
                dict.Remove(k);
        }
    }

    private static void PruneMissingKeys(HashSet<string> set, HashSet<string> runningGroups)
    {
        if (set.Count == 0)
            return;
        List<string>? stale = null;
        foreach (string k in set)
        {
            if (!runningGroups.Contains(k))
                (stale ??= []).Add(k);
        }
        if (stale != null)
        {
            foreach (string k in stale)
                set.Remove(k);
        }
    }

    private static bool IsLikelyYouTubeInlinePreview(
        BridgeTabDto tab,
        bool hasAudio,
        bool hasActiveAudio,
        float procPeak)
    {
        if (!Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri))
            return false;

        string host = uri.Host.ToLowerInvariant();
        if (host == "music.youtube.com")
            return false;
        if (host != "youtube.com" && !host.EndsWith(".youtube.com", StringComparison.Ordinal))
            return false;

        string path = uri.AbsolutePath;
        if (path.StartsWith("/watch", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/live/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/embed/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (tab.IsMuted || tab.Volume <= 0.005)
            return true;

        if (tab.IsPlaying && (!hasAudio || !hasActiveAudio || procPeak <= 0.0008f))
            return true;

        if (string.IsNullOrWhiteSpace(tab.Artist))
        {
            string title = (tab.Title ?? string.Empty).Trim();
            if (title.Length == 0 ||
                title.Equals("YouTube", StringComparison.OrdinalIgnoreCase) ||
                title.EndsWith(" - YouTube", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void PruneExpiredOptimistic<T>(Dictionary<string, T> dict)
    {
        if (dict.Count == 0)
            return;
        long now = Environment.TickCount64;
        List<string>? expired = null;
        foreach (var kv in dict)
        {
            long until = kv.Value switch
            {
                ValueTuple<bool, long> p => p.Item2,
                ValueTuple<bool, long, long> p3 => p3.Item3,
                ValueTuple<float, bool, long> v => v.Item3,
                _ => long.MaxValue
            };
            if (now >= until)
                (expired ??= []).Add(kv.Key);
        }
        if (expired != null)
        {
            foreach (string k in expired)
                dict.Remove(k);
        }
    }

    private static string ResolvePreferredExePath(List<RunningProcessInfo> procs, nint mainHwnd)
    {
        if (mainHwnd != 0)
        {
            Win32.GetWindowThreadProcessId(mainHwnd, out uint winPid);
            if (winPid != 0)
            {
                foreach (var p in procs)
                {
                    if (p.Pid == (int)winPid && !string.IsNullOrWhiteSpace(p.ExePath))
                        return p.ExePath;
                }
            }
        }

        foreach (var p in procs)
        {
            if (!string.IsNullOrWhiteSpace(p.ExePath))
                return p.ExePath;
        }
        return string.Empty;
    }

    private static string CleanAppWindowTitle(string rawTitle, string displayName)
    {
        string title = (rawTitle ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(title) || string.Equals(title, displayName, StringComparison.OrdinalIgnoreCase))
            return title;

        string suffixDash = $" - {displayName}";
        if (title.EndsWith(suffixDash, StringComparison.OrdinalIgnoreCase) && title.Length > suffixDash.Length)
            return title[..^suffixDash.Length].Trim();

        string suffixEm = $" — {displayName}";
        if (title.EndsWith(suffixEm, StringComparison.OrdinalIgnoreCase) && title.Length > suffixEm.Length)
            return title[..^suffixEm.Length].Trim();

        string prefixDash = $"{displayName} - ";
        if (title.StartsWith(prefixDash, StringComparison.OrdinalIgnoreCase) && title.Length > prefixDash.Length)
            return title[prefixDash.Length..].Trim();

        return title;
    }

    private void ApplyOptimisticLatch(
        string sessionId,
        ref bool isPlaying,
        ref bool isEffectivelyPlaying,
        bool hasAudio,
        bool isMuted,
        float volume)
    {
        lock (_sessionsLock)
        {
            if (_optimisticPlayback.TryGetValue(sessionId, out var opt))
            {
                long nowTick = Environment.TickCount64;
                if (nowTick < opt.MaxUntilTick)
                {
                    if (nowTick >= opt.MinHoldUntilTick && isPlaying == opt.ExpectedPlaying)
                    {
                        _optimisticPlayback.Remove(sessionId);
                    }
                    else
                    {
                        isPlaying = opt.ExpectedPlaying;
                        isEffectivelyPlaying = isPlaying && (!hasAudio || (!isMuted && volume > 0.005f));
                    }
                }
                else
                {
                    _optimisticPlayback.Remove(sessionId);
                }
            }
        }
    }

    private void ApplyOptimisticVolumeLatch(string sessionId, ref float volume, ref bool isMuted)
    {
        lock (_sessionsLock)
        {
            if (_optimisticVolume.TryGetValue(sessionId, out var opt))
            {
                long nowTick = Environment.TickCount64;
                if (nowTick < opt.UntilTick)
                {
                    if (MathF.Abs(volume - opt.Volume) <= 0.02f && isMuted == opt.IsMuted)
                    {
                        _optimisticVolume.Remove(sessionId);
                    }
                    else
                    {
                        volume = opt.Volume;
                        isMuted = opt.IsMuted;
                    }
                }
                else
                {
                    _optimisticVolume.Remove(sessionId);
                }
            }
        }
    }

    private static (bool HasAudio, bool HasActiveSession, bool IsMuted, float Volume, float MaxPeak) AggregateAudioState(
        int[] pids,
        Dictionary<uint, AudioProcessState> audioByPid)
    {
        bool foundAny = false;
        bool allMuted = true;
        float maxVolume = 0f;
        float maxPeak = 0f;

        bool foundActive = false;
        bool activeAllMuted = true;
        float activeMaxVol = 0f;
        float activeMaxPeak = 0f;

        foreach (int pid in pids)
        {
            if (pid <= 0) continue;
            if (!audioByPid.TryGetValue((uint)pid, out var state)) continue;

            foundAny = true;
            if (!state.IsMuted) allMuted = false;
            if (state.Volume > maxVolume) maxVolume = state.Volume;
            if (state.Peak > maxPeak) maxPeak = state.Peak;

            if (state.HasActiveSession)
            {
                foundActive = true;
                if (!state.IsMuted) activeAllMuted = false;
                if (state.Volume > activeMaxVol) activeMaxVol = state.Volume;
                if (state.Peak > activeMaxPeak) activeMaxPeak = state.Peak;
            }
        }

        if (!foundAny)
            return (false, false, false, 1f, 0f);

        if (foundActive)
            return (true, true, activeAllMuted, activeMaxVol, activeMaxPeak);

        return (true, false, allMuted, maxVolume, maxPeak);
    }

    public async Task<(bool Ok, bool TargetPlaying)> TogglePlaybackStateAsync(string sessionId)
    {
        MediaSessionInfo? info;
        bool hasActivePendingOrLatch;
        (string ConnectionId, int TabId) bridgeTarget = default;
        bool hasBridge;
        GlobalSystemMediaTransportControlsSession? smtc;

        lock (_sessionsLock)
        {
            info = _currentSessions.Find(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
            if (info == null) return (false, false);

            long now = Environment.TickCount64;
            hasActivePendingOrLatch =
                (_pendingPlayback.TryGetValue(sessionId, out var pend) && pend.WorkerRunning) ||
                (_optimisticPlayback.TryGetValue(sessionId, out var opt) && now < opt.MaxUntilTick);

            hasBridge = _bridgeTargets.TryGetValue(sessionId, out bridgeTarget);
            _smtcSessions.TryGetValue(sessionId, out smtc);
        }

        bool? liveState = null;
        if (!hasActivePendingOrLatch)
        {
            if (info.Source == SessionSource.BrowserBridge && hasBridge)
            {
                liveState = _bridgeServer.TryGetTabIsPlaying(bridgeTarget.ConnectionId, bridgeTarget.TabId);
            }
            else if (info.Source == SessionSource.Smtc && smtc != null)
            {
                try
                {
                    var playbackInfo = smtc.GetPlaybackInfo();
                    if (playbackInfo != null)
                        liveState = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                }
                catch { }
            }
        }

        bool targetPlaying;
        lock (_sessionsLock)
        {
            info = _currentSessions.Find(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
            if (info == null) return (false, false);

            long now = Environment.TickCount64;
            if (_pendingPlayback.TryGetValue(sessionId, out var pend) && pend.WorkerRunning)
                targetPlaying = !pend.DesiredPlaying;
            else if (_optimisticPlayback.TryGetValue(sessionId, out var opt) && now < opt.MaxUntilTick)
                targetPlaying = !opt.ExpectedPlaying;
            else
                targetPlaying = !(liveState ?? info.IsPlaying);
        }

        return await EnqueuePlaybackCommandAsync(sessionId, targetPlaying).ConfigureAwait(false);
    }

    public async Task<bool> TogglePlayPauseAsync(string sessionId)
        => (await TogglePlaybackStateAsync(sessionId).ConfigureAwait(false)).Ok;

    public async Task<bool> PlayAsync(string sessionId)
        => (await EnqueuePlaybackCommandAsync(sessionId, true).ConfigureAwait(false)).Ok;

    public async Task<bool> PauseAsync(string sessionId)
        => (await EnqueuePlaybackCommandAsync(sessionId, false).ConfigureAwait(false)).Ok;

    private async Task<(bool Ok, bool TargetPlaying)> EnqueuePlaybackCommandAsync(string sessionId, bool targetPlaying)
    {
        bool startWorker = false;
        bool updatedUi = false;
        Interlocked.Increment(ref _postCommandRefreshSeq);

        lock (_sessionsLock)
        {
            var cur = _currentSessions.Find(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
            if (cur == null) return (false, targetPlaying);

            long now = Environment.TickCount64;
            _optimisticPlayback[sessionId] = (targetPlaying, now + 550, now + 1600);
            updatedUi = ApplyCachedPlaybackStateLocked(sessionId, targetPlaying);

            if (!_pendingPlayback.TryGetValue(sessionId, out var pending))
            {
                pending = new PendingPlaybackCommand();
                _pendingPlayback[sessionId] = pending;
            }
            pending.DesiredPlaying = targetPlaying;
            pending.Version++;
            if (!pending.WorkerRunning)
            {
                pending.WorkerRunning = true;
                startWorker = true;
            }
        }

        if (updatedUi)
            _ = Task.Run(() => SessionsUpdated?.Invoke());

        if (startWorker)
            _ = Task.Run(() => DrainPlaybackCommandsAsync(sessionId));

        return (true, targetPlaying);
    }

    private async Task DrainPlaybackCommandsAsync(string sessionId)
    {
        bool hasSentOnce = false;
        bool lastSentPlaying = false;
        bool lastOk = false;

        try
        {
            while (!_disposed)
            {
                bool targetPlaying;
                long targetVersion;
                lock (_sessionsLock)
                {
                    if (!_pendingPlayback.TryGetValue(sessionId, out var state))
                        return;
                    targetPlaying = state.DesiredPlaying;
                    targetVersion = state.Version;
                    long now = Environment.TickCount64;
                    _optimisticPlayback[sessionId] = (targetPlaying, now + 550, now + 1600);
                }

                if (hasSentOnce && targetPlaying == lastSentPlaying)
                {
                    lastOk = true;
                }
                else
                {
                    lastOk = await ExecutePlaybackCommandCoreAsync(sessionId, targetPlaying).ConfigureAwait(false);
                    hasSentOnce = true;
                    lastSentPlaying = targetPlaying;
                }

                await Task.Delay(110).ConfigureAwait(false);

                bool done = false;
                lock (_sessionsLock)
                {
                    if (!_pendingPlayback.TryGetValue(sessionId, out var state) || state.Version == targetVersion)
                    {
                        if (state != null)
                        {
                            state.WorkerRunning = false;
                            _pendingPlayback.Remove(sessionId);
                        }
                        if (!lastOk)
                            _optimisticPlayback.Remove(sessionId);
                        done = true;
                    }
                }

                if (done)
                {
                    if (lastOk)
                        SchedulePostCommandRefresh();
                    else
                        _ = RefreshAsync();
                    return;
                }
            }
        }
        catch
        {
            lock (_sessionsLock)
            {
                _pendingPlayback.Remove(sessionId);
                _optimisticPlayback.Remove(sessionId);
            }
            _ = RefreshAsync();
        }
    }

    private async Task<bool> ExecutePlaybackCommandCoreAsync(string sessionId, bool targetPlaying)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return false;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            return await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, targetPlaying ? "play" : "pause").ConfigureAwait(false);
        }

        if (info.Source == SessionSource.MpvIpc)
        {
            return await _mpvClient.SetPauseAsync(_stateStore.GetSettingsSnapshot().MpvPipeName, !targetPlaying).ConfigureAwait(false);
        }

        if (info.Source == SessionSource.AudioSession)
        {
            nint hwnd = Win32.TryFindMainWindowForPids(info.ProcessIds, info.Title);
            if (hwnd == 0) return false;
            bool ok = Win32.TrySendAppCommand(hwnd, Win32.APPCOMMAND_MEDIA_PLAY_PAUSE);
            if (ok)
                TouchAudioPeak(info.AppKey, targetPlaying);
            return ok;
        }

        if (TryGetSmtcSession(sessionId, out var smtc))
        {
            try
            {
                bool ok = targetPlaying
                    ? await smtc.TryPlayAsync().AsTask().ConfigureAwait(false)
                    : await smtc.TryPauseAsync().AsTask().ConfigureAwait(false);

                if (!ok)
                {
                    var playbackInfo = smtc.GetPlaybackInfo();
                    if (playbackInfo == null) return false;
                    bool isCurrentlyPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    if (isCurrentlyPlaying != targetPlaying)
                        ok = await smtc.TryTogglePlayPauseAsync().AsTask().ConfigureAwait(false);
                    else
                        ok = true;
                }
                return ok;
            }
            catch { }
        }
        return false;
    }

    private bool ApplyCachedPlaybackStateLocked(string sessionId, bool isPlaying)
    {
        int idx = _currentSessions.FindIndex(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
        if (idx < 0) return false;

        var cur = _currentSessions[idx];
        bool eff = isPlaying && !cur.IsMuted && cur.Volume > 0.005f;
        if (cur.IsPlaying == isPlaying && cur.IsEffectivelyPlaying == eff)
            return false;

        _currentSessions[idx] = new MediaSessionInfo
        {
            SessionId = cur.SessionId,
            AppKey = cur.AppKey,
            SiteKey = cur.SiteKey,
            DisplayName = cur.DisplayName,
            ExePath = cur.ExePath,
            ProcessIds = cur.ProcessIds,
            Title = cur.Title,
            Artist = cur.Artist,
            IsPlaying = isPlaying,
            IsEffectivelyPlaying = eff,
            IsBrowser = cur.IsBrowser,
            IsVideoLikely = cur.IsVideoLikely,
            IsMuted = cur.IsMuted,
            Volume = cur.Volume,
            Source = cur.Source,
            IsPassiveTab = cur.IsPassiveTab
        };
        return true;
    }

    public bool? TryGetLiveIsPlaying(string sessionId)
    {
        GlobalSystemMediaTransportControlsSession? smtc;
        (string ConnectionId, int TabId) bridgeTarget = default;
        bool hasBridge;
        lock (_sessionsLock)
        {
            if (_pendingPlayback.TryGetValue(sessionId, out var pend) && pend.WorkerRunning)
                return pend.DesiredPlaying;

            if (_optimisticPlayback.TryGetValue(sessionId, out var opt))
            {
                if (Environment.TickCount64 < opt.MaxUntilTick)
                    return opt.ExpectedPlaying;
                _optimisticPlayback.Remove(sessionId);
            }

            hasBridge = _bridgeTargets.TryGetValue(sessionId, out bridgeTarget);
            _smtcSessions.TryGetValue(sessionId, out smtc);
        }

        if (hasBridge)
            return _bridgeServer.TryGetTabIsPlaying(bridgeTarget.ConnectionId, bridgeTarget.TabId);

        if (smtc == null)
        {
            var info = FindSessionInfo(sessionId);
            return info?.Source == SessionSource.AudioSession ? info.IsPlaying : null;
        }

        try
        {
            var playbackInfo = smtc.GetPlaybackInfo();
            if (playbackInfo == null) return null;
            var status = playbackInfo.PlaybackStatus;
            return status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch
        {
            return null;
        }
    }

    private void SchedulePostCommandRefresh()
    {
        long seq = Interlocked.Increment(ref _postCommandRefreshSeq);
        _ = Task.Run(async () =>
        {
            await Task.Delay(500).ConfigureAwait(false);
            if (_disposed || Interlocked.Read(ref _postCommandRefreshSeq) != seq)
                return;
            await RefreshAsync().ConfigureAwait(false);

            await Task.Delay(750).ConfigureAwait(false);
            if (_disposed || Interlocked.Read(ref _postCommandRefreshSeq) != seq)
                return;
            await RefreshAsync().ConfigureAwait(false);
        });
    }

    private static bool TryDesktopNextOrPrevFallback(MediaSessionInfo info, bool next)
    {
        nint hwnd = Win32.TryFindMainWindowForPids(info.ProcessIds, info.Title);
        if (hwnd == 0)
            return false;

        if (Win32.IsChromiumWindowClass(hwnd))
            return UiAutomation.TryInvokeMediaNavButton(hwnd, next, isChromiumWindow: true, info.Title);

        int appCmd = next ? Win32.APPCOMMAND_MEDIA_NEXTTRACK : Win32.APPCOMMAND_MEDIA_PREVIOUSTRACK;
        if (Win32.TrySendAppCommand(hwnd, appCmd))
            return true;

        return UiAutomation.TryInvokeMediaNavButton(hwnd, next, isChromiumWindow: false, info.Title);
    }

    public async Task<bool> NextAsync(string sessionId)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return false;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            bool ok = await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "next");
            if (ok) SchedulePostCommandRefresh();
            return ok;
        }

        if (info.Source == SessionSource.MpvIpc)
        {
            bool ok = await _mpvClient.NextAsync(_stateStore.GetSettingsSnapshot().MpvPipeName).ConfigureAwait(false);
            if (ok) _ = RefreshAsync();
            return ok;
        }

        if (info.Source == SessionSource.AudioSession)
        {
            bool ok = await Task.Run(() => TryDesktopNextOrPrevFallback(info, next: true)).ConfigureAwait(false);
            if (ok) SchedulePostCommandRefresh();
            return ok;
        }

        if (TryGetSmtcSession(sessionId, out var smtc))
        {
            try
            {
                var controls = smtc.GetPlaybackInfo()?.Controls;
                if (controls == null || controls.IsNextEnabled)
                {
                    bool ok = await smtc.TrySkipNextAsync().AsTask().ConfigureAwait(false);
                    if (ok)
                    {
                        _ = RefreshAsync();
                        return true;
                    }
                }
            }
            catch { }
        }

        bool fallbackOk = await Task.Run(() => TryDesktopNextOrPrevFallback(info, next: true)).ConfigureAwait(false);
        if (fallbackOk) SchedulePostCommandRefresh();
        return fallbackOk;
    }

    public async Task<bool> PreviousAsync(string sessionId)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return false;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            bool ok = await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "previous").ConfigureAwait(false);
            if (ok) SchedulePostCommandRefresh();
            return ok;
        }

        if (info.Source == SessionSource.MpvIpc)
        {
            bool ok = await _mpvClient.PreviousAsync(_stateStore.GetSettingsSnapshot().MpvPipeName).ConfigureAwait(false);
            if (ok) _ = RefreshAsync();
            return ok;
        }

        if (info.Source == SessionSource.AudioSession)
        {
            bool ok = await Task.Run(() => TryDesktopNextOrPrevFallback(info, next: false)).ConfigureAwait(false);
            if (ok) SchedulePostCommandRefresh();
            return ok;
        }

        if (TryGetSmtcSession(sessionId, out var smtc))
        {
            try
            {
                var controls = smtc.GetPlaybackInfo()?.Controls;
                if (controls == null || controls.IsPreviousEnabled)
                {
                    bool ok = await smtc.TrySkipPreviousAsync().AsTask().ConfigureAwait(false);
                    if (ok)
                    {
                        _ = RefreshAsync();
                        return true;
                    }
                }
            }
            catch { }
        }

        bool fallbackOk = await Task.Run(() => TryDesktopNextOrPrevFallback(info, next: false)).ConfigureAwait(false);
        if (fallbackOk) SchedulePostCommandRefresh();
        return fallbackOk;
    }

    public async Task<bool> SeekAsync(string sessionId, int deltaSeconds)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return false;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            return await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "seek", deltaSeconds).ConfigureAwait(false);
        }

        if (info.Source == SessionSource.MpvIpc)
        {
            return await _mpvClient.SeekAsync(_stateStore.GetSettingsSnapshot().MpvPipeName, deltaSeconds).ConfigureAwait(false);
        }

        if (TryGetSmtcSession(sessionId, out var smtc))
        {
            try
            {
                var timeline = smtc.GetTimelineProperties();
                var playback = smtc.GetPlaybackInfo();
                if (playback != null && timeline != null && timeline.EndTime > timeline.StartTime)
                {
                    bool isPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    long now = Environment.TickCount64;
                    long baseTicks = timeline.Position.Ticks;
                    long currentTicks = baseTicks;
                    bool usedOptimistic = false;

                    lock (_sessionsLock)
                    {
                        if (_optimisticSeekPos.TryGetValue(sessionId, out var opt))
                        {
                            if (now < opt.UntilTick && Math.Abs(baseTicks - opt.BaseTimelineTicks) < TimeSpan.TicksPerSecond)
                            {
                                currentTicks = opt.TargetTicks + (isPlaying ? TimeSpan.FromMilliseconds(Math.Max(0, now - opt.RecordedTick)).Ticks : 0);
                                usedOptimistic = true;
                            }
                            else
                            {
                                _optimisticSeekPos.Remove(sessionId);
                            }
                        }
                    }

                    if (!usedOptimistic && isPlaying && timeline.LastUpdatedTime > DateTimeOffset.MinValue)
                    {
                        var elapsed = DateTimeOffset.UtcNow - timeline.LastUpdatedTime;
                        if (elapsed > TimeSpan.Zero && elapsed < TimeSpan.FromMinutes(1))
                            currentTicks += elapsed.Ticks;
                    }

                    long targetTicks = currentTicks + TimeSpan.FromSeconds(deltaSeconds).Ticks;
                    targetTicks = Math.Clamp(targetTicks, timeline.StartTime.Ticks, timeline.EndTime.Ticks);
                    bool ok = await smtc.TryChangePlaybackPositionAsync(targetTicks).AsTask().ConfigureAwait(false);
                    if (ok)
                    {
                        lock (_sessionsLock)
                        {
                            _optimisticSeekPos[sessionId] = (baseTicks, targetTicks, now, now + 900);
                        }
                    }
                    return ok;
                }
            }
            catch { }
        }
        return false;
    }

    public async Task<int?> SetSessionVolumeAsync(string sessionId, float level, bool isUserAction = false)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return null;

        float clamped = Math.Clamp(level, 0f, 1f);
        int pct = (int)MathF.Round(clamped * 100f);

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            bool nextMuted = pct == 0;
            UpdateCachedVolumeState(sessionId, clamped, nextMuted);
            bool ok = await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "set_volume", pct).ConfigureAwait(false);

            // Older v1 extensions (before browser reload) did not handle set_volume, so fall back to browser WASAPI volume
            if (_bridgeServer.GetConnectionProtocolVersion(bTarget.ConnectionId) < 2)
            {
                _audioService.SetAppVolume(info.ProcessIds, clamped);
            }
            return ok ? pct : null;
        }

        bool desktopMuted = clamped > 0.005f ? false : info.IsMuted;
        if (isUserAction)
            MarkUserAudioAttenuation(info, desktopMuted, clamped);
        UpdateCachedVolumeState(sessionId, clamped, desktopMuted);
        EnqueueDesktopVolume(sessionId, info.ProcessIds, clamped);
        return pct;
    }

    private void EnqueueDesktopVolume(string sessionId, int[] pids, float clamped)
    {
        bool startWorker = false;
        PendingDesktopVolume pending;
        lock (_sessionsLock)
        {
            if (!_pendingDesktopVolumes.TryGetValue(sessionId, out pending!))
            {
                pending = new PendingDesktopVolume();
                _pendingDesktopVolumes[sessionId] = pending;
            }
            pending.Pids = pids;
            pending.Level = clamped;
            pending.Version++;
            if (!pending.WorkerRunning)
            {
                pending.WorkerRunning = true;
                startWorker = true;
            }
        }

        if (!startWorker)
            return;

        _ = Task.Run(() =>
        {
            while (true)
            {
                int[] runPids;
                float runLevel;
                long runVer;
                lock (_sessionsLock)
                {
                    runPids = pending.Pids;
                    runLevel = pending.Level;
                    runVer = pending.Version;
                }

                try
                {
                    _audioService.SetAppVolume(runPids, runLevel);
                }
                catch { }

                lock (_sessionsLock)
                {
                    if (pending.Version == runVer)
                    {
                        pending.WorkerRunning = false;
                        if (_pendingDesktopVolumes.Count > 32)
                            _pendingDesktopVolumes.Remove(sessionId);
                        break;
                    }
                }
            }
        });
    }

    public async Task<int?> AdjustSessionVolumeAsync(string sessionId, float delta, bool isUserAction = false)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return null;

        if (info.Source == SessionSource.BrowserBridge)
        {
            float baseVol = info.IsMuted && delta > 0f && info.Volume <= 0.005f ? 0f : info.Volume;
            float next = Math.Clamp(baseVol + delta, 0f, 1f);
            return await SetSessionVolumeAsync(sessionId, next, isUserAction).ConfigureAwait(false);
        }

        int? pct = _audioService.AdjustAppVolume(info.ProcessIds, delta);
        if (pct.HasValue)
        {
            float nextVol = Math.Clamp(pct.Value / 100f, 0f, 1f);
            bool nextMuted = delta > 0f ? false : info.IsMuted;
            if (isUserAction)
                MarkUserAudioAttenuation(info, nextMuted, nextVol);
            UpdateCachedVolumeState(sessionId, nextVol, nextMuted);
        }
        return pct;
    }

    public async Task<bool?> ToggleSessionMuteAsync(string sessionId)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return null;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            bool nextMuted = !info.IsMuted;
            float nextVol = (!nextMuted && info.Volume <= 0.005f) ? 0.5f : info.Volume;
            UpdateCachedVolumeState(sessionId, nextVol, nextMuted);
            bool ok = await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "toggle_mute").ConfigureAwait(false);

            if (_bridgeServer.GetConnectionProtocolVersion(bTarget.ConnectionId) < 2)
            {
                _audioService.ToggleAppMute(info.ProcessIds);
            }
            return ok ? nextMuted : null;
        }

        bool? result = await Task.Run(() => _audioService.ToggleAppMute(info.ProcessIds)).ConfigureAwait(false);
        if (result.HasValue)
        {
            float nextVol = (!result.Value && info.Volume <= 0.005f) ? 0.5f : info.Volume;
            MarkUserAudioAttenuation(info, result.Value, nextVol);
            UpdateCachedVolumeState(sessionId, nextVol, result.Value);
        }
        return result;
    }

    private void MarkUserAudioAttenuation(MediaSessionInfo info, bool isMuted, float volume)
    {
        string gKey = ProcessResolver.NormalizeAppGroupKey(info.AppKey);
        if (string.IsNullOrEmpty(gKey))
            return;

        lock (_sessionsLock)
        {
            if (isMuted || volume < 0.99f)
                _userAttenuatedAudioGroups.Add(gKey);
            else
                _userAttenuatedAudioGroups.Remove(gKey);

            _audioLastHeardTick[gKey] = Environment.TickCount64;
        }
    }

    public async Task<bool> FocusSessionAsync(string sessionId)
    {
        var info = FindSessionInfo(sessionId);
        if (info == null) return false;

        if (info.Source == SessionSource.BrowserBridge && TryGetBridgeTarget(sessionId, out var bTarget))
        {
            await _bridgeServer.SendCommandAsync(bTarget.ConnectionId, bTarget.TabId, "focus").ConfigureAwait(false);
            await Task.Delay(120).ConfigureAwait(false);

            if (Win32.TryFocusProcessWindow(info.ProcessIds, info.Title))
            {
                nint fg = Win32.GetForegroundWindow();
                string fgTitle = fg != 0 ? Win32.GetWindowText(fg) : string.Empty;
                if (string.IsNullOrWhiteSpace(info.Title) ||
                    fgTitle.Contains(info.Title, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            nint uiaHwnd = await Task.Run(() =>
                UiAutomation.TrySelectBrowserTab(Win32.GetVisibleWindowsForPids(info.ProcessIds), info.Title, info.DisplayName, info.SiteKey)
            ).ConfigureAwait(false);
            if (uiaHwnd != 0)
                return Win32.TryFocusWindow(uiaHwnd);

            return Win32.TryFocusProcessWindow(info.ProcessIds, info.Title);
        }

        if (info.IsBrowser)
        {
            string? bKey = BrowserSiteScanner.ExtractBrowserKeyFromAppKey(info.AppKey) ?? info.AppKey;
            if (_bridgeServer.TryFindMatchingTab(bKey, info.SiteKey, info.Title, out string connId, out int tabId))
            {
                await _bridgeServer.SendCommandAsync(connId, tabId, "focus").ConfigureAwait(false);
                await Task.Delay(120).ConfigureAwait(false);
            }

            nint tabHwnd = await Task.Run(() =>
                UiAutomation.TrySelectBrowserTab(Win32.GetVisibleWindowsForPids(info.ProcessIds), info.Title, info.DisplayName, info.SiteKey)
            ).ConfigureAwait(false);
            if (tabHwnd != 0)
                return Win32.TryFocusWindow(tabHwnd);
        }

        if (Win32.TryFocusProcessWindow(info.ProcessIds, info.Title))
            return true;

        // Daemon-backed desktop apps (e.g. kopuzd.exe -> kopuz.exe) and tray-minimized apps with 0 visible windows
        if (!info.IsBrowser)
        {
            string? companionExe = ProcessResolver.TryResolveCompanionGuiExePath(info.ExePath);
            if (!string.IsNullOrEmpty(companionExe))
            {
                string procName = Path.GetFileNameWithoutExtension(companionExe);
                var companionPids = new List<int>();
                Process[]? procs = null;
                try
                {
                    procs = Process.GetProcessesByName(procName);
                    foreach (var p in procs)
                        companionPids.Add(p.Id);
                }
                catch
                {
                    // Ignore process enumeration errors
                }
                finally
                {
                    if (procs != null)
                    {
                        foreach (var p in procs)
                            p.Dispose();
                    }
                }

                if (companionPids.Count > 0 && Win32.TryFocusProcessWindow(companionPids, info.Title))
                    return true;
            }

            string? activateExe = companionExe ??
                (!string.IsNullOrWhiteSpace(info.ExePath) &&
                 File.Exists(info.ExePath) &&
                 !ProcessResolver.IsLikelyDaemonExeName(info.ExePath)
                    ? info.ExePath
                    : null);
            if (!string.IsNullOrEmpty(activateExe))
            {
                try
                {
                    using var _ = Process.Start(new ProcessStartInfo(activateExe) { UseShellExecute = true });
                    return true;
                }
                catch
                {
                    // Ignore activation launch failure
                }
            }
        }

        return false;
    }

    private void TouchAudioPeak(string appKey, bool isPlaying)
    {
        string gKey = ProcessResolver.NormalizeAppGroupKey(appKey);
        lock (_sessionsLock)
        {
            if (isPlaying)
                _audioLastPeakTick[gKey] = Environment.TickCount64;
            else
                _audioLastPeakTick.Remove(gKey);
        }
    }

    private void UpdateCachedVolumeState(string sessionId, float volume, bool isMuted)
    {
        bool updated = false;
        lock (_sessionsLock)
        {
            _optimisticVolume[sessionId] = (volume, isMuted, Environment.TickCount64 + 900);
            int idx = _currentSessions.FindIndex(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
            if (idx >= 0)
            {
                var cur = _currentSessions[idx];
                bool eff = cur.IsPlaying && !isMuted && volume > 0.005f;
                if (MathF.Abs(cur.Volume - volume) > 0.001f || cur.IsMuted != isMuted || cur.IsEffectivelyPlaying != eff)
                {
                    _currentSessions[idx] = new MediaSessionInfo
                    {
                        SessionId = cur.SessionId,
                        AppKey = cur.AppKey,
                        SiteKey = cur.SiteKey,
                        DisplayName = cur.DisplayName,
                        ExePath = cur.ExePath,
                        ProcessIds = cur.ProcessIds,
                        Title = cur.Title,
                        Artist = cur.Artist,
                        IsPlaying = cur.IsPlaying,
                        IsEffectivelyPlaying = eff,
                        IsBrowser = cur.IsBrowser,
                        IsVideoLikely = cur.IsVideoLikely,
                        IsMuted = isMuted,
                        Volume = volume,
                        Source = cur.Source,
                        IsPassiveTab = cur.IsPassiveTab
                    };
                    updated = true;
                }
            }
        }
        if (updated)
            _ = Task.Run(() => SessionsUpdated?.Invoke());
    }

    private void PruneExpiredSeekPos()
    {
        if (_optimisticSeekPos.Count == 0)
            return;
        long now = Environment.TickCount64;
        List<string>? expired = null;
        foreach (var kv in _optimisticSeekPos)
        {
            if (now >= kv.Value.UntilTick)
                (expired ??= []).Add(kv.Key);
        }
        if (expired != null)
        {
            foreach (string k in expired)
                _optimisticSeekPos.Remove(k);
        }
    }

    private static (int Length, ulong H1, ulong H2) ComputeIconSignature(string s)
    {
        ulong h1 = 14695981039346656037UL;
        ulong h2 = 1099511628211UL ^ (ulong)s.Length;
        for (int i = 0; i < s.Length; i++)
        {
            uint c = s[i];
            h1 = (h1 ^ c) * 1099511628211UL;
            h2 = ((h2 << 7) | (h2 >> 57)) ^ (c * 2654435761UL);
        }
        return (s.Length, h1, h2);
    }

    private MediaSessionInfo? FindSessionInfo(string sessionId)
    {
        lock (_sessionsLock)
        {
            return _currentSessions.Find(s => string.Equals(s.SessionId, sessionId, StringComparison.Ordinal));
        }
    }

    private bool TryGetSmtcSession(string sessionId, out GlobalSystemMediaTransportControlsSession session)
    {
        lock (_sessionsLock)
        {
            return _smtcSessions.TryGetValue(sessionId, out session!);
        }
    }

    private bool TryGetBridgeTarget(string sessionId, out (string ConnectionId, int TabId) target)
    {
        lock (_sessionsLock)
        {
            return _bridgeTargets.TryGetValue(sessionId, out target);
        }
    }

    private static bool AreSessionListsEquivalent(List<MediaSessionInfo> a, List<MediaSessionInfo> b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a.Count != b.Count)
            return false;

        for (int i = 0; i < a.Count; i++)
        {
            var x = a[i];
            var y = b[i];
            if (!string.Equals(x.SessionId, y.SessionId, StringComparison.Ordinal) ||
                !string.Equals(x.AppKey, y.AppKey, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(x.SiteKey, y.SiteKey, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(x.DisplayName, y.DisplayName, StringComparison.Ordinal) ||
                !string.Equals(x.ExePath, y.ExePath, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(x.Title, y.Title, StringComparison.Ordinal) ||
                !string.Equals(x.Artist, y.Artist, StringComparison.Ordinal) ||
                x.IsPlaying != y.IsPlaying ||
                x.IsEffectivelyPlaying != y.IsEffectivelyPlaying ||
                x.IsBrowser != y.IsBrowser ||
                x.IsVideoLikely != y.IsVideoLikely ||
                x.IsMuted != y.IsMuted ||
                (int)MathF.Round(x.Volume * 100f) != (int)MathF.Round(y.Volume * 100f) ||
                x.IsPassiveTab != y.IsPassiveTab ||
                x.IsActiveTab != y.IsActiveTab ||
                x.Source != y.Source ||
                !x.ProcessIds.AsSpan().SequenceEqual(y.ProcessIds))
            {
                return false;
            }
        }
        return true;
    }

    public void Dispose()
    {
        lock (_debounceLock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _debounceTimer.Dispose(); } catch { }
        }
        _bridgeServer.SessionsChanged -= OnBridgeSessionsChanged;
        _stateStore.StateChanged -= OnStateStoreChanged;
        if (_smtcManager != null)
        {
            try
            {
                _smtcManager.SessionsChanged -= OnSmtcSessionsChanged;
                _smtcManager.CurrentSessionChanged -= OnSmtcCurrentSessionChanged;
            }
            catch { }
        }
        _refreshLock.Dispose();
        _smtcInitLock.Dispose();
    }
}
