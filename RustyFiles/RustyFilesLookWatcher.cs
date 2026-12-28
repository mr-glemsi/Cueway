namespace Cueway.RustyFiles;

/// <summary>
/// Event-driven watcher for rustyfiles' look.json using FileSystemWatcher (ReadDirectoryChangesW).
/// Handles atomic replace (write tmp + rename), transient sharing errors, bursts via one-shot debounce,
/// and missing parent directory recovery without periodic polling.
/// </summary>
internal sealed class RustyFilesLookWatcher : IDisposable
{
    private const int DebounceMs = 65;

    private readonly RustyFilesLaunchOptions _launchOptions;
    private readonly string? _lookFilePath;
    private readonly string? _watchDirectory;
    private readonly string _lookFileName;
    private readonly object _sync = new();

    private FileSystemWatcher? _watcher;
    private System.Threading.Timer? _debounceTimer;
    private RustyFilesResolvedLook _current;
    private bool _disposed;

    public event Action<RustyFilesResolvedLook>? LookChanged;

    public string? LookFilePath => _lookFilePath;

    public RustyFilesResolvedLook Current
    {
        get
        {
            lock (_sync)
                return _current;
        }
    }

    public RustyFilesLookWatcher(RustyFilesLaunchOptions launchOptions, string? lookFilePathOverride = null)
    {
        _launchOptions = launchOptions;
        _lookFilePath = lookFilePathOverride ?? RustyFilesLookResolver.ResolveLookFilePath();
        _watchDirectory = !string.IsNullOrWhiteSpace(_lookFilePath)
            ? Path.GetDirectoryName(_lookFilePath)
            : null;
        _lookFileName = !string.IsNullOrWhiteSpace(_lookFilePath)
            ? Path.GetFileName(_lookFilePath)
            : "look.json";

        if (RustyFilesLookResolver.TryReadFromFile(_lookFilePath, _launchOptions, out var loaded, out _) && loaded != null)
            _current = loaded;
        else
            _current = RustyFilesLookResolver.BuildFallback(_launchOptions);
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed || _watcher != null)
                return;

            TryStartWatcherLocked();
        }
    }

    /// <summary>
    /// Re-evaluates look.json or Windows system theme fallback (e.g. on WM_SETTINGCHANGE).
    /// </summary>
    public void RefreshNow()
    {
        ReloadAndNotify();
    }

    private void TryStartWatcherLocked()
    {
        if (string.IsNullOrWhiteSpace(_watchDirectory) || !Directory.Exists(_watchDirectory))
            return;

        try
        {
            var fsw = new FileSystemWatcher(_watchDirectory)
            {
                // Watch all files in the directory because rustyfiles atomically writes
                // look.json.tmp and renames it onto look.json.
                Filter = "*.*",
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName |
                               NotifyFilters.LastWrite |
                               NotifyFilters.CreationTime |
                               NotifyFilters.Size
            };

            fsw.Changed += OnFileEvent;
            fsw.Created += OnFileEvent;
            fsw.Deleted += OnFileEvent;
            fsw.Renamed += OnRenamedEvent;
            fsw.Error += OnWatcherError;
            fsw.EnableRaisingEvents = true;
            _watcher = fsw;
        }
        catch
        {
            // Keep running cleanly with current/fallback look if directory watching is unavailable.
        }
    }

    private bool MatchesTarget(string? nameOrPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath))
            return false;
        string name = Path.GetFileName(nameOrPath);
        return string.Equals(name, _lookFileName, StringComparison.OrdinalIgnoreCase);
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (MatchesTarget(e.Name) || MatchesTarget(e.FullPath))
            ScheduleReload();
    }

    private void OnRenamedEvent(object sender, RenamedEventArgs e)
    {
        if (MatchesTarget(e.Name) || MatchesTarget(e.FullPath) ||
            MatchesTarget(e.OldName) || MatchesTarget(e.OldFullPath))
        {
            ScheduleReload();
        }
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            DisposeWatcherLocked();
            TryStartWatcherLocked();
        }
        ScheduleReload();
    }

    private void ScheduleReload()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _debounceTimer ??= new System.Threading.Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);
            try
            {
                _debounceTimer.Change(DebounceMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private void OnDebounceElapsed(object? _)
    {
        ReloadAndNotify();
    }

    private void ReloadAndNotify()
    {
        if (_disposed)
            return;

        RustyFilesResolvedLook? next = null;
        if (RustyFilesLookResolver.TryReadFromFile(_lookFilePath, _launchOptions, out var loaded, out bool missing) && loaded != null)
        {
            next = loaded;
        }
        else if (missing)
        {
            next = RustyFilesLookResolver.BuildFallback(_launchOptions);
        }
        else
        {
            // Transiently corrupt / partially locked file: preserve previous valid look without flashing.
            return;
        }

        bool changed = false;
        lock (_sync)
        {
            if (_disposed)
                return;
            if (!_current.ValueEquals(next))
            {
                _current = next;
                changed = true;
            }
        }

        if (changed)
            LookChanged?.Invoke(next);
    }

    private void DisposeWatcherLocked()
    {
        if (_watcher == null)
            return;

        try
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnFileEvent;
            _watcher.Created -= OnFileEvent;
            _watcher.Deleted -= OnFileEvent;
            _watcher.Renamed -= OnRenamedEvent;
            _watcher.Error -= OnWatcherError;
            _watcher.Dispose();
        }
        catch
        {
        }
        finally
        {
            _watcher = null;
        }
    }

    public void Dispose()
    {
        System.Threading.Timer? timer;
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            DisposeWatcherLocked();
            timer = _debounceTimer;
            _debounceTimer = null;
        }

        try { timer?.Dispose(); } catch { }
    }
}
