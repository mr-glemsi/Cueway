//! Minimal C-ABI wrapper exposing rustyfiles' official `rf-glass` HyperGlass engine
//! to Cueway's C# Native AOT RustyFiles Add-on Edition.

#![cfg(windows)]

use rf_glass::{GlassOptions, GlassState, LookParams};

/// Glass state codes returned by `rf_glass_state`.
pub const STATE_OFF: i32 = 0;
pub const STATE_STARTING: i32 = 1;
pub const STATE_RUNNING: i32 = 2;
pub const STATE_FAILED: i32 = -1;

/// Attaches HyperGlass behind an ordinary window (system-rounded corners).
/// Returns 1 on immediate attach start, 0 if attach could not begin.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_attach(hwnd: isize, dark: u8) -> i32 {
    if hwnd == 0 {
        return 0;
    }
    let ok = rf_glass::attach(hwnd, dark != 0);
    if ok {
        rf_glass::set_freezable(hwnd, true);
        1
    } else {
        0
    }
}

/// Attaches HyperGlass behind a popup or custom-rounded window.
/// `radius_px` < 0 uses the system corner radius; `cut_corners` != 0 lets the shader cut corners.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_attach_popup(
    hwnd: isize,
    dark: u8,
    radius_px: f32,
    cut_corners: u8,
    rim_cap_css_px: f32,
) -> i32 {
    if hwnd == 0 {
        return 0;
    }
    if rim_cap_css_px.is_finite() && rim_cap_css_px > 0.0 {
        rf_glass::set_rim_cap(hwnd, Some(rim_cap_css_px));
    } else {
        rf_glass::set_rim_cap(hwnd, None);
    }
    let opts = GlassOptions {
        dark: dark != 0,
        radius_px: if radius_px.is_finite() && radius_px >= 0.0 {
            Some(radius_px)
        } else {
            None
        },
        cut_corners: cut_corners != 0,
        shape: None,
        shadow: None,
        notch_ear: None,
    };
    if rf_glass::attach_with(hwnd, opts) {
        1
    } else {
        0
    }
}

/// Detaches HyperGlass from `hwnd` and lifts its capture exclusion.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_detach(hwnd: isize) {
    if hwnd != 0 {
        rf_glass::detach(hwnd);
    }
}

/// Updates the dark/light tint of an attached window.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_set_dark(hwnd: isize, dark: u8) {
    if hwnd != 0 {
        rf_glass::set_dark(hwnd, dark != 0);
    }
}

/// Updates HyperGlass optical parameters (0..=100) for all attached windows.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_set_look(frost: f32, tint: f32, refraction: f32, saturation: f32) {
    rf_glass::set_look(LookParams {
        frost,
        tint,
        refraction,
        saturation,
    });
}

/// Requests a fresh glass frame after a previously hidden window becomes visible.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_shown(hwnd: isize) {
    if hwnd != 0 {
        rf_glass::shown(hwnd);
    }
}

/// Notifies the glass engine that the pointer entered `hwnd`.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_pointer_over(hwnd: isize) {
    if hwnd != 0 {
        rf_glass::pointer_over(hwnd);
    }
}

/// Excludes (or restores) an auxiliary window (dialog, OSD, menu) from glass capture.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_exclude_from_capture(hwnd: isize, exclude: u8) {
    if hwnd != 0 {
        rf_glass::exclude_from_capture(hwnd, exclude != 0);
    }
}

/// Queries the current HyperGlass state for `hwnd`.
#[unsafe(no_mangle)]
pub extern "C" fn rf_glass_state(hwnd: isize) -> i32 {
    if hwnd == 0 {
        return STATE_OFF;
    }
    match rf_glass::state(hwnd) {
        GlassState::Off => STATE_OFF,
        GlassState::Starting => STATE_STARTING,
        GlassState::Running => STATE_RUNNING,
        GlassState::Failed(_) => STATE_FAILED,
    }
}
