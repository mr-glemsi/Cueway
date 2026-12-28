using System.Runtime.CompilerServices;
using Cueway.Interop;

namespace Cueway.Config;

internal enum DistributionChannel
{
    Standalone = 0,
    MicrosoftStore = 1,
    RustyFiles = 2
}

internal static class DistributionInfo
{
#if CUEWAY_RUSTYFILES
    public static DistributionChannel Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => DistributionChannel.RustyFiles;
    }

    public static bool IsRustyFiles
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => true;
    }

    public static bool IsMicrosoftStore
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => false;
    }

    public static bool IsStandalone
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => false;
    }
#else
    public static readonly bool IsMicrosoftStore = Win32.IsRunningAsMsixPackage();

    public static bool IsRustyFiles
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => false;
    }

    public static bool IsStandalone => !IsMicrosoftStore;

    public static DistributionChannel Current => IsMicrosoftStore
        ? DistributionChannel.MicrosoftStore
        : DistributionChannel.Standalone;
#endif

    public static string GetPersistentConfigDirectory()
    {
        if (IsRustyFiles)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrWhiteSpace(appData))
                return Path.Combine(appData, "Cueway");
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Cueway",
                "RustyFilesConfig");
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Cueway");
    }

    public static string GetCacheDirectory()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return IsRustyFiles
            ? Path.Combine(localApp, "Cueway", "RustyFiles")
            : Path.Combine(localApp, "Cueway");
    }

    /// <summary>
    /// Resolves the RustyFiles add-on root folder (e.g. %LOCALAPPDATA%\rustyfiles-addons\cueway)
    /// when running from a versioned folder (&lt;root&gt;\&lt;version&gt;\cueway.exe) or junction (&lt;root&gt;\current\cueway.exe).
    /// Returns the executable's own directory if running from an unpacked standalone folder.
    /// </summary>
    public static string? TryGetRustyFilesAddonRootDirectory(string? exePath = null)
    {
        string? path = exePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            string? exeDir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (string.IsNullOrWhiteSpace(exeDir))
                return null;

            string? parentDir = Path.GetDirectoryName(exeDir);
            if (!string.IsNullOrWhiteSpace(parentDir))
            {
                string parentName = Path.GetFileName(parentDir);
                if (File.Exists(Path.Combine(parentDir, "installed.json")) ||
                    string.Equals(parentName, "cueway", StringComparison.OrdinalIgnoreCase))
                {
                    return parentDir;
                }
            }

            return exeDir;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Prefers RustyFiles' stable "current" junction (&lt;addons&gt;\cueway\current\cueway.exe) when present,
    /// so opt-in Windows startup registrations keep working across version updates.
    /// </summary>
    public static string? TryGetSteadyExecutablePath(string? exePath = null)
    {
        string? path = exePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        if (!IsRustyFiles)
            return path;

        try
        {
            string fullExe = Path.GetFullPath(path);
            string exeName = Path.GetFileName(fullExe);
            string? addonRoot = TryGetRustyFilesAddonRootDirectory(fullExe);
            if (!string.IsNullOrWhiteSpace(addonRoot))
            {
                string currentExe = Path.Combine(addonRoot, "current", exeName);
                if (File.Exists(currentExe))
                    return currentExe;
            }
            return fullExe;
        }
        catch
        {
            return path;
        }
    }

    public static bool IsPathInsideDirectory(string? candidatePath, string? rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(rootDirectory))
            return false;

        try
        {
            string fullCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath));
            string fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
            return fullCandidate.Equals(fullRoot, StringComparison.OrdinalIgnoreCase) ||
                   fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
