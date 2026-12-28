using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cueway.Config;
using Cueway.Interop;
using Cueway.Localization;
using Cueway.RustyFiles;

namespace Cueway.UI;

internal sealed unsafe class ThemeEditorWindow : IDisposable
{
    private const string ClassName = "Cueway_ThemeStudioDialog";

    private sealed record HitRegion(Win32.RECT Bounds, string Id, Action OnClick, bool IsButton = true);

    private static readonly uint[] AccentQuickSwatches =
    [
        0x5B9CF6, 0xF28C52, 0xCBA6F7, 0xA7C080,
        0x88C0D0, 0xEBBCBA, 0xE6B450, 0x7AA2F7
    ];

    private static readonly uint[] BgQuickSwatches =
    [
        0x000000, 0x101217, 0x181825, 0x1D2021,
        0x232A2E, 0xEFF1F5
    ];

    private static ThemeEditorWindow? _instance;

    private readonly nint _ownerHwnd;
    private readonly StateStore _stateStore;
    private readonly Action _onPreviewChanged;
    private readonly Action<string, bool>? _onStatusBanner;
    private readonly List<HitRegion> _hitRegions = [];
    private readonly Dictionary<(int PtSize, int ScalePct, int Weight, string Face, uint Dpi), nint> _fontCache = new();

    private nint _hwnd;
    private nint _editHwnd;
    private nint _editFont;
    private nint _editBgBrush;
    private uint _editBgBrushRgb = uint.MaxValue;
    private nint _cursorArrow;
    private nint _cursorHand;
    private nint _backDc;
    private nint _backBmp;
    private nint _backOldBmp;
    private int _backW;
    private int _backH;
    private uint _dpi = 96;
    private int _clientW = 480;
    private int _nameBoxY;
    private int _nameBoxH;
    private int _lastEditX = int.MinValue;
    private int _lastEditY = int.MinValue;
    private int _lastEditW = -1;
    private int _lastEditH = -1;

    private string? _editingThemeId;
    private uint _bgRgb = 0x13161F;
    private uint _cardRgb = 0x1C212E;
    private uint _accentRgb = 0x6366F1;
    private bool _autoCard = true;
    private bool _advancedExpanded;
    private uint? _borderRgb;
    private uint? _cardElevatedRgb;
    private uint? _sliderFillRgb;
    private uint? _sliderTrackRgb;
    private uint? _sliderThumbRgb;

    private string? _hoverId;
    private bool _trackingMouse;
    private bool _hoverIsHand;
    private bool _previewActive;
    private bool _disposed;

    public ThemeEditorWindow(
        nint ownerHwnd,
        StateStore stateStore,
        Action onPreviewChanged,
        Action<string, bool>? onStatusBanner = null)
    {
        _ownerHwnd = ownerHwnd;
        _stateStore = stateStore;
        _onPreviewChanged = onPreviewChanged;
        _onStatusBanner = onStatusBanner;
        _instance = this;

        CreateStudioWindow();
    }

    private void CreateStudioWindow()
    {
        _cursorArrow = Win32.LoadCursorW(0, Win32.IDC_ARROW);
        _cursorHand = Win32.LoadCursorW(0, Win32.IDC_HAND);
        nint hInst = Win32.GetModuleHandleW(null);
        fixed (char* cls = ClassName)
        {
            var wc = new Win32.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Win32.WNDCLASSEXW),
                style = Win32.CS_HREDRAW | Win32.CS_VREDRAW,
                lpfnWndProc = &WndProc,
                hInstance = hInst,
                hCursor = _cursorArrow,
                lpszClassName = cls
            };
            Win32.RegisterClassExW(&wc);
        }

        uint ownerDpi = _ownerHwnd != 0 ? Win32.GetDpiForWindow(_ownerHwnd) : 96;
        if (ownerDpi >= 96) _dpi = ownerDpi;

        int initW = Theme.Scale(520, _dpi);
        int initH = Theme.Scale(664, _dpi);

        _hwnd = Win32.CreateWindowExW(
            Win32.WS_EX_TOOLWINDOW,
            ClassName,
            Strings.ThemeStudioTitle,
            Win32.WS_OVERLAPPED | Win32.WS_CAPTION | Win32.WS_SYSMENU | Win32.WS_CLIPCHILDREN,
            0, 0, initW, initH,
            _ownerHwnd, 0, hInst, 0);

        if (_hwnd != 0)
        {
            uint winDpi = Win32.GetDpiForWindow(_hwnd);
            if (winDpi >= 96) _dpi = winDpi;

            _editHwnd = Win32.CreateWindowExW(
                0,
                "EDIT",
                string.Empty,
                Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_TABSTOP | Win32.ES_AUTOHSCROLL,
                S(32), S(104), S(416), S(24),
                _hwnd, 101, hInst, 0);

            if (_editHwnd != 0)
            {
                Win32.SendMessageW(_editHwnd, Win32.EM_SETLIMITTEXT, 28, 0);
                UpdateEditControlStyle();
            }

            ApplyDwmTheme();
            if (DistributionInfo.IsRustyFiles)
                HyperGlassBridge.ExcludeFromCapture(_hwnd, true);
        }
    }

    private void ApplyDwmTheme()
    {
        if (_hwnd == 0) return;
        int dark = Theme.IsLight ? 0 : 1;
        Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_USE_IMMERSIVE_DARK_MODE, &dark, sizeof(int));
        int corner = Win32.DWMWCP_ROUND;
        Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
        uint cap = Theme.ToColorRef(Theme.BgHeader);
        Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_CAPTION_COLOR, &cap, sizeof(uint));
        uint text = Theme.ToColorRef(Theme.TextPrimary);
        Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_TEXT_COLOR, &text, sizeof(uint));
        uint bdr = Theme.ToColorRef(Theme.BorderStrong);
        Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_BORDER_COLOR, &bdr, sizeof(uint));
        Win32.SetWindowPos(_hwnd, 0, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | Win32.SWP_FRAMECHANGED);
        Win32.RedrawWindow(_hwnd, null, 0, Win32.RDW_FRAME | Win32.RDW_INVALIDATE);
    }

    private void UpdateEditControlStyle()
    {
        if (_editHwnd == 0) return;

        nint oldFont = _editFont;
        var (editFace, editWeight) = Strings.ResolveFont(Win32.FW_SEMIBOLD);
        int editPx = Math.Max(10, (int)MathF.Round(S(13) * Theme.TextScaleFactor));
        nint newFont = Win32.CreateFontW(
            -editPx, 0, 0, 0, editWeight, 0, 0, 0,
            1, 0, 0, Win32.CLEARTYPE_QUALITY, 0, editFace);
        if (newFont != 0)
        {
            _editFont = newFont;
            Win32.SendMessageW(_editHwnd, Win32.WM_SETFONT, (nuint)newFont, 1);
            if (oldFont != 0)
                Win32.DeleteObject(oldFont);
        }

        uint targetBg = Theme.BgControl;
        if (_editBgBrush == 0 || _editBgBrushRgb != targetBg)
        {
            nint oldBrush = _editBgBrush;
            nint newBrush = Win32.CreateSolidBrush(Theme.ToColorRef(targetBg));
            if (newBrush != 0)
            {
                _editBgBrush = newBrush;
                _editBgBrushRgb = targetBg;
                Win32.InvalidateRect(_editHwnd, null, true);
                if (oldBrush != 0)
                    Win32.DeleteObject(oldBrush);
            }
        }
        else
        {
            Win32.InvalidateRect(_editHwnd, null, true);
        }
    }

    public void RefreshLocalizationAndTheme()
    {
        if (_disposed || _hwnd == 0) return;
        ClearFontCache();
        UpdateEditControlStyle();
        ApplyDwmTheme();
        Win32.SetWindowTextW(_hwnd, Strings.ThemeStudioTitle);
        RequestRepaint();
    }

    public void ShowCreate()
    {
        if (_disposed || _hwnd == 0) return;

        Theme.SetPreviewPalette(null);
        var seed = Theme.Current;
        _editingThemeId = null;
        _bgRgb = seed.BgWindow;
        _cardRgb = seed.BgCard;
        _accentRgb = seed.Accent;
        _autoCard = false;
        _advancedExpanded = false;
        _borderRgb = null;
        _cardElevatedRgb = null;
        _sliderFillRgb = null;
        _sliderTrackRgb = null;
        _sliderThumbRgb = null;

        if (_editHwnd != 0)
        {
            string baseName = Strings.ThemeDefaultCustomName;
            int n = _stateStore.GetSettingsSnapshot().CustomThemes.Count + 1;
            Win32.SetWindowTextW(_editHwnd, n > 1 ? $"{baseName} {n}" : baseName);
        }

        ResizeWindowForAccordion();
        ApplyLivePreview();
        ShowCenteredOverOwner();
    }

    public void ShowEdit(CustomThemePreset preset)
    {
        if (_disposed || _hwnd == 0) return;

        _editingThemeId = preset.Id;
        _bgRgb = Theme.TryParseHex(preset.BgHex, out uint b) ? b : 0x13161Fu;
        _cardRgb = Theme.TryParseHex(preset.CardHex, out uint c) ? c : Theme.SuggestCardColor(_bgRgb);
        _accentRgb = Theme.TryParseHex(preset.AccentHex, out uint a) ? a : 0x6366F1u;
        _autoCard = _cardRgb == Theme.SuggestCardColor(_bgRgb);
        _borderRgb = Theme.TryParseHex(preset.BorderHex, out uint br) ? br : null;
        _cardElevatedRgb = Theme.TryParseHex(preset.CardElevatedHex, out uint ce) ? ce : null;
        _sliderFillRgb = Theme.TryParseHex(preset.SliderFillHex, out uint sf) ? sf : null;
        _sliderTrackRgb = Theme.TryParseHex(preset.SliderTrackHex, out uint st) ? st : null;
        _sliderThumbRgb = Theme.TryParseHex(preset.SliderThumbHex, out uint sth) ? sth : null;
        _advancedExpanded = _borderRgb.HasValue || _cardElevatedRgb.HasValue ||
                            _sliderFillRgb.HasValue || _sliderTrackRgb.HasValue || _sliderThumbRgb.HasValue;

        if (_editHwnd != 0)
            Win32.SetWindowTextW(_editHwnd, preset.Name);

        ResizeWindowForAccordion();
        ApplyLivePreview();
        ShowCenteredOverOwner();
    }

    private void ResizeWindowForAccordion()
    {
        if (_hwnd == 0) return;
        int targetW = Theme.Scale(520, _dpi);
        int targetH = _advancedExpanded ? Theme.Scale(820, _dpi) : Theme.Scale(664, _dpi);

        nint mon = Win32.MonitorFromWindow(_hwnd, Win32.MONITOR_DEFAULTTONEAREST);
        var mi = new Win32.MONITORINFO { cbSize = (uint)sizeof(Win32.MONITORINFO) };
        if (mon != 0 && Win32.GetMonitorInfoW(mon, &mi))
        {
            targetH = Math.Min(targetH, Math.Max(Theme.Scale(520, _dpi), mi.rcWork.Height - Theme.Scale(24, _dpi)));
        }

        if (Win32.GetWindowRect(_hwnd, out var rc) && rc.Width > 0 && rc.Height > 0 && Win32.IsWindowVisible(_hwnd))
        {
            int x = rc.Left;
            int y = rc.Top;
            if (mon != 0 && mi.rcWork.Height > 0 && y + targetH > mi.rcWork.Bottom)
                y = Math.Max(mi.rcWork.Top, mi.rcWork.Bottom - targetH);
            Win32.SetWindowPos(_hwnd, 0, x, y, targetW, targetH, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }
        else
        {
            Win32.SetWindowPos(_hwnd, 0, 0, 0, targetW, targetH, Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }
    }

    private void ShowCenteredOverOwner()
    {
        Win32.RECT targetRect;
        if (_ownerHwnd != 0 && Win32.GetWindowRect(_ownerHwnd, out var ownerRc))
            targetRect = ownerRc;
        else
        {
            Win32.GetCursorPos(out var pt);
            nint mon = Win32.MonitorFromPoint(pt, Win32.MONITOR_DEFAULTTONEAREST);
            var mi = new Win32.MONITORINFO { cbSize = (uint)sizeof(Win32.MONITORINFO) };
            Win32.GetMonitorInfoW(mon, &mi);
            targetRect = mi.rcWork;
        }

        Win32.GetWindowRect(_hwnd, out var dlgRc);
        int w = dlgRc.Width > 0 ? dlgRc.Width : Theme.Scale(520, _dpi);
        int h = dlgRc.Height > 0 ? dlgRc.Height : Theme.Scale(664, _dpi);
        int x = targetRect.Left + (targetRect.Width - w) / 2;
        int y = targetRect.Top + (targetRect.Height - h) / 2;

        Win32.SetWindowPos(_hwnd, 0, x, y, w, h, Win32.SWP_NOZORDER | Win32.SWP_SHOWWINDOW);
        Win32.TryFocusWindow(_hwnd);
        if (_editHwnd != 0)
        {
            PositionEditControl();
            Win32.SendMessageW(_editHwnd, 0x00B1, 0, unchecked((nint)(-1))); // EM_SETSEL all
        }
        RequestRepaint();
    }

    private ThemePalette BuildPreviewPalette()
    {
        string name = ReadNameInput();
        if (string.IsNullOrWhiteSpace(name))
            name = Strings.ThemeDefaultCustomName;
        return Theme.GenerateCustomPalette(
            _editingThemeId ?? "custom:preview",
            name,
            _bgRgb,
            _cardRgb,
            _accentRgb,
            _borderRgb,
            _cardElevatedRgb,
            _sliderFillRgb,
            _sliderTrackRgb,
            _sliderThumbRgb);
    }

    private void ApplyLivePreview()
    {
        var palette = BuildPreviewPalette();
        _previewActive = true;
        Theme.SetPreviewPalette(palette);
        UpdateEditControlStyle();
        ApplyDwmTheme();
        _onPreviewChanged();
        RequestRepaint();
    }

    private void HideAndReleaseResources()
    {
        if (_hwnd != 0)
            Win32.ShowWindow(_hwnd, Win32.SW_HIDE);
        ReleaseBackBuffer();
        ClearFontCache();
        _hitRegions.Clear();
        _hitRegions.TrimExcess();
        _lastEditX = int.MinValue;
    }

    public void CloseAndRevert()
    {
        bool wasVisible = _hwnd != 0 && Win32.IsWindowVisible(_hwnd);
        if (_previewActive)
        {
            _previewActive = false;
            Theme.SetPreviewPalette(null);
            _onPreviewChanged();
        }
        if (wasVisible)
            HideAndReleaseResources();
    }

    private void SaveAndClose()
    {
        string name = ReadNameInput();
        _previewActive = false;
        Theme.SetPreviewPalette(null);
        if (DistributionInfo.IsRustyFiles && _stateStore.GetSettingsSnapshot().FollowRustyFilesAppearance)
            _stateStore.UpdateSettings(s => s.FollowRustyFilesAppearance = false);
        var saved = _stateStore.SaveCustomTheme(
            _editingThemeId,
            name,
            _bgRgb,
            _cardRgb,
            _accentRgb,
            activate: true,
            _borderRgb,
            _cardElevatedRgb,
            _sliderFillRgb,
            _sliderTrackRgb,
            _sliderThumbRgb);
        _onPreviewChanged();
        _onStatusBanner?.Invoke(Strings.MsgCustomThemeSaved(saved.Name), false);
        HideAndReleaseResources();
    }

    private void DeleteAndClose()
    {
        if (string.IsNullOrWhiteSpace(_editingThemeId))
            return;
        string name = ReadNameInput();
        _previewActive = false;
        Theme.SetPreviewPalette(null);
        _stateStore.DeleteCustomTheme(_editingThemeId);
        _onPreviewChanged();
        if (!string.IsNullOrWhiteSpace(name))
            _onStatusBanner?.Invoke(Strings.MsgCustomThemeDeleted(name), false);
        HideAndReleaseResources();
    }

    private string ReadNameInput()
    {
        if (_editHwnd == 0)
            return Strings.ThemeDefaultCustomName;
        char* buf = stackalloc char[64];
        int len = Win32.GetWindowTextW(_editHwnd, buf, 64);
        if (len <= 0)
            return string.Empty;
        return new string(buf, 0, len).Trim();
    }

    private void PositionEditControl()
    {
        if (_editHwnd == 0) return;
        int ex = S(32);
        int w = Math.Max(120, _clientW - S(64));
        int editH = S(20);
        int boxY = _nameBoxH > 0 ? _nameBoxY : S(89);
        int boxH = _nameBoxH > 0 ? _nameBoxH : S(36);
        int editY = boxY + Math.Max(0, (boxH - editH) / 2);
        if (ex == _lastEditX && editY == _lastEditY && w == _lastEditW && editH == _lastEditH)
            return;
        _lastEditX = ex;
        _lastEditY = editY;
        _lastEditW = w;
        _lastEditH = editH;
        Win32.SetWindowPos(_editHwnd, 0, ex, editY, w, editH, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
    }

    private void RequestRepaint()
    {
        if (_hwnd != 0)
            Win32.InvalidateRect(_hwnd, null, false);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        var inst = _instance;
        if (inst == null)
            return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);

        try
        {
            switch (msg)
            {
                case Win32.WM_SIZE:
                    inst._clientW = (int)(lParam & 0xFFFF);
                    inst.PositionEditControl();
                    inst.RequestRepaint();
                    return 0;

                case Win32.WM_DPICHANGED:
                    uint newDpi = (uint)(wParam & 0xFFFF);
                    if (newDpi >= 96 && newDpi != inst._dpi)
                    {
                        inst._dpi = newDpi;
                        inst.ClearFontCache();
                        inst.UpdateEditControlStyle();
                    }
                    var suggested = *(Win32.RECT*)lParam;
                    Win32.SetWindowPos(hwnd, 0, suggested.Left, suggested.Top, suggested.Width, suggested.Height,
                        Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
                    inst.PositionEditControl();
                    inst.RequestRepaint();
                    return 0;

                case Win32.WM_SETCURSOR:
                    if ((lParam & 0xFFFF) == Win32.HTCLIENT)
                    {
                        Win32.SetCursor(inst._hoverIsHand && inst._cursorHand != 0 ? inst._cursorHand : inst._cursorArrow);
                        return 1;
                    }
                    break;

                case Win32.WM_CTLCOLOREDIT:
                    if (lParam == inst._editHwnd && inst._editBgBrush != 0)
                    {
                        Win32.SetTextColor((nint)wParam, Theme.ToColorRef(Theme.TextPrimary));
                        Win32.SetBkColor((nint)wParam, Theme.ToColorRef(Theme.BgControl));
                        return inst._editBgBrush;
                    }
                    break;

                case Win32.WM_ERASEBKGND:
                    return 1;

                case Win32.WM_PAINT:
                    inst.HandlePaint(hwnd);
                    return 0;

                case Win32.WM_MOUSEMOVE:
                    inst.HandleMouseMove(lParam);
                    return 0;

                case Win32.WM_MOUSELEAVE:
                    inst._trackingMouse = false;
                    inst._hoverIsHand = false;
                    if (inst._hoverId != null)
                    {
                        inst._hoverId = null;
                        inst.RequestRepaint();
                    }
                    return 0;

                case Win32.WM_LBUTTONUP:
                    inst.HandleLeftClick(lParam);
                    return 0;

                case Win32.WM_KEYDOWN:
                    if (wParam == Win32.VK_ESCAPE)
                    {
                        inst.CloseAndRevert();
                        return 0;
                    }
                    break;

                case Win32.WM_CLOSE:
                    inst.CloseAndRevert();
                    return 0;
            }

            return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
        }
        catch
        {
            return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
        }
    }

    private void HandleMouseMove(nint lParam)
    {
        if (!_trackingMouse)
        {
            var tme = new Win32.TRACKMOUSEEVENT
            {
                cbSize = (uint)sizeof(Win32.TRACKMOUSEEVENT),
                dwFlags = Win32.TME_LEAVE,
                hwndTrack = _hwnd
            };
            Win32.TrackMouseEvent(&tme);
            _trackingMouse = true;
        }

        int x = unchecked((short)(lParam & 0xFFFF));
        int y = unchecked((short)((lParam >> 16) & 0xFFFF));
        HitRegion? hit = FindHit(x, y);
        string? nextHover = hit?.Id;
        _hoverIsHand = hit != null && hit.IsButton;
        Win32.SetCursor(_hoverIsHand && _cursorHand != 0 ? _cursorHand : _cursorArrow);

        if (!string.Equals(_hoverId, nextHover, StringComparison.Ordinal))
        {
            _hoverId = nextHover;
            RequestRepaint();
        }
    }

    private void HandleLeftClick(nint lParam)
    {
        int x = unchecked((short)(lParam & 0xFFFF));
        int y = unchecked((short)((lParam >> 16) & 0xFFFF));
        try { FindHit(x, y)?.OnClick(); } catch { }
    }

    private HitRegion? FindHit(int x, int y)
    {
        for (int i = _hitRegions.Count - 1; i >= 0; i--)
        {
            var r = _hitRegions[i].Bounds;
            if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom)
                return _hitRegions[i];
        }
        return null;
    }

    private void HandlePaint(nint hwnd)
    {
        Win32.GetClientRect(hwnd, out var rc);
        int w = Math.Max(1, rc.Width);
        int h = Math.Max(1, rc.Height);
        _clientW = w;

        EnsureBackBuffer(w, h);
        if (_backDc == 0) return;

        DrawScene(_backDc, w, h);

        Win32.PAINTSTRUCT ps;
        nint screenDc = Win32.BeginPaint(hwnd, &ps);
        Win32.BitBlt(screenDc, 0, 0, w, h, _backDc, 0, 0, Win32.SRCCOPY);
        Win32.EndPaint(hwnd, &ps);
    }

    private void DrawScene(nint dc, int w, int h)
    {
        _hitRegions.Clear();
        if (GdiPlus.GdipCreateFromHDC(dc, out nint gfx) != 0 || gfx == 0)
            return;

        try
        {
            GdiPlus.GdipSetSmoothingMode(gfx, GdiPlus.SmoothingModeAntiAlias);
            GdiPlus.GdipSetPixelOffsetMode(gfx, GdiPlus.PixelOffsetModeHighQuality);
            GdiPlus.GdipGraphicsClear(gfx, GdiPlus.Argb(Theme.BgWindow));

            int pad = S(20);
            int contentW = w - pad * 2;
            int y = S(16);

            // Header
            DrawText(dc, Strings.ThemeStudioTitle, pad, y, w - pad, y + S(26), 17, Win32.FW_BOLD, Theme.TextPrimary);
            y += S(25);
            DrawText(dc, Strings.ThemeStudioSub, pad, y, w - pad, y + S(20), 11, Win32.FW_NORMAL, Theme.TextSecondary);
            y += S(26);

            // Name input card
            DrawText(dc, Strings.ThemeFieldName, pad, y, w - pad, y + S(18), 11, Win32.FW_SEMIBOLD, Theme.TextSecondary);
            y += S(22);
            int nameBoxH = S(36);
            GdiPlus.FillAndStrokeRoundedRect(gfx, pad, y, contentW, nameBoxH, SF(8),
                GdiPlus.Argb(Theme.BgControl), GdiPlus.Argb(Theme.BorderStrong));
            _nameBoxY = y;
            _nameBoxH = nameBoxH;
            PositionEditControl();
            y += nameBoxH + S(14);

            // Accent Color row
            y = DrawColorPickerRow(
                dc, gfx, pad, y, contentW,
                id: "col_accent",
                label: Strings.ThemeFieldAccent,
                rgb: _accentRgb,
                swatches: AccentQuickSwatches,
                extraButton: null,
                onPick: () =>
                {
                    if (Win32.TryPickColor(_hwnd, _accentRgb, out uint picked))
                    {
                        _accentRgb = picked;
                        ApplyLivePreview();
                    }
                },
                onSwatch: sw =>
                {
                    _accentRgb = sw;
                    ApplyLivePreview();
                });
            y += S(10);

            // Background Color row
            y = DrawColorPickerRow(
                dc, gfx, pad, y, contentW,
                id: "col_bg",
                label: Strings.ThemeFieldBg,
                rgb: _bgRgb,
                swatches: BgQuickSwatches,
                extraButton: null,
                onPick: () =>
                {
                    if (Win32.TryPickColor(_hwnd, _bgRgb, out uint picked))
                    {
                        _bgRgb = picked;
                        if (_autoCard)
                            _cardRgb = Theme.SuggestCardColor(_bgRgb);
                        ApplyLivePreview();
                    }
                },
                onSwatch: sw =>
                {
                    _bgRgb = sw;
                    if (_autoCard)
                        _cardRgb = Theme.SuggestCardColor(_bgRgb);
                    ApplyLivePreview();
                });
            y += S(10);

            // Card Surface Color row
            y = DrawColorPickerRow(
                dc, gfx, pad, y, contentW,
                id: "col_card",
                label: Strings.ThemeFieldCard,
                rgb: _cardRgb,
                swatches: [],
                extraButton: (Strings.BtnAutoCard, _autoCard, () =>
                {
                    _autoCard = !_autoCard;
                    if (_autoCard)
                        _cardRgb = Theme.SuggestCardColor(_bgRgb);
                    ApplyLivePreview();
                }),
                onPick: () =>
                {
                    if (Win32.TryPickColor(_hwnd, _cardRgb, out uint picked))
                    {
                        _autoCard = false;
                        _cardRgb = picked;
                        ApplyLivePreview();
                    }
                },
                onSwatch: _ => { });
            y += S(10);

            // Live mini preview
            DrawText(dc, Strings.ThemePreviewHeading, pad, y, w - pad, y + S(18), 10, Win32.FW_BOLD, Theme.TextMuted);
            y += S(20);
            DrawMiniPreviewCard(dc, gfx, pad, y, contentW);
            y += S(78) + S(12);

            // Collapsible Advanced Settings section at bottom (above footer)
            DrawAdvancedAccordion(dc, gfx, pad, y, contentW);

            // Footer buttons pinned at bottom
            int btnH = S(36);
            int footY = h - pad - btnH;
            int saveW = Math.Clamp(MeasureTextWidth(dc, Strings.BtnSaveTheme, 12, Win32.FW_SEMIBOLD) + S(28), S(124), S(190));
            int cancelW = Math.Clamp(MeasureTextWidth(dc, Strings.BtnCancel, 12, Win32.FW_SEMIBOLD) + S(26), S(86), S(130));
            int saveX = w - pad - saveW;
            int cancelX = saveX - S(8) - cancelW;

            DrawActionButton(dc, gfx, "studio_save", Strings.BtnSaveTheme, saveX, footY, saveW, btnH,
                Theme.Accent, Theme.AccentHover, Theme.OnAccent, Theme.Accent, SaveAndClose);

            DrawActionButton(dc, gfx, "studio_cancel", Strings.BtnCancel, cancelX, footY, cancelW, btnH,
                Theme.BgControl, Theme.BgControlHover, Theme.TextPrimary, Theme.BorderStrong, CloseAndRevert);

            if (!string.IsNullOrWhiteSpace(_editingThemeId))
            {
                int delW = Math.Clamp(MeasureTextWidth(dc, Strings.BtnDeleteTheme, 12, Win32.FW_SEMIBOLD) + S(24), S(78), S(124));
                DrawActionButton(dc, gfx, "studio_delete", Strings.BtnDeleteTheme, pad, footY, delW, btnH,
                    Theme.RedSoft, Theme.BlendRgb(Theme.RedSoft, Theme.Red, 0.22f), Theme.Red, Theme.Red, DeleteAndClose);
            }
        }
        finally
        {
            GdiPlus.GdipDeleteGraphics(gfx);
        }
    }

    private int DrawColorPickerRow(
        nint dc, nint gfx, int x, int y, int w,
        string id, string label, uint rgb, uint[] swatches,
        (string Label, bool Active, Action OnClick)? extraButton,
        Action onPick, Action<uint> onSwatch)
    {
        bool hasSwatches = swatches.Length > 0;
        int rowH = hasSwatches ? S(82) : S(54);

        GdiPlus.FillAndStrokeRoundedRect(gfx, x, y, w, rowH, SF(10),
            GdiPlus.Argb(Theme.BgCard), GdiPlus.Argb(Theme.BorderSubtle));

        int pad = S(14);
        int swSz = S(26);
        int swY = y + S(14);
        GdiPlus.FillAndStrokeRoundedRect(gfx, x + pad, swY, swSz, swSz, SF(7),
            GdiPlus.Argb(rgb), GdiPlus.Argb(Theme.BorderStrong), 1.4f);

        int pickW = Math.Clamp(MeasureTextWidth(dc, Strings.BtnPickColor, 11, Win32.FW_SEMIBOLD) + S(24), S(74), S(116));
        int pickH = S(28);
        int pickX = x + w - pad - pickW;
        int pickY = y + S(13);

        DrawActionButton(dc, gfx, $"{id}_pick", Strings.BtnPickColor, pickX, pickY, pickW, pickH,
            Theme.BgControl, Theme.BgControlHover, Theme.TextPrimary, Theme.BorderStrong, onPick);

        int rightBound = pickX - S(8);
        if (extraButton.HasValue)
        {
            var extra = extraButton.Value;
            int autoW = Math.Clamp(MeasureTextWidth(dc, extra.Label, 11, Win32.FW_SEMIBOLD) + S(22), S(76), S(132));
            int autoX = rightBound - autoW;
            DrawActionButton(dc, gfx, $"{id}_auto", extra.Label, autoX, pickY, autoW, pickH,
                extra.Active ? Theme.AccentSoft : Theme.BgControl,
                extra.Active ? Theme.BlendRgb(Theme.AccentSoft, Theme.Accent, 0.16f) : Theme.BgControlHover,
                extra.Active ? Theme.Accent : Theme.TextSecondary,
                extra.Active ? Theme.Accent : Theme.BorderSubtle,
                extra.OnClick);
            rightBound = autoX - S(8);
        }

        int hexW = S(68);
        int hexX = rightBound - hexW;
        DrawText(dc, Theme.FormatHex(rgb), hexX, y + S(14), rightBound, y + S(38), 11, Win32.FW_SEMIBOLD, Theme.TextSecondary);

        int textX = x + pad + swSz + S(10);
        DrawText(dc, label, textX, y + S(14), hexX - S(6), y + S(38), 12, Win32.FW_SEMIBOLD, Theme.TextPrimary);

        _hitRegions.Add(new HitRegion(
            new Win32.RECT { Left = x + pad, Top = swY, Right = x + pad + swSz, Bottom = swY + swSz },
            $"{id}_swatch_box",
            onPick));

        if (hasSwatches)
        {
            int chipSz = S(20);
            int chipGap = S(8);
            int chipX = textX;
            int chipY = y + S(48);
            for (int i = 0; i < swatches.Length; i++)
            {
                uint sw = swatches[i];
                bool selected = (sw & 0xFFFFFF) == (rgb & 0xFFFFFF);
                string chipId = $"{id}_chip_{i}";
                bool hovered = string.Equals(_hoverId, chipId, StringComparison.Ordinal);

                GdiPlus.FillAndStrokeRoundedRect(gfx, chipX, chipY, chipSz, chipSz, SF(6),
                    GdiPlus.Argb(sw),
                    GdiPlus.Argb(selected || hovered ? Theme.TextPrimary : Theme.BorderStrong),
                    selected ? 2.0f : 1.0f);

                uint capturedSw = sw;
                _hitRegions.Add(new HitRegion(
                    new Win32.RECT { Left = chipX, Top = chipY, Right = chipX + chipSz, Bottom = chipY + chipSz },
                    chipId,
                    () => onSwatch(capturedSw)));

                chipX += chipSz + chipGap;
            }
        }

        return y + rowH;
    }

    private int DrawAdvancedAccordion(nint dc, nint gfx, int x, int y, int w)
    {
        int hdrH = S(36);
        bool hovered = string.Equals(_hoverId, "adv_toggle", StringComparison.Ordinal);
        uint hdrBg = hovered ? Theme.BgCardHover : Theme.BgCard;
        uint hdrBorder = _advancedExpanded ? Theme.Accent : Theme.BorderSubtle;
        GdiPlus.FillAndStrokeRoundedRect(gfx, x, y, w, hdrH, SF(10),
            GdiPlus.Argb(hdrBg), GdiPlus.Argb(hdrBorder));

        int overrideCount = (_borderRgb.HasValue ? 1 : 0) +
                            (_cardElevatedRgb.HasValue ? 1 : 0) +
                            (_sliderFillRgb.HasValue ? 1 : 0) +
                            (_sliderTrackRgb.HasValue ? 1 : 0) +
                            (_sliderThumbRgb.HasValue ? 1 : 0);

        string chevron = _advancedExpanded ? "▾" : "▸";
        DrawText(dc, chevron, x + S(12), y, x + S(28), y + hdrH, 12, Win32.FW_BOLD, Theme.Accent);
        int titleRight = x + w - (overrideCount > 0 ? S(44) : S(14));
        DrawText(dc, Strings.ThemeAdvancedTitle, x + S(30), y, titleRight, y + hdrH, 12, Win32.FW_SEMIBOLD, Theme.TextPrimary);

        if (overrideCount > 0)
        {
            int badgeW = S(26);
            int badgeH = S(20);
            int badgeX = x + w - S(10) - badgeW;
            int badgeY = y + (hdrH - badgeH) / 2;
            GdiPlus.FillRoundedRect(gfx, badgeX, badgeY, badgeW, badgeH, badgeH / 2f, GdiPlus.Argb(Theme.AccentSoft));
            DrawText(dc, overrideCount.ToString(), badgeX, badgeY, badgeX + badgeW, badgeY + badgeH,
                10, Win32.FW_BOLD, Theme.Accent, centered: true);
        }

        _hitRegions.Add(new HitRegion(
            new Win32.RECT { Left = x, Top = y, Right = x + w, Bottom = y + hdrH },
            "adv_toggle",
            () =>
            {
                _advancedExpanded = !_advancedExpanded;
                ResizeWindowForAccordion();
                RequestRepaint();
            }));

        y += hdrH;
        if (!_advancedExpanded)
            return y;

        y += S(8);
        int gap = S(8);
        int colW = (w - gap) / 2;
        int cellH = S(42);

        void DrawAdvColorCell(
            int cx, int cy, int cw, string cellId, string label,
            uint? val, uint fallbackRgb, Action<uint?> applyVal)
        {
            bool hasVal = val.HasValue;
            uint dispRgb = val ?? fallbackRgb;
            bool cellHov = string.Equals(_hoverId, cellId, StringComparison.Ordinal);
            GdiPlus.FillAndStrokeRoundedRect(gfx, cx, cy, cw, cellH, SF(8),
                GdiPlus.Argb(cellHov ? Theme.BgCardHover : Theme.BgCard),
                GdiPlus.Argb(hasVal ? Theme.Accent : Theme.BorderSubtle));

            int swSz = S(20);
            int swX = cx + S(10);
            int swY = cy + (cellH - swSz) / 2;
            GdiPlus.FillAndStrokeRoundedRect(gfx, swX, swY, swSz, swSz, SF(5),
                GdiPlus.Argb(dispRgb), GdiPlus.Argb(Theme.BorderStrong), 1.1f);

            int clrW = hasVal ? S(22) : 0;
            int hexW = S(58);
            int hexX = cx + cw - S(8) - clrW - hexW;
            int textX = swX + swSz + S(8);
            DrawText(dc, label, textX, cy, hexX - S(4), cy + cellH, 11, Win32.FW_SEMIBOLD, Theme.TextPrimary);
            DrawText(dc, hasVal ? Theme.FormatHex(dispRgb) : Strings.BtnAutoCard,
                hexX, cy, cx + cw - S(8) - clrW, cy + cellH,
                10, Win32.FW_MEDIUM, hasVal ? Theme.Accent : Theme.TextMuted);

            _hitRegions.Add(new HitRegion(
                new Win32.RECT { Left = cx, Top = cy, Right = cx + cw - clrW, Bottom = cy + cellH },
                cellId,
                () =>
                {
                    if (Win32.TryPickColor(_hwnd, dispRgb, out uint picked))
                    {
                        applyVal(picked);
                        ApplyLivePreview();
                    }
                }));

            if (hasVal)
            {
                int clrX = cx + cw - S(4) - clrW;
                int clrY = cy + (cellH - S(20)) / 2;
                string clrId = $"{cellId}_clr";
                bool clrHov = string.Equals(_hoverId, clrId, StringComparison.Ordinal);
                if (clrHov)
                    GdiPlus.FillRoundedRect(gfx, clrX, clrY, clrW - S(2), S(20), SF(4), GdiPlus.Argb(Theme.RedSoft));
                DrawText(dc, "×", clrX, clrY, clrX + clrW - S(2), clrY + S(20),
                    11, Win32.FW_BOLD, clrHov ? Theme.Red : Theme.TextMuted, centered: true);
                _hitRegions.Add(new HitRegion(
                    new Win32.RECT { Left = clrX, Top = clrY, Right = clrX + clrW, Bottom = clrY + S(20) },
                    clrId,
                    () =>
                    {
                        applyVal(null);
                        ApplyLivePreview();
                    }));
            }
        }

        var pal = Theme.Current;
        DrawAdvColorCell(x, y, colW, "adv_card_elev", Strings.ThemeFieldCardElevated, _cardElevatedRgb, pal.BgCardElevated, v => _cardElevatedRgb = v);
        DrawAdvColorCell(x + colW + gap, y, w - colW - gap, "adv_border", Strings.ThemeFieldBorder, _borderRgb, pal.BorderSubtle, v => _borderRgb = v);
        y += cellH + S(6);

        DrawAdvColorCell(x, y, colW, "adv_sl_fill", Strings.ThemeFieldSliderFill, _sliderFillRgb, pal.Accent, v => _sliderFillRgb = v);
        DrawAdvColorCell(x + colW + gap, y, w - colW - gap, "adv_sl_track", Strings.ThemeFieldSliderTrack, _sliderTrackRgb, pal.BgControl, v => _sliderTrackRgb = v);
        y += cellH + S(6);

        DrawAdvColorCell(x, y, colW, "adv_sl_thumb", Strings.ThemeFieldSliderThumb, _sliderThumbRgb, pal.IsLight ? 0xFFFFFFu : 0xF8FAFCu, v => _sliderThumbRgb = v);
        y += cellH;

        return y;
    }

    private void DrawMiniPreviewCard(nint dc, nint gfx, int x, int y, int w)
    {
        var p = Theme.Current;
        int cardH = S(78);
        uint rowBg = Theme.BlendRgb(p.BgCardElevated, p.Accent, p.IsLight ? 0.08f : 0.13f);

        GdiPlus.FillAndStrokeRoundedRect(gfx, x, y, w, cardH, SF(10),
            GdiPlus.Argb(rowBg), GdiPlus.Argb(p.BorderStrong, 235), 1.4f);
        GdiPlus.FillRoundedRect(gfx, x + S(4), y + S(10), S(3), cardH - S(20), SF(2), GdiPlus.Argb(p.Accent, 245));

        int iconX = x + S(14);
        int iconY = y + (cardH - S(34)) / 2;
        GdiPlus.FillRoundedRect(gfx, iconX, iconY, S(34), S(34), SF(8), GdiPlus.Argb(p.AccentSoft));
        GdiPlus.FillRoundedRect(gfx, iconX + S(10), iconY + S(10), S(14), S(14), SF(4), GdiPlus.Argb(p.Accent));

        int pillW = Math.Clamp(MeasureTextWidth(dc, Strings.StatusPlaying, 10, Win32.FW_SEMIBOLD) + S(20), S(84), S(128));
        int pillH = S(22);
        int pillX = x + w - S(14) - pillW;
        GdiPlus.FillRoundedRect(gfx, pillX, y + S(14), pillW, pillH, pillH / 2f, GdiPlus.Argb(p.GreenSoft));
        DrawText(dc, Strings.StatusPlaying, pillX, y + S(14), pillX + pillW, y + S(14) + pillH, 10, Win32.FW_SEMIBOLD, p.Green, centered: true);

        int barW = S(84);
        int barY = y + S(48);
        uint barTrack = p.SliderTrack ?? p.BgControl;
        uint barFill = p.SliderFill ?? p.Accent;
        uint barThumb = p.SliderThumb ?? (p.IsLight ? 0xFFFFFFu : 0xF8FAFCu);
        int fillW = (int)(barW * 0.68f);
        GdiPlus.FillRoundedRect(gfx, pillX, barY, barW, S(6), SF(3), GdiPlus.Argb(barTrack));
        GdiPlus.FillRoundedRect(gfx, pillX, barY, fillW, S(6), SF(3), GdiPlus.Argb(barFill));
        GdiPlus.FillRoundedRect(gfx, pillX + fillW - S(2), barY - S(2), S(4), S(10), SF(2), GdiPlus.Argb(barThumb));

        int textX = iconX + S(44);
        int maxPrioW = Math.Max(S(60), pillX - S(10) - (textX + S(78)));
        int prioW = Math.Clamp(MeasureTextWidth(dc, Strings.BadgePriorityTarget, 10, Win32.FW_SEMIBOLD) + S(16), S(60), maxPrioW);
        DrawText(dc, "YouTube", textX, y + S(14), textX + S(74), y + S(36), 13, Win32.FW_BOLD, p.TextPrimary);
        GdiPlus.FillRoundedRect(gfx, textX + S(78), y + S(14), prioW, pillH, pillH / 2f, GdiPlus.Argb(p.AccentSoft));
        DrawText(dc, Strings.BadgePriorityTarget, textX + S(78) + S(6), y + S(14), textX + S(78) + prioW - S(6), y + S(14) + pillH,
            10, Win32.FW_SEMIBOLD, p.Accent, centered: true);

        DrawText(dc, "Cueway Companion • 100%", textX, y + S(40), pillX - S(10), y + S(62), 11, Win32.FW_NORMAL, p.TextSecondary);
    }

    private void DrawActionButton(
        nint dc, nint gfx, string id, string text, int x, int y, int w, int h,
        uint bgNormal, uint bgHover, uint fg, uint border, Action onClick)
    {
        bool hovered = string.Equals(_hoverId, id, StringComparison.Ordinal);
        GdiPlus.FillAndStrokeRoundedRect(gfx, x, y, w, h, SF(8),
            GdiPlus.Argb(hovered ? bgHover : bgNormal),
            GdiPlus.Argb(border));
        DrawText(dc, text, x + S(6), y, x + w - S(6), y + h, 12, Win32.FW_SEMIBOLD, fg, centered: true);
        _hitRegions.Add(new HitRegion(new Win32.RECT { Left = x, Top = y, Right = x + w, Bottom = y + h }, id, onClick));
    }

    private int MeasureTextWidth(nint dc, string text, int ptSize, int weight)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        nint font = GetOrCreateFont(ptSize, weight);
        if (font == 0)
            return (int)MathF.Ceiling(text.Length * S(ptSize) * 0.6f);

        nint old = Win32.SelectObject(dc, font);
        try
        {
            var rc = new Win32.RECT { Left = 0, Top = 0, Right = 2000, Bottom = S(40) };
            Win32.DrawTextW(dc, text, -1, &rc, Win32.DT_CALCRECT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);
            return Math.Max(0, rc.Right - rc.Left);
        }
        finally
        {
            Win32.SelectObject(dc, old);
        }
    }

    private void DrawText(nint dc, string text, int left, int top, int right, int bottom, int ptSize, int weight, uint rgb, bool centered = false)
    {
        if (right <= left || bottom <= top || string.IsNullOrEmpty(text))
            return;
        nint font = GetOrCreateFont(ptSize, weight);
        nint old = Win32.SelectObject(dc, font);
        try
        {
            Win32.SetBkMode(dc, Win32.TRANSPARENT);
            Win32.SetTextColor(dc, Theme.ToColorRef(rgb));
            var rc = new Win32.RECT { Left = left, Top = top, Right = right, Bottom = bottom };
            uint fmt = (centered ? Win32.DT_CENTER : Win32.DT_LEFT)
                       | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_END_ELLIPSIS | Win32.DT_NOPREFIX;
            Win32.DrawTextW(dc, text, -1, &rc, fmt);
        }
        finally
        {
            Win32.SelectObject(dc, old);
        }
    }

    private nint GetOrCreateFont(int ptSize, int weight)
    {
        var (face, actualWeight) = Strings.ResolveFont(weight);
        float textScale = Theme.TextScaleFactor;
        int scalePct = (int)MathF.Round(textScale * 100f);
        var key = (ptSize, scalePct, actualWeight, face, _dpi);
        if (_fontCache.TryGetValue(key, out nint cached) && cached != 0)
            return cached;

        if (_fontCache.Count >= 32) ClearFontCache();
        int px = Math.Max(9, (int)MathF.Round(S(ptSize) * textScale));
        nint created = Win32.CreateFontW(
            -px, 0, 0, 0, actualWeight, 0, 0, 0,
            1, 0, 0, Win32.CLEARTYPE_QUALITY, 0, face);
        if (created != 0)
            _fontCache[key] = created;
        return created;
    }

    private void ClearFontCache()
    {
        foreach (nint f in _fontCache.Values)
            if (f != 0) Win32.DeleteObject(f);
        _fontCache.Clear();
    }

    private void EnsureBackBuffer(int w, int h)
    {
        if (_backDc != 0 && _backW == w && _backH == h)
            return;
        ReleaseBackBuffer();

        nint screenDc = Win32.GetDC(0);
        _backDc = Win32.CreateCompatibleDC(screenDc);
        var bmi = new Win32.BITMAPINFO();
        bmi.bmiHeader.biSize = (uint)sizeof(Win32.BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = w;
        bmi.bmiHeader.biHeight = -h;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0;

        _backBmp = Win32.CreateDIBSection(_backDc, &bmi, 0, out _, 0, 0);
        if (_backBmp != 0)
        {
            _backOldBmp = Win32.SelectObject(_backDc, _backBmp);
            _backW = w;
            _backH = h;
        }
        Win32.ReleaseDC(0, screenDc);
    }

    private void ReleaseBackBuffer()
    {
        if (_backDc != 0)
        {
            if (_backOldBmp != 0) { Win32.SelectObject(_backDc, _backOldBmp); _backOldBmp = 0; }
            if (_backBmp != 0) { Win32.DeleteObject(_backBmp); _backBmp = 0; }
            Win32.DeleteDC(_backDc);
            _backDc = 0;
        }
        _backW = 0;
        _backH = 0;
    }

    private int S(int px) => Theme.Scale(px, _dpi);
    private float SF(float px) => Theme.ScaleF(px, _dpi);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Theme.SetPreviewPalette(null);

        if (_editFont != 0) { Win32.DeleteObject(_editFont); _editFont = 0; }
        if (_editBgBrush != 0) { Win32.DeleteObject(_editBgBrush); _editBgBrush = 0; }
        if (_hwnd != 0)
        {
            if (DistributionInfo.IsRustyFiles)
                HyperGlassBridge.ExcludeFromCapture(_hwnd, false);
            Win32.DestroyWindow(_hwnd);
            _hwnd = 0;
            _editHwnd = 0;
        }
        ClearFontCache();
        ReleaseBackBuffer();
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }
}
