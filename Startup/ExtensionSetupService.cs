using System.Diagnostics;
using Cueway.Localization;
using Cueway.Media;

namespace Cueway.Startup;

internal static class ExtensionSetupService
{
    public const string ChromeStoreUrl = "https://chromewebstore.google.com/detail/cueway-companion/bhhfgcpibjhakikpbceelhadjflpofni";
    public const string EdgeStoreUrl = "https://microsoftedge.microsoft.com/addons/detail/cueway-companion/cebckhofejojabmcfeinkdclglibafmk";
    public const string FirefoxStoreUrl = "https://addons.mozilla.org/firefox/addon/cueway-companion/";

    public static (bool Success, string Message) LaunchChromeStoreInstall()
    {
        string? chromiumExe = FindPreferredChromiumBrowserExe();
        if (!string.IsNullOrEmpty(chromiumExe))
        {
            TryLaunchBrowserUrl(chromiumExe, ChromeStoreUrl);
            return (true, Strings.MsgBridgeChromeStoreOpened);
        }

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(ChromeStoreUrl) { UseShellExecute = true });
            return (true, Strings.MsgBridgeChromeStoreOpened);
        }
        catch
        {
            return (false, Strings.MsgBridgeChromeStoreFailed);
        }
    }

    public static (bool Success, string Message) LaunchEdgeStoreInstall()
    {
        string? edgeExe = FindEdgeBrowser();
        if (!string.IsNullOrEmpty(edgeExe))
        {
            TryLaunchBrowserUrl(edgeExe, EdgeStoreUrl);
            return (true, Strings.MsgBridgeEdgeStoreOpened);
        }

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(EdgeStoreUrl) { UseShellExecute = true });
            return (true, Strings.MsgBridgeEdgeStoreOpened);
        }
        catch
        {
            return (false, Strings.MsgBridgeEdgeStoreFailed);
        }
    }

    public static (bool Success, string Message) LaunchFirefoxStoreInstall()
    {
        string? geckoExe = FindPreferredGeckoBrowser();
        if (!string.IsNullOrEmpty(geckoExe))
        {
            TryLaunchBrowserUrl(geckoExe, FirefoxStoreUrl);
            return (true, Strings.MsgBridgeFirefoxStoreOpened);
        }

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(FirefoxStoreUrl) { UseShellExecute = true });
            return (true, Strings.MsgBridgeFirefoxStoreOpened);
        }
        catch
        {
            return (false, Strings.MsgBridgeFirefoxStoreFailed);
        }
    }

    private static string? FindPreferredChromiumBrowserExe()
    {
        var procs = ProcessResolver.TakeSnapshot();
        foreach (string procName in new[] { "chrome", "brave", "opera", "vivaldi", "arc" })
        {
            string? running = FindRunningExe(procs, procName);
            if (!string.IsNullOrEmpty(running))
                return running;
        }

        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        return FirstExistingFile(
            Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(localApp, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pf, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"),
            Path.Combine(localApp, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"),
            Path.Combine(localApp, "Programs", "Opera", "opera.exe"),
            Path.Combine(localApp, "Programs", "Opera GX", "opera.exe"),
            Path.Combine(localApp, "Vivaldi", "Application", "vivaldi.exe"));
    }

    private static string? FindEdgeBrowser()
    {
        var procs = ProcessResolver.TakeSnapshot();
        string? runningEdge = FindRunningExe(procs, "msedge");
        if (!string.IsNullOrEmpty(runningEdge))
            return runningEdge;

        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        return FirstExistingFile(
            Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(localApp, "Microsoft", "Edge", "Application", "msedge.exe"));
    }

    private static string? FindPreferredGeckoBrowser()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var procs = ProcessResolver.TakeSnapshot();
        string? runningZen = FindRunningExe(procs, "zen");
        if (!string.IsNullOrEmpty(runningZen))
            return runningZen;

        string? runningFf = FindRunningExe(procs, "firefox");
        if (!string.IsNullOrEmpty(runningFf))
            return runningFf;

        return FirstExistingFile(
            Path.Combine(pf, "Zen Browser", "zen.exe"),
            Path.Combine(localApp, "Zen Browser", "zen.exe"),
            Path.Combine(pf, "Mozilla Firefox", "firefox.exe"),
            Path.Combine(pf86, "Mozilla Firefox", "firefox.exe"),
            Path.Combine(localApp, "Mozilla Firefox", "firefox.exe"));
    }

    private static string? FindRunningExe(IReadOnlyList<RunningProcessInfo> procs, string procName)
    {
        foreach (var p in procs)
        {
            if (p.Name.Equals(procName, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(p.ExePath) &&
                File.Exists(p.ExePath))
            {
                return p.ExePath;
            }
        }
        return null;
    }

    private static string? FirstExistingFile(params string[] paths)
    {
        foreach (string p in paths)
        {
            if (!string.IsNullOrWhiteSpace(p) && File.Exists(p))
                return p;
        }
        return null;
    }

    private static void TryLaunchBrowserUrl(string exePath, string url)
    {
        try
        {
            var psi = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false
            };
            psi.ArgumentList.Add(url);
            using var _ = Process.Start(psi);
        }
        catch
        {
            // Ignore transient browser launch errors
        }
    }
}
