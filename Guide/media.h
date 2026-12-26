#pragma once
#include <atomic>
#include <bcrypt.h>
#include <winhttp.h>
#include <thread>
#pragma comment(lib,"winhttp.lib")
#pragma comment(lib,"bcrypt.lib")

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
using Bytes = std::vector<unsigned char>;
inline bool valid(const Bytes &data, Asset asset) {
  unsigned char hash[32];
  if (BCryptHash(BCRYPT_SHA256_ALG_HANDLE, nullptr, 0,
                 const_cast<PUCHAR>(data.data()), asset.bytes, hash, sizeof hash) < 0)
    return false;
  constexpr char hex[] = "0123456789ABCDEF";
  for (int i=0; i<32; ++i)
    if (hex[hash[i] >> 4] != asset.sha[2*i] || hex[hash[i]&15] != asset.sha[2*i+1])
      return false;
  return true;
}
inline std::atomic<int> current{0};
inline bool fetch(std::filesystem::path file, int lesson, int ticket, HWND window) {
  const auto asset = assets[lesson];
  Bytes data(asset.bytes);
  {
    std::ifstream in(file, std::ios::binary);
    if (in.read(reinterpret_cast<char*>(data.data()), asset.bytes) &&
        in.peek() == EOF && valid(data, asset)) return true;
  }
  if (current != ticket) return false;
  Internet session{WinHttpOpen(L"Cueway-Guide/1", WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,
                               nullptr, nullptr, 0)};
  if (!session.handle || !WinHttpSetTimeouts(session.handle, 5000, 8000, 10000, 15000))
    return false;
  Internet server{WinHttpConnect(session.handle, L"raw.githubusercontent.com",
                                 INTERNET_DEFAULT_HTTPS_PORT, 0)};
  if (!server.handle) return false;
  auto path = std::wstring(L"/mr-glemsi/Cueway/") + revision + L"/" + file.filename().wstring();
  Internet req{WinHttpOpenRequest(server.handle, L"GET", path.c_str(), nullptr, nullptr,
                                  nullptr, WINHTTP_FLAG_SECURE)};
  DWORD code=0, size=sizeof code;
  if (!req.handle || current != ticket ||
      !WinHttpSendRequest(req.handle, nullptr, 0, nullptr, 0, 0, 0) ||
      !WinHttpReceiveResponse(req.handle, nullptr) ||
      !WinHttpQueryHeaders(req.handle, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER,
                           nullptr, &code, &size, nullptr) || code != 200) return false;
  DWORD last=0;
  for (DWORD offset=0; offset<asset.bytes;) {
    DWORD n=0;
    if (current != ticket || !WinHttpReadData(req.handle, data.data()+offset,
        std::min<DWORD>(65536, asset.bytes-offset), &n) || !n) return false;
    offset+=n;
    DWORD percent = offset*100/asset.bytes;
    if (percent != last) PostMessageW(window, WM_APP+7, ticket, last=percent);
  }
  if (current != ticket || !valid(data, asset)) return false;
  std::filesystem::create_directories(file.parent_path());
  auto tmp = file;
  tmp += L"." + std::to_wstring(ticket) + L".tmp";
  std::ofstream out(tmp, std::ios::binary);
  if (!out) return false;
  out.write(reinterpret_cast<char*>(data.data()), asset.bytes);
  out.close();
  if (out && MoveFileExW(tmp.c_str(), file.c_str(), MOVEFILE_REPLACE_EXISTING)) return true;
  DeleteFileW(tmp.c_str());
  return false;
}
}
