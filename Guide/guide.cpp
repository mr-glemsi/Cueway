#define UNICODE
#define NOMINMAX
#include <algorithm>
#include <array>
#include <cmath>
#include <d2d1.h>
#include <dwmapi.h>
#include <dwrite.h>
#include <filesystem>
#include <fstream>
#include <mfplay.h>
#include <shlobj.h>
#include <sstream>
#include <string>
#include <unordered_map>
#include <vector>
#include <windows.h>
#include "media.h"
using namespace std;
namespace fs = std::filesystem;

HWND root = nullptr, video = nullptr;
IMFPMediaPlayer *player = nullptr;
HINSTANCE gInst = nullptr;
HICON gBrandIcon = nullptr;
int gBrandIconSize = 0;

int idx = 0, lang = 0, W = 0, H = 0, serial = 0, hover = -1, pressedId = -1;
bool ended = false, failed = false, playing = false, test = false, tr = false;
bool loading = false, scrubbing = false, sliderHover = false, trackingMouse = false;
bool fastTimer = true;
int progress = 0;
double pos = 0, duration = 0;
UINT gDpi = 96;

// Normalized Cueway UI tokens (aligned with UI/MainWindow.cs)
constexpr float kHeaderH = 62.f;
constexpr float kOuterPadX = 20.f;
constexpr float kStageGapTop = 14.f;
constexpr float kStageGapBottom = 8.f;
constexpr float kCaptionH = 48.f;
constexpr float kCaptionGapBottom = 6.f;
constexpr float kDockH = 84.f;
constexpr float kDockMarginBottom = 14.f;
constexpr float kCardRadius = 14.f;
constexpr float kNavOuterRadius = 11.f;
constexpr float kNavPillRadius = 8.f;
constexpr float kBtnRadius = 8.f;
constexpr float kBtnH = 36.f;
constexpr float kMenuPillRadius = 7.f;

fs::path folder, mark, cache, captionPreference;

// Direct2D / DirectWrite state + cached double-buffer DIB
ID2D1Factory *d2dFactory = nullptr;
IDWriteFactory *dwFactory = nullptr;
ID2D1DCRenderTarget *rt = nullptr;
ID2D1StrokeStyle *roundStroke = nullptr;
ID2D1SolidColorBrush *solidBrush = nullptr;
ID2D1LinearGradientBrush *specRimBrush = nullptr;
uint64_t specRimKey = 0;
unordered_map<uint64_t, ID2D1LinearGradientBrush *> gradBrushCache;

struct CachedTextFmt {
  IDWriteTextFormat *fmt = nullptr;
  IDWriteInlineObject *trim = nullptr;
};
unordered_map<uint64_t, CachedTextFmt> textFmtCache;
unordered_map<wstring, float> measureCache;
unordered_map<uint64_t, ID2D1PathGeometry *> iconGeoCache;

IDWriteTextLayout *capLayoutCache = nullptr;
wstring capLayoutText;
int capLayoutW = 0, capLayoutH = 0, capLayoutLang = -1;
UINT capLayoutDpi = 0;
int lastCueIdx = -2;

HDC memDC = nullptr;
HBITMAP memBmp = nullptr;
HGDIOBJ memOld = nullptr;
int memW = 0, memH = 0;

// Smooth UI animation state
float navCurX = 0.f, navCurW = 0.f, navFromX = 0.f, navFromW = 0.f;
bool navInit = false;
ULONGLONG navAnimStart = 0;
float crimsonT = 0.f;
bool lastCrimsonTarget = false;
ULONGLONG crimsonAnimStart = 0;
float crimsonFrom = 0.f;
float sliderHoverT = 0.f;
ULONGLONG lastFrameTick = 0;
unordered_map<int, float> hoverAlpha;
RECT gScrubTrack{0, 0, 0, 0};
RECT gCcButton{0, 0, 0, 0};
bool gReducedMotion = false;

int S(float v) { return int(roundf(v * (float(gDpi) / 96.0f))); }
float SF(float v) { return v * (float(gDpi) / 96.0f); }

static UINT queryWindowDpi(HWND w) {
  static auto fn = reinterpret_cast<UINT(WINAPI *)(HWND)>(
      GetProcAddress(GetModuleHandleW(L"user32.dll"), "GetDpiForWindow"));
  if (fn && w) {
    UINT d = fn(w);
    if (d >= 72) return d;
  }
  HDC dc = GetDC(w);
  int d = dc ? GetDeviceCaps(dc, LOGPIXELSX) : 96;
  if (dc) ReleaseDC(w, dc);
  return d >= 72 ? UINT(d) : 96;
}

static void enablePerMonitorDpi() {
  if (auto fn = reinterpret_cast<BOOL(WINAPI *)(DPI_AWARENESS_CONTEXT)>(
          GetProcAddress(GetModuleHandleW(L"user32.dll"),
                         "SetProcessDpiAwarenessContext"))) {
    fn(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
  }
}

static bool queryReducedMotion() {
  BOOL anim = TRUE;
  if (SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, &anim, 0))
    return !anim;
  return false;
}

static void loadBrandIcon(int sz) {
  if (gBrandIcon && gBrandIconSize == sz) return;
  if (gBrandIcon) DestroyIcon(gBrandIcon);
  gBrandIcon = static_cast<HICON>(LoadImageW(
      gInst, MAKEINTRESOURCEW(1), IMAGE_ICON, sz, sz, LR_DEFAULTCOLOR));
  gBrandIconSize = sz;
}

// Cueway exact Theme.cs palettes (AMOLED Black + AMOLED Crimson)
struct Palette {
  uint32_t bgWindow;
  uint32_t bgHeader;
  uint32_t bgCard;
  uint32_t bgCardElevated;
  uint32_t bgCardHover;
  uint32_t bgControl;
  uint32_t bgControlHover;
  uint32_t borderSubtle;
  uint32_t borderStrong;
  uint32_t accent;
  uint32_t accentHover;
  uint32_t accentSoft;
  uint32_t onAccent;
  uint32_t green;
  uint32_t greenSoft;
  uint32_t textPrimary;
  uint32_t textSecondary;
  uint32_t textMuted;
};

constexpr Palette kAmoledBlack = {
    0x000000, // bgWindow
    0x08090C, // bgHeader
    0x0D0E12, // bgCard
    0x14161C, // bgCardElevated
    0x1B1E26, // bgCardHover
    0x1E212A, // bgControl
    0x2A2E3A, // bgControlHover
    0x1C1F27, // borderSubtle
    0x2E3240, // borderStrong
    0xF28C52, // accent
    0xF7A474, // accentHover
    0x331E12, // accentSoft
    0x140C07, // onAccent
    0x4CC990, // green
    0x102A1F, // greenSoft
    0xF4F5F7, // textPrimary
    0x9A9FA8, // textSecondary
    0x626773  // textMuted
};

constexpr Palette kAmoledCrimson = {
    0x000000, // bgWindow
    0x070506, // bgHeader
    0x0C090A, // bgCard
    0x140E10, // bgCardElevated
    0x1D1417, // bgCardHover
    0x201619, // bgControl
    0x2E1F24, // bgControlHover
    0x26161B, // borderSubtle
    0x42212A, // borderStrong
    0xEF233C, // accent
    0xFF475C, // accentHover
    0x3A1018, // accentSoft
    0xFFFFFF, // onAccent
    0x4ADE80, // green
    0x102A1F, // greenSoft
    0xF7F2F3, // textPrimary
    0xA89B9F, // textSecondary
    0x726468  // textMuted
};

static uint32_t blendRgb(uint32_t a, uint32_t b, float t) {
  t = clamp(t, 0.f, 1.f);
  int ar = (a >> 16) & 255, ag = (a >> 8) & 255, ab = a & 255;
  int br = (b >> 16) & 255, bg = (b >> 8) & 255, bb = b & 255;
  int r = int(roundf(ar + (br - ar) * t));
  int g = int(roundf(ag + (bg - ag) * t));
  int bl = int(roundf(ab + (bb - ab) * t));
  return (uint32_t(r) << 16) | (uint32_t(g) << 8) | uint32_t(bl);
}

static Palette blendedPalette(float t) {
  if (t <= 0.001f) return kAmoledBlack;
  if (t >= 0.999f) return kAmoledCrimson;
  auto B = [t](uint32_t x, uint32_t y) { return blendRgb(x, y, t); };
  return {
      B(kAmoledBlack.bgWindow, kAmoledCrimson.bgWindow),
      B(kAmoledBlack.bgHeader, kAmoledCrimson.bgHeader),
      B(kAmoledBlack.bgCard, kAmoledCrimson.bgCard),
      B(kAmoledBlack.bgCardElevated, kAmoledCrimson.bgCardElevated),
      B(kAmoledBlack.bgCardHover, kAmoledCrimson.bgCardHover),
      B(kAmoledBlack.bgControl, kAmoledCrimson.bgControl),
      B(kAmoledBlack.bgControlHover, kAmoledCrimson.bgControlHover),
      B(kAmoledBlack.borderSubtle, kAmoledCrimson.borderSubtle),
      B(kAmoledBlack.borderStrong, kAmoledCrimson.borderStrong),
      B(kAmoledBlack.accent, kAmoledCrimson.accent),
      B(kAmoledBlack.accentHover, kAmoledCrimson.accentHover),
      B(kAmoledBlack.accentSoft, kAmoledCrimson.accentSoft),
      B(kAmoledBlack.onAccent, kAmoledCrimson.onAccent),
      B(kAmoledBlack.green, kAmoledCrimson.green),
      B(kAmoledBlack.greenSoft, kAmoledCrimson.greenSoft),
      B(kAmoledBlack.textPrimary, kAmoledCrimson.textPrimary),
      B(kAmoledBlack.textSecondary, kAmoledCrimson.textSecondary),
      B(kAmoledBlack.textMuted, kAmoledCrimson.textMuted),
  };
}

static COLORREF toColorRef(uint32_t rgb) {
  return RGB((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
}

static D2D1_COLOR_F toD2d(uint32_t rgb, float a = 1.0f) {
  return D2D1::ColorF(((rgb >> 16) & 255) / 255.0f,
                      ((rgb >> 8) & 255) / 255.0f,
                      (rgb & 255) / 255.0f, a);
}

static float easeOutCubic(float t) {
  t = clamp(t, 0.f, 1.f);
  float u = 1.f - t;
  return 1.f - u * u * u;
}

static void applyDwmTheme(HWND w, const Palette &pal) {
  if (!w) return;
  BOOL dark = TRUE;
  DwmSetWindowAttribute(w, 20, &dark, sizeof dark); // DWMWA_USE_IMMERSIVE_DARK_MODE
  int corner = 2; // DWMWCP_ROUND
  DwmSetWindowAttribute(w, 33, &corner, sizeof corner);
  COLORREF cap = toColorRef(pal.bgHeader);
  DwmSetWindowAttribute(w, 35, &cap, sizeof cap); // DWMWA_CAPTION_COLOR
  COLORREF txt = toColorRef(pal.textPrimary);
  DwmSetWindowAttribute(w, 36, &txt, sizeof txt); // DWMWA_TEXT_COLOR
  COLORREF brd = toColorRef(pal.borderSubtle);
  DwmSetWindowAttribute(w, 34, &brd, sizeof brd); // DWMWA_BORDER_COLOR
}

fs::path clip(int k);
wstring name(int k) { return L"0" + to_wstring(k + 1); }
fs::path clip(int k) { return cache / (name(k) + L".mp4"); }
wstring L10(wstring a, wstring b) { return tr ? a : b; }

// Column order after the timestamp in Media/01.txt through Media/05.txt.
struct CaptionLanguage {
  const wchar_t *code, *title;
  const wchar_t *face = L"Segoe UI";
};
constexpr CaptionLanguage languages[] = {
    {L"EN", L"English"}, {L"TR", L"Türkçe"}, {L"ES", L"Español"},
    {L"PT", L"Português (BR)"}, {L"FR", L"Français"}, {L"DE", L"Deutsch"},
    {L"IT", L"Italiano"}, {L"PL", L"Polski"}, {L"FI", L"Suomi"},
    {L"RU", L"Русский"}, {L"ZH", L"中文", L"Microsoft YaHei UI"},
    {L"JA", L"日本語", L"Yu Gothic UI"}, {L"KO", L"한국어", L"Malgun Gothic"},
    {L"OFF", L"Off"}};
constexpr int off = int(size(languages)) - 1;

int languageIndex(const wstring &code, int fallback) {
  for (int n = 0; n <= off; ++n)
    if (!_wcsicmp(languages[n].code, code.c_str())) return n;
  return fallback;
}
void loadLanguage(wstring args) {
  lang = args.rfind(L"--cc=", 0) == 0 ? languageIndex(args.substr(5), 0) : 0;
  wifstream in(captionPreference);
  wstring code;
  if (in >> code) lang = languageIndex(code, lang);
}
void selectLanguage(int n) {
  if (n < 0 || n > off) return;
  lang = n;
  lastCueIdx = -2;
  error_code ec;
  fs::create_directories(captionPreference.parent_path(), ec);
  wofstream out(captionPreference);
  out << languages[n].code;
  InvalidateRect(root, nullptr, FALSE);
}
struct Line {
  double start;
  array<wstring, off> txt;
};
vector<Line> lines;
struct Button {
  RECT r;
  wstring str;
  int id;
};
vector<Button> buttons;

struct Callback : IMFPMediaPlayerCallback {
  LONG refs = 1;
  int n;
  Callback(int k) : n(k) {}
  ULONG STDMETHODCALLTYPE AddRef() { return InterlockedIncrement(&refs); }
  ULONG STDMETHODCALLTYPE Release() {
    auto r = InterlockedDecrement(&refs);
    if (!r) delete this;
    return r;
  }
  HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void **out) {
    if (!out) return E_POINTER;
    *out = nullptr;
    if (id == IID_IUnknown || id == __uuidof(IMFPMediaPlayerCallback)) {
      *out = this;
      AddRef();
      return S_OK;
    }
    return E_NOINTERFACE;
  }
  void STDMETHODCALLTYPE OnMediaPlayerEvent(MFP_EVENT_HEADER *e) {
    if (e->eEventType == MFP_EVENT_TYPE_PLAYBACK_ENDED ||
        e->eEventType == MFP_EVENT_TYPE_ERROR)
      PostMessage(root, WM_APP + 5, n, e->eEventType);
  }
};

void closePlayer() {
  serial++;
  lessons::current = serial;
  if (player) {
    player->Shutdown();
    player->Release();
    player = nullptr;
  }
}
void seek(double t) {
  if (!player || !duration) return;
  double clamped = clamp(t, 0., duration);
  PROPVARIANT v{};
  v.vt = VT_I8;
  v.hVal.QuadPart = (LONGLONG)(clamped * 1e7);
  if (SUCCEEDED(player->SetPosition(GUID_NULL, &v))) {
    ended = false;
    pos = clamped;
  }
}
wstring utf(string s) {
  int size = MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, nullptr, 0);
  wstring r(size, L' ');
  MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, r.data(), size);
  r.resize(size - 1);
  return r;
}
void readCaptions(int k) {
  lines.clear();
  ifstream in(folder / (name(k) + L".txt"));
  string s;
  while (getline(in, s)) {
    istringstream row(s);
    string field;
    if (!getline(row, field, '|')) continue;
    Line line{atof(field.c_str()), {}};
    for (auto &text : line.txt)
      if (getline(row, field, '|')) text = utf(field);
    if (!line.txt[0].empty()) lines.push_back(std::move(line));
  }
}
void openVideo(int k) {
  if (k != idx && navInit) {
    navFromX = navCurX;
    navFromW = navCurW;
    navAnimStart = GetTickCount64();
    if (!fastTimer && root) {
      SetTimer(root, 1, 16, nullptr);
      fastTimer = true;
    }
  }
  closePlayer();
  idx = k;
  lastCueIdx = -2;
  loading = true;
  progress = 0;
  ShowWindow(video, SW_HIDE);
  InvalidateRect(root, nullptr, FALSE);
  pos = duration = 0;
  ended = failed = playing = false;
  readCaptions(k);
  try {
    thread([file = clip(k), k, ticket = serial, window = root] {
      bool ok = false;
      try { ok = lessons::fetch(file, k, ticket, window); } catch (...) {}
      if (lessons::current == ticket)
        PostMessageW(window, WM_APP + 6, ticket, ok);
    }).detach();
  } catch (...) {
    loading = false;
    failed = true;
  }
}
void playClip() {
  ShowWindow(video, SW_SHOWNA);
  auto cb = new Callback(serial);
  HRESULT hr = MFPCreateMediaPlayer(clip(idx).c_str(),
                                    FALSE, 0, cb, video, &player);
  cb->Release();
  if (FAILED(hr)) {
    failed = true;
    return;
  }
  PROPVARIANT v{};
  if (SUCCEEDED(player->GetDuration(GUID_NULL, &v)))
    duration = v.hVal.QuadPart / 1e7;
  PropVariantClear(&v);
  if (test) {
    player->SetMute(TRUE);
    duration = 0;
  }
  hr = player->Play();
  playing = SUCCEEDED(hr);
  failed = !playing;
}
void toggle() {
  if (failed) {
    openVideo(idx);
    return;
  }
  if (!player) return;
  if (ended) {
    openVideo(idx);
    return;
  }
  if (playing)
    player->Pause();
  else
    player->Play();
  playing = !playing;
}

void captionMenu();
void action(int id) {
  if (id >= 10 && id <= 14) {
    int target = id - 10;
    if (target != idx) openVideo(target);
    InvalidateRect(root, nullptr, FALSE);
    return;
  }
  if (id == 5) toggle();
  if (id == 6 && idx > 0) openVideo(idx - 1);
  if (id == 7 && idx < 4) openVideo(idx + 1);
  else if (id == 7 || id == 8) {
    error_code e;
    fs::create_directories(mark.parent_path(), e);
    ofstream out(mark);
    out << "done";
    out.flush();
    if (!out && test) {
      PostQuitMessage(6);
      return;
    }
    if (!out)
      MessageBox(
          root,
          L10(L"Tercih kaydedilemedi.", L"Could not save preference.").c_str(),
          L"Cueway", MB_OK);
    DestroyWindow(root);
    return;
  }
  if (id == 9) captionMenu();
  InvalidateRect(root, nullptr, FALSE);
}

const COLORREF fg = RGB(245, 246, 250);
bool crimson() { return idx > 3 || (idx == 3 && pos >= 4.52); }

void captionMenu() {
  auto menu = CreatePopupMenu();
  if (!menu) return;
  Palette pal = blendedPalette(crimsonT);
  auto brush = CreateSolidBrush(toColorRef(pal.bgCardElevated));
  MENUINFO info{sizeof(MENUINFO)};
  info.fMask = MIM_BACKGROUND;
  info.hbrBack = brush;
  SetMenuInfo(menu, &info);
  for (int i = -1; i < off; ++i) {
    int n = i < 0 ? off : i;
    AppendMenuW(menu, MF_STRING, 100 + n, languages[n].title);
    MENUITEMINFOW item{sizeof(MENUITEMINFOW)};
    item.fMask = MIIM_FTYPE | MIIM_STATE;
    item.fType = MFT_OWNERDRAW;
    item.fState = n == lang ? MFS_CHECKED : MFS_UNCHECKED;
    SetMenuItemInfoW(menu, 100 + n, FALSE, &item);
  }
  POINT p{gCcButton.left > 0 ? gCcButton.left : S(153),
          gCcButton.top > 0 ? gCcButton.top - S(6) : H - S(72)};
  ClientToScreen(root, &p);
  int result = TrackPopupMenuEx(
      menu,
      TPM_BOTTOMALIGN | TPM_LEFTALIGN | TPM_RETURNCMD | TPM_NONOTIFY |
          TPM_LEFTBUTTON | TPM_VERNEGANIMATION,
      p.x, p.y, root, nullptr);
  DestroyMenu(menu);
  DeleteObject(brush);
  if (result) selectLanguage(result - 100);
  hover = -1;
}

void drawChoice(const DRAWITEMSTRUCT &item) {
  int n = int(item.itemID) - 100;
  if (n < 0 || n > off) return;
  auto dc = item.hDC;
  int state = SaveDC(dc);
  RECT r = item.rcItem;
  Palette pal = blendedPalette(crimsonT);
  bool selected = (item.itemState & ODS_SELECTED) != 0;
  bool active = (n == lang);

  auto bgBr = CreateSolidBrush(toColorRef(pal.bgCardElevated));
  FillRect(dc, &r, bgBr);
  DeleteObject(bgBr);

  if (selected || active) {
    RECT pill = r;
    InflateRect(&pill, -S(4), -S(2));
    uint32_t pillCol = selected ? pal.bgControlHover : pal.accentSoft;
    auto br = CreateSolidBrush(toColorRef(pillCol));
    auto pen = CreatePen(PS_SOLID, 1,
                         toColorRef(selected ? pal.borderStrong : pal.accent));
    auto oldBr = SelectObject(dc, br);
    auto oldPen = SelectObject(dc, pen);
    RoundRect(dc, pill.left, pill.top, pill.right, pill.bottom, S(kMenuPillRadius), S(kMenuPillRadius));
    SelectObject(dc, oldPen);
    SelectObject(dc, oldBr);
    DeleteObject(pen);
    DeleteObject(br);
  }

  SetBkMode(dc, TRANSPARENT);
  SetTextColor(dc, toColorRef(active ? pal.accent
                                     : (selected ? pal.textPrimary : pal.textSecondary)));
  auto font = CreateFontW(-S(14), 0, 0, 0, active ? 600 : 400, 0, 0, 0,
                          DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0,
                          languages[n].face);
  SelectObject(dc, font);
  if (active) {
    HPEN pen = CreatePen(PS_SOLID, max(2, S(1.8f)), toColorRef(pal.accent));
    auto old = SelectObject(dc, pen);
    int y = (r.top + r.bottom) / 2;
    MoveToEx(dc, r.left + S(14), y, nullptr);
    LineTo(dc, r.left + S(18), y + S(4));
    LineTo(dc, r.left + S(26), y - S(4));
    SelectObject(dc, old);
    DeleteObject(pen);
  }
  RECT trc = r;
  trc.left += S(36);
  trc.right -= S(10);
  DrawTextW(dc, languages[n].title, -1, &trc,
            DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
  RestoreDC(dc, state);
  DeleteObject(font);
}

// Preserved GDI caption measurement/renderer for --test-cc verification
bool drawCaption(HDC dc, RECT area, const wstring &text, COLORREF color,
                 int language) {
  if (text.empty()) return true;
  for (int height = 20; height >= 12; --height) {
    HFONT font = CreateFontW(-height, 0, 0, 0, 500, 0, 0, 0, DEFAULT_CHARSET, 0,
                             0, CLEARTYPE_QUALITY, 0, languages[language].face);
    auto old = SelectObject(dc, font);
    UINT flags = DT_CENTER | DT_WORDBREAK | DT_NOPREFIX;
    RECT bounds = area;
    int needed = DrawTextW(dc, text.c_str(), -1, &bounds, flags | DT_CALCRECT);
    bool fits = needed > 0 && needed <= area.bottom - area.top &&
                bounds.right <= area.right;
    if (fits || height == 12) {
      SetTextColor(dc, color);
      area.top += (area.bottom - area.top - needed) / 2;
      DrawTextW(dc, text.c_str(), -1, &area, flags);
    }
    SelectObject(dc, old);
    DeleteObject(font);
    if (fits) return true;
  }
  return false;
}

static void releaseDeviceBrushes() {
  if (solidBrush) { solidBrush->Release(); solidBrush = nullptr; }
  if (specRimBrush) { specRimBrush->Release(); specRimBrush = nullptr; specRimKey = 0; }
  for (auto &kv : gradBrushCache)
    if (kv.second) kv.second->Release();
  gradBrushCache.clear();
}

static void releaseTextAndGeoCaches() {
  if (capLayoutCache) { capLayoutCache->Release(); capLayoutCache = nullptr; }
  capLayoutText.clear();
  capLayoutW = capLayoutH = 0;
  capLayoutLang = -1;
  capLayoutDpi = 0;
  for (auto &kv : textFmtCache) {
    if (kv.second.trim) kv.second.trim->Release();
    if (kv.second.fmt) kv.second.fmt->Release();
  }
  textFmtCache.clear();
  measureCache.clear();
  for (auto &kv : iconGeoCache)
    if (kv.second) kv.second->Release();
  iconGeoCache.clear();
}

static bool initDirect2D() {
  if (!d2dFactory) {
    if (FAILED(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED,
                                 &d2dFactory)))
      return false;
  }
  if (!dwFactory) {
    if (FAILED(DWriteCreateFactory(
            DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory),
            reinterpret_cast<IUnknown **>(&dwFactory))))
      return false;
  }
  if (!roundStroke && d2dFactory) {
    D2D1_STROKE_STYLE_PROPERTIES sp = D2D1::StrokeStyleProperties(
        D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND,
        D2D1_LINE_JOIN_ROUND, 10.f, D2D1_DASH_STYLE_SOLID, 0.f);
    d2dFactory->CreateStrokeStyle(&sp, nullptr, 0, &roundStroke);
  }
  if (!rt && d2dFactory) {
    releaseDeviceBrushes();
    D2D1_RENDER_TARGET_PROPERTIES props = D2D1::RenderTargetProperties(
        D2D1_RENDER_TARGET_TYPE_DEFAULT,
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE),
        96.f, 96.f, D2D1_RENDER_TARGET_USAGE_GDI_COMPATIBLE,
        D2D1_FEATURE_LEVEL_DEFAULT);
    if (FAILED(d2dFactory->CreateDCRenderTarget(&props, &rt))) return false;
    rt->SetAntialiasMode(D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
    rt->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_CLEARTYPE);
  }
  if (!solidBrush && rt) {
    rt->CreateSolidColorBrush(D2D1::ColorF(1.f, 1.f, 1.f, 1.f), &solidBrush);
  }
  return rt != nullptr && dwFactory != nullptr && solidBrush != nullptr;
}

static void releaseBackbuffer() {
  if (memDC) {
    if (memOld) SelectObject(memDC, memOld);
    if (memBmp) DeleteObject(memBmp);
    DeleteDC(memDC);
    memDC = nullptr;
    memBmp = nullptr;
    memOld = nullptr;
    memW = memH = 0;
  }
}

static void releaseDirect2D() {
  releaseBackbuffer();
  releaseDeviceBrushes();
  releaseTextAndGeoCaches();
  if (roundStroke) { roundStroke->Release(); roundStroke = nullptr; }
  if (rt) { rt->Release(); rt = nullptr; }
  if (dwFactory) { dwFactory->Release(); dwFactory = nullptr; }
  if (d2dFactory) { d2dFactory->Release(); d2dFactory = nullptr; }
  if (gBrandIcon) { DestroyIcon(gBrandIcon); gBrandIcon = nullptr; gBrandIconSize = 0; }
}

static bool ensureBackbuffer(HDC refDC, int w, int h) {
  if (w <= 0 || h <= 0) return false;
  if (memDC && memBmp && memW == w && memH == h) return true;
  releaseBackbuffer();
  memDC = CreateCompatibleDC(refDC);
  if (!memDC) return false;
  BITMAPINFO bi{};
  bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
  bi.bmiHeader.biWidth = w;
  bi.bmiHeader.biHeight = -h;
  bi.bmiHeader.biPlanes = 1;
  bi.bmiHeader.biBitCount = 32;
  bi.bmiHeader.biCompression = BI_RGB;
  void *bits = nullptr;
  memBmp = CreateDIBSection(refDC, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
  if (!memBmp) {
    DeleteDC(memDC);
    memDC = nullptr;
    return false;
  }
  memOld = SelectObject(memDC, memBmp);
  memW = w;
  memH = h;
  return true;
}

// Direct2D drawing helpers (reusing cached brushes, formats, layouts, geometries)
static ID2D1SolidColorBrush *getSolidBrush(uint32_t rgb, float a = 1.f) {
  solidBrush->SetColor(toD2d(rgb, a));
  return solidBrush;
}

static void fillRect(float x, float y, float w, float h, uint32_t rgb, float a = 1.f) {
  rt->FillRectangle(D2D1::RectF(x, y, x + w, y + h), getSolidBrush(rgb, a));
}

static void fillRound(float x, float y, float w, float h, float r, uint32_t rgb, float a = 1.f) {
  rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x, y, x + w, y + h), r, r),
                           getSolidBrush(rgb, a));
}

static void strokeRound(float x, float y, float w, float h, float r, uint32_t rgb,
                        float a = 1.f, float strokeW = 1.f) {
  float inset = strokeW * 0.5f;
  rt->DrawRoundedRectangle(
      D2D1::RoundedRect(D2D1::RectF(x + inset, y + inset, x + w - inset, y + h - inset),
                        max(0.f, r - inset), max(0.f, r - inset)),
      getSolidBrush(rgb, a), strokeW);
}

static void fillGradRound(float x, float y, float w, float h, float r,
                          uint32_t c0, float a0, uint32_t c1, float a1) {
  uint64_t q0 = uint64_t(c0 & 0xFFFFFFu) | (uint64_t(int(roundf(clamp(a0, 0.f, 1.f) * 255.f))) << 24);
  uint64_t q1 = uint64_t(c1 & 0xFFFFFFu) | (uint64_t(int(roundf(clamp(a1, 0.f, 1.f) * 255.f))) << 24);
  uint64_t key = q0 | (q1 << 32);
  ID2D1LinearGradientBrush *br = nullptr;
  auto it = gradBrushCache.find(key);
  if (it != gradBrushCache.end()) {
    br = it->second;
  } else {
    if (gradBrushCache.size() >= 32) {
      for (auto &kv : gradBrushCache)
        if (kv.second) kv.second->Release();
      gradBrushCache.clear();
    }
    D2D1_GRADIENT_STOP stops[2] = {
        {0.0f, toD2d(c0, a0)},
        {1.0f, toD2d(c1, a1)},
    };
    ID2D1GradientStopCollection *col = nullptr;
    if (FAILED(rt->CreateGradientStopCollection(stops, 2, &col))) return;
    auto props = D2D1::LinearGradientBrushProperties(D2D1::Point2F(x, y),
                                                     D2D1::Point2F(x + w, y));
    if (SUCCEEDED(rt->CreateLinearGradientBrush(props, col, &br)))
      gradBrushCache[key] = br;
    col->Release();
  }
  if (br) {
    br->SetStartPoint(D2D1::Point2F(x, y));
    br->SetEndPoint(D2D1::Point2F(x + w, y));
    rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x, y, x + w, y + h), r, r), br);
  }
}

static void fillSpecularRim(float x, float y, float w, float h, uint32_t accent,
                            uint32_t accentHover, float peakA) {
  uint64_t key = uint64_t(accent & 0xFFFFFFu) |
                 (uint64_t(accentHover & 0xFFFFFFu) << 24) |
                 (uint64_t(int(roundf(clamp(peakA, 0.f, 1.f) * 255.f))) << 48);
  if (!specRimBrush || specRimKey != key) {
    if (specRimBrush) { specRimBrush->Release(); specRimBrush = nullptr; }
    D2D1_GRADIENT_STOP stops[4] = {
        {0.00f, toD2d(accent, 0.0f)},
        {0.30f, toD2d(accent, peakA)},
        {0.70f, toD2d(accentHover, peakA)},
        {1.00f, toD2d(accentHover, 0.0f)},
    };
    ID2D1GradientStopCollection *col = nullptr;
    if (FAILED(rt->CreateGradientStopCollection(stops, 4, &col))) return;
    auto props = D2D1::LinearGradientBrushProperties(D2D1::Point2F(x, y),
                                                     D2D1::Point2F(x + w, y));
    if (SUCCEEDED(rt->CreateLinearGradientBrush(props, col, &specRimBrush)))
      specRimKey = key;
    col->Release();
  }
  if (specRimBrush) {
    specRimBrush->SetStartPoint(D2D1::Point2F(x, y));
    specRimBrush->SetEndPoint(D2D1::Point2F(x + w, y));
    rt->FillRectangle(D2D1::RectF(x, y, x + w, y + h), specRimBrush);
  }
}

static int fontFaceId(const wchar_t *face) {
  if (!face || !wcscmp(face, L"Segoe UI")) return 0;
  if (!wcscmp(face, L"Microsoft YaHei UI")) return 1;
  if (!wcscmp(face, L"Yu Gothic UI")) return 2;
  if (!wcscmp(face, L"Malgun Gothic")) return 3;
  return 4;
}

static IDWriteTextFormat *getTextFormat(const wchar_t *face, float pxSize,
                                        DWRITE_FONT_WEIGHT weight,
                                        DWRITE_TEXT_ALIGNMENT hAlign,
                                        DWRITE_PARAGRAPH_ALIGNMENT vAlign,
                                        bool wrap) {
  int px10 = max(10, int(roundf(pxSize * 10.f)));
  uint64_t key = (uint64_t(fontFaceId(face)) & 0x7u) |
                 ((uint64_t(px10) & 0xFFFFu) << 3) |
                 ((uint64_t(weight) & 0xFFFu) << 19) |
                 ((uint64_t(hAlign) & 0x7u) << 31) |
                 ((uint64_t(vAlign) & 0x7u) << 34) |
                 ((uint64_t(wrap ? 1u : 0u)) << 37);
  auto it = textFmtCache.find(key);
  if (it != textFmtCache.end()) return it->second.fmt;

  IDWriteTextFormat *fmt = nullptr;
  if (FAILED(dwFactory->CreateTextFormat(face, nullptr, weight,
                                         DWRITE_FONT_STYLE_NORMAL,
                                         DWRITE_FONT_STRETCH_NORMAL, px10 / 10.f,
                                         L"en-us", &fmt)))
    return nullptr;
  fmt->SetTextAlignment(hAlign);
  fmt->SetParagraphAlignment(vAlign);
  fmt->SetWordWrapping(wrap ? DWRITE_WORD_WRAPPING_WRAP : DWRITE_WORD_WRAPPING_NO_WRAP);
  IDWriteInlineObject *trimSign = nullptr;
  if (!wrap) {
    DWRITE_TRIMMING trim{DWRITE_TRIMMING_GRANULARITY_CHARACTER, 0, 0};
    if (SUCCEEDED(dwFactory->CreateEllipsisTrimmingSign(fmt, &trimSign)))
      fmt->SetTrimming(&trim, trimSign);
  }
  textFmtCache[key] = {fmt, trimSign};
  return fmt;
}

static float measureTextW(const wstring &text, float pxSize, DWRITE_FONT_WEIGHT weight,
                          const wchar_t *face = L"Segoe UI") {
  if (text.empty()) return 0.f;
  int px10 = max(10, int(roundf(pxSize * 10.f)));
  wstring key = to_wstring(fontFaceId(face)) + L"|" + to_wstring(px10) + L"|" +
                to_wstring(int(weight)) + L"|" + text;
  auto it = measureCache.find(key);
  if (it != measureCache.end()) return it->second;

  IDWriteTextFormat *fmt = getTextFormat(face, pxSize, weight,
                                         DWRITE_TEXT_ALIGNMENT_LEADING,
                                         DWRITE_PARAGRAPH_ALIGNMENT_NEAR, false);
  if (!fmt) return 0.f;
  IDWriteTextLayout *layout = nullptr;
  float w = 0.f;
  if (SUCCEEDED(dwFactory->CreateTextLayout(text.c_str(), UINT32(text.size()),
                                            fmt, 4096.f, 256.f, &layout))) {
    DWRITE_TEXT_METRICS m{};
    if (SUCCEEDED(layout->GetMetrics(&m))) w = ceilf(m.widthIncludingTrailingWhitespace);
    layout->Release();
  }
  if (measureCache.size() >= 256) measureCache.clear();
  measureCache[std::move(key)] = w;
  return w;
}

static void drawText(const wstring &text, float x, float y, float w, float h,
                     float pxSize, DWRITE_FONT_WEIGHT weight, uint32_t rgb,
                     float alpha = 1.f,
                     DWRITE_TEXT_ALIGNMENT hAlign = DWRITE_TEXT_ALIGNMENT_CENTER,
                     DWRITE_PARAGRAPH_ALIGNMENT vAlign = DWRITE_PARAGRAPH_ALIGNMENT_CENTER,
                     bool wrap = false, const wchar_t *face = L"Segoe UI") {
  if (text.empty() || w <= 1.f || h <= 1.f) return;
  IDWriteTextFormat *fmt = getTextFormat(face, pxSize, weight, hAlign, vAlign, wrap);
  if (!fmt) return;
  rt->DrawTextW(text.c_str(), UINT32(text.size()), fmt,
                D2D1::RectF(x, y, x + w, y + h), getSolidBrush(rgb, alpha),
                D2D1_DRAW_TEXT_OPTIONS_CLIP);
}

static void drawCaptionD2D(float x, float y, float w, float h, const wstring &text,
                           uint32_t rgb, int language) {
  if (text.empty() || w <= 10.f || h <= 10.f) return;
  int clampedLang = clamp(language, 0, off);
  int iw = int(roundf(w)), ih = int(roundf(h));
  if (!capLayoutCache || capLayoutW != iw || capLayoutH != ih ||
      capLayoutLang != clampedLang || capLayoutDpi != gDpi ||
      capLayoutText != text) {
    if (capLayoutCache) { capLayoutCache->Release(); capLayoutCache = nullptr; }
    const wchar_t *face = languages[clampedLang].face;
    float maxPx = SF(17.5f), minPx = SF(11.5f);
    float chosen = minPx;
    for (float sz = maxPx; sz >= minPx; sz -= SF(1.0f)) {
      IDWriteTextFormat *probeFmt = getTextFormat(face, sz, DWRITE_FONT_WEIGHT_MEDIUM,
                                                  DWRITE_TEXT_ALIGNMENT_CENTER,
                                                  DWRITE_PARAGRAPH_ALIGNMENT_NEAR, true);
      if (!probeFmt) continue;
      IDWriteTextLayout *probe = nullptr;
      bool fits = false;
      if (SUCCEEDED(dwFactory->CreateTextLayout(text.c_str(), UINT32(text.size()),
                                                probeFmt, w, h * 2.f, &probe))) {
        DWRITE_TEXT_METRICS m{};
        if (SUCCEEDED(probe->GetMetrics(&m)))
          fits = m.height <= h && m.width <= w + 1.f;
        probe->Release();
      }
      if (fits) {
        chosen = sz;
        break;
      }
    }
    IDWriteTextFormat *finalFmt = getTextFormat(face, chosen, DWRITE_FONT_WEIGHT_MEDIUM,
                                                DWRITE_TEXT_ALIGNMENT_CENTER,
                                                DWRITE_PARAGRAPH_ALIGNMENT_CENTER, true);
    if (finalFmt && SUCCEEDED(dwFactory->CreateTextLayout(
                        text.c_str(), UINT32(text.size()), finalFmt, w, h,
                        &capLayoutCache))) {
      capLayoutText = text;
      capLayoutW = iw;
      capLayoutH = ih;
      capLayoutLang = clampedLang;
      capLayoutDpi = gDpi;
    }
  }
  if (capLayoutCache) {
    rt->DrawTextLayout(D2D1::Point2F(x, y), capLayoutCache, getSolidBrush(rgb, 1.f),
                       D2D1_DRAW_TEXT_OPTIONS_CLIP);
  }
}

// Cached origin-centered Direct2D vector icon geometries
static ID2D1PathGeometry *getIconGeo(int kind, float sz) {
  int sz10 = max(10, int(roundf(sz * 10.f)));
  uint64_t key = (uint64_t(kind) << 32) | uint64_t(sz10);
  auto it = iconGeoCache.find(key);
  if (it != iconGeoCache.end()) return it->second;

  ID2D1PathGeometry *geo = nullptr;
  if (FAILED(d2dFactory->CreatePathGeometry(&geo))) return nullptr;
  ID2D1GeometrySink *sink = nullptr;
  if (SUCCEEDED(geo->Open(&sink))) {
    float s = sz10 / 10.f;
    if (kind == 0) { // Play triangle
      float r = s * 0.5f;
      sink->BeginFigure(D2D1::Point2F(-r * 0.58f, -r * 0.85f), D2D1_FIGURE_BEGIN_FILLED);
      sink->AddLine(D2D1::Point2F(r * 0.88f, 0.f));
      sink->AddLine(D2D1::Point2F(-r * 0.58f, r * 0.85f));
      sink->EndFigure(D2D1_FIGURE_END_CLOSED);
    } else if (kind == 1) { // Replay arc + arrowhead
      float r = s * 0.44f;
      float a0 = -2.35f, a1 = 2.45f;
      D2D1_POINT_2F p0 = D2D1::Point2F(cosf(a0) * r, sinf(a0) * r);
      D2D1_POINT_2F p1 = D2D1::Point2F(cosf(a1) * r, sinf(a1) * r);
      sink->BeginFigure(p0, D2D1_FIGURE_BEGIN_HOLLOW);
      sink->AddArc(D2D1::ArcSegment(p1, D2D1::SizeF(r, r), 0.f,
                                    D2D1_SWEEP_DIRECTION_CLOCKWISE,
                                    D2D1_ARC_SIZE_LARGE));
      sink->EndFigure(D2D1_FIGURE_END_OPEN);
      float ah = s * 0.28f;
      sink->BeginFigure(D2D1::Point2F(p0.x, p0.y - ah * 0.8f), D2D1_FIGURE_BEGIN_HOLLOW);
      sink->AddLine(p0);
      sink->AddLine(D2D1::Point2F(p0.x + ah * 0.95f, p0.y + ah * 0.1f));
      sink->EndFigure(D2D1_FIGURE_END_OPEN);
    } else if (kind == 2) { // Spinner 1.85rad arc
      float r = s * 0.44f;
      sink->BeginFigure(D2D1::Point2F(r, 0.f), D2D1_FIGURE_BEGIN_HOLLOW);
      sink->AddArc(D2D1::ArcSegment(
          D2D1::Point2F(cosf(1.85f) * r, sinf(1.85f) * r),
          D2D1::SizeF(r, r), 0.f, D2D1_SWEEP_DIRECTION_CLOCKWISE,
          D2D1_ARC_SIZE_SMALL));
      sink->EndFigure(D2D1_FIGURE_END_OPEN);
    } else if (kind >= 3 && kind <= 6) { // Chevron 0=up,1=right,2=down,3=left
      int dir = kind - 3;
      float r = s * 0.36f;
      D2D1_POINT_2F p0{}, p1{}, p2{};
      if (dir == 0) {
        p0 = {-r, r * 0.45f}; p1 = {0.f, -r * 0.55f}; p2 = {r, r * 0.45f};
      } else if (dir == 1) {
        p0 = {-r * 0.45f, -r}; p1 = {r * 0.55f, 0.f}; p2 = {-r * 0.45f, r};
      } else if (dir == 2) {
        p0 = {-r, -r * 0.45f}; p1 = {0.f, r * 0.55f}; p2 = {r, -r * 0.45f};
      } else {
        p0 = {r * 0.45f, -r}; p1 = {-r * 0.55f, 0.f}; p2 = {r * 0.45f, r};
      }
      sink->BeginFigure(p0, D2D1_FIGURE_BEGIN_HOLLOW);
      sink->AddLine(p1);
      sink->AddLine(p2);
      sink->EndFigure(D2D1_FIGURE_END_OPEN);
    } else if (kind == 7) { // Checkmark
      float r = s * 0.42f;
      sink->BeginFigure(D2D1::Point2F(-r * 0.9f, r * 0.05f), D2D1_FIGURE_BEGIN_HOLLOW);
      sink->AddLine(D2D1::Point2F(-r * 0.22f, r * 0.72f));
      sink->AddLine(D2D1::Point2F(r * 0.95f, -r * 0.62f));
      sink->EndFigure(D2D1_FIGURE_END_OPEN);
    }
    sink->Close();
    sink->Release();
  }
  iconGeoCache[key] = geo;
  return geo;
}

static void drawPlayIcon(float cx, float cy, float sz, uint32_t rgb) {
  ID2D1PathGeometry *geo = getIconGeo(0, sz);
  if (!geo) return;
  rt->SetTransform(D2D1::Matrix3x2F::Translation(cx, cy));
  rt->FillGeometry(geo, getSolidBrush(rgb));
  rt->SetTransform(D2D1::Matrix3x2F::Identity());
}

static void drawPauseIcon(float cx, float cy, float sz, uint32_t rgb) {
  float barW = max(2.f, sz * 0.25f);
  float barH = sz * 0.84f;
  float gap = sz * 0.24f;
  float rad = barW * 0.45f;
  fillRound(cx - gap * 0.5f - barW, cy - barH * 0.5f, barW, barH, rad, rgb);
  fillRound(cx + gap * 0.5f, cy - barH * 0.5f, barW, barH, rad, rgb);
}

static void drawReplayIcon(float cx, float cy, float sz, uint32_t rgb) {
  ID2D1PathGeometry *geo = getIconGeo(1, sz);
  if (!geo) return;
  float sw = max(1.5f, SF(1.7f));
  rt->SetTransform(D2D1::Matrix3x2F::Translation(cx, cy));
  rt->DrawGeometry(geo, getSolidBrush(rgb), sw, roundStroke);
  rt->SetTransform(D2D1::Matrix3x2F::Identity());
}

static void drawSpinnerIcon(float cx, float cy, float sz, uint32_t rgb, uint32_t trackRgb) {
  float r = sz * 0.44f;
  float sw = max(1.6f, SF(1.8f));
  rt->DrawEllipse(D2D1::Ellipse(D2D1::Point2F(cx, cy), r, r),
                  getSolidBrush(trackRgb, 0.7f), sw);
  ID2D1PathGeometry *geo = getIconGeo(2, sz);
  if (!geo) return;
  float deg = float((GetTickCount64() % 1000) * 0.36);
  rt->SetTransform(D2D1::Matrix3x2F::Rotation(deg) *
                   D2D1::Matrix3x2F::Translation(cx, cy));
  rt->DrawGeometry(geo, getSolidBrush(rgb), sw, roundStroke);
  rt->SetTransform(D2D1::Matrix3x2F::Identity());
}

static void drawChevron(float cx, float cy, float sz, int dir, uint32_t rgb, float alpha = 1.f) {
  ID2D1PathGeometry *geo = getIconGeo(3 + clamp(dir, 0, 3), sz);
  if (!geo) return;
  float sw = max(1.4f, SF(1.6f));
  rt->SetTransform(D2D1::Matrix3x2F::Translation(cx, cy));
  rt->DrawGeometry(geo, getSolidBrush(rgb, alpha), sw, roundStroke);
  rt->SetTransform(D2D1::Matrix3x2F::Identity());
}

static void drawCheckIcon(float cx, float cy, float sz, uint32_t rgb) {
  ID2D1PathGeometry *geo = getIconGeo(7, sz);
  if (!geo) return;
  float sw = max(1.6f, SF(1.8f));
  rt->SetTransform(D2D1::Matrix3x2F::Translation(cx, cy));
  rt->DrawGeometry(geo, getSolidBrush(rgb), sw, roundStroke);
  rt->SetTransform(D2D1::Matrix3x2F::Identity());
}

static void drawCcBadgeIcon(float x, float y, float w, float h, uint32_t rgb) {
  strokeRound(x, y, w, h, SF(3.5f), rgb, 0.92f, max(1.2f, SF(1.3f)));
  drawText(L"CC", x, y - SF(0.5f), w, h, SF(8.5f), DWRITE_FONT_WEIGHT_BOLD, rgb, 0.95f);
}

static wstring formatTime(double sec) {
  if (sec < 0 || !isfinite(sec)) sec = 0;
  int total = int(floor(sec + 0.05));
  int m = total / 60;
  int s = total % 60;
  wchar_t buf[16];
  swprintf_s(buf, L"%d:%02d", m, s);
  return buf;
}

int hit(POINT pt) {
  for (auto &b : buttons)
    if (PtInRect(&b.r, pt)) return b.id;
  return -1;
}

struct UiLayout {
  int headerH, outerX, stageTop, stageBottom, captionTop, captionH, dockTop, dockH;
  int vidX, vidY, vidW, vidH;
};

static UiLayout computeLayout(int w, int h) {
  UiLayout l{};
  l.headerH = S(kHeaderH);
  l.outerX = S(kOuterPadX);
  l.stageTop = l.headerH + S(kStageGapTop);
  l.dockH = S(kDockH);
  l.captionH = S(kCaptionH);
  l.dockTop = h - S(kDockMarginBottom) - l.dockH;
  l.captionTop = l.dockTop - S(kCaptionGapBottom) - l.captionH;
  l.stageBottom = l.captionTop - S(kStageGapBottom);
  int availW = max(160, w - l.outerX * 2 - S(8));
  int availH = max(90, l.stageBottom - l.stageTop - S(8));
  l.vidW = min(availW, availH * 16 / 9);
  l.vidH = l.vidW * 9 / 16;
  l.vidX = (w - l.vidW) / 2;
  l.vidY = l.stageTop + S(4) + (availH - l.vidH) / 2;
  return l;
}

static void layoutVideoWindow() {
  if (!video || W <= 0 || H <= 0) return;
  UiLayout l = computeLayout(W, H);
  MoveWindow(video, l.vidX, l.vidY, l.vidW, l.vidH, TRUE);
  if (player) player->UpdateVideo();
}

static float getHover(int id) {
  auto it = hoverAlpha.find(id);
  return it != hoverAlpha.end() ? it->second : 0.f;
}

static int findActiveCueIndex(double t) {
  for (int i = int(lines.size()) - 1; i >= 0; --i) {
    if (t >= lines[i].start) return i;
  }
  return -1;
}

static const wstring &activeCaptionRef() {
  static const wstring kEmpty;
  if (lang >= off) return kEmpty;
  int ci = findActiveCueIndex(pos);
  if (ci < 0) return kEmpty;
  const auto &l = lines[ci];
  return l.txt[lang].empty() ? l.txt[0] : l.txt[lang];
}

static bool stepAnimations() {
  ULONGLONG now = GetTickCount64();
  float dt = lastFrameTick ? min(0.05f, float(now - lastFrameTick) / 1000.f) : 0.016f;
  lastFrameTick = now;
  bool active = false;

  // Crimson cross-fade (synced with lesson 4 @ 4.52s)
  bool targetRed = crimson();
  if (targetRed != lastCrimsonTarget) {
    lastCrimsonTarget = targetRed;
    crimsonFrom = crimsonT;
    crimsonAnimStart = now;
    if (gReducedMotion) crimsonT = targetRed ? 1.f : 0.f;
    applyDwmTheme(root, blendedPalette(targetRed ? 1.f : 0.f));
    active = true;
  }
  if (!gReducedMotion && crimsonAnimStart > 0) {
    float p = float(now - crimsonAnimStart) / 320.f;
    if (p >= 1.f) {
      crimsonT = targetRed ? 1.f : 0.f;
      crimsonAnimStart = 0;
    } else {
      float e = easeOutCubic(p);
      crimsonT = crimsonFrom + ((targetRed ? 1.f : 0.f) - crimsonFrom) * e;
      active = true;
    }
  } else {
    crimsonT = targetRed ? 1.f : 0.f;
  }

  // Hover transitions
  const float speed = gReducedMotion ? 100.f : 10.f;
  for (int id : {5, 6, 7, 8, 9, 10, 11, 12, 13, 14}) {
    float target = (hover == id) ? 1.f : 0.f;
    float &cur = hoverAlpha[id];
    if (fabsf(cur - target) > 0.005f) {
      cur += (target - cur) * min(1.f, dt * speed);
      if (fabsf(cur - target) <= 0.005f) cur = target;
      else active = true;
    } else {
      cur = target;
    }
  }

  float st = (sliderHover || scrubbing) ? 1.f : 0.f;
  if (fabsf(sliderHoverT - st) > 0.005f) {
    sliderHoverT += (st - sliderHoverT) * min(1.f, dt * speed);
    if (fabsf(sliderHoverT - st) <= 0.005f) sliderHoverT = st;
    else active = true;
  } else {
    sliderHoverT = st;
  }

  if (!gReducedMotion && navAnimStart > 0) {
    if (float(now - navAnimStart) < 230.f) active = true;
    else navAnimStart = 0;
  }

  if (loading) active = true;
  return active;
}

static void drawScrubberRow(const Palette &pal, float dockX, float dockY, float dockW) {
  float innerPad = SF(14.f);
  float scrubRowY = dockY + SF(10.f);
  float scrubRowH = SF(20.f);
  float timeW = SF(34.f);
  float trackX = dockX + innerPad + timeW + SF(8.f);
  float trackRight = dockX + dockW - innerPad - timeW - SF(8.f);
  float trackW = max(SF(40.f), trackRight - trackX);
  float trackMidY = scrubRowY + scrubRowH * 0.5f;

  gScrubTrack = {int(trackX), int(scrubRowY - SF(4.f)), int(trackRight),
                 int(scrubRowY + scrubRowH + SF(4.f))};

  uint32_t totalTimeCol = blendRgb(pal.textMuted, pal.textSecondary, 0.55f);
  drawText(formatTime(pos), dockX + innerPad, scrubRowY, timeW, scrubRowH,
           SF(11.5f), DWRITE_FONT_WEIGHT_MEDIUM, pal.textSecondary, 1.f,
           DWRITE_TEXT_ALIGNMENT_LEADING);
  drawText(formatTime(duration), trackRight + SF(8.f), scrubRowY, timeW, scrubRowH,
           SF(11.5f), DWRITE_FONT_WEIGHT_MEDIUM, totalTimeCol, 1.f,
           DWRITE_TEXT_ALIGNMENT_TRAILING);

  float trackH = SF(4.5f) + SF(2.0f) * sliderHoverT;
  float trackTop = trackMidY - trackH * 0.5f;
  fillRound(trackX, trackTop, trackW, trackH, trackH * 0.5f, pal.bgControl);

  float ratio = (duration > 0.0) ? float(clamp(pos / duration, 0.0, 1.0)) : 0.f;
  float fillW = trackW * ratio;
  if (fillW > 0.5f) {
    fillGradRound(trackX, trackTop, max(trackH, fillW), trackH, trackH * 0.5f,
                  pal.accent, 1.f, pal.accentHover, 1.f);
  }
  if (duration > 0.0) {
    float knobR = SF(3.5f) + SF(2.8f) * sliderHoverT;
    float knobX = clamp(trackX + fillW, trackX + knobR, trackRight - knobR);
    if (sliderHoverT > 0.05f) {
      rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(knobX, trackMidY),
                                    knobR + SF(3.f), knobR + SF(3.f)),
                      getSolidBrush(pal.accent, 0.28f * sliderHoverT));
    }
    rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(knobX, trackMidY), knobR, knobR),
                    getSolidBrush(pal.textPrimary));
    rt->DrawEllipse(D2D1::Ellipse(D2D1::Point2F(knobX, trackMidY), knobR, knobR),
                    getSolidBrush(pal.accent), max(1.2f, SF(1.4f)));
  }
}

void paint() {
  PAINTSTRUCT ps;
  HDC h = BeginPaint(root, &ps);
  if (W <= 0 || H <= 0 || !initDirect2D() || !ensureBackbuffer(h, W, H)) {
    EndPaint(root, &ps);
    return;
  }

  RECT rcClient{0, 0, W, H};
  if (FAILED(rt->BindDC(memDC, &rcClient))) {
    EndPaint(root, &ps);
    return;
  }

  Palette pal = blendedPalette(crimsonT);
  UiLayout lay = computeLayout(W, H);
  const int headerH = lay.headerH;
  const int outerX = lay.outerX;
  const int dockH = lay.dockH;
  const int captionH = lay.captionH;
  const int dockTop = lay.dockTop;
  const int captionTop = lay.captionTop;
  const int vidW = lay.vidW;
  const int vidH = lay.vidH;
  const int vidX = lay.vidX;
  const int vidY = lay.vidY;
  const int padX = S(kOuterPadX);
  const int iconSz = S(24);
  const int iconY = (headerH - iconSz) / 2;

  bool partialScrubCap = !buttons.empty() && !loading && !failed && !ended &&
                         ps.rcPaint.left >= outerX && ps.rcPaint.right <= W - outerX &&
                         ps.rcPaint.top >= captionTop &&
                         ps.rcPaint.bottom <= dockTop + S(36);

  if (partialScrubCap) {
    rt->BeginDraw();
    rt->PushAxisAlignedClip(
        D2D1::RectF(float(ps.rcPaint.left), float(ps.rcPaint.top),
                    float(ps.rcPaint.right), float(ps.rcPaint.bottom)),
        D2D1_ANTIALIAS_MODE_ALIASED);

    if (ps.rcPaint.top < captionTop + captionH && ps.rcPaint.bottom > captionTop) {
      fillRect(float(outerX), float(captionTop), float(W - outerX * 2), float(captionH),
               pal.bgWindow);
      const wstring &subRef = activeCaptionRef();
      float capX = float(outerX + S(12));
      float capW = float(W - (outerX + S(12)) * 2);
      drawCaptionD2D(capX, float(captionTop), capW, float(captionH), subRef,
                     pal.textPrimary, lang);
    }

    if (ps.rcPaint.top < dockTop + S(36) && ps.rcPaint.bottom > dockTop) {
      float dockX = float(outerX);
      float dockY = float(dockTop);
      float dockW = float(W - outerX * 2);
      fillRect(dockX + SF(10.f), dockY + SF(4.f), dockW - SF(20.f), SF(32.f), pal.bgCard);
      drawScrubberRow(pal, dockX, dockY, dockW);
    }

    rt->PopAxisAlignedClip();
    HRESULT hr = rt->EndDraw();
    if (hr == D2DERR_RECREATE_TARGET) {
      releaseDeviceBrushes();
      if (rt) { rt->Release(); rt = nullptr; }
    }
    int rw = ps.rcPaint.right - ps.rcPaint.left;
    int rh = ps.rcPaint.bottom - ps.rcPaint.top;
    if (rw > 0 && rh > 0)
      BitBlt(h, ps.rcPaint.left, ps.rcPaint.top, rw, rh, memDC,
             ps.rcPaint.left, ps.rcPaint.top, SRCCOPY);
    EndPaint(root, &ps);
    return;
  }

  buttons.clear();
  rt->BeginDraw();

  // 1. Window base canvas (pure AMOLED black)
  rt->Clear(toD2d(pal.bgWindow));

  // 2. Cueway-native Top Header Bar
  fillRect(0, 0, float(W), float(headerH), pal.bgHeader);
  fillSpecularRim(0, 0, float(W), max(1.5f, SF(1.8f)), pal.accent, pal.accentHover, 0.78f);
  fillRect(0, float(headerH - 1), float(W), 1.f, pal.borderSubtle);

  // Brand title (icon drawn via DrawIconEx onto memDC after EndDraw)
  int titleX = padX + iconSz + S(10);
  if (!gBrandIcon)
    fillRound(float(padX), float(iconY), float(iconSz), float(iconSz), SF(6), pal.accent);

  // Right-side chapter progress badge ("1 / 5")
  wstring stepBadge = to_wstring(idx + 1) + L" / 5";
  float badgeTextW = measureTextW(stepBadge, SF(11.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
  int badgeW = max(S(50), int(badgeTextW) + S(20));
  int badgeH = S(26);
  int badgeX = W - padX - badgeW;
  int badgeY = (headerH - badgeH) / 2;
  fillRound(float(badgeX), float(badgeY), float(badgeW), float(badgeH), badgeH * 0.5f,
            pal.accentSoft);
  strokeRound(float(badgeX), float(badgeY), float(badgeW), float(badgeH), badgeH * 0.5f,
              pal.accent, 0.35f, 1.f);
  drawText(stepBadge, float(badgeX), float(badgeY), float(badgeW), float(badgeH),
           SF(11.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD, pal.accent);

  // Center 5-Chapter Segmented Pill Bar (matches Cueway MainWindow.DrawHeader)
  wstring titles[5] = {
      L10(L"Tarayıcı", L"Browser"),
      L10(L"Kontrol ve Uyg.", L"Control & Apps"),
      L10(L"Ses ve Kurallar", L"Audio & Rules"),
      L10(L"Temalar ve Kısayollar", L"Themes & Shortcuts"),
      L10(L"Ayarlar", L"Settings")};
  wstring tabLabels[5];
  float tabWidths[5];
  float totalTabsW = 0.f;
  for (int j = 0; j < 5; ++j) {
    tabLabels[j] = to_wstring(j + 1) + L"  " + titles[j];
    float tw = measureTextW(tabLabels[j], SF(12.0f), DWRITE_FONT_WEIGHT_SEMI_BOLD) + SF(24.f);
    tabWidths[j] = clamp(tw, SF(74.f), SF(186.f));
    totalTabsW += tabWidths[j];
  }

  float pillPad = SF(3.f);
  float tabGap = SF(2.f);
  float navW = totalTabsW + tabGap * 4.f + pillPad * 2.f;
  float minNavX = float(titleX + S(78));
  float maxNavRight = float(badgeX - S(12));
  if (minNavX + navW > maxNavRight && maxNavRight > minNavX + SF(260.f)) {
    float avail = maxNavRight - minNavX - pillPad * 2.f - tabGap * 4.f;
    float scale = avail / max(1.f, totalTabsW);
    totalTabsW = 0.f;
    for (int j = 0; j < 5; ++j) {
      tabWidths[j] = max(SF(54.f), floorf(tabWidths[j] * scale));
      totalTabsW += tabWidths[j];
    }
    navW = totalTabsW + tabGap * 4.f + pillPad * 2.f;
  }

  float navX = clamp((float(W) - navW) * 0.5f, minNavX, max(minNavX, maxNavRight - navW));
  float brandMaxW = max(SF(44.f), navX - float(titleX) - SF(8.f));
  drawText(L"Cueway", float(titleX), 0.f, min(SF(90.f), brandMaxW), float(headerH),
           SF(15.5f), DWRITE_FONT_WEIGHT_BOLD, pal.textPrimary, 1.f,
           DWRITE_TEXT_ALIGNMENT_LEADING);

  float navH = SF(34.f);
  float navY = (float(headerH) - navH) * 0.5f;
  fillRound(navX, navY, navW, navH, SF(kNavOuterRadius), pal.bgCard);
  strokeRound(navX, navY, navW, navH, SF(kNavOuterRadius), pal.borderSubtle, 1.f, 1.f);

  float btnY = navY + pillPad;
  float btnH = navH - pillPad * 2.f;
  float curX = navX + pillPad;
  float tabXs[5];
  float targetPillX = curX, targetPillW = tabWidths[0];
  for (int j = 0; j < 5; ++j) {
    tabXs[j] = curX;
    if (j == idx) {
      targetPillX = curX;
      targetPillW = tabWidths[j];
    }
    curX += tabWidths[j] + tabGap;
  }

  // Gliding active tab pill animation
  if (!navInit) {
    navCurX = targetPillX;
    navCurW = targetPillW;
    navInit = true;
  } else if (!gReducedMotion && navAnimStart > 0) {
    float p = float(GetTickCount64() - navAnimStart) / 220.f;
    float e = easeOutCubic(p);
    navCurX = navFromX + (targetPillX - navFromX) * e;
    navCurW = navFromW + (targetPillW - navFromW) * e;
    if (p >= 1.f) {
      navCurX = targetPillX;
      navCurW = targetPillW;
      navAnimStart = 0;
    }
  } else {
    navCurX = targetPillX;
    navCurW = targetPillW;
  }

  fillGradRound(navCurX, btnY, navCurW, btnH, SF(kNavPillRadius),
                pal.accent, 1.f, pal.accentHover, 1.f);

  for (int j = 0; j < 5; ++j) {
    bool active = (j == idx);
    bool pressed = (pressedId == 10 + j && hover == 10 + j);
    float hovT = active ? 0.f : getHover(10 + j);
    if (hovT > 0.01f)
      fillRound(tabXs[j], btnY, tabWidths[j], btnH, SF(kNavPillRadius),
                pressed ? pal.bgControlHover : pal.bgControl, 0.72f * hovT);
    uint32_t textCol = active ? pal.onAccent
                              : blendRgb(pal.textSecondary, pal.textPrimary, hovT);
    drawText(tabLabels[j], tabXs[j] + SF(4.f), btnY, tabWidths[j] - SF(8.f), btnH,
             SF(12.0f), active ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_MEDIUM,
             textCol);
    buttons.push_back({{int(tabXs[j]), int(btnY), int(tabXs[j] + tabWidths[j]),
                        int(btnY + btnH)},
                       tabLabels[j],
                       10 + j});
  }

  // 3. Framed Video Stage Card
  float framePad = SF(4.f);
  float stageX = float(vidX) - framePad;
  float stageY = float(vidY) - framePad;
  float stageW = float(vidW) + framePad * 2.f;
  float stageH = float(vidH) + framePad * 2.f;
  fillRound(stageX, stageY, stageW, stageH, SF(kCardRadius), pal.bgCard);
  uint32_t stageBorder = ended ? blendRgb(pal.borderStrong, pal.accent, 0.55f)
                               : pal.borderSubtle;
  strokeRound(stageX, stageY, stageW, stageH, SF(kCardRadius), stageBorder, 1.f, 1.f);

  // Loading / Failed states inside the stage card
  const wstring *subPtr = &activeCaptionRef();
  wstring subOwned;
  if (ended) {
    subOwned = idx == 4 ? L10(L"Rehber tamamlandı.", L"Guide complete.")
                        : L10(L"Ders bitti. Sonraki derse geçmek için → tuşuna bas.",
                              L"Lesson complete. Press → for the next lesson.");
    subPtr = &subOwned;
  }

  if (loading || failed) {
    float cx = stageX + stageW * 0.5f;
    float cy = stageY + stageH * 0.5f;
    if (loading) {
      drawSpinnerIcon(cx, cy - SF(40.f), SF(30.f), pal.accent, pal.bgControl);
      wstring heading = L"Loading lesson " + name(idx);
      drawText(heading, stageX + SF(24.f), cy - SF(14.f), stageW - SF(48.f), SF(28.f),
               SF(18.f), DWRITE_FONT_WEIGHT_SEMI_BOLD, pal.textPrimary);
      float barW = min(SF(280.f), stageW - SF(80.f));
      float barH = SF(6.f);
      float barX = cx - barW * 0.5f;
      float barY = cy + SF(26.f);
      fillRound(barX, barY, barW, barH, barH * 0.5f, pal.bgControl);
      float fillW = max(barH, barW * (clamp(progress, 0, 100) / 100.f));
      if (progress > 0)
        fillGradRound(barX, barY, fillW, barH, barH * 0.5f, pal.accent, 1.f,
                      pal.accentHover, 1.f);
      drawText(to_wstring(progress) + L"%", stageX, barY + SF(12.f), stageW, SF(20.f),
               SF(12.f), DWRITE_FONT_WEIGHT_MEDIUM, pal.textSecondary);
      subOwned = L"You can move ahead or skip at any time.";
      subPtr = &subOwned;
    } else {
      fillRound(cx - SF(22.f), cy - SF(56.f), SF(44.f), SF(44.f), SF(22.f), pal.accentSoft);
      drawReplayIcon(cx, cy - SF(34.f), SF(20.f), pal.accent);
      drawText(L"Video unavailable", stageX + SF(24.f), cy - SF(4.f), stageW - SF(48.f),
               SF(28.f), SF(18.f), DWRITE_FONT_WEIGHT_SEMI_BOLD, pal.textPrimary);
      subOwned = L"Check your connection and retry, or continue without watching.";
      subPtr = &subOwned;
    }
  }
  const wstring &sub = *subPtr;

  // 4. Caption Strip (untouched subtitle content, elevated Cueway typography)
  float capX = float(outerX + S(12));
  float capW = float(W - (outerX + S(12)) * 2);
  if (ended && !loading && !failed) {
    bool isFinal = (idx == 4);
    uint32_t pillBg = isFinal ? pal.greenSoft : pal.accentSoft;
    uint32_t pillFg = isFinal ? pal.green : pal.accent;
    float tw = measureTextW(sub, SF(13.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
    float pw = min(capW, tw + SF(46.f));
    float ph = SF(32.f);
    float px = (float(W) - pw) * 0.5f;
    float py = float(captionTop) + (float(captionH) - ph) * 0.5f;
    fillRound(px, py, pw, ph, ph * 0.5f, pillBg);
    strokeRound(px, py, pw, ph, ph * 0.5f, pillFg, 0.38f, 1.f);
    if (isFinal)
      drawCheckIcon(px + SF(18.f), py + ph * 0.5f, SF(13.f), pillFg);
    else
      drawChevron(px + SF(18.f), py + ph * 0.5f, SF(12.f), 1, pillFg);
    drawText(sub, px + SF(30.f), py, pw - SF(42.f), ph, SF(13.5f),
             DWRITE_FONT_WEIGHT_SEMI_BOLD, pillFg);
  } else {
    drawCaptionD2D(capX, float(captionTop), capW, float(captionH), sub,
                   (loading || failed) ? pal.textSecondary : pal.textPrimary,
                   (loading || failed || ended) ? 0 : lang);
  }

  // 5. Unified Cueway Bottom Control Dock Card
  float dockX = float(outerX);
  float dockY = float(dockTop);
  float dockW = float(W - outerX * 2);
  fillRound(dockX, dockY, dockW, float(dockH), SF(kCardRadius), pal.bgCard);
  strokeRound(dockX, dockY, dockW, float(dockH), SF(kCardRadius), pal.borderSubtle, 1.f, 1.f);

  // 5a. Scrubber Row (elapsed time + gradient pill track + hover knob + total time)
  float innerPad = SF(14.f);
  drawScrubberRow(pal, dockX, dockY, dockW);

  // 5b. Controls Row inside Bottom Dock
  float ctrlY = dockY + SF(38.f);
  float ctrlH = SF(kBtnH);
  float ctrlR = SF(kBtnRadius);
  float gap = SF(8.f);
  float lx = dockX + innerPad;

  // ID 5: Play / Pause / Replay / Retry
  wstring playLabel = failed    ? L"Retry"
                      : loading ? L"Loading…"
                      : ended   ? L10(L"Tekrar", L"Replay")
                      : playing ? L10(L"Duraklat", L"Pause")
                                : L10(L"Oynat", L"Play");
  float playTextW = measureTextW(playLabel, SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
  float playIconW = SF(13.f);
  float playIconGap = SF(8.f);
  float playW = max(SF(96.f), SF(30.f) + playIconW + playIconGap + playTextW);
  {
    bool disabled = loading;
    bool pressed = !disabled && pressedId == 5 && hover == 5;
    float hovT = disabled ? 0.f : getHover(5);
    uint32_t bgC = disabled ? pal.bgCard
                 : pressed  ? pal.bgControl
                            : blendRgb(pal.bgCardElevated, pal.bgCardHover, hovT);
    uint32_t brC = disabled ? pal.borderSubtle
                            : blendRgb(pal.borderStrong, pal.accent, (pressed ? 0.65f : 0.45f) * max(hovT, pressed ? 1.f : 0.f));
    fillRound(lx, ctrlY, playW, ctrlH, ctrlR, bgC);
    strokeRound(lx, ctrlY, playW, ctrlH, ctrlR, brC, 1.f, 1.f);
    float contentW = playIconW + playIconGap + playTextW;
    float contentX = lx + (playW - contentW) * 0.5f;
    float icx = contentX + playIconW * 0.5f;
    float icy = ctrlY + ctrlH * 0.5f;
    if (loading) drawSpinnerIcon(icx, icy, SF(13.f), pal.accent, pal.bgControl);
    else if (failed || ended) drawReplayIcon(icx, icy, SF(13.f), pal.accent);
    else if (playing) drawPauseIcon(icx, icy, SF(12.f), pal.accent);
    else drawPlayIcon(icx, icy, SF(12.f), pal.accent);
    drawText(playLabel, contentX + playIconW + playIconGap, ctrlY, playTextW + SF(4.f), ctrlH,
             SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD,
             disabled ? pal.textSecondary : pal.textPrimary, 1.f,
             DWRITE_TEXT_ALIGNMENT_LEADING);
    if (!disabled)
      buttons.push_back({{int(lx), int(ctrlY), int(lx + playW), int(ctrlY + ctrlH)},
                         playLabel, 5});
    lx += playW + gap;
  }

  // ID 9: CC Language Selector Pill
  wstring ccCode = languages[lang].code;
  float ccCodeW = measureTextW(ccCode, SF(12.0f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
  float ccW = max(SF(84.f), SF(52.f) + ccCodeW);
  {
    bool pressed = (pressedId == 9 && hover == 9);
    float hovT = getHover(9);
    uint32_t bgC = pressed ? pal.bgControl : blendRgb(pal.bgCardElevated, pal.bgCardHover, hovT);
    uint32_t brC = blendRgb(pal.borderStrong, pal.accent, (pressed ? 0.55f : 0.35f) * max(hovT, pressed ? 1.f : 0.f));
    fillRound(lx, ctrlY, ccW, ctrlH, ctrlR, bgC);
    strokeRound(lx, ctrlY, ccW, ctrlH, ctrlR, brC, 1.f, 1.f);
    drawCcBadgeIcon(lx + SF(11.f), ctrlY + (ctrlH - SF(14.f)) * 0.5f,
                    SF(21.f), SF(14.f), lang < off ? pal.accent : pal.textSecondary);
    drawText(ccCode, lx + SF(37.f), ctrlY, ccCodeW + SF(4.f), ctrlH,
             SF(12.0f), DWRITE_FONT_WEIGHT_SEMI_BOLD,
             lang < off ? pal.textPrimary : pal.textSecondary, 1.f,
             DWRITE_TEXT_ALIGNMENT_LEADING);
    drawChevron(lx + ccW - SF(14.f), ctrlY + ctrlH * 0.5f, SF(10.5f), 0, pal.textSecondary);
    gCcButton = {int(lx), int(ctrlY), int(lx + ccW), int(ctrlY + ctrlH)};
    buttons.push_back({gCcButton, L"CC", 9});
    lx += ccW + SF(12.f);
  }

  // Right cluster layout (measure first so Skip never overlaps)
  wstring nextLabel = idx == 4 ? L10(L"Bitir", L"Finish") : L10(L"Sonraki", L"Next");
  float nextTextW = measureTextW(nextLabel, SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
  float nextW = max(SF(108.f), SF(46.f) + nextTextW);
  float nextX = dockX + dockW - innerPad - nextW;

  wstring backLabel = L10(L"Geri", L"Back");
  float backTextW = measureTextW(backLabel, SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD);
  float backW = idx > 0 ? max(SF(88.f), SF(42.f) + backTextW) : 0.f;
  float backX = nextX - (idx > 0 ? (backW + gap) : 0.f);

  // ID 8: Subtle ghost button "Skip and don't show again"
  wstring skipLabel = L10(L"Atla ve bir daha gösterme", L"Skip and don't show again");
  float skipMaxW = max(SF(80.f), (idx > 0 ? backX : nextX) - lx - SF(12.f));
  float skipW = min(skipMaxW, measureTextW(skipLabel, SF(12.0f), DWRITE_FONT_WEIGHT_MEDIUM) + SF(24.f));
  {
    bool pressed = (pressedId == 8 && hover == 8);
    float hovT = getHover(8);
    if (hovT > 0.01f || pressed) {
      fillRound(lx, ctrlY, skipW, ctrlH, ctrlR, pressed ? pal.bgControl : pal.bgCardElevated, pressed ? 1.f : hovT);
      strokeRound(lx, ctrlY, skipW, ctrlH, ctrlR, pal.borderSubtle, pressed ? 1.f : hovT, 1.f);
    }
    uint32_t fgC = blendRgb(pal.textSecondary, pal.textPrimary, pressed ? 1.f : hovT);
    drawText(skipLabel, lx + SF(10.f), ctrlY, skipW - SF(20.f), ctrlH,
             SF(12.0f), DWRITE_FONT_WEIGHT_MEDIUM, fgC);
    buttons.push_back({{int(lx), int(ctrlY), int(lx + skipW), int(ctrlY + ctrlH)},
                       skipLabel, 8});
  }

  // ID 6: Back button (when idx > 0)
  if (idx > 0) {
    bool pressed = (pressedId == 6 && hover == 6);
    float hovT = getHover(6);
    uint32_t bgC = pressed ? pal.bgControl : blendRgb(pal.bgCardElevated, pal.bgCardHover, hovT);
    fillRound(backX, ctrlY, backW, ctrlH, ctrlR, bgC);
    strokeRound(backX, ctrlY, backW, ctrlH, ctrlR,
                pressed ? blendRgb(pal.borderStrong, pal.textPrimary, 0.25f) : pal.borderStrong, 1.f, 1.f);
    float iconW = SF(10.f), iconGap = SF(7.f);
    float contentW = iconW + iconGap + backTextW;
    float contentX = backX + (backW - contentW) * 0.5f;
    drawChevron(contentX + iconW * 0.5f, ctrlY + ctrlH * 0.5f, SF(11.f), 3, pal.textSecondary);
    drawText(backLabel, contentX + iconW + iconGap, ctrlY, backTextW + SF(4.f), ctrlH,
             SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD, pal.textPrimary, 1.f,
             DWRITE_TEXT_ALIGNMENT_LEADING);
    buttons.push_back({{int(backX), int(ctrlY), int(backX + backW), int(ctrlY + ctrlH)},
                       backLabel, 6});
  }

  // ID 7: Primary CTA (Next / Finish) — Cueway Accent Gradient
  {
    bool pressed = (pressedId == 7 && hover == 7);
    float hovT = getHover(7);
    uint32_t c0 = pressed ? blendRgb(pal.accent, 0x000000, 0.14f)
                          : blendRgb(pal.accent, pal.accentHover, 0.35f * hovT);
    uint32_t c1 = pressed ? pal.accent
                          : blendRgb(pal.accentHover, 0xFFFFFF, 0.12f * hovT);
    fillGradRound(nextX, ctrlY, nextW, ctrlH, ctrlR, c0, 1.f, c1, 1.f);
    float iconW = SF(11.f), iconGap = SF(7.f);
    float contentW = nextTextW + iconGap + iconW;
    float contentX = nextX + (nextW - contentW) * 0.5f;
    drawText(nextLabel, contentX, ctrlY, nextTextW + SF(4.f), ctrlH,
             SF(12.5f), DWRITE_FONT_WEIGHT_SEMI_BOLD, pal.onAccent, 1.f,
             DWRITE_TEXT_ALIGNMENT_LEADING);
    float icx = contentX + nextTextW + iconGap + iconW * 0.5f;
    if (idx == 4)
      drawCheckIcon(icx, ctrlY + ctrlH * 0.5f, SF(12.f), pal.onAccent);
    else
      drawChevron(icx, ctrlY + ctrlH * 0.5f, SF(11.f), 1, pal.onAccent);
    buttons.push_back({{int(nextX), int(ctrlY), int(nextX + nextW), int(ctrlY + ctrlH)},
                       nextLabel, 7});
  }

  HRESULT hr = rt->EndDraw();
  if (hr == D2DERR_RECREATE_TARGET) {
    releaseDeviceBrushes();
    if (rt) { rt->Release(); rt = nullptr; }
  }

  // Crisp 32-bit alpha Cueway brand icon on header left
  if (gBrandIcon) {
    DrawIconEx(memDC, padX, iconY, gBrandIcon, iconSz, iconSz, 0, nullptr, DI_NORMAL);
  }

  BitBlt(h, 0, 0, W, H, memDC, 0, 0, SRCCOPY);
  EndPaint(root, &ps);
}

static void seekFromMouseX(int mx) {
  if (gScrubTrack.right <= gScrubTrack.left || duration <= 0.0) return;
  double ratio = double(mx - gScrubTrack.left) / double(gScrubTrack.right - gScrubTrack.left);
  seek(clamp(ratio, 0.0, 1.0) * duration);
  InvalidateRect(root, nullptr, FALSE);
}

LRESULT CALLBACK wnd(HWND w, UINT m, WPARAM a, LPARAM b) {
  switch (m) {
  case WM_MEASUREITEM: {
    auto item = reinterpret_cast<MEASUREITEMSTRUCT *>(b);
    if (item->CtlType != ODT_MENU) break;
    item->itemWidth = UINT(S(198));
    item->itemHeight = UINT(S(32));
    return TRUE;
  }
  case WM_DRAWITEM: {
    auto item = reinterpret_cast<DRAWITEMSTRUCT *>(b);
    if (item->CtlType != ODT_MENU) break;
    drawChoice(*item);
    return TRUE;
  }
  case WM_DPICHANGED: {
    gDpi = HIWORD(a);
    releaseTextAndGeoCaches();
    loadBrandIcon(S(24));
    auto *suggested = reinterpret_cast<RECT *>(b);
    if (suggested) {
      SetWindowPos(w, nullptr, suggested->left, suggested->top,
                   suggested->right - suggested->left,
                   suggested->bottom - suggested->top,
                   SWP_NOZORDER | SWP_NOACTIVATE);
    }
    navInit = false;
    InvalidateRect(w, nullptr, FALSE);
    return 0;
  }
  case WM_SIZE: {
    W = LOWORD(b);
    H = HIWORD(b);
    navInit = false;
    layoutVideoWindow();
    InvalidateRect(w, nullptr, FALSE);
    return 0;
  }
  case WM_ERASEBKGND:
    return 1;
  case WM_PAINT:
    paint();
    return 0;
  case WM_KEYDOWN:
    if (b & (1LL << 30)) return 0;
    if (a == 'C') action(9);
    else if (a == VK_ESCAPE) DestroyWindow(w);
    else if (a == VK_SPACE) toggle();
    else if (a == VK_RIGHT) action(7);
    else if (a == VK_LEFT) action(6);
    else if (a >= '1' && a <= '5') action(10 + int(a - '1'));
    return 0;
  case WM_LBUTTONDOWN: {
    POINT p = {SHORT(LOWORD(b)), SHORT(HIWORD(b))};
    bool onSlider = p.y >= gScrubTrack.top && p.y <= gScrubTrack.bottom &&
                    p.x >= gScrubTrack.left - S(8) && p.x <= gScrubTrack.right + S(8);
    if (onSlider && duration > 0.0) {
      scrubbing = true;
      pressedId = -1;
      SetCapture(w);
      if (ended) openVideo(idx);
      else seekFromMouseX(p.x);
      return 0;
    }
    int id = hit(p);
    if (id >= 0) {
      pressedId = id;
      InvalidateRect(w, nullptr, FALSE);
    }
    return 0;
  }
  case WM_CAPTURECHANGED:
    scrubbing = false;
    pressedId = -1;
    return 0;
  case WM_MOUSELEAVE:
    trackingMouse = false;
    hover = -1;
    pressedId = -1;
    sliderHover = false;
    InvalidateRect(w, nullptr, FALSE);
    return 0;
  case WM_MOUSEMOVE:
  case WM_LBUTTONUP: {
    POINT p = {SHORT(LOWORD(b)), SHORT(HIWORD(b))};
    if (!trackingMouse && m == WM_MOUSEMOVE) {
      TRACKMOUSEEVENT tme{sizeof(tme), TME_LEAVE, w, 0};
      trackingMouse = TrackMouseEvent(&tme) != FALSE;
    }
    if (scrubbing) {
      seekFromMouseX(p.x);
      if (m == WM_LBUTTONUP) {
        scrubbing = false;
        ReleaseCapture();
      }
      SetCursor(LoadCursor(nullptr, IDC_HAND));
      return 0;
    }
    int prevHover = hover;
    bool prevSlider = sliderHover;
    hover = hit(p);
    sliderHover = p.y >= gScrubTrack.top && p.y <= gScrubTrack.bottom &&
                  p.x >= gScrubTrack.left - S(8) && p.x <= gScrubTrack.right + S(8);
    SetCursor(LoadCursor(nullptr, (hover >= 0 || (sliderHover && duration > 0.0)) ? IDC_HAND : IDC_ARROW));
    if (prevHover != hover || prevSlider != sliderHover) {
      if (!fastTimer) {
        SetTimer(w, 1, 16, nullptr);
        fastTimer = true;
      }
      InvalidateRect(w, nullptr, FALSE);
    }
    if (m == WM_LBUTTONUP) {
      int downId = pressedId;
      pressedId = -1;
      if (sliderHover && duration > 0.0 && downId < 0) {
        if (ended) openVideo(idx);
        else seekFromMouseX(p.x);
      } else if (hover >= 0 && (downId < 0 || downId == hover)) {
        action(hover);
      } else {
        InvalidateRect(w, nullptr, FALSE);
      }
    }
    return 0;
  }
  case WM_APP + 7:
    if ((int)a == serial && loading) {
      progress = (int)b;
      InvalidateRect(w, nullptr, FALSE);
    }
    return 0;
  case WM_APP + 6:
    if ((int)a == serial) {
      loading = false;
      failed = !b;
      if (b) playClip();
      if (failed) ShowWindow(video, SW_HIDE);
      InvalidateRect(w, nullptr, FALSE);
    }
    return 0;
  case WM_APP + 5:
    if ((int)a == serial) {
      playing = false;
      ended = b == MFP_EVENT_TYPE_PLAYBACK_ENDED;
      failed = !ended;
      if (failed) ShowWindow(video, SW_HIDE);
      if (ended) pos = duration;
      InvalidateRect(w, nullptr, FALSE);
      if (test && ended) {
        if (idx < 4) action(7);
        else {
          mark = fs::temp_directory_path() /
                 (L"Cueway-guide-test-" + to_wstring(GetCurrentProcessId()));
          action(7);
          if (fs::exists(mark)) fs::remove(mark);
        }
      }
    }
    return 0;
  case WM_TIMER: {
    if (player && playing && !scrubbing) {
      PROPVARIANT v{};
      if (duration <= 0 && SUCCEEDED(player->GetDuration(GUID_NULL, &v))) {
        duration = v.hVal.QuadPart / 1e7;
        PropVariantClear(&v);
        if (test && duration > 1) seek(duration - 1);
      }
      if (SUCCEEDED(player->GetPosition(GUID_NULL, &v)))
        pos = v.hVal.QuadPart / 1e7;
      PropVariantClear(&v);
    }
    static int ticks = 0;
    if (test) ++ticks;
    if (test && (failed || ticks > 7200)) PostQuitMessage(2);

    bool animating = stepAnimations();
    bool needFast = animating || loading || scrubbing;
    if (needFast != fastTimer) {
      SetTimer(w, 1, needFast ? 16 : 100, nullptr);
      fastTimer = needFast;
    }
    static double lastPos = -1.0;
    if (animating) {
      lastPos = pos;
      InvalidateRect(w, nullptr, FALSE);
    } else if (fabs(pos - lastPos) > 0.04) {
      lastPos = pos;
      if (!loading && !failed && !ended && !buttons.empty()) {
        UiLayout lay = computeLayout(W, H);
        RECT rcScrub{lay.outerX + S(10), lay.dockTop + S(4), W - lay.outerX - S(10),
                     lay.dockTop + S(36)};
        InvalidateRect(w, &rcScrub, FALSE);
        int curCue = (lang < off) ? findActiveCueIndex(pos) : -1;
        if (curCue != lastCueIdx) {
          lastCueIdx = curCue;
          RECT rcCap{lay.outerX, lay.captionTop, W - lay.outerX,
                     lay.captionTop + lay.captionH};
          InvalidateRect(w, &rcCap, FALSE);
        }
      } else {
        InvalidateRect(w, nullptr, FALSE);
      }
    }
    return 0;
  }
  case WM_DESTROY:
    closePlayer();
    releaseDirect2D();
    PostQuitMessage(0);
    return 0;
  }
  return DefWindowProc(w, m, a, b);
}

int WINAPI wWinMain(HINSTANCE h, HINSTANCE, LPWSTR argv, int) {
  gInst = h;
  enablePerMonitorDpi();
  gReducedMotion = queryReducedMotion();

  folder = fs::path([]() {
             static wchar_t path[32768];
             GetModuleFileName(nullptr, path, 32768);
             return path;
           }())
               .parent_path();
  wchar_t local[MAX_PATH];
  if (FAILED(SHGetFolderPath(nullptr, CSIDL_LOCAL_APPDATA, nullptr, 0, local)))
    return 4;
  mark = fs::path(local) / L"Cueway" / L"guide-complete";
  const bool testCC = wstring(argv) == L"--test-cc";
  const bool testSkip = wstring(argv) == L"--test-skip";
  const bool testNext = wstring(argv) == L"--test-next";
  test = wstring(argv) == L"--test" || testSkip || testNext || testCC;
  cache = (test ? fs::temp_directory_path() / L"Cueway-guide-tests"
                : mark.parent_path() / L"Guide") /
          lessons::revision;
  // A standalone bundle keeps its verified videos beside the player.
  error_code localError;
  if (fs::exists(folder / L"01.en.vtt", localError) &&
      fs::exists(folder / L"01.mp4", localError))
    cache = folder;
  error_code ec;
  if (wstring(argv) == L"--first-run" && fs::exists(mark, ec)) return 0;
  HANDLE single = CreateMutexW(nullptr, FALSE, L"Local\\Cueway_FirstRunGuide");
  if (!test && (!single || GetLastError() == ERROR_ALREADY_EXISTS)) return 0;
  tr = false;
  captionPreference =
      (test ? fs::temp_directory_path() : mark.parent_path()) /
      (test ? L"cueway-cc-test-" + to_wstring(GetCurrentProcessId())
            : wstring(L"guide-captions"));
  loadLanguage(argv);
  CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);

  WNDCLASS wc{};
  wc.lpfnWndProc = wnd;
  wc.lpszClassName = L"Cueway_FirstRunGuide";
  wc.hInstance = h;
  wc.hIcon = LoadIcon(h, MAKEINTRESOURCE(1));
  wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
  RegisterClass(&wc);

  gDpi = queryWindowDpi(nullptr);
  loadBrandIcon(S(24));

  RECT area;
  SystemParametersInfo(SPI_GETWORKAREA, 0, &area, 0);
  int chromeH = S(kHeaderH + kStageGapTop + kStageGapBottom + kCaptionH +
                  kCaptionGapBottom + kDockH + kDockMarginBottom + 8.f);
  int chromeW = S(kOuterPadX * 2.f + 8.f);
  int maxWFromH = (int(area.bottom - area.top) - S(56) - chromeH) * 16 / 9 + chromeW;
  int width = min({S(1160), int(area.right - area.left - S(24)), maxWFromH});
  width = max(S(840), width);
  int height = chromeH + (width - chromeW) * 9 / 16;

  auto style = WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_CLIPCHILDREN;
  RECT r = {0, 0, width, height};
  AdjustWindowRect(&r, style, FALSE);
  int winW = r.right - r.left;
  int winH = r.bottom - r.top;
  root = CreateWindow(
      wc.lpszClassName,
      L10(L"Cueway   •   Başlangıç rehberi", L"Cueway   •   Getting started").c_str(),
      style, area.left + (area.right - area.left - winW) / 2,
      area.top + max(0, int(area.bottom - area.top - winH) / 2), winW, winH,
      nullptr, nullptr, h, nullptr);
  if (!root) return 3;

  gDpi = queryWindowDpi(root);
  loadBrandIcon(S(24));
  applyDwmTheme(root, kAmoledBlack);

  video = CreateWindow(L"STATIC", L"", WS_CHILD | WS_VISIBLE | SS_BLACKRECT,
                       0, 0, 100, 100, root, nullptr, h, nullptr);
  if (!test) ShowWindow(root, SW_SHOW);
  GetClientRect(root, &r);
  SendMessage(root, WM_SIZE, 0, MAKELPARAM(r.right, r.bottom));

  if (testCC) {
    fs::remove(captionPreference, ec);
    loadLanguage(L"--cc=tr");
    if (lang != 1) return 20;
    HDC dc = CreateCompatibleDC(nullptr);
    auto bmp = CreateBitmap(806, 46, 1, 32, nullptr);
    auto prev = SelectObject(dc, bmp);
    for (int n = 0; n <= off; ++n) {
      selectLanguage(n);
      loadLanguage(L"--cc=es");
      if (lang != n) return 21;
      if (n == off) continue;
      for (int k = 0; k < 5; ++k) {
        readCaptions(k);
        if (lines.empty() || lang != n) return 22;
        double last = -1;
        for (auto &l : lines) {
          if (l.start <= last || l.txt[n].empty()) return 23;
          if (!drawCaption(dc, {9, 0, 797, 46}, l.txt[n], fg, n)) return 30 + n;
          last = l.start;
        }
      }
    }
    SelectObject(dc, prev);
    DeleteObject(bmp);
    DeleteDC(dc);
    fs::remove(captionPreference, ec);
    DestroyWindow(root);
    return 0;
  }

  SetTimer(root, 1, 16, nullptr);
  openVideo(0);
  if (testSkip || testNext) {
    mark = fs::temp_directory_path() /
           (L"Cueway-flow-test-" + to_wstring(GetCurrentProcessId()));
    if (testNext) {
      for (int j = 1; j <= 4; ++j) {
        action(7);
        if (idx != j || failed || fs::exists(mark)) return 10 + j;
      }
      action(6);
      if (idx != 3) return 16;
      action(7);
    }
    action(testSkip ? 8 : 7);
    if (!fs::exists(mark)) return 17;
    fs::remove(mark);
  }

  MSG msg;
  while (GetMessage(&msg, nullptr, 0, 0) > 0) {
    TranslateMessage(&msg);
    DispatchMessage(&msg);
  }
  closePlayer();
  if (single) CloseHandle(single);
  CoUninitialize();
  return (int)msg.wParam;
}
