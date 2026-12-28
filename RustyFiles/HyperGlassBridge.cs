using System.Runtime.InteropServices;

namespace Cueway.RustyFiles;

internal enum HyperGlassState
{
    Off = 0,
    Starting = 1,
    Running = 2,
    Failed = -1
}

/// <summary>
/// Lazy-loaded native bridge to cueway_rf_glass.dll (thin C-ABI wrapper around rustyfiles' official rf-glass crate).
/// Loaded on demand only when HyperGlass ("glass") material is requested in the RustyFiles Add-on Edition.
/// </summary>
internal static unsafe class HyperGlassBridge
{
    private const string DllName = "cueway_rf_glass.dll";

    private static readonly object LoadLock = new();
    private static bool _loadAttempted;
    private static nint _moduleHandle;

    private static delegate* unmanaged[Cdecl]<nint, byte, int> _attach;
    private static delegate* unmanaged[Cdecl]<nint, byte, float, byte, float, int> _attachPopup;
    private static delegate* unmanaged[Cdecl]<nint, void> _detach;
    private static delegate* unmanaged[Cdecl]<nint, byte, void> _setDark;
    private static delegate* unmanaged[Cdecl]<float, float, float, float, void> _setLook;
    private static delegate* unmanaged[Cdecl]<nint, void> _shown;
    private static delegate* unmanaged[Cdecl]<nint, void> _pointerOver;
    private static delegate* unmanaged[Cdecl]<nint, byte, void> _excludeFromCapture;
    private static delegate* unmanaged[Cdecl]<nint, int> _state;

    public static bool EnsureLoaded()
    {
        if (_loadAttempted)
            return _moduleHandle != 0;

        lock (LoadLock)
        {
            if (_loadAttempted)
                return _moduleHandle != 0;
            _loadAttempted = true;

            string candidate = Path.Combine(AppContext.BaseDirectory, DllName);
            if (!NativeLibrary.TryLoad(candidate, out nint handle) &&
                !NativeLibrary.TryLoad(DllName, out handle))
            {
                return false;
            }

            if (!NativeLibrary.TryGetExport(handle, "rf_glass_attach", out nint pAttach) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_attach_popup", out nint pAttachPopup) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_detach", out nint pDetach) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_set_dark", out nint pSetDark) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_set_look", out nint pSetLook) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_shown", out nint pShown) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_pointer_over", out nint pPointerOver) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_exclude_from_capture", out nint pExclude) ||
                !NativeLibrary.TryGetExport(handle, "rf_glass_state", out nint pState))
            {
                NativeLibrary.Free(handle);
                return false;
            }

            _attach = (delegate* unmanaged[Cdecl]<nint, byte, int>)pAttach;
            _attachPopup = (delegate* unmanaged[Cdecl]<nint, byte, float, byte, float, int>)pAttachPopup;
            _detach = (delegate* unmanaged[Cdecl]<nint, void>)pDetach;
            _setDark = (delegate* unmanaged[Cdecl]<nint, byte, void>)pSetDark;
            _setLook = (delegate* unmanaged[Cdecl]<float, float, float, float, void>)pSetLook;
            _shown = (delegate* unmanaged[Cdecl]<nint, void>)pShown;
            _pointerOver = (delegate* unmanaged[Cdecl]<nint, void>)pPointerOver;
            _excludeFromCapture = (delegate* unmanaged[Cdecl]<nint, byte, void>)pExclude;
            _state = (delegate* unmanaged[Cdecl]<nint, int>)pState;
            _moduleHandle = handle;
            return true;
        }
    }

    public static bool Attach(nint hwnd, bool dark)
    {
        if (hwnd == 0 || !EnsureLoaded() || _attach == null)
            return false;
        return _attach(hwnd, dark ? (byte)1 : (byte)0) != 0;
    }

    public static bool AttachPopup(nint hwnd, bool dark, float radiusPx = -1f, bool cutCorners = false, float rimCapCssPx = 12f)
    {
        if (hwnd == 0 || !EnsureLoaded() || _attachPopup == null)
            return false;
        return _attachPopup(hwnd, dark ? (byte)1 : (byte)0, radiusPx, cutCorners ? (byte)1 : (byte)0, rimCapCssPx) != 0;
    }

    public static void Detach(nint hwnd)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _detach == null)
            return;
        _detach(hwnd);
    }

    public static void SetDark(nint hwnd, bool dark)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _setDark == null)
            return;
        _setDark(hwnd, dark ? (byte)1 : (byte)0);
    }

    public static void SetLook(float frost, float tint, float refraction, float saturation)
    {
        if (!EnsureLoaded() || _setLook == null)
            return;
        _setLook(frost, tint, refraction, saturation);
    }

    public static void Shown(nint hwnd)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _shown == null)
            return;
        _shown(hwnd);
    }

    public static void PointerOver(nint hwnd)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _pointerOver == null)
            return;
        _pointerOver(hwnd);
    }

    public static void ExcludeFromCapture(nint hwnd, bool exclude)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _excludeFromCapture == null)
            return;
        _excludeFromCapture(hwnd, exclude ? (byte)1 : (byte)0);
    }

    public static HyperGlassState GetState(nint hwnd)
    {
        if (hwnd == 0 || _moduleHandle == 0 || _state == null)
            return HyperGlassState.Off;
        return _state(hwnd) switch
        {
            1 => HyperGlassState.Starting,
            2 => HyperGlassState.Running,
            -1 => HyperGlassState.Failed,
            _ => HyperGlassState.Off
        };
    }
}
