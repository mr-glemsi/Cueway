using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cueway.Config;
using Cueway.Interop;
using Cueway.Localization;
using Cueway.UI;

namespace Cueway.RustyFiles;

internal enum RustyFilesMaterial
{
    Solid = 0,
    Mica = 1,
    MicaAlt = 2,
    Acrylic = 3,
    Glass = 4
}

internal readonly record struct RgbaColor(uint Rgb, byte Alpha)
{
    public float AlphaF => Alpha / 255f;

    public uint CompositeOver(uint backdropRgb)
    {
        if (Alpha >= 255)
            return Rgb & 0xFFFFFFu;
        if (Alpha == 0)
            return backdropRgb & 0xFFFFFFu;
        return Theme.BlendRgb(backdropRgb, Rgb, Alpha / 255f);
    }

    public static bool TryParseHex(string? hex, out RgbaColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        ReadOnlySpan<char> s = hex.AsSpan().Trim();
        if (s.Length > 0 && s[0] == '#')
            s = s[1..];

        // Strictly #RRGGBB or #RRGGBBAA (RGBA byte order per docs/addons.md, never ARGB).
        if (s.Length == 6)
        {
            if (uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                color = new RgbaColor(rgb & 0xFFFFFFu, 255);
                return true;
            }
            return false;
        }

        if (s.Length == 8)
        {
            if (uint.TryParse(s[..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb) &&
                byte.TryParse(s[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte alpha))
            {
                color = new RgbaColor(rgb & 0xFFFFFFu, alpha);
                return true;
            }
            return false;
        }

        return false;
    }
}

internal sealed class RustyFilesLaunchOptions
{
    public bool StartMinimized { get; init; }
    public bool ForceShow { get; init; }
    public bool ForceShowSettings { get; init; }
    public bool Uninstall { get; init; }
    public string? ThemeArg { get; init; }
    public string? LangArg { get; init; }
    public string? DebugPreviewUpdateArg { get; init; }

    public static RustyFilesLaunchOptions Parse(string[] args)
    {
        bool startMinimized = false;
        bool forceShowSettings = false;
        bool forceShow = false;
        bool uninstall = false;
        string? themeArg = null;
        string? langArg = null;
        string? debugPreviewUpdateArg = null;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (string.IsNullOrWhiteSpace(a))
                continue;

            if (a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("-minimized", StringComparison.OrdinalIgnoreCase))
            {
                startMinimized = true;
            }
            else if (a.Equals("--show-settings", StringComparison.OrdinalIgnoreCase) ||
                     a.Equals("-show-settings", StringComparison.OrdinalIgnoreCase))
            {
                forceShowSettings = true;
                forceShow = true;
            }
            else if (a.Equals("--show", StringComparison.OrdinalIgnoreCase) ||
                     a.Equals("-show", StringComparison.OrdinalIgnoreCase))
            {
                forceShow = true;
            }
            else if (a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                uninstall = true;
            }
            else if (a.Equals("--theme", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                    themeArg = NormalizeThemeArg(args[++i]);
            }
            else if (a.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))
            {
                themeArg = NormalizeThemeArg(a["--theme=".Length..]);
            }
            else if (a.Equals("--lang", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                    langArg = args[++i].Trim();
            }
            else if (a.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))
            {
                langArg = a["--lang=".Length..].Trim();
            }
            else if (a.StartsWith("--preview-update=", StringComparison.OrdinalIgnoreCase))
            {
                debugPreviewUpdateArg = a["--preview-update=".Length..];
            }
            // Unknown arguments are silently ignored per RustyFiles add-on contract.
        }

        return new RustyFilesLaunchOptions
        {
            StartMinimized = startMinimized,
            ForceShow = forceShow,
            ForceShowSettings = forceShowSettings,
            Uninstall = uninstall,
            ThemeArg = themeArg,
            LangArg = string.IsNullOrWhiteSpace(langArg) ? null : langArg,
            DebugPreviewUpdateArg = debugPreviewUpdateArg
        };
    }

    private static string? NormalizeThemeArg(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        return raw.Trim().ToLowerInvariant() switch
        {
            "system" => "system",
            "light" => "light",
            "dark" => "dark",
            "black" => "black",
            _ => null
        };
    }
}

internal sealed class RustyFilesLookDocument
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("theme")]
    public string? Theme { get; set; }

    [JsonPropertyName("theme_setting")]
    public string? ThemeSetting { get; set; }

    [JsonPropertyName("language")]
    public string? Language { get; set; }

    [JsonPropertyName("accent")]
    public string? Accent { get; set; }

    [JsonPropertyName("font")]
    public string? Font { get; set; }

    [JsonPropertyName("text_percent")]
    public int? TextPercent { get; set; }

    [JsonPropertyName("material")]
    public string? Material { get; set; }

    [JsonPropertyName("glass")]
    public RustyFilesGlassParams? Glass { get; set; }

    [JsonPropertyName("colors")]
    public RustyFilesLookColors? Colors { get; set; }
}

internal sealed class RustyFilesGlassParams
{
    [JsonPropertyName("frost")]
    public int Frost { get; set; } = 52;

    [JsonPropertyName("tint")]
    public int Tint { get; set; } = 50;

    [JsonPropertyName("refraction")]
    public int Refraction { get; set; } = 67;

    [JsonPropertyName("saturation")]
    public int Saturation { get; set; } = 62;

    [JsonPropertyName("surface")]
    public int Surface { get; set; } = 50;
}

internal sealed class RustyFilesLookColors
{
    [JsonPropertyName("window")]
    public string? Window { get; set; }

    [JsonPropertyName("sidebar")]
    public string? Sidebar { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("card")]
    public string? Card { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("text_secondary")]
    public string? TextSecondary { get; set; }

    [JsonPropertyName("text_tertiary")]
    public string? TextTertiary { get; set; }

    [JsonPropertyName("border")]
    public string? Border { get; set; }

    [JsonPropertyName("divider")]
    public string? Divider { get; set; }

    [JsonPropertyName("accent")]
    public string? Accent { get; set; }

    [JsonPropertyName("accent_text")]
    public string? AccentText { get; set; }

    [JsonPropertyName("hover")]
    public string? Hover { get; set; }

    [JsonPropertyName("pressed")]
    public string? Pressed { get; set; }

    [JsonPropertyName("selection")]
    public string? Selection { get; set; }

    [JsonPropertyName("danger")]
    public string? Danger { get; set; }
}

internal sealed record RustyFilesResolvedLook(
    bool FromLookFile,
    string ThemeMode,
    bool IsLight,
    bool IsPureBlack,
    string? LanguageCode,
    string? FontFamily,
    int TextPercent,
    RustyFilesMaterial Material,
    int GlassFrost,
    int GlassTint,
    int GlassRefraction,
    int GlassSaturation,
    int GlassSurface,
    float WindowBgAlpha,
    float HeaderBgAlpha,
    float CardBgAlpha,
    ThemePalette Palette)
{
    public float TextScaleFactor => Math.Clamp(TextPercent / 100f, 0.80f, 1.35f);

    public bool UsesTranslucentBackdrop =>
        !IsPureBlack && Material != RustyFilesMaterial.Solid;

    public bool ValueEquals(RustyFilesResolvedLook? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return FromLookFile == other.FromLookFile &&
               string.Equals(ThemeMode, other.ThemeMode, StringComparison.Ordinal) &&
               IsLight == other.IsLight &&
               IsPureBlack == other.IsPureBlack &&
               string.Equals(LanguageCode, other.LanguageCode, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(FontFamily, other.FontFamily, StringComparison.Ordinal) &&
               TextPercent == other.TextPercent &&
               Material == other.Material &&
               GlassFrost == other.GlassFrost &&
               GlassTint == other.GlassTint &&
               GlassRefraction == other.GlassRefraction &&
               GlassSaturation == other.GlassSaturation &&
               GlassSurface == other.GlassSurface &&
               MathF.Abs(WindowBgAlpha - other.WindowBgAlpha) < 0.001f &&
               MathF.Abs(HeaderBgAlpha - other.HeaderBgAlpha) < 0.001f &&
               MathF.Abs(CardBgAlpha - other.CardBgAlpha) < 0.001f &&
               PaletteEquals(Palette, other.Palette);
    }

    private static bool PaletteEquals(ThemePalette a, ThemePalette b)
        => a.IsLight == b.IsLight &&
           a.BgWindow == b.BgWindow &&
           a.BgHeader == b.BgHeader &&
           a.BgCard == b.BgCard &&
           a.BgCardElevated == b.BgCardElevated &&
           a.BgCardHover == b.BgCardHover &&
           a.BgControl == b.BgControl &&
           a.BgControlHover == b.BgControlHover &&
           a.BgOsd == b.BgOsd &&
           a.BorderSubtle == b.BorderSubtle &&
           a.BorderStrong == b.BorderStrong &&
           a.Accent == b.Accent &&
           a.AccentHover == b.AccentHover &&
           a.AccentSoft == b.AccentSoft &&
           a.OnAccent == b.OnAccent &&
           a.Red == b.Red &&
           a.TextPrimary == b.TextPrimary &&
           a.TextSecondary == b.TextSecondary &&
           a.TextMuted == b.TextMuted;
}

internal static class RustyFilesLookResolver
{
    public static readonly bool SupportsSystemBackdrop =
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

    /// <summary>
    /// Resolves look.json path:
    /// 1) RUSTYFILES_LOOK environment variable,
    /// 2) two folders above the program's folder (&lt;addons&gt;\look.json per docs/addons.md),
    /// 3) %LOCALAPPDATA%\rustyfiles-addons\look.json fallback when launched outside the add-ons folder.
    /// </summary>
    public static string? ResolveLookFilePath(string? exeDirOverride = null, string? envVarOverride = null)
    {
        string? envPath = envVarOverride ?? Environment.GetEnvironmentVariable("RUSTYFILES_LOOK");
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            try
            {
                return Path.GetFullPath(envPath.Trim());
            }
            catch
            {
            }
        }

        string? exeDir = exeDirOverride;
        if (string.IsNullOrWhiteSpace(exeDir))
        {
            string? procPath = Environment.ProcessPath;
            exeDir = !string.IsNullOrWhiteSpace(procPath)
                ? Path.GetDirectoryName(procPath)
                : AppContext.BaseDirectory;
        }

        string? twoUpCandidate = null;
        if (!string.IsNullOrWhiteSpace(exeDir))
        {
            try
            {
                twoUpCandidate = Path.GetFullPath(Path.Combine(exeDir, "..", "..", "look.json"));
                if (File.Exists(twoUpCandidate))
                    return twoUpCandidate;
            }
            catch
            {
            }
        }

        try
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localApp))
            {
                string defaultPath = Path.Combine(localApp, "rustyfiles-addons", "look.json");
                if (File.Exists(defaultPath))
                    return defaultPath;
                return twoUpCandidate ?? defaultPath;
            }
        }
        catch
        {
        }

        return twoUpCandidate;
    }

    public static bool TryReadFromFile(
        string? path,
        RustyFilesLaunchOptions cli,
        out RustyFilesResolvedLook? resolved,
        out bool fileMissing)
    {
        resolved = null;
        fileMissing = false;

        if (string.IsNullOrWhiteSpace(path))
        {
            fileMissing = true;
            return false;
        }

        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                {
                    fileMissing = true;
                    return false;
                }

                byte[] bytes;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length == 0 || fs.Length > 256 * 1024)
                        return false;
                    bytes = new byte[fs.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = fs.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read != bytes.Length)
                        return false;
                }

                var doc = JsonSerializer.Deserialize(bytes, AppJsonContext.Default.RustyFilesLookDocument);
                if (doc == null)
                    return false;

                resolved = BuildFromDocument(doc, cli);
                return true;
            }
            catch (FileNotFoundException)
            {
                fileMissing = true;
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                fileMissing = true;
                return false;
            }
            catch (IOException) when (attempt < 3)
            {
                Thread.Sleep(25 * (attempt + 1));
            }
            catch (UnauthorizedAccessException) when (attempt < 3)
            {
                Thread.Sleep(25 * (attempt + 1));
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    public static RustyFilesResolvedLook BuildFallback(RustyFilesLaunchOptions cli)
    {
        string themeMode = ResolveThemeMode(cli.ThemeArg);
        bool isLight = themeMode == "light";
        bool isBlack = themeMode == "black";
        uint accent = Win32.TryReadWindowsAccentColor(out uint winAccent)
            ? winAccent
            : (isLight ? 0x0067C0u : 0x60CDFFu);

        string? lang = ResolveLanguage(cli.LangArg);
        var palette = BuildPalette(
            isLight: isLight,
            isBlack: isBlack,
            colors: null,
            topLevelAccent: new RgbaColor(accent, 255));

        return new RustyFilesResolvedLook(
            FromLookFile: false,
            ThemeMode: themeMode,
            IsLight: isLight,
            IsPureBlack: isBlack,
            LanguageCode: lang,
            FontFamily: null,
            TextPercent: 100,
            Material: RustyFilesMaterial.Solid,
            GlassFrost: 52,
            GlassTint: 50,
            GlassRefraction: 67,
            GlassSaturation: 62,
            GlassSurface: 50,
            WindowBgAlpha: 1f,
            HeaderBgAlpha: 1f,
            CardBgAlpha: 1f,
            Palette: palette);
    }

    public static RustyFilesResolvedLook BuildFromDocument(RustyFilesLookDocument doc, RustyFilesLaunchOptions cli)
    {
        string themeMode = NormalizeThemeMode(doc.Theme)
            ?? ResolveThemeMode(doc.ThemeSetting ?? cli.ThemeArg);
        bool isLight = themeMode == "light";
        bool isBlack = themeMode == "black";

        RustyFilesMaterial material = ParseMaterial(doc.Material, isBlack);

        int frost = Math.Clamp(doc.Glass?.Frost ?? 52, 0, 100);
        int tint = Math.Clamp(doc.Glass?.Tint ?? 50, 0, 100);
        int refraction = Math.Clamp(doc.Glass?.Refraction ?? 67, 0, 100);
        int saturation = Math.Clamp(doc.Glass?.Saturation ?? 62, 0, 100);
        int surface = Math.Clamp(doc.Glass?.Surface ?? 50, 0, 100);

        RgbaColor? topAccent = RgbaColor.TryParseHex(doc.Accent, out var parsedAccent) ? parsedAccent : null;
        var palette = BuildPalette(isLight, isBlack, doc.Colors, topAccent);

        string? font = string.IsNullOrWhiteSpace(doc.Font) ? null : doc.Font.Trim();
        int textPercent = doc.TextPercent.HasValue
            ? Math.Clamp(doc.TextPercent.Value, 80, 135)
            : 100;

        string? lang = ResolveLanguage(doc.Language ?? cli.LangArg);

        ComputeSurfaceAlphas(
            material,
            isLight,
            isBlack,
            doc.Colors,
            surface,
            out float winAlpha,
            out float hdrAlpha,
            out float cardAlpha);

        return new RustyFilesResolvedLook(
            FromLookFile: true,
            ThemeMode: themeMode,
            IsLight: isLight,
            IsPureBlack: isBlack,
            LanguageCode: lang,
            FontFamily: font,
            TextPercent: textPercent,
            Material: material,
            GlassFrost: frost,
            GlassTint: tint,
            GlassRefraction: refraction,
            GlassSaturation: saturation,
            GlassSurface: surface,
            WindowBgAlpha: winAlpha,
            HeaderBgAlpha: hdrAlpha,
            CardBgAlpha: cardAlpha,
            Palette: palette);
    }

    /// <summary>
    /// Computes HyperGlass window and content surface washes matching rustyfiles' crates/rf-app/src/theme.rs.
    /// </summary>
    public static (float WindowWash, float ContentWash, float BarWash) ComputeGlassWashes(bool isDark, int surface)
    {
        float v = Math.Clamp(surface, 0, 100);
        (float w50, float c50, float w100, float c100) = isDark
            ? (0.18f, 0.22f, 0.40f, 0.45f)
            : (0.20f, 0.35f, 0.30f, 0.50f);

        float winWash;
        float contentWash;
        if (v <= 50f)
        {
            float t = v / 50f;
            winWash = w50 * t;
            contentWash = c50 * t;
        }
        else
        {
            float t = (v - 50f) / 50f;
            winWash = w50 + (w100 - w50) * t;
            contentWash = c50 + (c100 - c50) * t;
        }

        float barWash = 0.40f + 0.30f * (v / 100f);
        return (winWash, contentWash, barWash);
    }

    private static void ComputeSurfaceAlphas(
        RustyFilesMaterial material,
        bool isLight,
        bool isBlack,
        RustyFilesLookColors? colors,
        int glassSurface,
        out float windowAlpha,
        out float headerAlpha,
        out float cardAlpha)
    {
        if (isBlack || material == RustyFilesMaterial.Solid)
        {
            windowAlpha = 1f;
            headerAlpha = 1f;
            cardAlpha = 1f;
            return;
        }

        if (material == RustyFilesMaterial.Glass)
        {
            var (winWash, contentWash, barWash) = ComputeGlassWashes(!isLight, glassSurface);
            windowAlpha = Math.Clamp(winWash, 0.04f, 0.65f);
            headerAlpha = Math.Clamp(barWash, 0.38f, 0.78f);
            cardAlpha = Math.Clamp(MathF.Max(contentWash + 0.32f, barWash + 0.14f), 0.56f, 0.88f);
            return;
        }

        float docWinAlpha = RgbaColor.TryParseHex(colors?.Window, out var winCol)
            ? winCol.AlphaF
            : (isLight ? 0.30f : 0.40f);

        // If a custom theme folder sets an explicit opaque window color (#RRGGBB), still allow subtle backdrop
        // breathability on Mica/Acrylic unless it's pure solid.
        if (docWinAlpha >= 0.99f)
        {
            docWinAlpha = material switch
            {
                RustyFilesMaterial.Mica => isLight ? 0.65f : 0.60f,
                RustyFilesMaterial.MicaAlt => isLight ? 0.55f : 0.52f,
                RustyFilesMaterial.Acrylic => isLight ? 0.45f : 0.42f,
                _ => 1f
            };
        }

        windowAlpha = Math.Clamp(docWinAlpha, 0.12f, 0.85f);
        headerAlpha = Math.Clamp(windowAlpha + 0.16f, 0.35f, 0.88f);
        cardAlpha = material == RustyFilesMaterial.Acrylic
            ? (isLight ? 0.80f : 0.74f)
            : (isLight ? 0.86f : 0.80f);
    }

    private static RustyFilesMaterial ParseMaterial(string? raw, bool isBlack)
    {
        if (isBlack)
            return RustyFilesMaterial.Solid;

        string m = (raw ?? string.Empty).Trim().ToLowerInvariant();
        RustyFilesMaterial parsed = m switch
        {
            "mica" => RustyFilesMaterial.Mica,
            "mica_alt" or "mica-alt" or "micaalt" => RustyFilesMaterial.MicaAlt,
            "acrylic" => RustyFilesMaterial.Acrylic,
            "glass" or "hyperglass" => RustyFilesMaterial.Glass,
            "solid" => RustyFilesMaterial.Solid,
            _ => RustyFilesMaterial.Solid
        };

        if (parsed is RustyFilesMaterial.Mica or RustyFilesMaterial.MicaAlt or RustyFilesMaterial.Acrylic &&
            !SupportsSystemBackdrop)
        {
            return RustyFilesMaterial.Solid;
        }

        return parsed;
    }

    private static string? NormalizeThemeMode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        return raw.Trim().ToLowerInvariant() switch
        {
            "light" => "light",
            "dark" => "dark",
            "black" => "black",
            _ => null
        };
    }

    private static string ResolveThemeMode(string? setting)
    {
        string? direct = NormalizeThemeMode(setting);
        if (direct != null)
            return direct;

        return Win32.IsWindowsAppsLightTheme() ? "light" : "dark";
    }

    /// <summary>
    /// Resolves a RustyFiles language tag to one of Cueway's 13 supported languages,
    /// falling back to English ("en") for unsupported locales per docs/addons.md.
    /// </summary>
    public static string? ResolveLanguage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        string tag = raw.Trim();
        if (tag.Equals("system", StringComparison.OrdinalIgnoreCase))
            tag = Win32.GetWindowsUiLocaleName() ?? "en";

        string lower = tag.Replace('_', '-').ToLowerInvariant();
        string primary = lower.Split('-')[0];

        return primary switch
        {
            "tr" => "tr",
            "en" => "en",
            "zh" => "zh",
            "es" => "es",
            "ru" => "ru",
            "de" => "de",
            "fr" => "fr",
            "ja" or "jp" => "ja",
            "ko" or "kr" => "ko",
            "pt" => "pt",
            "it" => "it",
            "pl" => "pl",
            "fi" => "fi",
            _ => "en"
        };
    }

    private static ThemePalette BuildPalette(
        bool isLight,
        bool isBlack,
        RustyFilesLookColors? colors,
        RgbaColor? topLevelAccent)
    {
        uint defaultWindow = isBlack ? 0x000000u : (isLight ? 0xF3F3F3u : 0x202020u);
        uint defaultContent = isBlack ? 0x090A0Eu : (isLight ? 0xF9F9F9u : 0x181818u);
        uint defaultCard = isBlack ? 0x101218u : (isLight ? 0xFFFFFFu : 0x2C2C2Cu);
        uint defaultText = isLight ? 0x1A1A1Au : 0xF0F0F0u;
        uint defaultTextSec = isLight ? 0x5C5C5Cu : 0xB3B3B3u;
        uint defaultTextMuted = isLight ? 0x767676u : 0x808080u;
        uint defaultAccent = isLight ? 0x0067C0u : 0x60CDFFu;
        uint defaultDanger = isLight ? 0xC42B1Cu : 0xFF99A4u;

        // Window & base surfaces
        uint bgWindow = TryColorRgb(colors?.Window, defaultWindow);
        uint contentSurface = RgbaColor.TryParseHex(colors?.Content, out var contentCol)
            ? contentCol.CompositeOver(bgWindow)
            : defaultContent;
        uint bgCard = RgbaColor.TryParseHex(colors?.Card, out var cardCol)
            ? cardCol.CompositeOver(contentSurface)
            : defaultCard;

        // Keep header distinct and subtle; honor sidebar color when opaque
        uint bgHeader = RgbaColor.TryParseHex(colors?.Sidebar, out var sidebarCol) && sidebarCol.Alpha > 16
            ? sidebarCol.CompositeOver(bgWindow)
            : (isLight
                ? Theme.BlendRgb(bgWindow, bgCard, 0.55f)
                : Theme.BlendRgb(bgWindow, contentSurface, 0.50f));

        uint hoverRgb = RgbaColor.TryParseHex(colors?.Hover, out var hoverCol)
            ? hoverCol.CompositeOver(bgCard)
            : (isLight ? Theme.BlendRgb(bgCard, 0x000000u, 0.05f) : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.06f));

        uint pressedRgb = RgbaColor.TryParseHex(colors?.Pressed, out var pressedCol)
            ? pressedCol.CompositeOver(bgCard)
            : (isLight ? Theme.BlendRgb(bgCard, 0x000000u, 0.10f) : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.10f));

        uint bgCardElevated = isLight
            ? Theme.BlendRgb(bgCard, bgWindow, 0.30f)
            : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.045f);

        uint bgControl = hoverRgb;
        uint bgControlHover = pressedRgb;
        uint bgOsd = isBlack ? bgCard : Theme.BlendRgb(bgWindow, bgCard, 0.65f);

        // Borders (composited over card so #FFFFFF14 / #9DB4FF26 look crisp and never neon)
        uint borderSubtle = RgbaColor.TryParseHex(colors?.Divider, out var divCol)
            ? divCol.CompositeOver(bgCard)
            : (RgbaColor.TryParseHex(colors?.Border, out var bdrFallback)
                ? bdrFallback.CompositeOver(bgCard)
                : (isLight ? Theme.BlendRgb(bgCard, 0x000000u, 0.10f) : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.09f)));

        uint borderStrong = RgbaColor.TryParseHex(colors?.Border, out var bdrCol)
            ? Theme.BlendRgb(bdrCol.CompositeOver(bgCard), isLight ? 0x000000u : 0xFFFFFFu, 0.08f)
            : (isLight ? Theme.BlendRgb(bgCard, 0x000000u, 0.20f) : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.18f));

        // Accent & contrast-checked OnAccent
        uint accent = RgbaColor.TryParseHex(colors?.Accent, out var accentCol)
            ? accentCol.Rgb
            : (topLevelAccent?.Rgb ?? defaultAccent);
        float accentLum = Theme.RelativeLuminance(accent);
        uint accentHover = accentLum > 0.62f
            ? Theme.BlendRgb(accent, 0x000000u, 0.13f)
            : Theme.BlendRgb(accent, 0xFFFFFFu, 0.18f);
        uint accentSoft = RgbaColor.TryParseHex(colors?.Selection, out var selCol) && selCol.Alpha >= 20
            ? Theme.BlendRgb(selCol.CompositeOver(bgCard), accent, isLight ? 0.16f : 0.22f)
            : Theme.BlendRgb(bgCard, accent, isLight ? 0.16f : 0.22f);

        uint onAccent = RgbaColor.TryParseHex(colors?.AccentText, out var accentTextCol)
            ? accentTextCol.CompositeOver(accent)
            : (accentLum >= 0.54f ? 0x111827u : 0xFFFFFFu);

        // Text hierarchy (composited over card surface so translucent white/black hex values are exact)
        uint textPrimary = RgbaColor.TryParseHex(colors?.Text, out var textCol)
            ? textCol.CompositeOver(bgCard)
            : defaultText;
        uint textSecondary = RgbaColor.TryParseHex(colors?.TextSecondary, out var textSecCol)
            ? textSecCol.CompositeOver(bgCard)
            : defaultTextSec;
        uint textMuted = RgbaColor.TryParseHex(colors?.TextTertiary, out var textTerCol)
            ? textTerCol.CompositeOver(bgCard)
            : defaultTextMuted;

        // Status colors
        uint red = RgbaColor.TryParseHex(colors?.Danger, out var dangerCol)
            ? dangerCol.CompositeOver(bgCard)
            : defaultDanger;
        uint green = isLight ? 0x0F7B4Cu : 0x4ADE80u;
        uint amber = isLight ? 0xB86E08u : 0xF5B951u;

        uint switchOffTrack = isLight
            ? Theme.BlendRgb(bgCard, 0x000000u, 0.22f)
            : Theme.BlendRgb(bgCard, 0xFFFFFFu, 0.20f);

        return new ThemePalette
        {
            Id = "rustyfiles_runtime",
            CustomName = "RustyFiles",
            IsLight = isLight,
            BgWindow = bgWindow,
            BgHeader = bgHeader,
            BgCard = bgCard,
            BgCardElevated = bgCardElevated,
            BgCardHover = hoverRgb,
            BgControl = bgControl,
            BgControlHover = bgControlHover,
            BgOsd = bgOsd,
            BorderSubtle = borderSubtle,
            BorderStrong = borderStrong,
            Accent = accent,
            AccentHover = accentHover,
            AccentSoft = accentSoft,
            OnAccent = onAccent,
            Green = green,
            GreenSoft = Theme.BlendRgb(bgCard, green, isLight ? 0.16f : 0.20f),
            Amber = amber,
            AmberSoft = Theme.BlendRgb(bgCard, amber, isLight ? 0.16f : 0.20f),
            Red = red,
            RedSoft = Theme.BlendRgb(bgCard, red, isLight ? 0.16f : 0.20f),
            TextPrimary = textPrimary,
            TextSecondary = textSecondary,
            TextMuted = textMuted,
            SwitchOffTrack = switchOffTrack,
            SwitchKnob = 0xFFFFFFu,
            SwatchBg = bgWindow,
            SwatchAccent = accent
        };
    }

    private static uint TryColorRgb(string? hex, uint fallback)
        => RgbaColor.TryParseHex(hex, out var col) ? col.Rgb : fallback;

    public static string NormalizeMaterialPreference(string? pref)
    {
        if (string.IsNullOrWhiteSpace(pref))
            return "auto";

        return pref.Trim().ToLowerInvariant() switch
        {
            "solid" => "solid",
            "mica" => "mica",
            "mica_alt" or "mica-alt" or "micaalt" => "mica_alt",
            "acrylic" => "acrylic",
            "glass" or "hyperglass" => "glass",
            _ => "auto"
        };
    }

    public static RustyFilesMaterial ResolveEffectiveMaterial(
        RustyFilesResolvedLook? look,
        bool followEnabled,
        string? materialPreference)
    {
        return NormalizeMaterialPreference(materialPreference) switch
        {
            "solid" => RustyFilesMaterial.Solid,
            "mica" => RustyFilesMaterial.Mica,
            "mica_alt" => RustyFilesMaterial.MicaAlt,
            "acrylic" => RustyFilesMaterial.Acrylic,
            "glass" => RustyFilesMaterial.Glass,
            _ => (followEnabled && look != null && !look.IsPureBlack)
                ? look.Material
                : RustyFilesMaterial.Solid
        };
    }
}
