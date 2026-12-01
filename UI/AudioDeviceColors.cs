using Cueway.Audio;

namespace Cueway.UI;

internal static class AudioDeviceColors
{
    private static readonly uint[] DarkPalette =
    [
        0x38BDF8u, // Blue (Headset/Headphone preferred)
        0xF43F5Eu, // Red (Speaker/Monitor preferred)
        0x34D399u, // Emerald (Earbuds/In-Ear preferred)
        0xF59E0Bu, // Amber
        0xA855F7u, // Purple
        0xEC4899u, // Pink
        0x2DD4BFu, // Teal
        0xA3E635u, // Lime
        0x818CF8u, // Indigo
        0xFB923Cu  // Orange
    ];

    private static readonly uint[] LightPalette =
    [
        0x0284C7u, // Blue
        0xDC2626u, // Red
        0x059669u, // Emerald
        0xD97706u, // Amber
        0x9333EAu, // Purple
        0xDB2777u, // Pink
        0x0D9488u, // Teal
        0x65A30Du, // Lime
        0x4F46E5u, // Indigo
        0xEA580Cu  // Orange
    ];

    public static string? GetDefaultDeviceId(IReadOnlyList<AudioOutputDevice> devices)
    {
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i].IsDefault)
                return devices[i].Id;
        }
        return devices.Count > 0 ? devices[0].Id : null;
    }

    public static Dictionary<string, uint> BuildDeviceColorMap(
        IReadOnlyList<AudioOutputDevice> devices,
        bool isLightTheme,
        uint themeAccent)
    {
        var map = new Dictionary<string, uint>(devices.Count, StringComparer.OrdinalIgnoreCase);
        if (devices.Count == 0)
            return map;

        uint[] palette = isLightTheme ? LightPalette : DarkPalette;
        uint defaultColor = themeAccent & 0xFFFFFFu;
        string? defaultId = GetDefaultDeviceId(devices);

        if (!string.IsNullOrWhiteSpace(defaultId))
            map[defaultId] = defaultColor;

        // Sort canonically by device ID so non-default device colors stay stable
        var sorted = new List<AudioOutputDevice>(devices.Count);
        for (int i = 0; i < devices.Count; i++)
        {
            var dev = devices[i];
            if (!string.IsNullOrWhiteSpace(dev.Id) &&
                !string.Equals(dev.Id, defaultId, StringComparison.OrdinalIgnoreCase))
            {
                sorted.Add(dev);
            }
        }
        sorted.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase));

        var usedIndices = new HashSet<int>();
        var unassigned = new List<AudioOutputDevice>();

        // Pass 1: Semantic preference for non-default devices, avoiding colors too close to themeAccent
        foreach (var dev in sorted)
        {
            int preferred = GetPreferredPaletteIndex(dev.Name);
            if (preferred >= 0 &&
                !IsColorTooClose(palette[preferred], defaultColor) &&
                usedIndices.Add(preferred))
            {
                map[dev.Id] = palette[preferred];
            }
            else
            {
                unassigned.Add(dev);
            }
        }

        // Pass 2: Assign remaining devices to lowest unused non-clashing slot
        int nextIdx = 0;
        foreach (var dev in unassigned)
        {
            uint assigned = 0;
            while (true)
            {
                while (usedIndices.Contains(nextIdx))
                    nextIdx++;

                uint candidate = nextIdx < palette.Length
                    ? palette[nextIdx]
                    : HslToRgb((195f + nextIdx * 137.508f) % 360f, isLightTheme ? 0.72f : 0.80f, isLightTheme ? 0.44f : 0.62f);

                usedIndices.Add(nextIdx);
                nextIdx++;

                if (!IsColorTooClose(candidate, defaultColor) || nextIdx > 32)
                {
                    assigned = candidate;
                    break;
                }
            }

            map[dev.Id] = assigned;
        }

        return map;
    }

    private static bool IsColorTooClose(uint a, uint b)
    {
        int r1 = (int)((a >> 16) & 0xFF);
        int g1 = (int)((a >> 8) & 0xFF);
        int b1 = (int)(a & 0xFF);
        int r2 = (int)((b >> 16) & 0xFF);
        int g2 = (int)((b >> 8) & 0xFF);
        int b2 = (int)(b & 0xFF);

        int dr = r1 - r2;
        int dg = g1 - g2;
        int db = b1 - b2;
        if (dr * dr + dg * dg + db * db < 95 * 95)
            return true;

        var (h1, s1) = RgbToHueSat(r1, g1, b1);
        var (h2, s2) = RgbToHueSat(r2, g2, b2);
        if (s1 >= 0.25f && s2 >= 0.25f)
        {
            float dh = MathF.Abs(h1 - h2);
            if (dh > 180f) dh = 360f - dh;
            if (dh < 36f)
                return true;
        }

        return false;
    }

    private static (float HueDeg, float Sat) RgbToHueSat(int r, int g, int b)
    {
        float rf = r / 255f;
        float gf = g / 255f;
        float bf = b / 255f;
        float max = MathF.Max(rf, MathF.Max(gf, bf));
        float min = MathF.Min(rf, MathF.Min(gf, bf));
        float d = max - min;
        if (d < 0.001f)
            return (0f, 0f);

        float l = (max + min) * 0.5f;
        float sat = l > 0.5f ? d / (2f - max - min) : d / (max + min);
        float h;
        if (max == rf)
            h = (gf - bf) / d + (gf < bf ? 6f : 0f);
        else if (max == gf)
            h = (bf - rf) / d + 2f;
        else
            h = (rf - gf) / d + 4f;

        return (h * 60f, sat);
    }

    private static int GetPreferredPaletteIndex(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return -1;

        string lower = name
            .Replace('İ', 'i')
            .Replace('I', 'i')
            .ToLowerInvariant()
            .Replace("\u0307", string.Empty);

        if (ContainsAny(lower, "earbud", "airpod", "buds", "in-ear", "tws", "kulak ici", "freebuds", "wf-",
                "oreillette", "oortjes", "イヤホン", "이어폰"))
            return 2; // Emerald

        if (ContainsAny(lower, "headset", "headphone", "earphone", "kulaklik", "kopfhörer", "kopfhorer", "casque",
                "auriculares", "cuffie", "słuchawki", "sluchawki", "наушники", "kuulokkeet", "ヘッドホン", "헤드폰", "耳机",
                "hyperx", "steelseries", "razer", "corsair", "arctis", "cloud"))
            return 0; // Blue

        if (ContainsAny(lower, "speaker", "hoparlor", "hoparlör", "lautsprecher", "haut-parleur", "altavoz", "altavoces",
                "altoparlante", "altoparlanti", "głośnik", "glosnik", "динамик", "kaiutin", "スピーカー", "스피커", "扬声器",
                "realtek", "line out", "hdmi", "displayport", "soundbar", "monitor", "tv", "high definition"))
            return 1; // Red

        return -1;
    }

    private static bool ContainsAny(string text, params string[] terms)
    {
        foreach (string term in terms)
        {
            if (text.Contains(term, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static uint HslToRgb(float hueDeg, float sat, float light)
    {
        float h = ((hueDeg % 360f) + 360f) % 360f / 360f;
        float q = light < 0.5f ? light * (1f + sat) : light + sat - light * sat;
        float p = 2f * light - q;

        float r = HueToRgb(p, q, h + 1f / 3f);
        float g = HueToRgb(p, q, h);
        float b = HueToRgb(p, q, h - 1f / 3f);

        uint ri = (uint)Math.Clamp((int)MathF.Round(r * 255f), 0, 255);
        uint gi = (uint)Math.Clamp((int)MathF.Round(g * 255f), 0, 255);
        uint bi = (uint)Math.Clamp((int)MathF.Round(b * 255f), 0, 255);
        return (ri << 16) | (gi << 8) | bi;
    }

    private static float HueToRgb(float p, float q, float t)
    {
        if (t < 0f) t += 1f;
        if (t > 1f) t -= 1f;
        if (t < 1f / 6f) return p + (q - p) * 6f * t;
        if (t < 1f / 2f) return q;
        if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
        return p;
    }
}
