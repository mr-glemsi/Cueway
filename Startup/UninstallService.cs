using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cueway.Config;
using Cueway.Interop;
using Cueway.UI;

namespace Cueway.Startup;

/// <summary>
/// Handles `cueway.exe --uninstall` for the RustyFiles Add-on Edition.
/// Executes headlessly before UI creation or single-instance acquisition.
/// Only removes registrations and running processes owned by the RustyFiles Cueway installation;
/// never modifies Standalone/Store Cueway, user settings (%APPDATA%\Cueway), or browser extensions.
/// </summary>
internal static unsafe class UninstallService
{
    private static string? _targetAddonRoot;

    public static int RunRustyFilesUninstall(string? exePathOverride = null, bool skipProcessStop = false)
    {
        try
        {
            string? addonRoot = DistributionInfo.TryGetRustyFilesAddonRootDirectory(exePathOverride);

            if (!skipProcessStop && !string.IsNullOrWhiteSpace(addonRoot))
                StopRunningRustyFilesInstances(addonRoot);

            CleanupRustyFilesRegistryStartup(addonRoot);
            CleanupRustyFilesScheduledTask();
            CleanupRustyFilesCacheFiles();
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static void StopRunningRustyFilesInstances(string addonRoot)
    {
        int currentPid = Environment.ProcessId;
        var matchingPids = new List<uint>();

        _targetAddonRoot = addonRoot;
        try
        {
            Win32.EnumWindows(&SignalRustyFilesWindowProc, 0);
        }
        finally
        {
            _targetAddonRoot = null;
        }

        try
        {
            foreach (var p in Process.GetProcessesByName("cueway"))
            {
                try
                {
                    if (p.Id == currentPid)
                        continue;
                    string? img = Win32.TryGetProcessImagePath((uint)p.Id);
                    if (DistributionInfo.IsPathInsideDirectory(img, addonRoot))
                        matchingPids.Add((uint)p.Id);
                }
                catch
                {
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

        if (matchingPids.Count == 0)
            return;

        // Wait gracefully (up to 3 seconds) so running RustyFiles Cueway restores audio ducking and removes tray icon.
        long deadline = Environment.TickCount64 + 3000;
        foreach (uint pid in matchingPids)
        {
            try
            {
                using var proc = Process.GetProcessById((int)pid);
                int waitMs = (int)Math.Max(50, deadline - Environment.TickCount64);
                proc.WaitForExit(waitMs);
            }
            catch
            {
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SignalRustyFilesWindowProc(nint hwnd, nint lParam)
    {
        try
        {
            string? root = _targetAddonRoot;
            if (string.IsNullOrWhiteSpace(root))
                return 0;

            string cls = Win32.GetWindowClassName(hwnd);
            if (cls == "Cueway_MainWindow")
            {
                Win32.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0 && pid != Environment.ProcessId)
                {
                    string? img = Win32.TryGetProcessImagePath(pid);
                    if (DistributionInfo.IsPathInsideDirectory(img, root))
                    {
                        Win32.PostMessageW(hwnd, MainWindow.WM_APP_SHUTDOWN_INSTANCE, 0, 0);
                    }
                }
            }
        }
        catch
        {
        }
        return 1;
    }

    internal static void CleanupRustyFilesRegistryStartup(string? addonRoot)
    {
        // Only touch the dedicated RustyFiles value name — never touch Standalone's "Cueway" entry.
        string? existingCmd = StartupService.TryReadRegistryRunCommand(StartupService.RustyFilesAppValueName);
        if (!string.IsNullOrWhiteSpace(existingCmd))
        {
            string? regExe = StartupService.ExtractExecutablePath(existingCmd);
            bool ownedByUs = string.IsNullOrWhiteSpace(addonRoot) ||
                             string.IsNullOrWhiteSpace(regExe) ||
                             DistributionInfo.IsPathInsideDirectory(regExe, addonRoot) ||
                             !File.Exists(regExe);

            if (ownedByUs)
            {
                DeleteRegistryValueIfPresent(StartupService.RunSubKey, StartupService.RustyFilesAppValueName);
                DeleteRegistryValueIfPresent(StartupService.StartupApprovedRunSubKey, StartupService.RustyFilesAppValueName);
            }
        }
        else
        {
            DeleteRegistryValueIfPresent(StartupService.StartupApprovedRunSubKey, StartupService.RustyFilesAppValueName);
        }
    }

    private static void DeleteRegistryValueIfPresent(string subKey, string valueName)
    {
        nint hKey = 0;
        try
        {
            if (Win32.RegOpenKeyExW(Win32.HKEY_CURRENT_USER, subKey, 0, Win32.KEY_SET_VALUE, out hKey) == 0 && hKey != 0)
            {
                Win32.RegDeleteValueW(hKey, valueName);
            }
        }
        catch
        {
        }
        finally
        {
            if (hKey != 0) Win32.RegCloseKey(hKey);
        }
    }

    private static void CleanupRustyFilesScheduledTask()
    {
        try
        {
            // Check whether the RustyFiles-scoped task exists before deleting (never touch Standalone's "Cueway" task).
            var queryPsi = new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{StartupService.RustyFilesTaskName}\" /XML")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            bool exists = false;
            bool isHighest = false;
            using (var q = Process.Start(queryPsi))
            {
                if (q != null)
                {
                    var outTask = q.StandardOutput.ReadToEndAsync();
                    if (q.WaitForExit(3000))
                    {
                        exists = q.ExitCode == 0;
                        string xml = outTask.Wait(500) ? outTask.Result : string.Empty;
                        isHighest = exists && xml.Contains("HighestAvailable", StringComparison.OrdinalIgnoreCase);
                    }
                    else
                    {
                        try { q.Kill(); } catch { }
                    }
                }
            }

            if (!exists)
                return;

            // Try non-elevated deletion first; only invoke UAC if task requires elevation and we aren't elevated.
            int rc = RunSchtasksDelete(StartupService.RustyFilesTaskName, useUac: false);
            if (rc != 0 && isHighest && !StartupService.QueryIsElevated())
            {
                RunSchtasksDelete(StartupService.RustyFilesTaskName, useUac: true);
            }
        }
        catch
        {
        }
    }

    private static int RunSchtasksDelete(string taskName, bool useUac)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", $"/Delete /TN \"{taskName}\" /F")
            {
                UseShellExecute = useUac,
                Verb = useUac ? "runas" : string.Empty,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = !useUac
            };
            using var proc = Process.Start(psi);
            if (proc == null)
                return -1;
            int waitMs = useUac ? 60_000 : 8_000;
            if (!proc.WaitForExit(waitMs))
                return -1;
            return proc.ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    private static void CleanupRustyFilesCacheFiles()
    {
        try
        {
            string cacheDir = DistributionInfo.GetCacheDirectory();
            if (!Directory.Exists(cacheDir))
                return;

            string crashLog = Path.Combine(cacheDir, "crash.log");
            if (File.Exists(crashLog))
                try { File.Delete(crashLog); } catch { }

            foreach (string tmpXml in Directory.EnumerateFiles(cacheDir, "Cueway_Task_*.xml"))
            {
                try { File.Delete(tmpXml); } catch { }
            }

            foreach (string tmpFile in Directory.EnumerateFiles(cacheDir, "*.tmp"))
            {
                try { File.Delete(tmpFile); } catch { }
            }

            // Remove empty cache directory if nothing else remains.
            if (!Directory.EnumerateFileSystemEntries(cacheDir).Any())
                try { Directory.Delete(cacheDir, recursive: false); } catch { }
        }
        catch
        {
        }
    }
}
