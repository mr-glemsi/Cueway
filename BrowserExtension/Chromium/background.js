const api = globalThis.browser ?? globalThis.chrome;
const WS_URL = "ws://127.0.0.1:47621";
const HEALTH_URL = "http://127.0.0.1:47621/health";
const BRIDGE_PROTOCOL_VERSION = 4;
const BUILTIN_ICON_HOSTS = /(^|\.)(youtube\.com|youtu\.be|x\.com|twitter\.com|twitch\.tv|kick\.com|spotify\.com|soundcloud\.com|netflix\.com|instagram\.com|tiktok\.com|reddit\.com|facebook\.com)$/i;

const tabStates = new Map();
const tabFrames = new Map();
const tabMeta = new Map();
const activeTabsByWindow = new Map();
const hostIconCache = new Map();
const hostIconPending = new Set();
const hostIconAttempts = new Map();
const sentIconHosts = new Set();
let lastFocusedWindowId = -1;
let ws = null;
let connected = false;
let reconnectDelayMs = 350;
let lastPongAt = 0;
let reconnectTimer = null;
let connectTimeout = null;
let heartbeatTimer = null;
let flushTimer = null;
let probeEpoch = 0;
let connectInFlight = false;
let scanInFlight = false;
let lastScanAt = 0;
let connectWaiters = [];
let lastSentTabsSig = null;

api.windows?.getLastFocused?.().then((w) => {
  if (w && typeof w.id === "number" && w.id > 0) {
    lastFocusedWindowId = w.id;
  }
}).catch(() => {});

function isTabActiveForRouting(tabId, windowId) {
  if (!windowId || activeTabsByWindow.get(windowId) !== tabId) {
    return false;
  }
  if (lastFocusedWindowId <= 0 || windowId === lastFocusedWindowId) {
    return true;
  }
  const focusedTabId = activeTabsByWindow.get(lastFocusedWindowId);
  return !focusedTabId || !tabStates.has(focusedTabId);
}

function syncTrackedActiveFlags() {
  let changed = false;
  for (const [id, st] of tabStates.entries()) {
    const nextActive = isTabActiveForRouting(id, st.windowId);
    if (Boolean(st.isActive) !== nextActive) {
      st.isActive = nextActive;
      changed = true;
    }
  }
  if (changed) {
    scheduleFlush();
  }
}

function ensureConnected(urgent = false) {
  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) {
    return;
  }
  if (!urgent && (reconnectTimer || connectInFlight)) {
    return;
  }
  if (urgent) {
    reconnectDelayMs = 350;
  }
  connect(urgent);
}

function serializeTabState(st, forWs = false, pendingIconHosts = null) {
  let iconDataUrl = st.iconDataUrl || "";
  if (forWs && iconDataUrl) {
    const host = normHost(st.url);
    if (host) {
      if (sentIconHosts.has(host)) {
        iconDataUrl = "";
      } else if (pendingIconHosts) {
        pendingIconHosts.push(host);
      }
    }
  }
  return {
    tabId: st.tabId,
    windowId: st.windowId,
    url: st.url,
    title: st.title,
    artist: st.artist,
    siteName: st.siteName || "",
    iconDataUrl,
    isPlaying: Boolean(st.isPlaying),
    isPaused: Boolean(st.isPaused),
    isMuted: Boolean(st.isMuted),
    isActive: Boolean(st.isActive),
    volume: Number.isFinite(Number(st.volume)) ? Number(st.volume) : 1,
    hasVideo: Boolean(st.hasVideo),
    hasAudio: st.hasAudio !== false,
    duration: Number(st.duration) || 0,
    currentTime: Number(st.currentTime) || 0
  };
}

function detectBrowserKey() {
  const ua = navigator.userAgent || "";
  if (ua.includes("Zen/")) return "zen";
  if (ua.includes("Edg/")) return "msedge";
  if (ua.includes("OPR/") || ua.includes("Opera/")) return "opera";
  if (ua.includes("Vivaldi/")) return "vivaldi";
  if (ua.includes("Firefox/")) return "firefox";
  const brands = navigator.userAgentData?.brands;
  if (Array.isArray(brands) && brands.some((b) => /brave/i.test(b.brand))) {
    return "brave";
  }
  return "chrome";
}

const BROWSER_KEY = detectBrowserKey();

function sendWs(payload) {
  if (ws && ws.readyState === WebSocket.OPEN) {
    try {
      ws.send(JSON.stringify(payload));
      return true;
    } catch {}
  }
  return false;
}

function tabStateSig(st) {
  return `${st.tabId}|${st.windowId}|${st.url}|${st.title}|${st.artist}|${st.siteName || ""}|${(st.iconDataUrl || "").length}|${st.isPlaying ? 1 : 0}|${st.isPaused ? 1 : 0}|${st.isMuted ? 1 : 0}|${st.isActive ? 1 : 0}|${Math.round((Number.isFinite(Number(st.volume)) ? Number(st.volume) : 1) * 100)}|${st.hasVideo ? 1 : 0}|${st.hasAudio !== false ? 1 : 0}`;
}

function sendTabsNow(force = false) {
  const values = Array.from(tabStates.values());
  const sig = values.map(tabStateSig).join("\n");
  if (!force && sig === lastSentTabsSig) {
    return false;
  }
  const pendingIconHosts = [];
  const tabs = values.map((st) => serializeTabState(st, true, pendingIconHosts));
  const ok = sendWs({
    type: "tabs",
    browser: BROWSER_KEY,
    version: BRIDGE_PROTOCOL_VERSION,
    tabs
  });
  if (ok) {
    lastSentTabsSig = sig;
    for (const host of pendingIconHosts) {
      sentIconHosts.add(host);
    }
  }
  return ok;
}

function scheduleFlush() {
  if (flushTimer) clearTimeout(flushTimer);
  flushTimer = setTimeout(() => {
    flushTimer = null;
    sendTabsNow();
  }, 60);
}

async function injectContentScript(tabId) {
  if (api.scripting?.executeScript) {
    await api.scripting.executeScript({
      target: { tabId, allFrames: true },
      files: ["content.js"]
    });
  } else if (api.tabs?.executeScript) {
    await api.tabs.executeScript(tabId, { file: "content.js", allFrames: true });
  }
}

function removeTabTracking(tabId) {
  const prev = tabStates.get(tabId);
  const had = tabStates.delete(tabId);
  tabFrames.delete(tabId);
  tabMeta.delete(tabId);
  for (const [winId, activeTabId] of activeTabsByWindow.entries()) {
    if (activeTabId === tabId) {
      activeTabsByWindow.delete(winId);
    }
  }
  if (had && prev && prev.windowId === lastFocusedWindowId && tabStates.size > 0) {
    syncTrackedActiveFlags();
  }
  return had;
}

function pruneClosedTabsFromList(allTabs) {
  if (tabStates.size === 0 && tabFrames.size === 0 && tabMeta.size === 0) return;
  const liveIds = new Set();
  for (const t of allTabs) {
    if (t?.id && !t.discarded && typeof t.url === "string" &&
        (t.url.startsWith("http://") || t.url.startsWith("https://"))) {
      liveIds.add(t.id);
    }
  }

  let removed = false;
  for (const id of new Set([...tabStates.keys(), ...tabFrames.keys(), ...tabMeta.keys()])) {
    if (!liveIds.has(id)) {
      if (removeTabTracking(id)) removed = true;
    }
  }
  if (removed) scheduleFlush();
}

async function pruneClosedTabs() {
  if (tabStates.size === 0 && tabFrames.size === 0 && tabMeta.size === 0) return;
  let allTabs = [];
  try {
    allTabs = await api.tabs.query({});
  } catch {
    return;
  }
  pruneClosedTabsFromList(allTabs);
}

async function scanAndInjectTabs(forceInject = false) {
  const now = Date.now();
  if (scanInFlight && !forceInject) return;
  if (!forceInject && now - lastScanAt < 1500) return;
  scanInFlight = true;
  lastScanAt = now;
  try {
    let allTabs = [];
    try {
      allTabs = await api.tabs.query({});
    } catch {
      return;
    }

    pruneClosedTabsFromList(allTabs);

    const candidateTabs = allTabs
      .filter((t) => Boolean(t?.id) && t.discarded !== true && typeof t.url === "string" &&
        (t.url.startsWith("http://") || t.url.startsWith("https://")))
      .sort((a, b) => (b.audible ? 1 : 0) - (a.audible ? 1 : 0));

    await Promise.allSettled(candidateTabs.map(async (tab) => {
      if (tab.active && typeof tab.windowId === "number") {
        activeTabsByWindow.set(tab.windowId, tab.id);
      }
      if (tab.audible === true) {
        const meta = getEffectiveMeta(tab.id, tab);
        meta.audible = true;
        recomputeTabState(tab.id, tab);
      }
      if (forceInject) {
        try {
          await injectContentScript(tab.id);
        } catch {
          // Restricted pages (edge://, chrome://, extension stores) throw cleanly
        }

        try {
          await api.tabs.sendMessage(tab.id, { type: "query_state" });
        } catch {
          // Tab without injectable content script
        }
      } else {
        try {
          await api.tabs.sendMessage(tab.id, { type: "query_state" });
        } catch {
          try {
            await injectContentScript(tab.id);
            await api.tabs.sendMessage(tab.id, { type: "query_state" });
          } catch {
            // Tab without injectable content script
          }
        }
      }
    }));
  } finally {
    scanInFlight = false;
  }
}

async function focusTab(tabId) {
  if (!tabId) return;
  let tab = null;
  try {
    tab = await api.tabs.get(tabId);
  } catch {}

  try {
    await api.tabs.update(tabId, { active: true });
  } catch {}

  try {
    const check = await api.tabs.get(tabId);
    if (check && !check.active && typeof api.tabs?.highlight === "function" && Number.isInteger(check.index)) {
      await api.tabs.highlight({ windowId: check.windowId, tabs: [check.index] });
    }
    tab = check || tab;
  } catch {}

  if (tab?.windowId && api.windows?.update) {
    try {
      await api.windows.update(tab.windowId, { focused: true });
    } catch {}
  }

  try {
    await api.tabs.sendMessage(tabId, { type: "query_state" });
  } catch {}
}

function applyMainWorldPlayerVolume(action, delta) {
  const host = (location.hostname || "").toLowerCase();
  if (!host.includes("youtube.com")) {
    return { handled: false };
  }

  const isShorts = (location.pathname || "").startsWith("/shorts/");
  const order = isShorts ? ["#shorts-player", "#movie_player"] : ["#movie_player", "#shorts-player"];
  let player = null;
  let fallback = null;
  for (const sel of order) {
    const node = document.querySelector(sel);
    if (!node || typeof node.setVolume !== "function") continue;
    const rect = node.getBoundingClientRect();
    if (rect.width > 0 && rect.height > 0) {
      player = node;
      break;
    }
    if (!fallback) fallback = node;
  }
  player = player || fallback;

  if (!player) {
    return { handled: false };
  }

  const syncSlider = (pct) => {
    const slider = document.querySelector("ytmusic-player-bar #volume-slider");
    if (!slider) return;
    try {
      slider.value = pct;
      slider.dispatchEvent(new Event("change", { bubbles: true }));
      slider.dispatchEvent(new Event("input", { bubbles: true }));
    } catch {}
  };

  try {
    if (action === "set_volume") {
      const pct = Math.max(0, Math.min(100, Math.round(Number(delta) || 0)));
      player.setVolume(pct);
      if (pct > 0 && typeof player.unMute === "function") player.unMute();
      else if (pct === 0 && typeof player.mute === "function") player.mute();
      syncSlider(pct);
      return { handled: true, volume: pct / 100, isMuted: pct === 0 };
    }

    if (action === "adjust_volume") {
      const cur = typeof player.getVolume === "function" ? Number(player.getVolume()) : 100;
      const base = player.isMuted?.() && delta > 0 && cur <= 1 ? 0 : (Number.isFinite(cur) ? cur : 100);
      const pct = Math.max(0, Math.min(100, Math.round(base + (Number(delta) || 0))));
      player.setVolume(pct);
      if (pct > 0 && typeof player.unMute === "function") player.unMute();
      else if (pct === 0 && typeof player.mute === "function") player.mute();
      syncSlider(pct);
      return { handled: true, volume: pct / 100, isMuted: pct === 0 };
    }

    if (action === "toggle_mute") {
      const wasMuted = Boolean(player.isMuted?.());
      if (wasMuted) {
        player.unMute?.();
        let pct = typeof player.getVolume === "function" ? Number(player.getVolume()) : 50;
        if (!Number.isFinite(pct) || pct <= 1) {
          pct = 50;
          player.setVolume(50);
          syncSlider(50);
        }
        return { handled: true, volume: pct / 100, isMuted: false };
      } else {
        player.mute?.();
        const cur = typeof player.getVolume === "function" ? Number(player.getVolume()) : 100;
        return { handled: true, volume: (Number.isFinite(cur) ? cur : 100) / 100, isMuted: true };
      }
    }
  } catch {}

  return { handled: false };
}

async function applyTabVolumeCommand(tabId, action, delta) {
  if (!tabId) return;

  if (api.scripting?.executeScript) {
    try {
      const results = await api.scripting.executeScript({
        target: { tabId },
        world: "MAIN",
        func: applyMainWorldPlayerVolume,
        args: [action, Number(delta) || 0]
      });
      const res = results?.[0]?.result;
      if (res?.handled) {
        const cur = tabStates.get(tabId);
        if (cur) {
          cur.volume = Math.max(0, Math.min(1, Number(res.volume)));
          cur.isMuted = Boolean(res.isMuted);
          scheduleFlush();
        }
        api.tabs.sendMessage(tabId, { type: "query_state" }).catch(() => {});
        return;
      }
    } catch {}
  }

  await forwardCommand(tabId, action, delta);
}

async function sendCmdToFrame(tabId, payload, targetFrameId) {
  const sendOpts = Number.isInteger(targetFrameId) && targetFrameId >= 0 ? { frameId: targetFrameId } : undefined;
  try {
    return sendOpts
      ? await api.tabs.sendMessage(tabId, payload, sendOpts)
      : await api.tabs.sendMessage(tabId, payload);
  } catch {
    try {
      await injectContentScript(tabId);
      return sendOpts
        ? await api.tabs.sendMessage(tabId, payload, sendOpts)
        : await api.tabs.sendMessage(tabId, payload);
    } catch {
      return null;
    }
  }
}

async function forwardCommand(tabId, action, delta) {
  if (!tabId) return;
  const payload = { type: "wmr_cmd", action, delta: delta || 0 };
  const frameId = tabStates.get(tabId)?._frameId;

  if (frameId === -1 && action === "toggle_mute") {
    try {
      const t = await api.tabs.get(tabId);
      await api.tabs.update(tabId, { muted: !t?.mutedInfo?.muted });
    } catch {}
    return;
  }

  if (action === "next" || action === "previous") {
    if (Number.isInteger(frameId) && frameId > 0) {
      const iframeResp = await sendCmdToFrame(tabId, { ...payload, skipRewindFallback: true }, frameId);
      if (iframeResp?.handled) return;

      const topResp = await sendCmdToFrame(tabId, { ...payload, skipRewindFallback: true }, 0);
      if (topResp?.handled) return;

      if (action === "previous") {
        await sendCmdToFrame(tabId, { type: "wmr_cmd", action: "rewind_zero", delta: 0 }, frameId);
      }
      return;
    }

    await sendCmdToFrame(tabId, payload, 0);
    return;
  }

  const resp = await sendCmdToFrame(tabId, payload, frameId);
  if (resp == null && action === "toggle_mute") {
    try {
      const t = await api.tabs.get(tabId);
      await api.tabs.update(tabId, { muted: !t?.mutedInfo?.muted });
    } catch {}
  }
}

function clearConnectTimeout() {
  if (connectTimeout) {
    clearTimeout(connectTimeout);
    connectTimeout = null;
  }
}

function stopHeartbeat() {
  if (heartbeatTimer) {
    clearInterval(heartbeatTimer);
    heartbeatTimer = null;
  }
}

function resolveConnectWaiters(isConnected) {
  if (connectWaiters.length === 0) return;
  const waiters = connectWaiters;
  connectWaiters = [];
  for (const resolve of waiters) {
    try { resolve(Boolean(isConnected)); } catch {}
  }
}

function waitForConnect(timeoutMs = 1500) {
  if (connected) return Promise.resolve(true);
  return new Promise((resolve) => {
    let settled = false;
    const finish = (ok) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      resolve(Boolean(ok));
    };
    const timer = setTimeout(() => finish(connected), timeoutMs);
    connectWaiters.push(finish);
  });
}

async function probeBridgeReady(timeoutMs = 900) {
  const ctrl = new AbortController();
  const timer = setTimeout(() => ctrl.abort(), timeoutMs);
  try {
    await fetch(HEALTH_URL, { method: "GET", cache: "no-store", signal: ctrl.signal });
    return true;
  } catch {
    return false;
  } finally {
    clearTimeout(timer);
  }
}

function teardownSocket(socket) {
  if (ws === socket) {
    ws = null;
    connected = false;
    lastSentTabsSig = null;
    sentIconHosts.clear();
    clearConnectTimeout();
    stopHeartbeat();
  }
  try {
    socket.close();
  } catch {}
}

function openWebSocket() {
  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) {
    return;
  }

  let socket;
  try {
    socket = new WebSocket(WS_URL);
    ws = socket;
  } catch {
    ws = null;
    resolveConnectWaiters(false);
    scheduleReconnect();
    return;
  }

  connectTimeout = setTimeout(() => {
    connectTimeout = null;
    if (ws === socket && socket.readyState === WebSocket.CONNECTING) {
      teardownSocket(socket);
      resolveConnectWaiters(false);
      scheduleReconnect();
    }
  }, 5000);

  socket.onopen = () => {
    if (ws !== socket) return;
    clearConnectTimeout();
    connected = true;
    lastSentTabsSig = null;
    sentIconHosts.clear();
    reconnectDelayMs = 350;
    lastPongAt = Date.now();
    sendWs({ type: "hello", browser: BROWSER_KEY, version: BRIDGE_PROTOCOL_VERSION });
    if (tabStates.size > 0) {
      sendTabsNow(true);
    } else {
      scheduleFlush();
    }
    resolveConnectWaiters(true);
    scanAndInjectTabs();

    stopHeartbeat();
    heartbeatTimer = setInterval(() => {
      if (ws !== socket || socket.readyState !== WebSocket.OPEN || Date.now() - lastPongAt > 25000) {
        teardownSocket(socket);
        scheduleReconnect();
        return;
      }
      sendWs({ type: "ping", browser: BROWSER_KEY, version: BRIDGE_PROTOCOL_VERSION });
    }, 15000);
  };

  socket.onmessage = (event) => {
    if (ws !== socket) return;
    lastPongAt = Date.now();
    let msg;
    try {
      msg = JSON.parse(event.data);
    } catch {
      return;
    }
    if (msg?.type === "cmd") {
      if (msg.action === "focus") {
        focusTab(msg.tabId);
      } else if (msg.action === "set_volume" || msg.action === "adjust_volume" || msg.action === "toggle_mute") {
        applyTabVolumeCommand(msg.tabId, msg.action, msg.delta);
      } else {
        forwardCommand(msg.tabId, msg.action, msg.delta);
      }
    }
  };

  socket.onclose = () => {
    if (ws !== socket) return;
    teardownSocket(socket);
    resolveConnectWaiters(false);
    scheduleReconnect();
  };

  socket.onerror = () => {
    if (ws !== socket) return;
    teardownSocket(socket);
    resolveConnectWaiters(false);
    scheduleReconnect();
  };
}

async function connect(forceImmediate = false) {
  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) {
    return;
  }
  if (connectInFlight && !forceImmediate) {
    return;
  }

  if (reconnectTimer) {
    clearTimeout(reconnectTimer);
    reconnectTimer = null;
  }
  clearConnectTimeout();

  const epoch = ++probeEpoch;
  connectInFlight = true;
  const ready = await probeBridgeReady(forceImmediate ? 1200 : 900);
  if (epoch !== probeEpoch) {
    return;
  }
  connectInFlight = false;

  if (!ready) {
    resolveConnectWaiters(false);
    scheduleReconnect();
    return;
  }

  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) {
    return;
  }
  openWebSocket();
}

function scheduleReconnect() {
  if (reconnectTimer) return;
  const delay = reconnectDelayMs;
  reconnectDelayMs = Math.min(5000, Math.round(reconnectDelayMs * 2));
  reconnectTimer = setTimeout(() => {
    reconnectTimer = null;
    connect();
  }, delay);
}

function sanitizeUrl(rawUrl) {
  if (!rawUrl) return "";
  try {
    const u = new URL(rawUrl);
    return u.origin + u.pathname;
  } catch {
    return "";
  }
}

function normHost(rawUrl) {
  if (!rawUrl) return "";
  try {
    return new URL(rawUrl).hostname.toLowerCase().replace(/^(www|m|mobile)\./, "");
  } catch {
    return "";
  }
}

function getEffectiveMeta(tabId, tabObj) {
  const prev = tabMeta.get(tabId) || { url: "", title: "", siteName: "", favIconUrl: "", audible: false, inlinePreview: false };
  if (tabObj) {
    if (tabObj.url && (tabObj.url.startsWith("http://") || tabObj.url.startsWith("https://"))) {
      const clean = sanitizeUrl(tabObj.url);
      const prevHost = normHost(prev.url);
      const nextHost = normHost(clean);
      if (prevHost && nextHost && prevHost !== nextHost) {
        prev.siteName = "";
        prev.favIconUrl = "";
      }
      prev.url = clean;
    }
    if (tabObj.title) prev.title = tabObj.title;
    if (tabObj.favIconUrl) prev.favIconUrl = tabObj.favIconUrl;
    if (typeof tabObj.audible === "boolean") prev.audible = tabObj.audible;
    tabMeta.set(tabId, prev);
  }
  return prev;
}

function pickWinningFrame(framesMap) {
  if (!framesMap || framesMap.size === 0) return null;
  let best = null;
  let bestScore = -1;
  for (const fr of framesMap.values()) {
    if (!fr || !fr.hasMedia) continue;
    let score = 1;
    if (fr.isPlaying && !fr.isMuted) score += 1000;
    else if (fr.isPlaying) score += 400;
    if (fr.frameId === 0) score += 60;
    if (fr.hasVideo) score += 40;
    if ((fr.duration || 0) >= 120) score += 120;
    if (!best || score > bestScore || (score === bestScore && (fr.updatedAt || 0) > (best.updatedAt || 0))) {
      best = fr;
      bestScore = score;
    }
  }
  return best;
}

async function convertFaviconUrlToPngDataUrl(rawUrl) {
  if (!rawUrl || (!rawUrl.startsWith("data:image/") && !rawUrl.startsWith("http://") && !rawUrl.startsWith("https://"))) {
    return "";
  }
  const resp = await fetch(rawUrl, { cache: "force-cache", credentials: "omit" });
  if (!resp.ok) return "";
  const blob = await resp.blob();
  if (!blob || blob.size === 0 || blob.size > 512 * 1024) return "";

  const bitmap = await createImageBitmap(blob);
  try {
    const size = 48;
    const canvas = new OffscreenCanvas(size, size);
    const ctx = canvas.getContext("2d");
    if (!ctx) return "";
    ctx.clearRect(0, 0, size, size);
    const bw = Math.max(1, bitmap.width);
    const bh = Math.max(1, bitmap.height);
    const pad = 2;
    const avail = size - pad * 2;
    const ratio = Math.min(avail / bw, avail / bh);
    const dw = Math.max(1, Math.round(bw * ratio));
    const dh = Math.max(1, Math.round(bh * ratio));
    const dx = Math.round((size - dw) / 2);
    const dy = Math.round((size - dh) / 2);
    ctx.drawImage(bitmap, dx, dy, dw, dh);

    const pngBlob = await canvas.convertToBlob({ type: "image/png" });
    const ab = await pngBlob.arrayBuffer();
    const bytes = new Uint8Array(ab);
    if (bytes.length === 0 || bytes.length > 49152) return "";
    let bin = "";
    for (let i = 0; i < bytes.length; i++) bin += String.fromCharCode(bytes[i]);
    return "data:image/png;base64," + btoa(bin);
  } finally {
    bitmap.close?.();
  }
}

async function ensureFaviconForTab(tabId, tabUrl, rawFavIconUrl) {
  const host = normHost(tabUrl);
  if (!host || BUILTIN_ICON_HOSTS.test(host) || hostIconCache.has(host) || hostIconPending.has(host)) {
    return;
  }
  if ((hostIconAttempts.get(host) || 0) >= 2) return;

  let iconUrl = rawFavIconUrl || "";
  if (!iconUrl) {
    try {
      const t = await api.tabs.get(tabId);
      iconUrl = t?.favIconUrl || "";
      if (iconUrl) {
        const meta = getEffectiveMeta(tabId, t);
        meta.favIconUrl = iconUrl;
      }
    } catch {}
  }
  if (!iconUrl) return;

  hostIconPending.add(host);
  hostIconAttempts.set(host, (hostIconAttempts.get(host) || 0) + 1);
  try {
    const dataUrl = await convertFaviconUrlToPngDataUrl(iconUrl);
    if (dataUrl) {
      if (hostIconCache.size >= 64) {
        const oldest = hostIconCache.keys().next().value;
        if (oldest) hostIconCache.delete(oldest);
      }
      hostIconCache.set(host, dataUrl);
      let updated = false;
      for (const [id, st] of tabStates.entries()) {
        if (normHost(st.url) === host && st.iconDataUrl !== dataUrl) {
          st.iconDataUrl = dataUrl;
          tabStates.set(id, st);
          updated = true;
        }
      }
      if (updated) scheduleFlush();
    }
  } catch {
  } finally {
    hostIconPending.delete(host);
  }
}

function recomputeTabState(tabId, tabObj) {
  if (tabObj && typeof tabObj.windowId === "number" && tabObj.active === true) {
    activeTabsByWindow.set(tabObj.windowId, tabId);
  }
  const meta = getEffectiveMeta(tabId, tabObj);
  const frames = tabFrames.get(tabId);
  const best = pickWinningFrame(frames);
  const prev = tabStates.get(tabId);
  const prevSig = prev ? tabStateSig(prev) : null;

  if (!best) {
    if (meta.audible && meta.url && !meta.inlinePreview) {
      const host = normHost(meta.url);
      const iconDataUrl = hostIconCache.get(host) || prev?.iconDataUrl || "";
      const winId = tabObj?.windowId || prev?.windowId || 0;
      const nextState = {
        tabId,
        windowId: winId,
        url: meta.url,
        title: tabObj?.title || meta.title || prev?.title || "",
        artist: prev?.artist || "",
        siteName: meta.siteName || prev?.siteName || "",
        iconDataUrl,
        isPlaying: true,
        isPaused: false,
        isMuted: Boolean(tabObj?.mutedInfo?.muted ?? prev?.isMuted),
        isActive: isTabActiveForRouting(tabId, winId),
        volume: prev?.volume ?? 1,
        hasVideo: true,
        hasAudio: true,
        duration: 0,
        currentTime: 0,
        _frameId: -1
      };
      tabStates.set(tabId, nextState);
      ensureFaviconForTab(tabId, meta.url, meta.favIconUrl);
      if (prevSig !== tabStateSig(nextState)) {
        scheduleFlush();
      }
      return;
    }

    if (tabStates.delete(tabId)) {
      scheduleFlush();
    }
    return;
  }

  const finalUrl = sanitizeUrl(tabObj?.url || meta.url || best.url || "");
  if (!finalUrl) return;
  const host = normHost(finalUrl);
  const siteName = meta.siteName || (best.frameId === 0 ? best.siteName : "") || "";
  const title = best.frameId === 0
    ? (best.title || tabObj?.title || meta.title || "")
    : (tabObj?.title || meta.title || best.title || "");
  const iconDataUrl = hostIconCache.get(host) || prev?.iconDataUrl || "";
  const winId = tabObj?.windowId || prev?.windowId || 0;

  const nextState = {
    tabId,
    windowId: winId,
    url: finalUrl,
    title,
    artist: best.artist || "",
    siteName,
    iconDataUrl,
    isPlaying: Boolean(best.isPlaying),
    isPaused: Boolean(best.isPaused),
    isMuted: Boolean(best.isMuted),
    isActive: isTabActiveForRouting(tabId, winId),
    volume: Number.isFinite(Number(best.volume)) ? Math.max(0, Math.min(1, Number(best.volume))) : 1,
    hasVideo: Boolean(best.hasVideo),
    hasAudio: best.hasAudio !== false,
    duration: Number(best.duration) || 0,
    currentTime: Number(best.currentTime) || 0,
    _frameId: best.frameId
  };
  tabStates.set(tabId, nextState);

  ensureFaviconForTab(tabId, finalUrl, meta.favIconUrl);
  if (prevSig !== tabStateSig(nextState)) {
    scheduleFlush();
  }
}

api.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (!msg) return;

  if (msg.type === "page_meta" && sender.tab?.id) {
    ensureConnected();
    const tabId = sender.tab.id;
    const meta = getEffectiveMeta(tabId, sender.tab);
    if (msg.url) {
      const clean = sanitizeUrl(msg.url);
      if (clean) meta.url = clean;
    }
    if (msg.title) meta.title = msg.title;
    if (msg.siteName) meta.siteName = msg.siteName;
    if (sender.tab.favIconUrl) meta.favIconUrl = sender.tab.favIconUrl;
    tabMeta.set(tabId, meta);
    if (tabStates.has(tabId)) {
      recomputeTabState(tabId, sender.tab);
    }
    sendResponse({ ok: true });
    return true;
  }

  if (msg.type === "media_state" && sender.tab?.id) {
    const st = msg.state;
    ensureConnected(Boolean(st && st.hasMedia && st.isPlaying));
    const tabId = sender.tab.id;
    const frameId = typeof sender.frameId === "number" ? sender.frameId : 0;
    getEffectiveMeta(tabId, sender.tab);

    let frames = tabFrames.get(tabId);
    if (!frames) {
      frames = new Map();
      tabFrames.set(tabId, frames);
    }

    if (st && st.hasMedia) {
      const meta = tabMeta.get(tabId);
      if (meta) {
        meta.inlinePreview = false;
        if (frameId === 0 && st.siteName) meta.siteName = st.siteName;
      }
      frames.set(frameId, {
        ...st,
        frameId,
        updatedAt: Date.now()
      });
      recomputeTabState(tabId, sender.tab);
      if (frameId > 0 && meta && !meta.siteName) {
        api.tabs.sendMessage(tabId, { type: "query_state", needMeta: true }, { frameId: 0 }).catch(() => {});
      }
    } else if (frames.has(frameId) && st?.keepSticky) {
      const existing = frames.get(frameId);
      existing.isPlaying = false;
      existing.isPaused = true;
      existing.updatedAt = Date.now();
      frames.set(frameId, existing);
      recomputeTabState(tabId, sender.tab);
    } else {
      const meta = tabMeta.get(tabId);
      const nextPreview = Boolean(st?.isInlinePreview);
      const previewChanged = Boolean(meta && meta.inlinePreview !== nextPreview);
      if (meta) meta.inlinePreview = nextPreview;
      const deleted = frames.delete(frameId);
      if (frames.size === 0) tabFrames.delete(tabId);
      if (deleted || tabStates.has(tabId) || previewChanged) {
        recomputeTabState(tabId, sender.tab);
      }
    }
    sendResponse({ ok: true });
    return true;
  }

  if (msg.type === "popup_get_status") {
    sendResponse({
      connected,
      browser: BROWSER_KEY,
      tabs: Array.from(tabStates.values(), serializeTabState)
    });
    return true;
  }

  if (msg.type === "popup_reconnect") {
    if (reconnectTimer) {
      clearTimeout(reconnectTimer);
      reconnectTimer = null;
    }
    if (ws) {
      teardownSocket(ws);
    } else {
      clearConnectTimeout();
      stopHeartbeat();
      connected = false;
    }
    reconnectDelayMs = 350;
    connect(true);
    scanAndInjectTabs();
    waitForConnect(1500)
      .then(() => {
        try {
          sendResponse({
            ok: true,
            connected,
            browser: BROWSER_KEY,
            tabs: Array.from(tabStates.values(), serializeTabState)
          });
        } catch {}
      })
      .catch(() => {
        try { sendResponse({ ok: false, connected, browser: BROWSER_KEY, tabs: [] }); } catch {}
      });
    return true;
  }
});

api.tabs.onActivated?.addListener((activeInfo) => {
  ensureConnected();
  if (activeInfo && typeof activeInfo.tabId === "number") {
    if (typeof activeInfo.windowId === "number") {
      activeTabsByWindow.set(activeInfo.windowId, activeInfo.tabId);
      if (activeInfo.windowId > 0) {
        lastFocusedWindowId = activeInfo.windowId;
      }
    }
    syncTrackedActiveFlags();
  }
});

api.windows?.onFocusChanged?.addListener((winId) => {
  if (winId > 0) {
    ensureConnected();
    if (winId !== lastFocusedWindowId) {
      lastFocusedWindowId = winId;
      syncTrackedActiveFlags();
    }
  }
});

api.tabs.onRemoved.addListener((tabId) => {
  if (removeTabTracking(tabId)) {
    scheduleFlush();
  }
});

api.tabs.onUpdated.addListener((tabId, changeInfo, tab) => {
  if (changeInfo.discarded !== true &&
      !changeInfo.url &&
      !changeInfo.favIconUrl &&
      !changeInfo.title &&
      changeInfo.status !== "complete" &&
      typeof changeInfo.audible !== "boolean") {
    return;
  }

  if (changeInfo.discarded === true) {
    if (removeTabTracking(tabId)) {
      scheduleFlush();
    }
    return;
  }

  const isTracked = tabStates.has(tabId) || tabFrames.has(tabId) || tabMeta.has(tabId);
  if (!isTracked && changeInfo.audible !== true) {
    return;
  }

  ensureConnected(changeInfo.audible === true);

  if (changeInfo.url) {
    const newUrl = changeInfo.url;
    if (!newUrl.startsWith("http://") && !newUrl.startsWith("https://")) {
      if (removeTabTracking(tabId)) {
        scheduleFlush();
      }
      return;
    }

    const cur = tabStates.get(tabId);
    const oldHost = normHost(cur?.url || tabMeta.get(tabId)?.url);
    const newHost = normHost(newUrl);
    if (oldHost && newHost && oldHost !== newHost) {
      if (removeTabTracking(tabId)) {
        scheduleFlush();
      }
    } else if (isTracked) {
      getEffectiveMeta(tabId, tab);
      api.tabs.sendMessage(tabId, { type: "query_state" }).catch(() => {});
    }
  }

  const tabUrl = tab?.url || "";
  const isHttp = tabUrl.startsWith("http://") || tabUrl.startsWith("https://");

  if (isTracked && isHttp && (changeInfo.favIconUrl || changeInfo.title)) {
    getEffectiveMeta(tabId, tab);
    if (tabStates.has(tabId)) {
      const host = normHost(tabUrl);
      const skipFaviconOnly = !changeInfo.title && (BUILTIN_ICON_HOSTS.test(host) || hostIconCache.has(host));
      if (!skipFaviconOnly) {
        recomputeTabState(tabId, tab);
      }
    }
  }

  if (isTracked && changeInfo.status === "complete" && isHttp) {
    getEffectiveMeta(tabId, tab);
    if (tabStates.has(tabId)) {
      recomputeTabState(tabId, tab);
      const frames = tabFrames.get(tabId);
      let recentlyReported = false;
      if (frames) {
        const now = Date.now();
        for (const fr of frames.values()) {
          if (now - (fr.updatedAt || 0) < 250) {
            recentlyReported = true;
            break;
          }
        }
      }
      if (!recentlyReported) {
        api.tabs.sendMessage(tabId, { type: "query_state" }).catch(() => {});
      }
    }
  }

  if (typeof changeInfo.audible === "boolean" && isHttp) {
    const meta = getEffectiveMeta(tabId, tab);
    meta.audible = changeInfo.audible;
    recomputeTabState(tabId, tab);

    if (changeInfo.audible === true) {
      api.tabs.sendMessage(tabId, { type: "query_state", needMeta: true }).catch(() => {
        injectContentScript(tabId)
          .then(() => api.tabs.sendMessage(tabId, { type: "query_state", needMeta: true }))
          .catch(() => {});
      });
    }
  }
});

api.runtime.onInstalled.addListener(() => {
  connect();
  scanAndInjectTabs(true);
});

api.runtime.onStartup?.addListener(() => {
  connect();
  scanAndInjectTabs();
});

if (api.alarms) {
  api.alarms.create("wmr_keepalive", { periodInMinutes: 0.5 });
  api.alarms.onAlarm.addListener((alarm) => {
    if (alarm.name === "wmr_keepalive") {
      pruneClosedTabs();
      if (!ws || (ws.readyState !== WebSocket.OPEN && ws.readyState !== WebSocket.CONNECTING)) {
        ensureConnected();
      } else if (ws.readyState === WebSocket.OPEN) {
        if (Date.now() - lastPongAt > 26000) {
          teardownSocket(ws);
          connect();
        } else {
          sendWs({ type: "ping", browser: BROWSER_KEY, version: BRIDGE_PROTOCOL_VERSION });
        }
      }
    }
  });
}

connect();
