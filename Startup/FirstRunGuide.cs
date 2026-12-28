using System.Diagnostics;
using Cueway.Config;
using Cueway.Localization;

namespace Cueway.Startup;

internal static class FirstRunGuide
{
    private static readonly string Marker = Path.Combine(
        DistributionInfo.GetCacheDirectory(), "guide-invite-v1");
    private static readonly string Player = Path.Combine(AppContext.BaseDirectory, "Guide", "CuewayGuide.exe");
    internal static bool Available { get; } = !DistributionInfo.IsRustyFiles && File.Exists(Player);
    internal static bool ShouldOffer => Available && !File.Exists(Marker);

    internal static void RememberChoice(bool watch)
    {
        if (DistributionInfo.IsRustyFiles)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Marker)!);
            File.WriteAllText(Marker, watch ? "watch" : "skip");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    internal static void TryLaunch()
    {
        if (!Available)
            return;
        try
        {
            var language = Strings.Languages.First(x => x.Language == Strings.Current);
            using var process = Process.Start(new ProcessStartInfo(Player, "--cc=" + language.Code)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(Player)!
            });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception
                                   or UnauthorizedAccessException or InvalidOperationException)
        {
            // A missing or blocked optional player must never prevent Cueway from opening.
            Debug.WriteLine(ex.Message);
        }
    }
}
