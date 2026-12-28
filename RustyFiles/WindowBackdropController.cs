using Cueway.Config;
using Cueway.Interop;
using Cueway.UI;

namespace Cueway.RustyFiles;

/// <summary>
/// Manages DWM system backdrops (Mica, Mica Alt, Acrylic, Solid) and official rf-glass HyperGlass
/// for a Win32 Direct2D window in the RustyFiles Add-on Edition.
/// No-op on Standalone and Microsoft Store builds.
/// </summary>
internal sealed unsafe class WindowBackdropController : IDisposable
{
    private readonly bool _isPopup;
    private nint _hwnd;
    private bool _glassAttached;
    private bool _glassRunning;
    private bool _glassFailed;
    private bool _glassDark;
    private bool _extendedFrame;
    private int _appliedBackdropType = -1;
    private int _lastFrost = -1;
    private int _lastTint = -1;
    private int _lastRefraction = -1;
    private int _lastSaturation = -1;
    private RustyFilesMaterial _lastRequestedMaterial = RustyFilesMaterial.Solid;
    private bool _disposed;

    public bool IsGlassAttached => _glassAttached;
    public bool IsGlassRunning => _glassRunning;
    public bool NeedsGlassPoll => _glassAttached && !_glassFailed;

    public WindowBackdropController(bool isPopup)
    {
        _isPopup = isPopup;
    }

    public static string NormalizeMaterialPreference(string? pref)
        => RustyFilesLookResolver.NormalizeMaterialPreference(pref);

    public static RustyFilesMaterial ResolveEffectiveMaterial(
        RustyFilesResolvedLook? look,
        bool followEnabled,
        string? materialPreference)
        => RustyFilesLookResolver.ResolveEffectiveMaterial(look, followEnabled, materialPreference);

    public bool Apply(
        nint hwnd,
        D2DRenderer d2d,
        RustyFilesResolvedLook? look,
        bool followEnabled,
        string? materialPreference,
        bool windowVisible,
        uint dpi)
    {
        if (!DistributionInfo.IsRustyFiles || hwnd == 0 || _disposed)
            return false;

        _hwnd = hwnd;
        RustyFilesMaterial desired = ResolveEffectiveMaterial(look, followEnabled, materialPreference);

        if (desired != _lastRequestedMaterial)
        {
            // A fresh material change retries HyperGlass if it had previously failed.
            _glassFailed = false;
            _lastRequestedMaterial = desired;
        }

        if (desired == RustyFilesMaterial.Solid)
        {
            DetachGlass();
            ApplyDwmBackdrop(hwnd, Win32.DWMSBT_NONE, extendFrame: false);
            d2d.SetTransparentBackdrop(false);
            Theme.SetActiveMaterial(RustyFilesMaterial.Solid);
            Theme.SetEffectiveBackdropSurfaceAlphas(1f, 1f, 1f);
            return false;
        }

        bool isLight = Theme.IsLight;
        bool isDark = !isLight;

        if (desired == RustyFilesMaterial.Glass && !_glassFailed)
        {
            bool useLookGlassParams = look != null && look.Material == RustyFilesMaterial.Glass;
            int frost = useLookGlassParams ? look!.GlassFrost : 52;
            int tint = useLookGlassParams ? look!.GlassTint : 50;
            int refraction = useLookGlassParams ? look!.GlassRefraction : 67;
            int saturation = useLookGlassParams ? look!.GlassSaturation : 62;
            int surface = useLookGlassParams ? look!.GlassSurface : 50;
            SyncGlassLook(frost, tint, refraction, saturation);

            if (!_glassAttached)
            {
                bool started = _isPopup
                    ? HyperGlassBridge.AttachPopup(hwnd, isDark, radiusPx: Theme.ScaleF(8f, dpi), cutCorners: false, rimCapCssPx: 12f)
                    : HyperGlassBridge.Attach(hwnd, isDark);

                if (started)
                {
                    _glassAttached = true;
                    _glassDark = isDark;
                    _glassRunning = HyperGlassBridge.GetState(hwnd) == HyperGlassState.Running;
                }
                else
                {
                    _glassFailed = true;
                    _glassRunning = false;
                }
            }
            else if (_glassDark != isDark)
            {
                _glassDark = isDark;
                HyperGlassBridge.SetDark(hwnd, isDark);
            }

            if (_glassAttached)
            {
                var st = HyperGlassBridge.GetState(hwnd);
                if (st == HyperGlassState.Failed)
                {
                    DetachGlass();
                    _glassFailed = true;
                }
                else
                {
                    _glassRunning = st == HyperGlassState.Running;
                    if (_glassRunning)
                    {
                        // rf-glass draws behind our topmost=true DirectComposition scene; turn off DWM Mica/Acrylic.
                        d2d.SetTransparentBackdrop(true);
                        ApplyDwmBackdrop(hwnd, Win32.DWMSBT_NONE, extendFrame: true);
                        var (winWash, contentWash, barWash) = RustyFilesLookResolver.ComputeGlassWashes(isDark, surface);
                        Theme.SetActiveMaterial(RustyFilesMaterial.Glass);
                        Theme.SetEffectiveBackdropSurfaceAlphas(
                            Math.Clamp(winWash, 0.04f, 0.65f),
                            Math.Clamp(barWash, 0.38f, 0.78f),
                            Math.Clamp(MathF.Max(contentWash + 0.32f, barWash + 0.14f), 0.56f, 0.88f));
                        if (windowVisible)
                            HyperGlassBridge.Shown(hwnd);
                        return true;
                    }

                    // While Starting (~50ms), show Acrylic underneath so there is zero black flash.
                    return ApplySystemBackdropFallback(hwnd, d2d, RustyFilesMaterial.Acrylic, look, followEnabled, isLight, fromGlassFallback: true);
                }
            }

            // HyperGlass failed or DLL unavailable -> official fallback to Acrylic (or Solid on Win10).
            return ApplySystemBackdropFallback(hwnd, d2d, RustyFilesMaterial.Acrylic, look, followEnabled, isLight, fromGlassFallback: true);
        }

        DetachGlass();
        return ApplySystemBackdropFallback(hwnd, d2d, desired, look, followEnabled, isLight, fromGlassFallback: false);
    }

    /// <summary>
    /// Polls rf-glass state while attached. Returns true if the glass state transitioned (requiring repaint/DWM update).
    /// </summary>
    public bool PollGlassState(
        nint hwnd,
        D2DRenderer d2d,
        RustyFilesResolvedLook? look,
        bool followEnabled,
        string? materialPreference,
        uint dpi)
    {
        if (!_glassAttached || hwnd == 0 || _disposed)
            return false;

        var st = HyperGlassBridge.GetState(hwnd);
        if (st == HyperGlassState.Running && !_glassRunning)
        {
            Apply(hwnd, d2d, look, followEnabled, materialPreference, windowVisible: true, dpi);
            return true;
        }
        if (st == HyperGlassState.Failed)
        {
            DetachGlass();
            _glassFailed = true;
            Apply(hwnd, d2d, look, followEnabled, materialPreference, windowVisible: true, dpi);
            return true;
        }
        return false;
    }

    public void NotifyShown()
    {
        if (_glassAttached && _hwnd != 0)
            HyperGlassBridge.Shown(_hwnd);
    }

    public void NotifyPointerEnter()
    {
        if (_glassAttached && _hwnd != 0)
            HyperGlassBridge.PointerOver(_hwnd);
    }

    private bool ApplySystemBackdropFallback(
        nint hwnd,
        D2DRenderer d2d,
        RustyFilesMaterial material,
        RustyFilesResolvedLook? look,
        bool followEnabled,
        bool isLight,
        bool fromGlassFallback)
    {
        if (!RustyFilesLookResolver.SupportsSystemBackdrop)
        {
            ApplyDwmBackdrop(hwnd, Win32.DWMSBT_NONE, extendFrame: false);
            d2d.SetTransparentBackdrop(false);
            Theme.SetActiveMaterial(RustyFilesMaterial.Solid);
            Theme.SetEffectiveBackdropSurfaceAlphas(1f, 1f, 1f);
            return false;
        }

        int dwmType = material switch
        {
            RustyFilesMaterial.Mica => Win32.DWMSBT_MAINWINDOW,
            RustyFilesMaterial.MicaAlt => Win32.DWMSBT_TABBEDWINDOW,
            RustyFilesMaterial.Acrylic => Win32.DWMSBT_TRANSIENTWINDOW,
            _ => Win32.DWMSBT_NONE
        };

        if (dwmType == Win32.DWMSBT_NONE)
        {
            ApplyDwmBackdrop(hwnd, Win32.DWMSBT_NONE, extendFrame: false);
            d2d.SetTransparentBackdrop(false);
            Theme.SetActiveMaterial(RustyFilesMaterial.Solid);
            Theme.SetEffectiveBackdropSurfaceAlphas(1f, 1f, 1f);
            return false;
        }

        d2d.SetTransparentBackdrop(true);
        ApplyDwmBackdrop(hwnd, dwmType, extendFrame: true);
        Theme.SetActiveMaterial(material);

        // If following look.json with its exact native material, preserve look.json's surface opacities verbatim.
        if (!fromGlassFallback && followEnabled && look != null && !look.IsPureBlack && look.Material == material)
        {
            Theme.SetEffectiveBackdropSurfaceAlphas(look.WindowBgAlpha, look.HeaderBgAlpha, look.CardBgAlpha);
            return true;
        }

        if (material == RustyFilesMaterial.Acrylic)
        {
            float winA = isLight ? 0.34f : 0.40f;
            float hdrA = isLight ? 0.50f : 0.56f;
            float cardA = isLight ? 0.82f : 0.76f;
            Theme.SetEffectiveBackdropSurfaceAlphas(winA, hdrA, cardA);
        }
        else
        {
            // Mica / Mica Alt over any Cueway theme or manual override
            float winA = isLight ? 0.42f : 0.46f;
            float hdrA = isLight ? 0.56f : 0.60f;
            float cardA = isLight ? 0.84f : 0.80f;
            Theme.SetEffectiveBackdropSurfaceAlphas(winA, hdrA, cardA);
        }

        return true;
    }

    private void SyncGlassLook(int frost, int tint, int refraction, int saturation)
    {
        if (_lastFrost == frost &&
            _lastTint == tint &&
            _lastRefraction == refraction &&
            _lastSaturation == saturation)
        {
            return;
        }

        _lastFrost = frost;
        _lastTint = tint;
        _lastRefraction = refraction;
        _lastSaturation = saturation;
        HyperGlassBridge.SetLook(frost, tint, refraction, saturation);
    }

    private void ApplyDwmBackdrop(nint hwnd, int dwmType, bool extendFrame)
    {
        if (_extendedFrame != extendFrame)
        {
            _extendedFrame = extendFrame;
            var margins = extendFrame
                ? new Win32.MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 }
                : new Win32.MARGINS();
            Win32.DwmExtendFrameIntoClientArea(hwnd, in margins);
        }

        if (RustyFilesLookResolver.SupportsSystemBackdrop && _appliedBackdropType != dwmType)
        {
            _appliedBackdropType = dwmType;
            int val = dwmType;
            Win32.DwmSetWindowAttribute(hwnd, Win32.DWMWA_SYSTEMBACKDROP_TYPE, &val, sizeof(int));
        }
    }

    private void DetachGlass()
    {
        if (_glassAttached && _hwnd != 0)
            HyperGlassBridge.Detach(_hwnd);
        _glassAttached = false;
        _glassRunning = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DetachGlass();
        _hwnd = 0;
    }
}
