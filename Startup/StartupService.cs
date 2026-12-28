using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using Cueway.Config;
using Cueway.Interop;
using Cueway.Localization;
using Windows.ApplicationModel;

namespace Cueway.Startup;

internal sealed class StartupService
{
    internal const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string StartupApprovedRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    internal const string StandaloneAppValueName = "Cueway";
    internal const string RustyFilesAppValueName = "CuewayRustyFiles";
    internal const string StandaloneTaskName = "Cueway";
    internal const string RustyFilesTaskName = "Cueway (RustyFiles)";
    private const string MsixStartupTaskId = "CuewayStartup";

    private static string AppValueName => DistributionInfo.IsRustyFiles ? RustyFilesAppValueName : StandaloneAppValueName;
    private static string TaskName => DistributionInfo.IsRustyFiles ? RustyFilesTaskName : StandaloneTaskName;

    private volatile bool _isScheduledTaskInstalled;
    private volatile bool _isScheduledTaskElevated;
    private volatile bool _isMsixStartupEnabled;
    private volatile bool _isRegistryStartupEnabled;
    private int _initialTaskStatusQueried;
    private readonly bool _isElevated;
    private readonly bool _isMsixPackaged;

    public bool IsElevated => _isElevated;
    public bool IsMsixPackaged => _isMsixPackaged;
    public bool IsScheduledTaskInstalled => _isScheduledTaskInstalled;
    public bool IsScheduledTaskElevated => _isScheduledTaskElevated;
    public bool IsStartupEnabled => (_isMsixPackaged ? _isMsixStartupEnabled : _isRegistryStartupEnabled) || _isScheduledTaskInstalled;

    public event Action? StatusChanged;

    public StartupService()
    {
        _isElevated = QueryIsElevated();
        _isMsixPackaged = DistributionInfo.IsMicrosoftStore;
    }

    internal static unsafe bool QueryIsElevated()
    {
        nint hToken = 0;
        try
        {
            if (!Win32.OpenProcessToken(Win32.GetCurrentProcess(), Win32.TOKEN_QUERY, out hToken) || hToken == 0)
                return false;

            uint elevation = 0;
            if (Win32.GetTokenInformation(hToken, Win32.TokenElevation, &elevation, sizeof(uint), out _))
                return elevation != 0;

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (hToken != 0) Win32.CloseHandle(hToken);
        }
    }

    public bool IsRegistryStartupEnabled()
    {
        if (_isMsixPackaged)
            return false;

        string? cmd = TryReadRegistryRunCommand();
        if (string.IsNullOrWhiteSpace(cmd))
        {
            _isRegistryStartupEnabled = false;
            return false;
        }

        string? exe = ExtractExecutablePath(cmd);
        bool enabled = !string.IsNullOrWhiteSpace(exe) && File.Exists(exe) && IsRegistryStartupApproved();
        _isRegistryStartupEnabled = enabled;
        return enabled;
    }

    internal static unsafe string? TryReadRegistryRunCommand(string? valueName = null)
    {
        string targetValue = valueName ?? AppValueName;
        nint hKey = 0;
        try
        {
            if (Win32.RegOpenKeyExW(Win32.HKEY_CURRENT_USER, RunSubKey, 0, Win32.KEY_READ, out hKey) != 0 || hKey == 0)
                return null;

            uint size = 0;
            if (Win32.RegQueryValueExW(hKey, targetValue, 0, out uint type, null, ref size) != 0 ||
                type != Win32.REG_SZ || size < 4 || size > 4096)
            {
                return null;
            }

            byte[] buf = new byte[size];
            fixed (byte* pBuf = buf)
            {
                if (Win32.RegQueryValueExW(hKey, targetValue, 0, out _, pBuf, ref size) != 0)
                    return null;
            }
            return Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0');
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hKey != 0) Win32.RegCloseKey(hKey);
        }
    }

    private static unsafe bool IsRegistryStartupApproved()
    {
        nint hKey = 0;
        try
        {
            if (Win32.RegOpenKeyExW(Win32.HKEY_CURRENT_USER, StartupApprovedRunSubKey, 0, Win32.KEY_READ, out hKey) != 0 || hKey == 0)
                return true;

            uint size = 0;
            if (Win32.RegQueryValueExW(hKey, AppValueName, 0, out _, null, ref size) != 0 || size == 0 || size > 64)
                return true;

            byte[] buf = new byte[size];
            fixed (byte* pBuf = buf)
            {
                if (Win32.RegQueryValueExW(hKey, AppValueName, 0, out _, pBuf, ref size) != 0 || size == 0)
                    return true;
            }
            // Windows Task Manager / Settings StartupApproved status byte: 0x02 / 0x06 = enabled, odd (0x03/0x01) = disabled
            return buf[0] == 0x02 || buf[0] == 0x06;
        }
        catch
        {
            return true;
        }
        finally
        {
            if (hKey != 0) Win32.RegCloseKey(hKey);
        }
    }

    private static void ClearStartupApprovedDisabledFlag()
    {
        nint hKey = 0;
        try
        {
            if (Win32.RegOpenKeyExW(Win32.HKEY_CURRENT_USER, StartupApprovedRunSubKey, 0, Win32.KEY_SET_VALUE, out hKey) == 0 && hKey != 0)
                Win32.RegDeleteValueW(hKey, AppValueName);
        }
        catch
        {
        }
        finally
        {
            if (hKey != 0) Win32.RegCloseKey(hKey);
        }
    }

    internal static string? ExtractExecutablePath(string cmdLine)
    {
        string trimmed = cmdLine.Trim();
        if (trimmed.Length == 0)
            return null;

        if (trimmed[0] == '"')
        {
            int endQuote = trimmed.IndexOf('"', 1);
            return endQuote > 1 ? trimmed[1..endQuote] : null;
        }

        int space = trimmed.IndexOf(' ');
        return space > 0 ? trimmed[..space] : trimmed;
    }

    public void EnsureScheduledTaskStatusLoaded()
    {
        if (Interlocked.CompareExchange(ref _initialTaskStatusQueried, 1, 0) == 0)
            _ = RefreshScheduledTaskStatusAsync();
    }

    public async Task SyncStartupRegistrationOnBootAsync()
    {
        if (_isMsixPackaged)
        {
            try
            {
                var task = await StartupTask.GetAsync(MsixStartupTaskId);
                bool enabled = task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
                if (_isMsixStartupEnabled != enabled)
                {
                    _isMsixStartupEnabled = enabled;
                    StatusChanged?.Invoke();
                }
            }
            catch
            {
            }
            return;
        }

        bool regEnabled = await Task.Run(() =>
        {
            string? cmd = TryReadRegistryRunCommand();
            string? desiredExe = DistributionInfo.IsRustyFiles
                ? DistributionInfo.TryGetSteadyExecutablePath()
                : Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(cmd) &&
                !string.IsNullOrWhiteSpace(desiredExe) &&
                File.Exists(desiredExe) &&
                IsRegistryStartupApproved())
            {
                string? registeredExe = ExtractExecutablePath(cmd);
                bool canRepairPath = !DistributionInfo.IsRustyFiles ||
                    DistributionInfo.IsPathInsideDirectory(registeredExe, DistributionInfo.TryGetRustyFilesAddonRootDirectory());
                if (canRepairPath && !string.Equals(registeredExe, desiredExe, StringComparison.OrdinalIgnoreCase))
                {
                    SetRegistryRun(true, cmd.Contains("--minimized", StringComparison.OrdinalIgnoreCase));
                }
                return true;
            }
            return IsRegistryStartupEnabled();
        }).ConfigureAwait(false);

        if (_isRegistryStartupEnabled != regEnabled)
        {
            _isRegistryStartupEnabled = regEnabled;
            StatusChanged?.Invoke();
        }
    }

    public async Task RefreshScheduledTaskStatusAsync()
    {
        Interlocked.Exchange(ref _initialTaskStatusQueried, 1);
        var (installed, elevated, regEnabled) = await Task.Run(() =>
        {
            bool taskOk = false;
            bool taskHighest = false;
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{TaskName}\" /XML")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = false
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    var readTask = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(3000))
                    {
                        try { p.Kill(); } catch { }
                    }
                    else
                    {
                        string xml = readTask.Wait(500) ? readTask.Result : string.Empty;
                        taskOk = p.ExitCode == 0;
                        taskHighest = taskOk && xml.Contains("HighestAvailable", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch
            {
            }

            bool regOk = false;
            if (!_isMsixPackaged)
            {
                string? cmd = TryReadRegistryRunCommand();
                string? desiredExe = DistributionInfo.IsRustyFiles
                    ? DistributionInfo.TryGetSteadyExecutablePath()
                    : Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(cmd) &&
                    !string.IsNullOrWhiteSpace(desiredExe) &&
                    File.Exists(desiredExe) &&
                    IsRegistryStartupApproved())
                {
                    string? registeredExe = ExtractExecutablePath(cmd);
                    bool canRepairPath = !DistributionInfo.IsRustyFiles ||
                        DistributionInfo.IsPathInsideDirectory(registeredExe, DistributionInfo.TryGetRustyFilesAddonRootDirectory());
                    if (canRepairPath && !string.Equals(registeredExe, desiredExe, StringComparison.OrdinalIgnoreCase))
                    {
                        SetRegistryRun(true, cmd.Contains("--minimized", StringComparison.OrdinalIgnoreCase));
                    }
                    regOk = true;
                }
                else
                {
                    regOk = IsRegistryStartupEnabled();
                }
            }

            return (taskOk, taskHighest, regOk);
        }).ConfigureAwait(false);

        bool startupStateChanged = false;
        if (_isMsixPackaged)
        {
            try
            {
                var task = await StartupTask.GetAsync(MsixStartupTaskId);
                bool enabled = task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
                if (_isMsixStartupEnabled != enabled)
                {
                    _isMsixStartupEnabled = enabled;
                    startupStateChanged = true;
                }
            }
            catch
            {
            }
        }
        else if (_isRegistryStartupEnabled != regEnabled)
        {
            _isRegistryStartupEnabled = regEnabled;
            startupStateChanged = true;
        }

        if (_isScheduledTaskInstalled != installed || _isScheduledTaskElevated != elevated || startupStateChanged)
        {
            _isScheduledTaskInstalled = installed;
            _isScheduledTaskElevated = elevated;
            StatusChanged?.Invoke();
        }
    }

    public async Task<(bool Success, string Message)> SetBasicStartupAsync(bool enabled, bool startMinimized)
    {
        if (_isMsixPackaged)
        {
            if (enabled)
            {
                if (_isScheduledTaskInstalled && (!_isScheduledTaskElevated || _isElevated))
                {
                    _ = InstallScheduledTaskAsync(startMinimized, _isScheduledTaskElevated);
                    return (true, Strings.MsgStartupOn);
                }

                try
                {
                    var task = await StartupTask.GetAsync(MsixStartupTaskId);
                    var state = await task.RequestEnableAsync();
                    if (state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy)
                    {
                        _isMsixStartupEnabled = true;
                        StatusChanged?.Invoke();
                        return (true, Strings.MsgStartupOn);
                    }

                    _isMsixStartupEnabled = false;
                    StatusChanged?.Invoke();
                    return state is StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy
                        ? (false, Strings.MsgStartupDisabledByWindows)
                        : (false, Strings.MsgStartupFail);
                }
                catch
                {
                    _isMsixStartupEnabled = false;
                    StatusChanged?.Invoke();
                    return (false, Strings.MsgStartupFail);
                }
            }
            else
            {
                try
                {
                    var task = await StartupTask.GetAsync(MsixStartupTaskId);
                    task.Disable();
                }
                catch
                {
                }

                _isMsixStartupEnabled = false;
                if (_isScheduledTaskInstalled)
                    await RemoveScheduledTaskAsync().ConfigureAwait(false);
                else
                    StatusChanged?.Invoke();
                return (true, Strings.MsgStartupOff);
            }
        }

        bool ok = SetBasicStartup(enabled, startMinimized);
        return (ok, ok ? (enabled ? Strings.MsgStartupOn : Strings.MsgStartupOff) : Strings.MsgStartupFail);
    }

    public bool SetBasicStartup(bool enabled, bool startMinimized)
    {
        if (_isMsixPackaged)
            return false;

        if (enabled)
        {
            if (_isScheduledTaskInstalled && (!_isScheduledTaskElevated || _isElevated))
            {
                // Update existing task arguments seamlessly when privilege allows silent update
                _ = InstallScheduledTaskAsync(startMinimized, _isScheduledTaskElevated);
                return true;
            }

            bool ok = SetRegistryRun(true, startMinimized);
            if (ok) _isRegistryStartupEnabled = true;
            StatusChanged?.Invoke();
            return ok;
        }
        else
        {
            bool ok = SetRegistryRun(false, false);
            if (ok) _isRegistryStartupEnabled = false;
            if (_isScheduledTaskInstalled)
            {
                _ = RemoveScheduledTaskAsync();
            }
            else
            {
                StatusChanged?.Invoke();
            }
            return ok;
        }
    }

    public void SyncStartupArgumentsIfEnabled(bool startMinimized)
    {
        if (!_isMsixPackaged && _isRegistryStartupEnabled)
        {
            _ = Task.Run(() =>
            {
                if (IsRegistryStartupEnabled())
                    SetRegistryRun(true, startMinimized);
            });
        }
        if (_isScheduledTaskInstalled && (!_isScheduledTaskElevated || _isElevated))
        {
            _ = InstallScheduledTaskAsync(startMinimized, _isScheduledTaskElevated);
        }
    }

    private static unsafe bool SetRegistryRun(bool enable, bool startMinimized)
    {
        nint hKey = 0;
        try
        {
            int rc = enable
                ? Win32.RegCreateKeyExW(Win32.HKEY_CURRENT_USER, RunSubKey, 0, null, 0, Win32.KEY_SET_VALUE, 0, out hKey, out _)
                : Win32.RegOpenKeyExW(Win32.HKEY_CURRENT_USER, RunSubKey, 0, Win32.KEY_SET_VALUE, out hKey);

            if (!enable && rc == 2)
                return true;

            if (rc != 0 || hKey == 0)
                return false;

            if (!enable)
            {
                Win32.RegDeleteValueW(hKey, AppValueName);
                return true;
            }

            string? exe = DistributionInfo.IsRustyFiles
                ? DistributionInfo.TryGetSteadyExecutablePath()
                : Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
                return false;

            string cmd = startMinimized ? $"\"{exe}\" --minimized" : $"\"{exe}\"";
            fixed (char* pCmd = cmd)
            {
                uint bytes = (uint)((cmd.Length + 1) * sizeof(char));
                if (Win32.RegSetValueExW(hKey, AppValueName, 0, Win32.REG_SZ, (byte*)pCmd, bytes) != 0)
                    return false;
            }
            ClearStartupApprovedDisabledFlag();
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (hKey != 0) Win32.RegCloseKey(hKey);
        }
    }

    public void InstallScheduledTask(bool elevated, bool startMinimized, Action<bool, string> onDone)
    {
        _ = Task.Run(async () =>
        {
            var res = await InstallScheduledTaskAsync(startMinimized, elevated).ConfigureAwait(false);
            onDone(res.Success, res.Message);
        });
    }

    public void RemoveScheduledTask(Action<bool, string> onDone)
    {
        _ = Task.Run(async () =>
        {
            var res = await RemoveScheduledTaskAsync().ConfigureAwait(false);
            onDone(res.Success, res.Message);
        });
    }

    public async Task<(bool Success, string Message)> InstallScheduledTaskAsync(bool startMinimized, bool elevated = true)
    {
        string? exe = null;
        if (_isMsixPackaged)
        {
            string alias = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "cueway.exe");
            if (File.Exists(alias))
                exe = alias;
        }
        else if (DistributionInfo.IsRustyFiles)
        {
            exe = DistributionInfo.TryGetSteadyExecutablePath();
        }
        exe ??= Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            return (false, Strings.MsgTaskExeMissing);

        string workDir = Path.GetDirectoryName(exe) ?? string.Empty;
        string userId;
        try
        {
            userId = WindowsIdentity.GetCurrent().Name;
        }
        catch
        {
            userId = $@"{Environment.UserDomainName}\{Environment.UserName}";
        }

        string runLevel = elevated ? "HighestAvailable" : "LeastPrivilege";
        string argsXml = startMinimized ? "<Arguments>--minimized</Arguments>" : string.Empty;
        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Cueway - Windows Media Router ({runLevel})</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{SecurityElement.Escape(userId)}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{SecurityElement.Escape(userId)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>{runLevel}</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{SecurityElement.Escape(exe)}</Command>
                  {argsXml}
                  <WorkingDirectory>{SecurityElement.Escape(workDir)}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;

        string taskDir = DistributionInfo.GetCacheDirectory();
        Directory.CreateDirectory(taskDir);
        string tempXml = Path.Combine(taskDir, $"Cueway_Task_{Guid.NewGuid():N}.xml");
        try
        {
            await File.WriteAllTextAsync(tempXml, xml, Encoding.Unicode).ConfigureAwait(false);
            int code = await RunSchtasksAsync($"/Create /TN \"{TaskName}\" /XML \"{tempXml}\" /F", requireElevation: elevated).ConfigureAwait(false);
            if (code == 0)
            {
                // Avoid duplicate launch from HKCU Run when Task Scheduler handles logon start
                SetRegistryRun(false, false);
                _isScheduledTaskInstalled = true;
                _isScheduledTaskElevated = elevated;
                StatusChanged?.Invoke();
                return (true, elevated ? Strings.MsgTaskInstalledElevated : Strings.MsgTaskInstalledNormal);
            }
            return (false, elevated ? Strings.MsgTaskInstallFail : Strings.MsgTaskInstallFailNormal);
        }
        catch (Exception ex)
        {
            return (false, $"{(elevated ? Strings.MsgTaskInstallFail : Strings.MsgTaskInstallFailNormal)} ({ex.Message})");
        }
        finally
        {
            try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
        }
    }

    public async Task<(bool Success, string Message)> RemoveScheduledTaskAsync()
    {
        try
        {
            int code = await RunSchtasksAsync($"/Delete /TN \"{TaskName}\" /F", requireElevation: _isScheduledTaskElevated).ConfigureAwait(false);
            if (code != 0 && !_isScheduledTaskElevated && !_isElevated)
            {
                code = await RunSchtasksAsync($"/Delete /TN \"{TaskName}\" /F", requireElevation: true).ConfigureAwait(false);
            }
            if (code == 0)
            {
                _isScheduledTaskInstalled = false;
                _isScheduledTaskElevated = false;
                StatusChanged?.Invoke();
                return (true, Strings.MsgTaskRemoved);
            }
            await RefreshScheduledTaskStatusAsync().ConfigureAwait(false);
            return (false, Strings.MsgTaskRemoveFail);
        }
        catch
        {
            return (false, Strings.MsgTaskCancelled);
        }
    }

    private async Task<int> RunSchtasksAsync(string arguments, bool requireElevation)
    {
        return await Task.Run(() =>
        {
            bool useUac = requireElevation && !_isElevated;
            var psi = new ProcessStartInfo("schtasks.exe", arguments)
            {
                UseShellExecute = useUac,
                Verb = useUac ? "runas" : string.Empty,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = !useUac
            };
            using var proc = Process.Start(psi);
            if (proc == null) return -1;
            int waitMs = useUac ? 60_000 : 10_000;
            if (!proc.WaitForExit(waitMs))
                return -1;
            return proc.ExitCode;
        }).ConfigureAwait(false);
    }

    public bool RestartAsAdministrator(bool openSettings = true)
    {
        try
        {
            string? exe = DistributionInfo.IsRustyFiles
                ? DistributionInfo.TryGetSteadyExecutablePath()
                : Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
                return false;

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = openSettings ? "--show-settings" : "--show"
            };
            using var _ = Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool EnsureStoreDesktopShortcut()
    {
        if (!_isMsixPackaged)
            return false;

        try
        {
            string lnkPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "Cueway.lnk");
            if (File.Exists(lnkPath))
                return true;

            string? iconPath = null;
            try
            {
                string srcIco = Path.Combine(AppContext.BaseDirectory, "Assets", "Cueway.ico");
                if (File.Exists(srcIco))
                {
                    string dstDir = Windows.Storage.ApplicationData.Current.LocalFolder.Path;
                    Directory.CreateDirectory(dstDir);
                    string dstIco = Path.Combine(dstDir, "Cueway.ico");
                    if (!File.Exists(dstIco))
                        File.Copy(srcIco, dstIco, overwrite: false);
                    if (File.Exists(dstIco))
                        iconPath = dstIco;
                }
            }
            catch
            {
            }

            string aliasPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "Local", "Microsoft", "WindowsApps", "cueway.exe");
            if (File.Exists(aliasPath))
                return Win32.CreateShellShortcut(lnkPath, aliasPath, null, iconPath, "Cueway");

            string familyName = Package.Current.Id.FamilyName;
            if (!string.IsNullOrWhiteSpace(familyName))
                return Win32.CreateShellShortcut(lnkPath, "explorer.exe", $"shell:AppsFolder\\{familyName}!Cueway", iconPath, "Cueway");
        }
        catch
        {
        }

        return false;
    }

    public static void OpenConfigFolder(string filePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"")
                {
                    UseShellExecute = true
                });
            }
        }
        catch { }
    }
}
