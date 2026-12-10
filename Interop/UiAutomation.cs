using System.Runtime.InteropServices;
using Cueway.Media;

namespace Cueway.Interop;

internal static unsafe partial class UiAutomation
{
    private const uint CLSCTX_INPROC_SERVER = 1;
    private const uint COINIT_MULTITHREADED = 0x0;
    private const int UIA_ControlTypePropertyId = 30003;
    private const int UIA_ButtonControlTypeId = 50000;
    private const int UIA_HyperlinkControlTypeId = 50005;
    private const int UIA_TabItemControlTypeId = 50019;
    private const int UIA_InvokePatternId = 10000;
    private const int UIA_SelectionItemPatternId = 10010;
    private const int UIA_LegacyIAccessiblePatternId = 10018;
    private const int TreeScope_Descendants = 4;
    private const ushort VT_I4 = 3;

    private static readonly Guid CLSID_CUIAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid IID_IUIAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private static readonly Guid IID_IUIAutomationInvokePattern = new("fb377fbe-8ea6-46d5-9c73-6499642d3059");
    private static readonly Guid IID_IUIAutomationSelectionItemPattern = new("a8efa66a-0fda-421a-9194-38021f3578ea");
    private static readonly Guid IID_IUIAutomationLegacyIAccessiblePattern = new("828055ad-355b-4435-86d5-3b51c14a9b1b");

    [StructLayout(LayoutKind.Sequential)]
    private struct VARIANT
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public int lVal;
        public int _pad0;
        public nint _pad1;
    }

    [LibraryImport("oleaut32.dll")]
    private static partial void SysFreeString(nint bstr);

    private static void Release(nint comPtr)
    {
        if (comPtr == 0) return;
        nint* vtbl = *(nint**)comPtr;
        ((delegate* unmanaged[Stdcall]<nint, uint>)vtbl[2])(comPtr);
    }

    public static List<string> GetTabNamesForWindows(IReadOnlyList<nint> hwnds)
    {
        var names = new List<string>();
        if (hwnds.Count == 0)
            return names;

        int coHr = Win32.CoInitializeEx(0, COINIT_MULTITHREADED);
        bool mustUninit = coHr == 0 || coHr == 1;

        nint uia = 0;
        nint tabCondition = 0;

        try
        {
            Guid clsid = CLSID_CUIAutomation;
            Guid iid = IID_IUIAutomation;
            if (Win32.CoCreateInstance(&clsid, 0, CLSCTX_INPROC_SERVER, &iid, out uia) != 0 || uia == 0)
                return names;

            var variant = new VARIANT
            {
                vt = VT_I4,
                lVal = UIA_TabItemControlTypeId
            };

            nint* uiaVtbl = *(nint**)uia;
            // IUIAutomation::CreatePropertyCondition (slot 23)
            int hrCond = ((delegate* unmanaged[Stdcall]<nint, int, VARIANT, nint*, int>)uiaVtbl[23])(
                uia, UIA_ControlTypePropertyId, variant, &tabCondition);
            if (hrCond != 0 || tabCondition == 0)
                return names;

            int winCount = Math.Min(hwnds.Count, 8);
            for (int w = 0; w < winCount; w++)
            {
                nint hwnd = hwnds[w];
                if (hwnd == 0) continue;

                nint rootEl = 0;
                nint elArray = 0;
                try
                {
                    // IUIAutomation::ElementFromHandle (slot 6)
                    int hrEl = ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)uiaVtbl[6])(uia, hwnd, &rootEl);
                    if (hrEl != 0 || rootEl == 0)
                        continue;

                    nint* elVtbl = *(nint**)rootEl;
                    // IUIAutomationElement::FindAll (slot 6)
                    int hrFind = ((delegate* unmanaged[Stdcall]<nint, int, nint, nint*, int>)elVtbl[6])(
                        rootEl, TreeScope_Descendants, tabCondition, &elArray);
                    if (hrFind != 0 || elArray == 0)
                        continue;

                    nint* arrVtbl = *(nint**)elArray;
                    int len = 0;
                    // IUIAutomationElementArray::get_Length (slot 3)
                    if (((delegate* unmanaged[Stdcall]<nint, int*, int>)arrVtbl[3])(elArray, &len) != 0 || len <= 0)
                        continue;

                    int cap = Math.Min(len, 80);
                    for (int i = 0; i < cap; i++)
                    {
                        nint itemEl = 0;
                        try
                        {
                            // IUIAutomationElementArray::GetElement (slot 4)
                            if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)arrVtbl[4])(elArray, i, &itemEl) != 0 || itemEl == 0)
                                continue;

                            nint* itemVtbl = *(nint**)itemEl;
                            nint bstr = 0;
                            // IUIAutomationElement::get_CurrentName (slot 23)
                            if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)itemVtbl[23])(itemEl, &bstr) == 0 && bstr != 0)
                            {
                                try
                                {
                                    string? tabName = Marshal.PtrToStringUni(bstr);
                                    if (!string.IsNullOrWhiteSpace(tabName))
                                        names.Add(tabName);
                                }
                                finally
                                {
                                    SysFreeString(bstr);
                                }
                            }
                        }
                        finally
                        {
                            if (itemEl != 0) Release(itemEl);
                        }
                    }
                }
                finally
                {
                    if (elArray != 0) Release(elArray);
                    if (rootEl != 0) Release(rootEl);
                }
            }
        }
        catch
        {
            // Browser window might close mid-enumeration
        }
        finally
        {
            if (tabCondition != 0) Release(tabCondition);
            if (uia != 0) Release(uia);
            if (mustUninit) Win32.CoUninitialize();
        }

        return names;
    }

    public static nint TrySelectBrowserTab(
        IReadOnlyList<nint> hwnds,
        string? mediaTitle,
        string? siteDisplayName,
        string? siteKey)
    {
        if (hwnds.Count == 0)
            return 0;

        int coHr = Win32.CoInitializeEx(0, COINIT_MULTITHREADED);
        bool mustUninit = coHr == 0 || coHr == 1;

        nint uia = 0;
        nint tabCondition = 0;
        nint bestEl = 0;
        nint bestHwnd = 0;
        int bestScore = 0;

        try
        {
            Guid clsid = CLSID_CUIAutomation;
            Guid iid = IID_IUIAutomation;
            if (Win32.CoCreateInstance(&clsid, 0, CLSCTX_INPROC_SERVER, &iid, out uia) != 0 || uia == 0)
                return 0;

            var variant = new VARIANT
            {
                vt = VT_I4,
                lVal = UIA_TabItemControlTypeId
            };

            nint* uiaVtbl = *(nint**)uia;
            int hrCond = ((delegate* unmanaged[Stdcall]<nint, int, VARIANT, nint*, int>)uiaVtbl[23])(
                uia, UIA_ControlTypePropertyId, variant, &tabCondition);
            if (hrCond != 0 || tabCondition == 0)
                return 0;

            int winCount = Math.Min(hwnds.Count, 8);
            for (int w = 0; w < winCount; w++)
            {
                nint hwnd = hwnds[w];
                if (hwnd == 0) continue;

                nint rootEl = 0;
                nint elArray = 0;
                try
                {
                    if (((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)uiaVtbl[6])(uia, hwnd, &rootEl) != 0 || rootEl == 0)
                        continue;

                    nint* elVtbl = *(nint**)rootEl;
                    if (((delegate* unmanaged[Stdcall]<nint, int, nint, nint*, int>)elVtbl[6])(
                        rootEl, TreeScope_Descendants, tabCondition, &elArray) != 0 || elArray == 0)
                        continue;

                    nint* arrVtbl = *(nint**)elArray;
                    int len = 0;
                    if (((delegate* unmanaged[Stdcall]<nint, int*, int>)arrVtbl[3])(elArray, &len) != 0 || len <= 0)
                        continue;

                    int cap = Math.Min(len, 120);
                    for (int i = 0; i < cap; i++)
                    {
                        nint itemEl = 0;
                        try
                        {
                            if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)arrVtbl[4])(elArray, i, &itemEl) != 0 || itemEl == 0)
                                continue;

                            nint* itemVtbl = *(nint**)itemEl;
                            nint bstr = 0;
                            if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)itemVtbl[23])(itemEl, &bstr) != 0 || bstr == 0)
                                continue;

                            string? rawName;
                            try
                            {
                                rawName = Marshal.PtrToStringUni(bstr);
                            }
                            finally
                            {
                                SysFreeString(bstr);
                            }

                            if (string.IsNullOrWhiteSpace(rawName))
                                continue;

                            int score = ScoreCandidateTab(rawName, mediaTitle, siteDisplayName, siteKey);
                            if (score > bestScore && score >= 25)
                            {
                                if (bestEl != 0) Release(bestEl);
                                bestEl = itemEl;
                                bestHwnd = hwnd;
                                bestScore = score;
                                itemEl = 0; // Ownership transferred to bestEl
                            }
                        }
                        finally
                        {
                            if (itemEl != 0) Release(itemEl);
                        }
                    }
                }
                finally
                {
                    if (elArray != 0) Release(elArray);
                    if (rootEl != 0) Release(rootEl);
                }
            }

            if (bestEl != 0 && bestHwnd != 0)
            {
                Win32.TryFocusWindow(bestHwnd);

                nint* bestVtbl = *(nint**)bestEl;
                nint selPat = 0;
                nint invPat = 0;
                bool selected = false;
                try
                {
                    Guid iidSel = IID_IUIAutomationSelectionItemPattern;
                    if (((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)bestVtbl[14])(
                        bestEl, UIA_SelectionItemPatternId, &iidSel, &selPat) == 0 && selPat != 0)
                    {
                        nint* selVtbl = *(nint**)selPat;
                        if (((delegate* unmanaged[Stdcall]<nint, int>)selVtbl[3])(selPat) == 0)
                            selected = true;
                    }

                    if (!selected)
                    {
                        Guid iidInv = IID_IUIAutomationInvokePattern;
                        if (((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)bestVtbl[14])(
                            bestEl, UIA_InvokePatternId, &iidInv, &invPat) == 0 && invPat != 0)
                        {
                            nint* invVtbl = *(nint**)invPat;
                            if (((delegate* unmanaged[Stdcall]<nint, int>)invVtbl[3])(invPat) == 0)
                                selected = true;
                        }
                    }
                }
                finally
                {
                    if (selPat != 0) Release(selPat);
                    if (invPat != 0) Release(invPat);
                }

                return selected ? bestHwnd : 0;
            }

            return 0;
        }
        catch
        {
            return 0;
        }
        finally
        {
            if (bestEl != 0) Release(bestEl);
            if (tabCondition != 0) Release(tabCondition);
            if (uia != 0) Release(uia);
            if (mustUninit) Win32.CoUninitialize();
        }
    }

    private static int ScoreCandidateTab(string rawName, string? mediaTitle, string? siteDisplayName, string? siteKey)
    {
        int score = 0;
        string cleanName = BrowserSiteScanner.NormalizeBrowserWindowTitle(rawName);

        if (rawName.Contains("Ses çalıyor", StringComparison.OrdinalIgnoreCase) ||
            rawName.Contains("Ses çalınıyor", StringComparison.OrdinalIgnoreCase) ||
            rawName.Contains("Ses yürütülüyor", StringComparison.OrdinalIgnoreCase) ||
            rawName.Contains("Playing audio", StringComparison.OrdinalIgnoreCase) ||
            rawName.Contains("Audio playing", StringComparison.OrdinalIgnoreCase) ||
            rawName.Contains("Audio is playing", StringComparison.OrdinalIgnoreCase))
        {
            score += 15;
        }

        if (!string.IsNullOrWhiteSpace(siteKey))
        {
            string? detected = BrowserSiteScanner.DetectSite(rawName, allowStandaloneX: true) ??
                               BrowserSiteScanner.DetectSite(cleanName, allowStandaloneX: true);
            if (!string.IsNullOrEmpty(detected) && detected.Equals(siteKey, StringComparison.OrdinalIgnoreCase))
                score += 35;
        }

        if (!string.IsNullOrWhiteSpace(siteDisplayName) &&
            rawName.Contains(siteDisplayName, StringComparison.OrdinalIgnoreCase))
        {
            score += 25;
        }

        if (!string.IsNullOrWhiteSpace(mediaTitle))
        {
            string t = mediaTitle.Trim();
            if (t.Length >= 3)
            {
                if (cleanName.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                    rawName.Contains(t, StringComparison.OrdinalIgnoreCase))
                {
                    score += 100;
                }
                else if (cleanName.Length >= 6 && t.Contains(cleanName, StringComparison.OrdinalIgnoreCase))
                {
                    score += 80;
                }
                else
                {
                    string[] words = t.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                    int matched = 0;
                    int eligible = 0;
                    foreach (string word in words)
                    {
                        if (word.Length < 4) continue;
                        eligible++;
                        if (cleanName.Contains(word, StringComparison.OrdinalIgnoreCase))
                            matched++;
                    }
                    if (eligible > 0 && matched >= Math.Min(2, eligible))
                        score += 40 + matched * 5;
                }
            }
        }

        return score;
    }

    private static string? ReadElementBstr(nint el, int vtblSlot)
    {
        nint* vtbl = *(nint**)el;
        nint bstr = 0;
        if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[vtblSlot])(el, &bstr) != 0 || bstr == 0)
            return null;
        try
        {
            return Marshal.PtrToStringUni(bstr);
        }
        finally
        {
            SysFreeString(bstr);
        }
    }

    private static string NormalizeNavToken(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        return raw.Trim()
            .Replace('İ', 'i')
            .Replace('I', 'i')
            .Replace('ı', 'i')
            .Replace('Ö', 'o')
            .Replace('ö', 'o')
            .Replace('Ü', 'u')
            .Replace('ü', 'u')
            .Replace('Ş', 's')
            .Replace('ş', 's')
            .Replace('Ç', 'c')
            .Replace('ç', 'c')
            .Replace('Ğ', 'g')
            .Replace('ğ', 'g')
            .ToLowerInvariant()
            .Replace("\u0307", "");
    }

    private static bool ContainsAny(string text, ReadOnlySpan<string> terms)
    {
        foreach (string t in terms)
        {
            if (text.Contains(t, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static string StripNavDecorations(string norm)
    {
        if (norm.Length == 0)
            return norm;

        int parenIdx = norm.IndexOf('(');
        if (parenIdx > 0 && norm.EndsWith(')') && norm.Length - parenIdx <= 12)
            norm = norm[..parenIdx].TrimEnd();

        int bracketIdx = norm.IndexOf('[');
        if (bracketIdx > 0 && norm.EndsWith(']') && norm.Length - bracketIdx <= 12)
            norm = norm[..bracketIdx].TrimEnd();

        ReadOnlySpan<char> trimChars = [' ', '\t', '\r', '\n', '>', '<', '›', '‹', '»', '«', '→', '←', '|', '•', '-', '–', '—'];
        return norm.AsSpan().Trim(trimChars).ToString();
    }

    private static bool MatchesMediaNavClassName(string normClassName, bool next)
    {
        if (normClassName.Length == 0)
            return false;

        ReadOnlySpan<string> compactNext =
        [
            "nexticon", "iconnext", "nextbtn", "btnnext", "nextbutton", "buttonnext",
            "skipnext", "nextepisode", "nexttrack", "nextvideo", "nextchapter", "nextsong"
        ];
        ReadOnlySpan<string> compactPrev =
        [
            "previcon", "previousicon", "iconprev", "iconprevious",
            "prevbtn", "previousbtn", "btnprev", "btnprevious",
            "prevbutton", "previousbutton", "buttonprev", "buttonprevious",
            "skipprev", "skipprevious", "prevepisode", "previousepisode",
            "prevtrack", "previoustrack", "prevvideo", "previousvideo",
            "prevchapter", "previouschapter", "prevsong", "previoussong"
        ];

        string[] tokens = normClassName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (string tok in tokens)
        {
            string[] parts = tok.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
            bool hasNext = false;
            bool hasPrev = false;
            bool hasCompanion = false;

            foreach (string part in parts)
            {
                if (part == "next")
                    hasNext = true;
                else if (part is "prev" or "previous")
                    hasPrev = true;
                else if (part is "icon" or "btn" or "button" or "control" or "ctrl" or "skip"
                    or "episode" or "ep" or "track" or "song" or "video" or "chapter"
                    or "media" or "player" or "bolum" or "parca" or "sarki")
                    hasCompanion = true;
            }

            if (next)
            {
                if (hasNext && !hasPrev && hasCompanion)
                    return true;
                if (ContainsAny(tok, compactNext) && !ContainsAny(tok, compactPrev))
                    return true;
            }
            else
            {
                if (hasPrev && !hasNext && hasCompanion)
                    return true;
                if (ContainsAny(tok, compactPrev) && !ContainsAny(tok, compactNext))
                    return true;
            }
        }

        return false;
    }

    private static int ScoreMediaNavCandidate(string? rawName, string? rawHelp, string? rawAutoId, string? rawClassName, bool isOffscreen, bool next)
    {
        string name = NormalizeNavToken(rawName);
        string help = NormalizeNavToken(rawHelp);
        string autoId = NormalizeNavToken(rawAutoId);
        string className = NormalizeNavToken(rawClassName);

        if (name.Length == 0 && help.Length == 0 && autoId.Length == 0 && className.Length == 0)
            return 0;
        if (name.Length > 60)
            return 0;

        string combined = $"{name} {help} {autoId} {className}".Trim();
        ReadOnlySpan<string> blocked =
        [
            "logo", "next-gen", "next gen", "next generation",
            "skip ad", "skip-ad", "ad-skip", "reklam", "skip intro", "skip-intro", "intro",
            "skip recap", "skip-recap", "recap", "skip outro", "skip-outro", "outro",
            "ileri sar", "geri sar", "seek", "seek-forward", "seek-back", "seek-backward",
            "rewind", "fast forward", "fast-forward", "forward 10", "forward 5", "forward 15",
            "back 10", "back 5", "back 15", "10 sn", "5 sn", "15 sn", "10 saniye", "5 saniye", "15 saniye",
            "10s", "5s", "15s", "30s", "sayfa", "page ", "next page", "prev page", "previous page",
            "next-page", "prev-page", "previous-page", "page-next", "page-prev", "page-previous",
            "next_page", "prev_page", "previous_page", "nextpage", "prevpage", "previouspage",
            "pagination", "pager", "breadcrumb", "calendar", "datepicker", "stepper", "wizard",
            "yorum", "comment", "carousel", "slider", "swiper", "slick", "splide", "glide",
            "next-slide", "prev-slide", "slide-next", "slide-prev", "gallery", "lightbox",
            "banner", "kapat", "close", "minimize", "maximize", "restore", "simge", "buyut", "kucult",
            "geri don", "go back", "go-back", "go_back", "ana sayfa", "anasayfa", "homepage", "download", "indir"
        ];
        if (ContainsAny(combined, blocked))
            return 0;

        string cleanName = StripNavDecorations(name);
        string cleanHelp = StripNavDecorations(help);
        string textMeta = $"{cleanName} {cleanHelp}".Trim();

        bool hasOppositeLabel = next
            ? (cleanName is "onceki" or "previous" or "prev" || cleanHelp is "onceki" or "previous" or "prev")
            : (cleanName is "sonraki" or "next" || cleanHelp is "sonraki" or "next");

        int score = 0;

        if (next)
        {
            ReadOnlySpan<string> strongNext =
            [
                "sonraki bolum", "sonraki video", "sonraki parca", "sonraki sarki",
                "next episode", "next video", "next track", "next song", "next chapter",
                "skip next", "skip forward", "play next"
            ];
            ReadOnlySpan<string> idNext =
            [
                "next-episode", "nextepisode", "next_episode", "next-track", "nexttrack",
                "next_track", "next-video", "nextvideo", "btn-next", "next-btn", "skip-next", "skip-forward"
            ];

            if (textMeta.Length <= 48 && ContainsAny(textMeta, strongNext))
                score = 100;
            else if (cleanName is "sonraki" or "next" or "siguiente" or "nachster" or "nachstes" or "suivant" or "следующий" or "次へ" or "次の" or "다음" ||
                     cleanHelp is "sonraki" or "next" or "siguiente" or "nachster" or "nachstes" or "suivant" or "следующий" or "次へ" or "次の" or "다음")
                score = 85;
            else if (ContainsAny(autoId, idNext))
                score = 78;
            else if (!hasOppositeLabel && MatchesMediaNavClassName(className, next: true))
                score = 80;
        }
        else
        {
            ReadOnlySpan<string> strongPrev =
            [
                "onceki bolum", "onceki video", "onceki parca", "onceki sarki",
                "previous episode", "prev episode", "previous video", "prev video",
                "previous track", "prev track", "previous song", "prev song",
                "previous chapter", "skip previous", "skip back", "play previous"
            ];
            ReadOnlySpan<string> idPrev =
            [
                "prev-episode", "prevepisode", "prev_episode", "previous-episode",
                "prev-track", "prevtrack", "prev_track", "previous-track",
                "prev-video", "prevvideo", "btn-prev", "prev-btn", "skip-prev", "skip-back"
            ];

            if (textMeta.Length <= 48 && ContainsAny(textMeta, strongPrev))
                score = 100;
            else if (cleanName is "onceki" or "previous" or "prev" or "anterior" or "vorheriger" or "vorheriges" or "precedent" or "предыдущий" or "前へ" or "前の" or "이전" ||
                     cleanHelp is "onceki" or "previous" or "prev" or "anterior" or "vorheriger" or "vorheriges" or "precedent" or "предыдущий" or "前へ" or "前の" or "이전")
                score = 85;
            else if (ContainsAny(autoId, idPrev))
                score = 78;
            else if (!hasOppositeLabel && MatchesMediaNavClassName(className, next: false))
                score = 80;
        }

        if (score == 0)
            return 0;

        score += isOffscreen ? -5 : 10;
        if (cleanName.Length > 0 && cleanName.Length <= 24)
            score += 5;

        return score;
    }

    private static int TryParsePositiveIntAt(ReadOnlySpan<char> s, int pos, int maxDigits, out int endPos)
    {
        endPos = pos;
        if (pos >= s.Length || !char.IsAsciiDigit(s[pos]))
            return 0;

        int val = 0;
        int digits = 0;
        while (pos < s.Length && char.IsAsciiDigit(s[pos]) && digits < maxDigits)
        {
            val = (val * 10) + (s[pos] - '0');
            pos++;
            digits++;
        }

        if (pos < s.Length && char.IsAsciiDigit(s[pos]))
            return 0; // Exceeded maxDigits

        endPos = pos;
        return val;
    }

    internal static int TryExtractEpisodeNumber(string? rawTitle)
    {
        string t = NormalizeNavToken(rawTitle);
        if (t.Length < 3)
            return 0;

        ReadOnlySpan<char> s = t.AsSpan();
        int foundEp = 0;

        // 1) S01B02 / S1B2 / S01E02 / S1E2 (take last occurrence in title)
        for (int i = 0; i < s.Length - 3; i++)
        {
            if (s[i] != 's' || (i > 0 && char.IsLetterOrDigit(s[i - 1])))
                continue;

            int season = TryParsePositiveIntAt(s, i + 1, 3, out int p);
            if (season <= 0 || p >= s.Length)
                continue;

            if (s[p] is ' ' or '.' or '-' or '_')
                p++;

            if (p >= s.Length || (s[p] != 'b' && s[p] != 'e'))
                continue;

            int ep = TryParsePositiveIntAt(s, p + 1, 4, out int epEnd);
            if (ep > 0 && (epEnd == s.Length || !char.IsLetterOrDigit(s[epEnd])))
                foundEp = ep;
        }

        if (foundEp > 0)
            return foundEp;

        // 2) "<N>. bolum" (e.g. "2. bolum" / "12.bolum")
        int idx = 0;
        while (idx < s.Length)
        {
            int bIdx = s[idx..].IndexOf("bolum", StringComparison.Ordinal);
            if (bIdx < 0)
                break;
            int abs = idx + bIdx;

            // Check preceding "<N>."
            int back = abs - 1;
            while (back >= 0 && s[back] == ' ')
                back--;
            if (back > 0 && s[back] == '.')
            {
                int dEnd = back;
                int dStart = dEnd - 1;
                while (dStart >= 0 && char.IsAsciiDigit(s[dStart]))
                    dStart--;
                dStart++;
                if (dEnd - dStart is >= 1 and <= 4 && (dStart == 0 || !char.IsLetterOrDigit(s[dStart - 1])))
                {
                    int ep = TryParsePositiveIntAt(s[..dEnd], dStart, 4, out _);
                    if (ep > 0)
                        foundEp = ep;
                }
            }

            // Check following "bolum <N>" / "bolum: <N>"
            int fwd = abs + 5;
            while (fwd < s.Length && s[fwd] is ' ' or ':' or '-' or '#')
                fwd++;
            if (fwd > abs + 5 && fwd < s.Length && char.IsAsciiDigit(s[fwd]))
            {
                int ep = TryParsePositiveIntAt(s, fwd, 4, out int epEnd);
                if (ep > 0 && (epEnd == s.Length || !char.IsLetterOrDigit(s[epEnd])))
                    foundEp = ep;
            }

            idx = abs + 5;
        }

        if (foundEp > 0)
            return foundEp;

        // 3) "episode <N>" / "ep. <N>" / "ep <N>"
        ReadOnlySpan<string> epPrefixes = ["episode", "ep.", "ep"];
        foreach (string pref in epPrefixes)
        {
            int pIdx = 0;
            while (pIdx < s.Length)
            {
                int rel = s[pIdx..].IndexOf(pref, StringComparison.Ordinal);
                if (rel < 0)
                    break;
                int abs = pIdx + rel;
                if (abs == 0 || !char.IsLetterOrDigit(s[abs - 1]))
                {
                    int fwd = abs + pref.Length;
                    if (fwd < s.Length && !char.IsLetterOrDigit(s[fwd]))
                    {
                        while (fwd < s.Length && s[fwd] is ' ' or ':' or '-' or '#')
                            fwd++;
                        int ep = TryParsePositiveIntAt(s, fwd, 4, out int epEnd);
                        if (ep > 0 && (epEnd == s.Length || !char.IsLetterOrDigit(s[epEnd])))
                            foundEp = ep;
                    }
                }
                pIdx = abs + pref.Length;
            }
        }

        return foundEp;
    }

    private static bool StartsWithNumberPrefix(ReadOnlySpan<char> text, ReadOnlySpan<char> prefixWithNum)
    {
        if (!text.StartsWith(prefixWithNum, StringComparison.Ordinal))
            return false;
        int end = prefixWithNum.Length;
        return end == text.Length || !char.IsAsciiDigit(text[end]);
    }

    // Returns: 0 = no match, 1 = bare "<ep>", 2 = "<ep> - <title>" / "<ep>: <title>", 3 = explicit "<ep>. bolum" / "episode <ep>"
    private static int ClassifyEpisodeListItem(string normName, int ep)
    {
        if (ep <= 0 || normName.Length == 0)
            return 0;

        string epStr = ep.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ReadOnlySpan<char> s = normName.AsSpan();

        if (s.SequenceEqual(epStr))
            return 1;

        if (s.StartsWith($"{epStr}. bolum", StringComparison.Ordinal) ||
            s.StartsWith($"{epStr}.bolum", StringComparison.Ordinal) ||
            StartsWithNumberPrefix(s, $"bolum {epStr}") ||
            StartsWithNumberPrefix(s, $"episode {epStr}") ||
            StartsWithNumberPrefix(s, $"ep. {epStr}") ||
            StartsWithNumberPrefix(s, $"ep {epStr}"))
        {
            return 3;
        }

        if (s.StartsWith(epStr, StringComparison.Ordinal) && s.Length > epStr.Length + 2)
        {
            int p = epStr.Length;
            if (!char.IsAsciiDigit(s[p]))
            {
                while (p < s.Length && s[p] == ' ')
                    p++;
                if (p < s.Length && s[p] is '-' or '–' or '—' or ':')
                {
                    p++;
                    if (p < s.Length && s[p] == ' ')
                        return 2;
                }
            }
        }

        return 0;
    }

    private static bool InvokeOrDoDefaultAction(nint targetEl)
    {
        nint invPat = 0;
        nint legPat = 0;
        try
        {
            nint* vtbl = *(nint**)targetEl;
            Guid iidInv = IID_IUIAutomationInvokePattern;
            // IUIAutomationElement::GetCurrentPatternAs (slot 14)
            if (((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)vtbl[14])(
                    targetEl, UIA_InvokePatternId, &iidInv, &invPat) == 0 && invPat != 0)
            {
                nint* invVtbl = *(nint**)invPat;
                // IUIAutomationInvokePattern::Invoke (slot 3)
                if (((delegate* unmanaged[Stdcall]<nint, int>)invVtbl[3])(invPat) == 0)
                    return true;
            }

            Guid iidLeg = IID_IUIAutomationLegacyIAccessiblePattern;
            if (((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)vtbl[14])(
                    targetEl, UIA_LegacyIAccessiblePatternId, &iidLeg, &legPat) == 0 && legPat != 0)
            {
                nint* legVtbl = *(nint**)legPat;
                // IUIAutomationLegacyIAccessiblePattern::DoDefaultAction (slot 4)
                if (((delegate* unmanaged[Stdcall]<nint, int>)legVtbl[4])(legPat) == 0)
                    return true;
            }
        }
        finally
        {
            if (legPat != 0) Release(legPat);
            if (invPat != 0) Release(invPat);
        }

        return false;
    }

    public static bool TryInvokeMediaNavButton(nint hwnd, bool next, bool isChromiumWindow = false, string? mediaTitle = null)
    {
        if (hwnd == 0 || !Win32.IsWindow(hwnd))
            return false;

        int currentEp = TryExtractEpisodeNumber(mediaTitle);
        if (currentEp <= 0)
            currentEp = TryExtractEpisodeNumber(Win32.GetWindowText(hwnd));
        int targetEp = currentEp > 0 ? (next ? currentEp + 1 : currentEp - 1) : 0;

        int coHr = Win32.CoInitializeEx(0, COINIT_MULTITHREADED);
        bool mustUninit = coHr == 0 || coHr == 1;

        nint uia = 0;
        nint btnCond = 0;
        nint lnkCond = 0;
        nint orCond = 0;
        nint rootEl = 0;
        nint bestEl = 0;
        nint targetEpEl = 0;

        try
        {
            Guid clsid = CLSID_CUIAutomation;
            Guid iid = IID_IUIAutomation;
            if (Win32.CoCreateInstance(&clsid, 0, CLSCTX_INPROC_SERVER, &iid, out uia) != 0 || uia == 0)
                return false;

            nint* uiaVtbl = *(nint**)uia;
            var btnVar = new VARIANT { vt = VT_I4, lVal = UIA_ButtonControlTypeId };
            var lnkVar = new VARIANT { vt = VT_I4, lVal = UIA_HyperlinkControlTypeId };

            // IUIAutomation::CreatePropertyCondition (slot 23)
            if (((delegate* unmanaged[Stdcall]<nint, int, VARIANT, nint*, int>)uiaVtbl[23])(
                    uia, UIA_ControlTypePropertyId, btnVar, &btnCond) != 0 || btnCond == 0)
                return false;
            if (((delegate* unmanaged[Stdcall]<nint, int, VARIANT, nint*, int>)uiaVtbl[23])(
                    uia, UIA_ControlTypePropertyId, lnkVar, &lnkCond) != 0 || lnkCond == 0)
                return false;

            // IUIAutomation::CreateOrCondition (slot 28)
            if (((delegate* unmanaged[Stdcall]<nint, nint, nint, nint*, int>)uiaVtbl[28])(
                    uia, btnCond, lnkCond, &orCond) != 0 || orCond == 0)
                return false;

            // IUIAutomation::ElementFromHandle (slot 6)
            if (((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)uiaVtbl[6])(uia, hwnd, &rootEl) != 0 || rootEl == 0)
                return false;

            int bestScore = 0;
            int bestEpKind = 0;
            bool sawCurrentRow = false;
            bool sawCurrentBare = false;
            int maxAttempts = isChromiumWindow ? 3 : 1;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                if (targetEpEl != 0)
                {
                    Release(targetEpEl);
                    targetEpEl = 0;
                }
                bestEpKind = 0;
                sawCurrentRow = false;
                sawCurrentBare = false;

                nint elArray = 0;
                int len = 0;
                try
                {
                    nint* rootVtbl = *(nint**)rootEl;
                    // IUIAutomationElement::FindAll (slot 6)
                    if (((delegate* unmanaged[Stdcall]<nint, int, nint, nint*, int>)rootVtbl[6])(
                            rootEl, TreeScope_Descendants, orCond, &elArray) != 0 || elArray == 0)
                        break;

                    nint* arrVtbl = *(nint**)elArray;
                    // IUIAutomationElementArray::get_Length (slot 3)
                    if (((delegate* unmanaged[Stdcall]<nint, int*, int>)arrVtbl[3])(elArray, &len) != 0)
                        break;

                    int cap = Math.Min(len, 1200);
                    for (int i = 0; i < cap; i++)
                    {
                        nint itemEl = 0;
                        try
                        {
                            // IUIAutomationElementArray::GetElement (slot 4)
                            if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)arrVtbl[4])(elArray, i, &itemEl) != 0 || itemEl == 0)
                                continue;

                            nint* itemVtbl = *(nint**)itemEl;
                            int isEnabled = 1;
                            // IUIAutomationElement::get_CurrentIsEnabled (slot 28)
                            if (((delegate* unmanaged[Stdcall]<nint, int*, int>)itemVtbl[28])(itemEl, &isEnabled) == 0 && isEnabled == 0)
                                continue;

                            int isOffscreen = 0;
                            // IUIAutomationElement::get_CurrentIsOffscreen (slot 38)
                            ((delegate* unmanaged[Stdcall]<nint, int*, int>)itemVtbl[38])(itemEl, &isOffscreen);

                            string? name = ReadElementBstr(itemEl, 23);
                            string? autoId = ReadElementBstr(itemEl, 29);
                            string? className = ReadElementBstr(itemEl, 30);
                            string? help = ReadElementBstr(itemEl, 31);

                            int score = ScoreMediaNavCandidate(name, help, autoId, className, isOffscreen != 0, next);
                            if (score > bestScore && score >= 75)
                            {
                                if (bestEl != 0) Release(bestEl);
                                bestEl = itemEl;
                                bestScore = score;
                                itemEl = 0;
                                continue;
                            }

                            if (currentEp > 0 && !string.IsNullOrWhiteSpace(name))
                            {
                                string normName = NormalizeNavToken(name);
                                int curKind = ClassifyEpisodeListItem(normName, currentEp);
                                if (curKind >= 2) sawCurrentRow = true;
                                else if (curKind == 1) sawCurrentBare = true;

                                if (targetEp > 0)
                                {
                                    int tgtKind = ClassifyEpisodeListItem(normName, targetEp);
                                    if (tgtKind > bestEpKind)
                                    {
                                        if (targetEpEl != 0) Release(targetEpEl);
                                        targetEpEl = itemEl;
                                        bestEpKind = tgtKind;
                                        itemEl = 0;
                                    }
                                }
                            }
                        }
                        finally
                        {
                            if (itemEl != 0) Release(itemEl);
                        }
                    }
                }
                finally
                {
                    if (elArray != 0) Release(elArray);
                }

                if (bestEl != 0)
                    break;

                if (targetEpEl != 0 && (bestEpKind == 3 || (bestEpKind == 2 && sawCurrentRow) || (bestEpKind == 1 && sawCurrentBare)))
                    break;

                // Electron/Chromium lazily activates its DOM accessibility tree on first UIA request
                if (isChromiumWindow && attempt < maxAttempts - 1 && len <= 12)
                {
                    Thread.Sleep(attempt == 0 ? 260 : 420);
                    continue;
                }
                break;
            }

            if (bestEl != 0)
                return InvokeOrDoDefaultAction(bestEl);

            if (targetEpEl != 0 && (bestEpKind == 3 || (bestEpKind == 2 && sawCurrentRow) || (bestEpKind == 1 && sawCurrentBare)))
                return InvokeOrDoDefaultAction(targetEpEl);

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (targetEpEl != 0) Release(targetEpEl);
            if (bestEl != 0) Release(bestEl);
            if (rootEl != 0) Release(rootEl);
            if (orCond != 0) Release(orCond);
            if (lnkCond != 0) Release(lnkCond);
            if (btnCond != 0) Release(btnCond);
            if (uia != 0) Release(uia);
            if (mustUninit) Win32.CoUninitialize();
        }
    }
}
