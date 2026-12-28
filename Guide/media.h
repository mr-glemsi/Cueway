#pragma once
#include <array>
#include <atomic>
#include <bcrypt.h>
#include <memory>
#include <mutex>
#include <thread>
#include <unordered_map>
#include <winhttp.h>
#pragma comment(lib, "winhttp.lib")
#pragma comment(lib, "bcrypt.lib")

namespace lessons {
constexpr wchar_t revision[] = L"6da4e036edd17029eaceb8c501dc33b0ee062f71";
struct Asset { DWORD bytes; const char *sha; };
constexpr Asset assets[] = {
    {6526283, "DECD12201A7041EB07D64272DF72E23B61EA91AD1AC24588A67D48F70F3758B7"},
    {6557374, "E9FB108CE853CAF02C3E1110BCCA8EF129BE022783B59782274DAEDF022DF572"},
    {10554737, "C2AFDCA029371017FB51EB667D66F80EA66CF5EAE39B246E9B52C4EB63782F12"},
    {10885121, "96C028A62505116AEC45A39881B555FA7633CEE7773C19839CE0205D9942D5D5"},
    {6344366, "8E91B36EF736EF8FE8E10630FEFDB46E3B012F597AFC0B19B5EB9182B3D22297"},
};

struct Internet {
  HINTERNET handle;
  ~Internet() { if (handle) WinHttpCloseHandle(handle); }
};

struct HashStream {
  BCRYPT_HASH_HANDLE handle = nullptr;
  bool init() {
    return BCryptCreateHash(BCRYPT_SHA256_ALG_HANDLE, &handle, nullptr, 0,
                            nullptr, 0, 0) >= 0;
  }
  bool update(const unsigned char *buf, ULONG len) {
    return handle && BCryptHashData(handle, const_cast<PUCHAR>(buf), len, 0) >= 0;
  }
  bool finish(unsigned char (&out)[32]) {
    return handle && BCryptFinishHash(handle, out, sizeof out, 0) >= 0;
  }
  ~HashStream() { if (handle) BCryptDestroyHash(handle); }
};

inline bool matchesSha(const unsigned char (&hash)[32], const char *expected) {
  constexpr char hex[] = "0123456789ABCDEF";
  for (int i = 0; i < 32; ++i) {
    if (hex[hash[i] >> 4] != expected[2 * i] ||
        hex[hash[i] & 15] != expected[2 * i + 1])
      return false;
  }
  return true;
}

struct VerifiedEntry {
  uint64_t size;
  std::filesystem::file_time_type mtime;
};

inline std::atomic<int> current{0};
inline std::mutex verifiedMu;
inline std::unordered_map<std::wstring, VerifiedEntry> verifiedCache;

inline HINTERNET sharedSession() {
  static HINTERNET session = []() -> HINTERNET {
    HINTERNET h = WinHttpOpen(L"Cueway-Guide/1", WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,
                              nullptr, nullptr, 0);
    if (h) WinHttpSetTimeouts(h, 5000, 8000, 10000, 15000);
    return h;
  }();
  return session;
}

inline bool verifyCachedFile(const std::filesystem::path &file, Asset asset,
                             int ticket, std::array<unsigned char, 65536> &buf) {
  std::error_code ec;
  auto sz = std::filesystem::file_size(file, ec);
  if (ec || sz != asset.bytes) return false;

  auto mtime = std::filesystem::last_write_time(file, ec);
  const std::wstring key = file.wstring();
  if (!ec) {
    std::lock_guard<std::mutex> lk(verifiedMu);
    auto it = verifiedCache.find(key);
    if (it != verifiedCache.end() && it->second.size == asset.bytes &&
        it->second.mtime == mtime) {
      return true;
    }
  }

  std::ifstream in(file, std::ios::binary);
  if (!in) return false;
  HashStream hasher;
  if (!hasher.init()) return false;

  DWORD total = 0;
  while (total < asset.bytes) {
    if (current != ticket) return false;
    DWORD want = std::min<DWORD>(static_cast<DWORD>(buf.size()), asset.bytes - total);
    in.read(reinterpret_cast<char *>(buf.data()), want);
    auto got = static_cast<DWORD>(in.gcount());
    if (got == 0) return false;
    if (!hasher.update(buf.data(), got)) return false;
    total += got;
  }
  if (in.peek() != EOF) return false;

  unsigned char hash[32];
  if (!hasher.finish(hash) || !matchesSha(hash, asset.sha)) return false;

  if (!ec) {
    std::lock_guard<std::mutex> lk(verifiedMu);
    verifiedCache[key] = {asset.bytes, mtime};
  }
  return true;
}

inline bool fetch(std::filesystem::path file, int lesson, int ticket, HWND window) {
  const auto asset = assets[lesson];
  auto bufPtr = std::make_unique<std::array<unsigned char, 65536>>();
  auto &buf = *bufPtr;

  if (verifyCachedFile(file, asset, ticket, buf)) return true;
  if (current != ticket) return false;

  HINTERNET session = sharedSession();
  if (!session) return false;
  Internet server{WinHttpConnect(session, L"raw.githubusercontent.com",
                                 INTERNET_DEFAULT_HTTPS_PORT, 0)};
  if (!server.handle) return false;

  auto path = std::wstring(L"/mr-glemsi/Cueway/") + revision + L"/" + file.filename().wstring();
  Internet req{WinHttpOpenRequest(server.handle, L"GET", path.c_str(), nullptr,
                                  nullptr, nullptr, WINHTTP_FLAG_SECURE)};
  DWORD code = 0, size = sizeof code;
  if (!req.handle || current != ticket ||
      !WinHttpSendRequest(req.handle, nullptr, 0, nullptr, 0, 0, 0) ||
      !WinHttpReceiveResponse(req.handle, nullptr) ||
      !WinHttpQueryHeaders(req.handle, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER,
                           nullptr, &code, &size, nullptr) ||
      code != 200) {
    return false;
  }

  std::error_code ec;
  std::filesystem::create_directories(file.parent_path(), ec);
  auto tmp = file;
  tmp += L"." + std::to_wstring(ticket) + L".tmp";

  std::ofstream out(tmp, std::ios::binary | std::ios::trunc);
  if (!out) return false;

  bool moved = false;
  struct TmpGuard {
    std::ofstream &s;
    const std::filesystem::path &p;
    bool &ok;
    ~TmpGuard() {
      if (!ok) {
        if (s.is_open()) s.close();
        DeleteFileW(p.c_str());
      }
    }
  } tmpGuard{out, tmp, moved};

  HashStream hasher;
  if (!hasher.init()) return false;

  DWORD last = 0;
  for (DWORD offset = 0; offset < asset.bytes;) {
    DWORD n = 0;
    if (current != ticket ||
        !WinHttpReadData(req.handle, buf.data(),
                         std::min<DWORD>(static_cast<DWORD>(buf.size()), asset.bytes - offset),
                         &n) ||
        !n) {
      return false;
    }
    out.write(reinterpret_cast<const char *>(buf.data()), n);
    if (!out || !hasher.update(buf.data(), n)) return false;
    offset += n;
    DWORD percent = static_cast<DWORD>((static_cast<uint64_t>(offset) * 100) / asset.bytes);
    if (percent != last) PostMessageW(window, WM_APP + 7, ticket, last = percent);
  }

  out.flush();
  bool writeOk = static_cast<bool>(out);
  out.close();

  unsigned char hash[32];
  if (!writeOk || current != ticket || !hasher.finish(hash) ||
      !matchesSha(hash, asset.sha)) {
    return false;
  }

  if (MoveFileExW(tmp.c_str(), file.c_str(), MOVEFILE_REPLACE_EXISTING)) {
    moved = true;
    auto mtime = std::filesystem::last_write_time(file, ec);
    if (!ec) {
      std::lock_guard<std::mutex> lk(verifiedMu);
      verifiedCache[file.wstring()] = {asset.bytes, mtime};
    }
    return true;
  }
  return false;
}
}
