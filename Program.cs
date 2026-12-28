using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cueway.Audio;
using Cueway.Config;
using Cueway.Input;
using Cueway.Interop;
using Cueway.Media;
using Cueway.Routing;
using Cueway.RustyFiles;
using Cueway.Startup;
using Cueway.Localization;
using Cueway.UI;

namespace Cueway;

internal static unsafe class Program
{
    private const nuint TIMER_REFRESH_POLL = 8001;
    private const nuint TIMER_SLEEP_TICK = 8002;
    private const uint POLL_INTERVAL_VISIBLE_MS = 2000;
    private const uint POLL_INTERVAL_HIDDEN_ACTIVE_MS = 3500;
    private const uint POLL_INTERVAL_HIDDEN_IDLE_MS = 6000;

    private static nint _discoveredExistingHwnd;
    private static uint _discoveredExistingPid;

    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            WriteCrashLog("UnhandledException", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteCrashLog("UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        var launch = RustyFilesLaunchOptions.Parse(args);
        if (DistributionInfo.IsRustyFiles && launch.Uninstall)
        {
            return UninstallService.RunRustyFilesUninstall();
        }

        bool startMinimized = launch.StartMinimized;
        bool forceShowSettings = launch.ForceShowSettings;
        bool forceShow = launch.ForceShow;

        if (!EnsureSingleInstanceOrHandoff(launch))
            return 0;

        using var instanceMutex = new Mutex(true, @"Local\Cueway_SingleInstance_Mutex", out _);

        int coHr = Win32.CoInitializeEx(0, Win32.COINIT_APARTMENTTHREADED);
        bool coInit = coHr == 0 || coHr == 1;

        nuint gdipToken = 0;
        var gdipInput = new GdiPlus.GdiplusStartupInput { GdiplusVersion = 1, SuppressExternalCodecs = 1 };
        GdiPlus.GdiplusStartup(out gdipToken, &gdipInput, 0);

        try
        {
            using var bridgeServer = new BrowserBridgeServer();
            bridgeServer.Start();
            using var stateStore = new StateStore();
            using var rfLookWatcher = DistributionInfo.IsRustyFiles
                ? new RustyFilesLookWatcher(launch)
                : null;
            if (rfLookWatcher != null && stateStore.GetSettingsSnapshot().FollowRustyFilesAppearance)
            {
                var initialLook = rfLookWatcher.Current;
                Theme.SetRuntimeAppearance(initialLook);
                Strings.SetRuntimeFontOverride(initialLook.FontFamily);
                if (!string.IsNullOrWhiteSpace(initialLook.LanguageCode))
                    Strings.SetRuntimeLanguageOverride(initialLook.LanguageCode);
                Win32.SyncWin32DarkMenus(!Theme.IsLight);
            }
            var startupService = new StartupService();
            if (startupService.IsMsixPackaged)
            {
                Win32.RegisterApplicationRestart(
                    startMinimized ? "--minimized" : null,
                    Win32.RESTART_NO_CRASH | Win32.RESTART_NO_HANG);

                if (!stateStore.GetSettingsSnapshot().StoreDesktopShortcutCreated)
                {
                    _ = Task.Run(() =>
                    {
                        if (startupService.EnsureStoreDesktopShortcut())
                            stateStore.UpdateSettings(s => s.StoreDesktopShortcutCreated = true);
                    });
                }
            }
            using var updateService = new AppUpdateService();
            using var audioService = new CoreAudioService();
            using var sessionManager = new MediaSessionManager(stateStore, audioService, bridgeServer);
            using var engine = new MediaRouterEngine(stateStore, audioService, sessionManager);
            using var iconRenderer = new DynamicIconRenderer();

            using var mainWindow = new MainWindow(stateStore, sessionManager, engine, iconRenderer, startupService, bridgeServer, updateService);
            updateService.SetOwnerWindow(mainWindow.Handle, mainWindow.BeginInvoke);
            using var tray = new TrayController(mainWindow.Handle, iconRenderer, stateStore, updateService, () => engine.GetSleepTimerRemaining());
            using var flyout = new TrayFlyoutWindow(stateStore, engine, iconRenderer, () => tray.TryGetIconRect());
            using var osd = new OsdOverlayWindow(iconRenderer);

            if (rfLookWatcher != null)
            {
                mainWindow.RustyFilesAppearanceUpdated += look =>
                {
                    flyout.ApplyRustyFilesLook(look);
                    tray.ForceRefresh(engine.GetSnapshot());
                };
                mainWindow.SystemSettingsChanged += () => rfLookWatcher.RefreshNow();
                rfLookWatcher.LookChanged += look => mainWindow.BeginInvoke(() => mainWindow.SetRustyFilesLook(look));
                mainWindow.SetRustyFilesLook(rfLookWatcher.Current, isInitial: true);
                rfLookWatcher.Start();
            }
            using var keyboardHook = new KeyboardHookService(mainWindow.Handle, stateStore, engine);
            mainWindow.ConfigureKeyboardHook(keyboardHook);
            keyboardHook.ToggleWindowRequested += () => mainWindow.BeginInvoke(() => mainWindow.ToggleVisibility());
            using var trayWheelHook = new TrayWheelHookService(stateStore, () => tray.TryGetIconRect(), engine, mainWindow.BeginInvoke);

            bool isWindowVisible = false;
            bool hasLiveSessions = false;
            bool hasActivePlaybackOrMic = false;
            uint currentPollMs = 0;
            uint currentSleepTickMs = 0;

            void UpdatePollTimer()
            {
                bool micWatch = stateStore.GetSettingsSnapshot().MicDuckingEnabled && hasActivePlaybackOrMic;
                uint desired = isWindowVisible
                    ? POLL_INTERVAL_VISIBLE_MS
                    : (hasLiveSessions ? (micWatch ? POLL_INTERVAL_VISIBLE_MS : POLL_INTERVAL_HIDDEN_ACTIVE_MS) : POLL_INTERVAL_HIDDEN_IDLE_MS);
                if (desired != currentPollMs && mainWindow.Handle != 0)
                {
                    currentPollMs = desired;
                    Win32.SetTimer(mainWindow.Handle, TIMER_REFRESH_POLL, desired, 0);
                }
            }

            void UpdateSleepTickTimer()
            {
                if (mainWindow.Handle == 0)
                    return;
                var rem = engine.GetSleepTimerRemaining();
                if (!rem.HasValue)
                {
                    if (currentSleepTickMs != 0)
                    {
                        currentSleepTickMs = 0;
                        Win32.KillTimer(mainWindow.Handle, TIMER_SLEEP_TICK);
                    }
                    return;
                }

                uint desired;
                if (isWindowVisible || flyout.IsVisible || rem.Value.TotalMilliseconds <= 15_000)
                    desired = 1000;
                else
                    desired = (uint)Math.Clamp((long)(rem.Value.TotalMilliseconds - 11_000), 1000, 15_000);

                if (desired != currentSleepTickMs)
                {
                    currentSleepTickMs = desired;
                    Win32.SetTimer(mainWindow.Handle, TIMER_SLEEP_TICK, desired, 0);
                }
            }

            void ShutdownApp()
            {
                Win32.KillTimer(mainWindow.Handle, TIMER_REFRESH_POLL);
                Win32.KillTimer(mainWindow.Handle, TIMER_SLEEP_TICK);
                Win32.PostQuitMessage(0);
            }

            mainWindow.ExitRequested += ShutdownApp;
            mainWindow.VisibilityChanged += visible =>
            {
                isWindowVisible = visible;
                if (visible)
                    flyout.Hide();
                engine.SetUiVisible(visible || flyout.IsVisible);
                UpdatePollTimer();
                UpdateSleepTickTimer();
            };

            void TrimIfAllUiHidden()
            {
                if (!Win32.IsWindowVisible(mainWindow.Handle) && !flyout.IsVisible)
                {
                    engine.SetUiVisible(false);
                    UpdateSleepTickTimer();
                    GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
                    Win32.TrimWorkingSet();
                }
            }
            mainWindow.IdleResourcesReleased += TrimIfAllUiHidden;
            flyout.IdleResourcesReleased += TrimIfAllUiHidden;

            mainWindow.ConfigureHostHooks(
                onTimer: timerId =>
                {
                    if (timerId == TIMER_REFRESH_POLL)
                    {
                        _ = sessionManager.RefreshAsync();
                        return true;
                    }
                    if (timerId == TIMER_SLEEP_TICK)
                    {
                        engine.TickSleepTimer();
                        UpdateSleepTickTimer();
                        return true;
                    }
                    keyboardHook.HandleTimer(timerId);
                    return false;
                },
                onWakeOrUnlock: () =>
                {
                    keyboardHook.OnSystemWakeOrUnlock();
                    trayWheelHook.OnSystemWakeOrUnlock();
                    _ = sessionManager.RefreshAsync();
                },
                onTaskbarCreated: () =>
                {
                    trayWheelHook.InvalidateRectCache();
                    tray.AddOrRestore(engine.GetSnapshot());
                },
                onTrayMessage: (wp, lp) => tray.HandleTrayMessage(wp, lp, engine.GetSnapshot()),
                onRefreshHooks: () =>
                {
                    keyboardHook.ForceRefreshHook();
                    trayWheelHook.OnSystemWakeOrUnlock();
                });

            tray.ToggleFlyoutRequested += () =>
            {
                _ = sessionManager.RefreshAsync();
                flyout.Toggle();
                engine.SetUiVisible(isWindowVisible || flyout.IsVisible);
                UpdateSleepTickTimer();
            };
            tray.ShowMainWindowRequested += () =>
            {
                flyout.Hide();
                mainWindow.ShowAndFocus();
            };
            tray.OpenSettingsRequested += () =>
            {
                flyout.Hide();
                mainWindow.ShowAndFocus(settingsTab: true);
            };
            tray.OpenUpdateRequested += () =>
            {
                flyout.Hide();
                mainWindow.ShowAndFocus();
            };
            flyout.OpenDashboardRequested += () => mainWindow.ShowAndFocus(settingsTab: false);
            flyout.OpenSettingsRequested += () => mainWindow.ShowAndFocus(settingsTab: true);
            flyout.OpenAppsRequested += () => mainWindow.ShowAndFocus(appsTab: true);
            tray.ToggleManualLockRequested += () => engine.ToggleManualLockOnActiveOrSelected();
            tray.SleepTimerSelected += mins => engine.StartSleepTimer(mins);
            tray.SleepTimerCancelRequested += () => engine.CancelSleepTimer();
            tray.ExitRequested += ShutdownApp;

            stateStore.StateChanged += () => mainWindow.BeginInvoke(() => UpdatePollTimer());
            audioService.OutputDevicesChanged += () =>
            {
                if (!isWindowVisible && !flyout.IsVisible)
                    return;
                mainWindow.BeginInvoke(() =>
                {
                    flyout.RefreshAudioDevices();
                    mainWindow.RefreshOutputDevices();
                });
            };
            engine.SleepTimerChanged += () => mainWindow.BeginInvoke(() =>
            {
                UpdateSleepTickTimer();
                tray.Update(engine.GetSnapshot());
                if (isWindowVisible)
                    mainWindow.RefreshVisuals(clearIcons: false);
            });

            engine.StateChanged += snap => mainWindow.BeginInvoke(() =>
            {
                tray.Update(snap);
                if (snap.Sessions.Count > 0 && (isWindowVisible || flyout.IsVisible))
                    iconRenderer.WarmupIconsAsync(snap.Sessions.Select(s => ((string?)s.AppKey, (string?)s.ExePath)));
                bool live = snap.Sessions.Count > 0;
                bool activePlayOrMic = engine.IsMicDuckingActive;
                if (!activePlayOrMic)
                {
                    for (int i = 0; i < snap.Sessions.Count; i++)
                    {
                        if (!snap.Sessions[i].IsPassiveTab && snap.Sessions[i].IsEffectivelyPlaying)
                        {
                            activePlayOrMic = true;
                            break;
                        }
                    }
                }
                if (live != hasLiveSessions || activePlayOrMic != hasActivePlaybackOrMic)
                {
                    hasLiveSessions = live;
                    hasActivePlaybackOrMic = activePlayOrMic;
                    UpdatePollTimer();
                }
            });
            engine.OsdRequested += msg => mainWindow.BeginInvoke(() => osd.ShowMessage(msg));
            iconRenderer.IconsUpdated += () => mainWindow.BeginInvoke(() =>
            {
                var snap = engine.GetSnapshot();
                if (snap.ActiveTarget != null)
                    tray.ForceRefresh(snap);
            });
            sessionManager.SiteIconReceived += (siteKey, iconDataUrl) =>
            {
                if (iconRenderer.CacheSiteIconFromDataUrl(siteKey, iconDataUrl))
                {
                    mainWindow.BeginInvoke(() =>
                    {
                        tray.ForceRefresh(engine.GetSnapshot());
                        mainWindow.InvalidateIconCache();
                        flyout.InvalidateIconCache();
                        iconRenderer.FlushRetiredIcons();
                        mainWindow.RefreshVisuals(clearIcons: false);
                        flyout.RefreshVisuals();
                    });
                }
            };
            updateService.UpdateAvailableNotified += ver => mainWindow.BeginInvoke(() =>
            {
                if (!Win32.IsWindowVisible(mainWindow.Handle))
                    osd.ShowMessage(new OsdMessage(Strings.OsdUpdateTitle, Strings.OsdUpdateBody(ver), null));
            });

            // Start remaining services
            audioService.StartEndpointNotifications();
            tray.AddOrRestore(engine.GetSnapshot());
            keyboardHook.Start();
            trayWheelHook.Start();

            bool showAtStart = forceShow || (!startMinimized &&
                (mainWindow.GuideInvitePending || !stateStore.GetSettingsSnapshot().StartMinimized));
            isWindowVisible = showAtStart;
            engine.SetUiVisible(showAtStart);
            UpdatePollTimer();
            _ = sessionManager.InitializeAsync();
            _ = startupService.SyncStartupRegistrationOnBootAsync();
            if (!showAtStart)
            {
                _ = Task.Delay(6000).ContinueWith(static _ => Win32.TrimWorkingSet());
            }

#if DEBUG
            string? previewArg = launch.DebugPreviewUpdateArg;
            if (!DistributionInfo.IsRustyFiles && previewArg != null)
            {
                updateService.ApplyDebugPreview(previewArg);
            }
            else if (!DistributionInfo.IsRustyFiles && stateStore.GetSettingsSnapshot().AutoCheckUpdates)
            {
                _ = updateService.CheckForUpdatesAsync(silent: true, initialDelayMs: showAtStart ? 1200 : 5000);
            }
#else
            if (!DistributionInfo.IsRustyFiles && stateStore.GetSettingsSnapshot().AutoCheckUpdates)
            {
                _ = updateService.CheckForUpdatesAsync(silent: true, initialDelayMs: showAtStart ? 1200 : 5000);
            }
#endif

            if (showAtStart)
            {
                mainWindow.ShowAndFocus(settingsTab: forceShowSettings);
            }

            // Win32 STA message loop
            var msg = new Win32.MSG();
            int gm;
            while ((gm = Win32.GetMessageW(&msg, 0, 0, 0)) > 0)
            {
                try
                {
                    Win32.TranslateMessage(&msg);
                    Win32.DispatchMessageW(&msg);
                }
                catch (Exception ex)
                {
                    WriteCrashLog("MessageLoop", ex);
                }
            }
            if (gm == -1)
            {
                WriteCrashLog("GetMessageW(-1)", null);
            }
        }
        finally
        {
            if (gdipToken != 0)
                GdiPlus.GdiplusShutdown(gdipToken);
            if (coInit)
                Win32.CoUninitialize();
        }

        return 0;
    }

    private static void WriteCrashLog(string source, Exception? ex)
    {
        try
        {
            string dir = DistributionInfo.GetCacheDirectory();
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "crash.log");
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{source}] {ex?.ToString() ?? "Unknown error"}{Environment.NewLine}{Environment.NewLine}";
            if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
            {
                File.WriteAllText(path, entry);
            }
            else
            {
                File.AppendAllText(path, entry);
            }
        }
        catch
        {
            // Ignore logging errors during shutdown/crash
        }
    }

    private static bool EnsureSingleInstanceOrHandoff(RustyFilesLaunchOptions launch)
    {
        Mutex? startupMutex = null;
        bool mutexAcquired = false;
        try
        {
            startupMutex = new Mutex(false, @"Local\Cueway_Startup_Mutex");
            try
            {
                mutexAcquired = startupMutex.WaitOne(3000);
            }
            catch (AbandonedMutexException)
            {
                mutexAcquired = true;
            }
        }
        catch
        {
            startupMutex?.Dispose();
            startupMutex = null;
        }

        try
        {
            int currentPid = Environment.ProcessId;
            string? currentExe = Environment.ProcessPath;

            // Check for an active Cueway main window first so cross-edition coexistence is safe and deterministic.
            _discoveredExistingHwnd = 0;
            _discoveredExistingPid = 0;
            Win32.EnumWindows(&FindExistingMainWindowProc, 0);

            if (DistributionInfo.IsRustyFiles)
            {
                string? addonRoot = DistributionInfo.TryGetRustyFilesAddonRootDirectory(currentExe);
                if (_discoveredExistingHwnd != 0 && _discoveredExistingPid != 0 && _discoveredExistingPid != (uint)currentPid)
                {
                    string? otherExe = Win32.TryGetProcessImagePath(_discoveredExistingPid);
                    bool sameExe = !string.IsNullOrWhiteSpace(currentExe) &&
                                   !string.IsNullOrWhiteSpace(otherExe) &&
                                   string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(otherExe), StringComparison.OrdinalIgnoreCase);

                    if (sameExe)
                    {
                        // Same RustyFiles version already running: bring its window to front and exit cleanly.
                        Win32.PostMessageW(_discoveredExistingHwnd, MainWindow.WM_APP_SHOW_INSTANCE,
                            launch.ForceShowSettings ? (nuint)1 : (nuint)0, 0);
                        return false;
                    }

                    bool sameAddonRoot = !string.IsNullOrWhiteSpace(addonRoot) &&
                                         DistributionInfo.IsPathInsideDirectory(otherExe, addonRoot);
                    if (sameAddonRoot)
                    {
                        // RustyFiles updated Cueway to a new version folder: ask the older version to exit gracefully.
                        Win32.PostMessageW(_discoveredExistingHwnd, MainWindow.WM_APP_SHUTDOWN_INSTANCE, 0, 0);
                        WaitForPidGracefulExit(_discoveredExistingPid, 2500);
                        return true;
                    }

                    // Another edition (Standalone or Microsoft Store) is running: NEVER force-kill it.
                    // Resolve UI language from look.json / --lang so the notice matches the user's language.
                    try
                    {
                        using var tempLook = new RustyFilesLookWatcher(launch);
                        if (!string.IsNullOrWhiteSpace(tempLook.Current.LanguageCode))
                            Strings.SetRuntimeLanguageOverride(tempLook.Current.LanguageCode);
                    }
                    catch
                    {
                    }

                    if (!launch.StartMinimized)
                    {
                        Win32.MessageBoxW(
                            0,
                            Strings.MsgAnotherCuewayRunningBody,
                            Strings.MsgAnotherCuewayRunningTitle,
                            Win32.MB_OK | Win32.MB_ICONINFORMATION | Win32.MB_SETFOREGROUND);
                    }
                    return false;
                }

                // Also check for any orphaned RustyFiles process without a main window yet inside the same add-on folder.
                if (!string.IsNullOrWhiteSpace(addonRoot))
                {
                    try
                    {
                        foreach (var p in Process.GetProcessesByName("cueway"))
                        {
                            try
                            {
                                if (p.Id == currentPid) continue;
                                string? img = Win32.TryGetProcessImagePath((uint)p.Id);
                                if (!DistributionInfo.IsPathInsideDirectory(img, addonRoot))
                                {
                                    // Another edition is active; do not run concurrently.
                                    return false;
                                }
                            }
                            finally
                            {
                                p.Dispose();
                            }
                        }
                    }
                    catch
                    {
                    }
                }

                return true;
            }

            // Standalone / Microsoft Store single-instance behavior:
            // Preserve seamless restart for same edition, while refusing to force-kill an unrelated RustyFiles add-on edition.
            if (_discoveredExistingHwnd != 0 && _discoveredExistingPid != 0 && _discoveredExistingPid != (uint)currentPid)
            {
                string? otherExe = Win32.TryGetProcessImagePath(_discoveredExistingPid);
                if (!string.IsNullOrWhiteSpace(otherExe) &&
                    otherExe.Contains(@"\rustyfiles-addons\", StringComparison.OrdinalIgnoreCase))
                {
                    if (!launch.StartMinimized)
                    {
                        Win32.MessageBoxW(
                            0,
                            Strings.MsgAnotherCuewayRunningBody,
                            Strings.MsgAnotherCuewayRunningTitle,
                            Win32.MB_OK | Win32.MB_ICONINFORMATION | Win32.MB_SETFOREGROUND);
                    }
                    return false;
                }
            }

            string currentName;
            using (var self = Process.GetCurrentProcess())
                currentName = self.ProcessName;

            Process[] existing;
            try
            {
                existing = Process.GetProcessesByName(currentName);
            }
            catch
            {
                return true;
            }

            var others = new List<Process>();
            foreach (var p in existing)
            {
                if (p.Id != currentPid)
                {
                    string? img = Win32.TryGetProcessImagePath((uint)p.Id);
                    if (!string.IsNullOrWhiteSpace(img) &&
                        img.Contains(@"\rustyfiles-addons\", StringComparison.OrdinalIgnoreCase))
                    {
                        p.Dispose();
                        continue;
                    }
                    others.Add(p);
                }
                else
                {
                    p.Dispose();
                }
            }

            if (others.Count == 0)
                return true;

            // Ask any previous Standalone/Store Cueway (or legacy WinMediaRouter) window to exit gracefully
            Win32.EnumWindows(&NotifyOldWindowProc, 0);

            var deadline = Environment.TickCount64 + 1200;
            foreach (var proc in others)
            {
                try
                {
                    int waitMs = (int)Math.Max(50, deadline - Environment.TickCount64);
                    if (!proc.WaitForExit(waitMs))
                    {
                        proc.Kill();
                        proc.WaitForExit(500);
                    }
                }
                catch { }
                finally
                {
                    proc.Dispose();
                }
            }

            return true;
        }
        finally
        {
            if (mutexAcquired)
            {
                try { startupMutex?.ReleaseMutex(); }
                catch { }
            }
            startupMutex?.Dispose();
        }
    }

    private static void WaitForPidGracefulExit(uint pid, int timeoutMs)
    {
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            proc.WaitForExit(timeoutMs);
        }
        catch
        {
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int FindExistingMainWindowProc(nint hwnd, nint lParam)
    {
        try
        {
            string cls = Win32.GetWindowClassName(hwnd);
            if (cls == "Cueway_MainWindow" || cls == "WinMediaRouter_MainWindow")
            {
                Win32.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0 && pid != Environment.ProcessId)
                {
                    _discoveredExistingHwnd = hwnd;
                    _discoveredExistingPid = pid;
                    return 0;
                }
            }
        }
        catch
        {
        }
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int NotifyOldWindowProc(nint hwnd, nint lParam)
    {
        try
        {
            string cls = Win32.GetWindowClassName(hwnd);
            if (cls == "Cueway_MainWindow" || cls == "WinMediaRouter_MainWindow")
            {
                Win32.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0 && pid != Environment.ProcessId)
                {
                    string? img = Win32.TryGetProcessImagePath(pid);
                    if (!string.IsNullOrWhiteSpace(img) &&
                        img.Contains(@"\rustyfiles-addons\", StringComparison.OrdinalIgnoreCase))
                    {
                        return 1;
                    }
                    Win32.PostMessageW(hwnd, MainWindow.WM_APP_SHUTDOWN_INSTANCE, 0, 0);
                }
            }
        }
        catch { }
        return 1;
    }
}
