(() => {
  const WMR_VERSION = 8;
  if (window.__wmrVersion === WMR_VERSION) return;
  try { window.__wmrCleanup?.(); } catch {}
  window.__wmrVersion = WMR_VERSION;

  const api = globalThis.browser ?? globalThis.chrome;
  const IS_TOP_FRAME = window === window.top;
  const FEED_HOSTS = /(^|\.)(x\.com|twitter\.com|instagram\.com|tiktok\.com|reddit\.com|facebook\.com)$/i;
  const GENERIC_SITE_WORDS = new Set(["home", "index", "video", "player", "watch", "embed", "live", "anasayfa", "ana sayfa"]);
  const SECOND_LEVEL_TLDS = new Set(["com.tr", "org.tr", "net.tr", "co.uk", "org.uk", "com.br", "co.jp", "com.au", "co.kr", "com.cn"]);

  const PLAY_PAUSE_SELECTORS = [
    "#play-pause-button",
    ".ytp-play-button",
    "[data-testid='control-button-playpause']",
    ".playControl",
    "[data-a-target='player-play-pause-button']",
    "[data-testid='playButton']",
    "button[aria-label*='Play']",
    "button[aria-label*='Pause']",
    "button[aria-label*='Oynat']",
    "button[aria-label*='Duraklat']"
  ];

  const NEXT_SELECTORS = [
    ".next-button.ytmusic-player-bar",
    "ytmusic-player-bar tp-yt-paper-icon-button.next-button",
    ".ytp-next-button",
    "[data-testid='control-button-skip-forward']",
    ".skipControl__next",
    "[data-uia='control-next']",
    "[data-uia='next-episode-seamless-button']",
    "[data-testid='vilos-next_episode_button']",
    ".vjs-next-button",
    ".jw-icon-next",
    "a[rel='next']"
  ];

  const PREV_SELECTORS = [
    ".previous-button.ytmusic-player-bar",
    "ytmusic-player-bar tp-yt-paper-icon-button.previous-button",
    ".ytp-prev-button",
    "[data-testid='control-button-skip-back']",
    ".skipControl__previous",
    "[data-uia='control-prev']",
    "[data-testid='vilos-prev_episode_button']",
    ".vjs-previous-button",
    ".jw-icon-prev",
    "a[rel='prev']"
  ];

  let lastActiveEl = null;
  let lastMediaSnapshot = null;
  let hadMediaOnHost = "";
  let hadMediaInFrame = false;
  let missingSince = 0;
  let lastSerialized = "";
  let lastPageMetaSig = "";
  let lastSiteNameKey = "";
  let lastSiteNameVal = "";
  let watcherId = 0;
  let watcherIntervalMs = 0;
  let lastShadowScanTs = 0;
  let debounceTimer = 0;
  let playbackCmdSeq = 0;
  let pauseFallbackTimer = 0;
  let postCmdReportTimer = 0;
  let titleObs = null;

  function normalizedHost(rawHost = location.hostname) {
    return (rawHost || "").toLowerCase().replace(/^(www|m|mobile)\./, "");
  }

  function isFeedSite() {
    return FEED_HOSTS.test(location.hostname || "");
  }

  function isExplicitMediaPath() {
    const p = (location.pathname || "").toLowerCase();
    return p.includes("/status/") || p.includes("/video/") || p.includes("/reel/") || p.includes("/reels/");
  }

  function isDedicatedWatchUrl() {
    const h = normalizedHost();
    const p = (location.pathname || "").toLowerCase();
    if (h === "music.youtube.com" || h === "open.spotify.com" || h === "soundcloud.com" || h === "netflix.com") {
      return true;
    }
    if (h.includes("youtube.com") && (p.startsWith("/watch") || p.startsWith("/shorts/") || p.startsWith("/live/"))) {
      return true;
    }
    if ((h === "x.com" || h === "twitter.com") && (p.includes("/status/") || p.startsWith("/i/spaces"))) {
      return true;
    }
    if ((h === "twitch.tv" || h === "kick.com") && p.length > 1) {
      return true;
    }
    return false;
  }

  function collectFromShadowHosts(hosts, out) {
    for (const host of hosts) {
      if (host?.shadowRoot) {
        const inner = host.shadowRoot.querySelectorAll("video, audio");
        for (const el of inner) out.push(el);
      }
    }
  }

  function collectMediaElements(forceShadowScan = false) {
    const out = [];
    const direct = document.querySelectorAll("video, audio");
    for (const el of direct) {
      out.push(el);
    }
    if (out.length > 0) return out;

    const knownHosts = document.querySelectorAll("shreddit-player, shreddit-player-2, reddit-pdp-media, ytmusic-player");
    collectFromShadowHosts(knownHosts, out);
    if (out.length > 0) return out;

    if (!forceShadowScan && document.hidden) {
      return out;
    }

    const now = Date.now();
    if (!forceShadowScan && now - lastShadowScanTs < 6000) {
      return out;
    }
    lastShadowScanTs = now;

    const queue = [document];
    let visited = 0;
    while (queue.length > 0 && visited < 1500 && out.length === 0) {
      const root = queue.shift();
      let walker;
      try {
        walker = document.createTreeWalker(root, NodeFilter.SHOW_ELEMENT);
      } catch {
        continue;
      }
      let host = walker.nextNode();
      while (host && visited < 1500) {
        visited++;
        if (host.shadowRoot) {
          const inner = host.shadowRoot.querySelectorAll("video, audio");
          for (const el of inner) out.push(el);
          if (out.length === 0) queue.push(host.shadowRoot);
        }
        host = walker.nextNode();
      }
    }
    return out;
  }

  function isYouTubeInlinePreview(el) {
    if (!el || el.tagName !== "VIDEO") return false;
    const host = normalizedHost();
    if (!host.includes("youtube.com") || host === "music.youtube.com") return false;
    if (el.closest("ytd-video-preview, #video-preview, #inline-preview-player, .ytp-inline-preview-ui, ytd-thumbnail-overlay-inline-playback-renderer")) {
      return true;
    }
    if (!isDedicatedWatchUrl() && !el.closest("ytd-miniplayer[active]") && (el.muted || el.volume === 0)) {
      return true;
    }
    return false;
  }

  function hasActiveYouTubeInlinePreview() {
    const host = normalizedHost();
    if (!host.includes("youtube.com") || host === "music.youtube.com" || isDedicatedWatchUrl()) return false;
    const vids = document.querySelectorAll("ytd-video-preview video, #video-preview video, #inline-preview-player video");
    for (const v of vids) {
      if (!v.paused && !v.ended) return true;
    }
    return false;
  }

  function isValidMediaElement(el) {
    if (!el || !el.isConnected) return false;
    if (isYouTubeInlinePreview(el)) return false;
    const hasSrc = Boolean(el.currentSrc || el.src || el.srcObject);
    const dur = Number.isFinite(el.duration) ? el.duration : 0;
    if (!(hasSrc && (el.readyState > 0 || dur > 0 || !el.paused))) return false;

    if (el.ended && el.paused && !isDedicatedWatchUrl()) return false;

    if (!IS_TOP_FRAME && el.tagName === "VIDEO" && (el.paused || el.muted || el.volume === 0) &&
        !document.hidden && el !== lastActiveEl) {
      const rect = el.getBoundingClientRect();
      if (rect.width < 80 || rect.height < 60) return false;
    }

    const host = normalizedHost();
    if (host.includes("youtube.com") && host !== "music.youtube.com" && !isDedicatedWatchUrl() && el.paused) {
      if (el.closest("[hidden]")) return false;
      const miniplayer = el.closest("ytd-miniplayer");
      if (miniplayer && !document.querySelector("ytd-miniplayer[active]")) return false;
      if (!document.hidden) {
        const rect = el.getBoundingClientRect();
        if (rect.width < 2 || rect.height < 2) return false;
      }
      if (el !== lastActiveEl || (lastMediaSnapshot && lastMediaSnapshot.url !== sanitizeUrl())) {
        return false;
      }
    }

    return true;
  }

  function pickPrimaryMediaElement(forceShadowScan = false) {
    const candidates = collectMediaElements(forceShadowScan).filter(isValidMediaElement);
    if (candidates.length === 0) return null;

    const feedSite = isFeedSite();
    const stickyHost = hadMediaOnHost === normalizedHost() || isExplicitMediaPath();
    if (candidates.length === 1) {
      const only = candidates[0];
      const muted = only.muted || only.volume === 0;
      if (feedSite && muted && only !== lastActiveEl && !stickyHost) {
        return null;
      }
      return only;
    }

    let best = null;
    let bestScore = -1;

    for (const el of candidates) {
      const playing = !el.paused && !el.ended;
      const muted = el.muted || el.volume === 0;

      if (feedSite && muted && el !== lastActiveEl && !stickyHost) {
        continue;
      }

      let score = 1;
      if (playing && !muted) score += 1000;
      if (el === lastActiveEl) score += 500;
      if (playing) score += 200;

      if (el.tagName === "VIDEO") {
        if (el.classList.contains("html5-main-video") || el.closest("ytd-reel-video-renderer[is-active]")) {
          score += 150;
        }
        if (!document.hidden) {
          const rect = el.getBoundingClientRect();
          const area = Math.max(0, Math.min(rect.width * rect.height, 2_000_000));
          score += Math.floor(area / 10000);
        }
      } else {
        score += 50;
      }

      if (score > bestScore) {
        bestScore = score;
        best = el;
      }
    }

    return best;
  }

  function getYouTubePlayer(targetEl = null) {
    const host = (location.hostname || "").toLowerCase();
    if (!host.includes("youtube.com")) return null;

    const isShorts = (location.pathname || "").startsWith("/shorts/");
    const order = isShorts ? ["#shorts-player", "#movie_player"] : ["#movie_player", "#shorts-player"];
    let fallback = null;
    for (const sel of order) {
      const node = document.querySelector(sel);
      if (!node) continue;
      if (targetEl && !node.contains(targetEl)) continue;
      const player = node.wrappedJSObject || node;
      if (!player || typeof player.setVolume !== "function") continue;
      if (targetEl) {
        return player;
      }
      const rect = node.getBoundingClientRect();
      if (rect.width > 0 && rect.height > 0) {
        return player;
      }
      if (!fallback) fallback = player;
    }
    return fallback;
  }

  function syncYouTubeMusicSlider(pct) {
    const slider = document.querySelector("ytmusic-player-bar #volume-slider");
    if (!slider) return;
    const unwrapped = slider.wrappedJSObject || slider;
    try {
      unwrapped.value = pct;
      unwrapped.dispatchEvent(new Event("change", { bubbles: true }));
      unwrapped.dispatchEvent(new Event("input", { bubbles: true }));
    } catch {}
  }

  function readPlayerVolumeState(el) {
    const ytPlayer = getYouTubePlayer(el);
    if (ytPlayer) {
      try {
        if (typeof ytPlayer.getVolume === "function" && typeof ytPlayer.isMuted === "function") {
          const rawVol = Number(ytPlayer.getVolume());
          const ytMuted = Boolean(ytPlayer.isMuted());
          if (Number.isFinite(rawVol)) {
            const norm = Math.max(0, Math.min(1, rawVol / 100));
            return { volume: norm, isMuted: ytMuted || norm === 0 };
          }
        }
      } catch {}
    }

    const host = normalizedHost();
    if (host === "music.youtube.com") {
      const sliderNode = document.querySelector("ytmusic-player-bar #volume-slider");
      if (sliderNode) {
        const rawNow = Number(sliderNode.getAttribute("aria-valuenow"));
        if (Number.isFinite(rawNow)) {
          const norm = Math.max(0, Math.min(1, rawNow / 100));
          return { volume: norm, isMuted: Boolean(el.muted || norm === 0) };
        }
      }
    } else if (host.includes("youtube.com")) {
      const sliderNode = el.closest?.(".html5-video-player")?.querySelector(".ytp-volume-panel");
      if (sliderNode) {
        const rawNow = Number(sliderNode.getAttribute("aria-valuenow"));
        if (Number.isFinite(rawNow)) {
          const norm = Math.max(0, Math.min(1, rawNow / 100));
          return { volume: norm, isMuted: Boolean(el.muted || norm === 0) };
        }
      }
    }

    const volume = Number.isFinite(el.volume) ? Math.max(0, Math.min(1, el.volume)) : 1;
    const isMuted = Boolean(el.muted || volume === 0);
    return { volume, isMuted };
  }

  function applyYouTubeVolume(action, delta) {
    const ytPlayer = getYouTubePlayer();
    if (!ytPlayer) return false;

    try {
      if (action === "set_volume" && Number.isFinite(Number(delta))) {
        const pct = Math.max(0, Math.min(100, Math.round(Number(delta))));
        ytPlayer.setVolume(pct);
        if (pct > 0 && typeof ytPlayer.unMute === "function") ytPlayer.unMute();
        else if (pct === 0 && typeof ytPlayer.mute === "function") ytPlayer.mute();
        syncYouTubeMusicSlider(pct);
        return true;
      }

      if (action === "adjust_volume" && Number.isFinite(Number(delta))) {
        const cur = typeof ytPlayer.getVolume === "function" ? Number(ytPlayer.getVolume()) : 100;
        const base = ytPlayer.isMuted?.() && delta > 0 && cur <= 1 ? 0 : (Number.isFinite(cur) ? cur : 100);
        const pct = Math.max(0, Math.min(100, Math.round(base + Number(delta))));
        ytPlayer.setVolume(pct);
        if (pct > 0 && typeof ytPlayer.unMute === "function") ytPlayer.unMute();
        else if (pct === 0 && typeof ytPlayer.mute === "function") ytPlayer.mute();
        syncYouTubeMusicSlider(pct);
        return true;
      }

      if (action === "toggle_mute") {
        const muted = Boolean(ytPlayer.isMuted?.());
        if (muted) {
          ytPlayer.unMute?.();
          const cur = typeof ytPlayer.getVolume === "function" ? Number(ytPlayer.getVolume()) : 50;
          if (!Number.isFinite(cur) || cur <= 1) {
            ytPlayer.setVolume(50);
            syncYouTubeMusicSlider(50);
          }
        } else {
          ytPlayer.mute?.();
        }
        return true;
      }
    } catch {}

    return false;
  }

  function applyHtml5Volume(primaryEl, action, delta) {
    const targets = [];
    if (primaryEl) targets.push(primaryEl);
    for (const candidate of collectMediaElements()) {
      if (candidate !== primaryEl && isValidMediaElement(candidate) && (!candidate.paused || candidate === lastActiveEl)) {
        targets.push(candidate);
      }
    }

    for (const el of targets) {
      if (action === "set_volume" && Number.isFinite(Number(delta))) {
        const vol = Math.max(0, Math.min(1, Number(delta) / 100));
        el.volume = vol;
        if (vol > 0 && el.muted) el.muted = false;
      } else if (action === "adjust_volume" && Number.isFinite(Number(delta))) {
        const cur = Number.isFinite(el.volume) ? el.volume : 1;
        const vol = Math.max(0, Math.min(1, cur + Number(delta) / 100));
        el.volume = vol;
        if (vol > 0 && el.muted) el.muted = false;
      } else if (action === "toggle_mute") {
        const nextMuted = !el.muted;
        el.muted = nextMuted;
        if (!nextMuted && el.volume === 0) el.volume = 0.5;
      }
      try {
        el.dispatchEvent(new Event("volumechange", { bubbles: true }));
      } catch {}
    }

    if (targets.length === 0 && lastMediaSnapshot) {
      if (action === "set_volume" && Number.isFinite(Number(delta))) {
        const vol = Math.max(0, Math.min(1, Number(delta) / 100));
        lastMediaSnapshot.volume = vol;
        lastMediaSnapshot.isMuted = vol === 0;
      } else if (action === "toggle_mute") {
        lastMediaSnapshot.isMuted = !lastMediaSnapshot.isMuted;
      }
    }
  }

  function textOf(selector) {
    const el = document.querySelector(selector);
    const txt = el?.textContent?.trim();
    return txt || "";
  }

  function cleanDocTitle() {
    return (document.title || "").replace(/^\(\d+\+?\)\s*/, "").trim();
  }

  function extractSiteName() {
    if (!IS_TOP_FRAME) return "";

    const rawTitle = cleanDocTitle();
    const cacheKey = `${location.hostname}|${location.pathname}|${rawTitle}`;
    if (cacheKey === lastSiteNameKey) {
      return lastSiteNameVal;
    }

    let resolved = "";
    const metaSelectors = [
      "meta[property='og:site_name']",
      "meta[name='og:site_name']",
      "meta[name='application-name']",
      "meta[name='apple-mobile-web-app-title']"
    ];
    for (const sel of metaSelectors) {
      const val = document.querySelector(sel)?.getAttribute("content")?.trim() || "";
      if (val.length >= 2 && val.length <= 28 && !val.includes("://") && !GENERIC_SITE_WORDS.has(val.toLowerCase())) {
        resolved = val;
        break;
      }
    }

    if (!resolved && rawTitle) {
      const host = normalizedHost();
      const parts = host.split(".").filter(Boolean);
      if (parts.length > 0) {
        const lastTwo = parts.length >= 2 ? `${parts[parts.length - 2]}.${parts[parts.length - 1]}` : "";
        let label = parts[0];
        let joined = parts.length >= 2 ? `${parts[parts.length - 2]}${parts[parts.length - 1]}` : parts[0];
        if (parts.length >= 3 && SECOND_LEVEL_TLDS.has(lastTwo)) {
          label = parts[parts.length - 3];
          joined = label;
        } else if (parts.length >= 2) {
          label = parts[parts.length - 2];
        }

        const labelNorm = label.toLowerCase().replace(/[^a-z0-9]/g, "");
        const joinedNorm = joined.toLowerCase().replace(/[^a-z0-9]/g, "");
        const segs = rawTitle.split(/\s+(?:\||-|—|–|·|•|:)\s+/).map((s) => s.trim()).filter(Boolean);
        if (segs.length >= 2) {
          const candidates = [segs[segs.length - 1], segs[0]];
          for (const seg of candidates) {
            if (seg.length < 2 || seg.length > 28 || GENERIC_SITE_WORDS.has(seg.toLowerCase())) continue;
            const segNorm = seg.toLowerCase().replace(/[^a-z0-9]/g, "");
            if (!segNorm) continue;
            if (segNorm === labelNorm || segNorm === joinedNorm) {
              resolved = seg;
              break;
            }
            if (labelNorm.length >= 4 &&
                (segNorm.startsWith(labelNorm) || labelNorm.startsWith(segNorm)) &&
                Math.abs(segNorm.length - labelNorm.length) <= 4) {
              resolved = seg;
              break;
            }
          }
        }
      }
    }

    lastSiteNameKey = cacheKey;
    lastSiteNameVal = resolved;
    return resolved;
  }

  function extractMetadata() {
    const host = (location.hostname || "").toLowerCase();
    let title = "";
    let artist = "";

    if (host.includes("music.youtube.com")) {
      title = textOf("ytmusic-player-bar .title");
      artist = textOf("ytmusic-player-bar .byline");
    } else if (host.includes("youtube.com")) {
      title =
        textOf("ytd-reel-video-renderer[is-active] h2.title") ||
        textOf("h1.ytd-watch-metadata yt-formatted-string") ||
        textOf("#title h1 yt-formatted-string");
      artist =
        textOf("ytd-reel-video-renderer[is-active] ytd-channel-name a") ||
        textOf("#owner #channel-name a");
    } else if (host.includes("open.spotify.com")) {
      title = textOf("[data-testid='context-item-info-title']");
      artist = textOf("[data-testid='context-item-info-subtitles']");
    } else if (host.includes("soundcloud.com")) {
      title = textOf(".playbackSoundBadge__titleLink span:last-child") || textOf(".playbackSoundBadge__titleLink");
      artist = textOf(".playbackSoundBadge__lightLink");
    }

    try {
      const msMeta = navigator.mediaSession?.metadata;
      if (msMeta) {
        if (!title && msMeta.title) title = msMeta.title.trim();
        if (!artist && msMeta.artist) artist = msMeta.artist.trim();
      }
    } catch {}

    if (!title) {
      title = cleanDocTitle();
    }

    return { title, artist };
  }

  function sanitizeUrl() {
    try {
      const u = new URL(location.href);
      return u.origin + u.pathname;
    } catch {
      return "";
    }
  }

  function buildState() {
    const el = pickPrimaryMediaElement();
    const cleanUrl = sanitizeUrl();
    const host = normalizedHost();

    if (!el) {
      if (hasActiveYouTubeInlinePreview()) {
        lastMediaSnapshot = null;
        hadMediaOnHost = "";
        missingSince = 0;
        return { hasMedia: false, isInlinePreview: true, isIframe: !IS_TOP_FRAME, url: cleanUrl };
      }
      if (lastMediaSnapshot && lastMediaSnapshot.host === host) {
        const now = Date.now();
        if (!missingSince) missingSince = now;
        if (lastMediaSnapshot.url === cleanUrl && now - missingSince < 1500) {
          return {
            ...lastMediaSnapshot,
            hasMedia: true,
            url: cleanUrl,
            title: lastMediaSnapshot.title || cleanDocTitle(),
            isPlaying: false,
            isPaused: true,
            keepSticky: true
          };
        }
        lastMediaSnapshot = null;
        hadMediaOnHost = "";
        missingSince = 0;
      }
      return { hasMedia: false, isIframe: !IS_TOP_FRAME, url: cleanUrl };
    }

    missingSince = 0;
    hadMediaOnHost = host;
    const { title, artist } = extractMetadata();
    const isPlaying = !el.paused && !el.ended;
    const { volume, isMuted } = readPlayerVolumeState(el);
    const hasVideo = el.tagName === "VIDEO";
    const duration = Number.isFinite(el.duration) ? el.duration : 0;
    const currentTime = Number.isFinite(el.currentTime) ? el.currentTime : 0;

    const state = {
      hasMedia: true,
      isIframe: !IS_TOP_FRAME,
      url: cleanUrl,
      title,
      artist,
      siteName: IS_TOP_FRAME ? extractSiteName() : "",
      isPlaying,
      isPaused: !isPlaying,
      isMuted,
      volume,
      hasVideo,
      hasAudio: true,
      duration,
      currentTime
    };

    lastMediaSnapshot = { ...state, host };
    return state;
  }

  function reportPageMeta(force = false) {
    if (!IS_TOP_FRAME) return;
    const url = sanitizeUrl();
    const title = cleanDocTitle();
    const siteName = extractSiteName();
    const metaSig = `${url}|${title}|${siteName}`;
    if (!force && metaSig === lastPageMetaSig) return;
    lastPageMetaSig = metaSig;
    try {
      const res = api.runtime.sendMessage({ type: "page_meta", url, title, siteName });
      if (res && typeof res.catch === "function") res.catch(() => {});
    } catch {}
  }

  function reportState(force = false, needMeta = false) {
    if (window.__wmrVersion !== WMR_VERSION) return;
    const state = buildState();
    if (IS_TOP_FRAME && (needMeta || state.hasMedia || hadMediaInFrame)) {
      reportPageMeta(force || needMeta);
    }

    if (!IS_TOP_FRAME && !state.hasMedia) {
      if (hadMediaInFrame) {
        hadMediaInFrame = false;
        lastSerialized = "";
        try {
          const res = api.runtime.sendMessage({ type: "media_state", state });
          if (res && typeof res.catch === "function") res.catch(() => {});
        } catch {}
      }
      ensureWatcher(false, false);
      return;
    }

    const signature = `${state.hasMedia ? 1 : 0}|${state.isInlinePreview ? 1 : 0}|${state.url || ""}|${state.title || ""}|${state.artist || ""}|${state.siteName || ""}|${state.isPlaying ? 1 : 0}|${state.isMuted ? 1 : 0}|${Math.round((state.volume ?? 1) * 100)}|${state.hasVideo ? 1 : 0}`;

    if (IS_TOP_FRAME && !state.hasMedia && !state.isInlinePreview && !hadMediaInFrame) {
      lastSerialized = signature;
      ensureWatcher(false, false);
      return;
    }

    if (state.hasMedia) {
      hadMediaInFrame = true;
    } else if (hadMediaInFrame) {
      hadMediaInFrame = false;
    }

    if (force || signature !== lastSerialized) {
      lastSerialized = signature;
      try {
        const res = api.runtime.sendMessage({ type: "media_state", state });
        if (res && typeof res.catch === "function") res.catch(() => {});
      } catch {}
    }

    ensureWatcher(state.hasMedia, state.isPlaying);
  }

  function scheduleReport(force = false) {
    if (debounceTimer) clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => reportState(force), 60);
  }

  function ensureWatcher(active, isPlaying = true) {
    if (!active) {
      if (watcherId) {
        clearInterval(watcherId);
        watcherId = 0;
        watcherIntervalMs = 0;
      }
      return;
    }

    const desiredMs = (document.hidden || !isPlaying) ? 5000 : 2000;
    if (watcherId && watcherIntervalMs === desiredMs) return;
    if (watcherId) clearInterval(watcherId);
    watcherIntervalMs = desiredMs;
    watcherId = setInterval(() => reportState(false), desiredMs);
  }

  function isSelectorButtonUsable(btn) {
    if (!btn || btn.disabled || btn.getAttribute?.("aria-disabled") === "true") return false;
    try {
      if (getComputedStyle(btn).display === "none") return false;
    } catch {}
    return true;
  }

  function isClickableVisible(btn) {
    if (!isSelectorButtonUsable(btn)) return false;
    try {
      const st = getComputedStyle(btn);
      if (st.visibility === "hidden") return false;
    } catch {}
    return true;
  }

  function clickFirst(selectors) {
    for (const sel of selectors) {
      let matches;
      try { matches = document.querySelectorAll(sel); } catch { continue; }
      for (const btn of matches) {
        if (isSelectorButtonUsable(btn)) {
          btn.click();
          return true;
        }
      }
    }
    return false;
  }

  function normalizeNavText(raw) {
    return String(raw || "")
      .replace(/İ/g, "i").replace(/I/g, "i").replace(/ı/g, "i")
      .replace(/[Öö]/g, "o").replace(/[Üü]/g, "u")
      .replace(/[Şş]/g, "s").replace(/[Çç]/g, "c").replace(/[Ğğ]/g, "g")
      .toLowerCase()
      .replace(/\u0307/g, "")
      .replace(/\s+/g, " ")
      .trim();
  }

  function stripNavDecorations(norm) {
    if (!norm) return "";
    return norm
      .replace(/\s*(?:\([^)]{1,12}\)|\[[^\]]{1,12}\])$/, "")
      .replace(/^[\s><›‹»«→←|•\-–—]+|[\s><›‹»«→←|•\-–—]+$/g, "")
      .trim();
  }

  function extractCurrentEpisodeNumber() {
    const t = normalizeNavText(document.title || "");
    let m;
    const sbRe = /(?:^|[^a-z0-9])s(\d{1,3})[\s._-]*[be](\d{1,4})(?=$|[^a-z0-9])/g;
    let found = 0;
    while ((m = sbRe.exec(t)) !== null) {
      const n = parseInt(m[2], 10);
      if (n > 0) found = n;
    }
    if (found > 0) return found;

    const bolumRe = /(?:(?:^|[^a-z0-9])(\d{1,4})\s*\.\s*bolum(?=$|[^a-z0-9])|(?:^|[^a-z0-9])(?:bolum|episode|ep\.?)\s*[:#-]?\s*(\d{1,4})(?=$|[^a-z0-9]))/g;
    while ((m = bolumRe.exec(t)) !== null) {
      const n = parseInt(m[1] || m[2], 10);
      if (n > 0) found = n;
    }
    if (found > 0) return found;

    const p = normalizeNavText(location.pathname || "");
    const urlRe = /(?:\/|-)(?:s\d{1,3}[be](\d{1,4})|(\d{1,4})-bolum|bolum-(\d{1,4})|episode-(\d{1,4})|ep-(\d{1,4}))(?=$|\/|-)/g;
    while ((m = urlRe.exec(p)) !== null) {
      const n = parseInt(m[1] || m[2] || m[3] || m[4] || m[5], 10);
      if (n > 0) found = n;
    }
    return found;
  }

  function classifyEpisodeItemText(normText, ep) {
    if (!normText || ep <= 0) return 0;
    const s = String(ep);
    if (normText === s) return 1;
    if (
      normText.startsWith(`${s}. bolum`) ||
      normText.startsWith(`${s}.bolum`) ||
      new RegExp(`^(?:bolum|episode|ep\\.?)\\s*${s}(?:$|[^0-9])`).test(normText)
    ) {
      return 3;
    }
    if (new RegExp(`^${s}\\s*[-–—:]\\s+\\S`).test(normText)) {
      return 2;
    }
    return 0;
  }

  function findEpisodeListControl(direction) {
    if (!IS_TOP_FRAME) return null;
    const curEp = extractCurrentEpisodeNumber();
    if (curEp <= 0) return null;
    const targetEp = direction === "next" ? curEp + 1 : curEp - 1;
    if (targetEp <= 0) return null;

    let candidates;
    try { candidates = document.querySelectorAll("button, a[href], [role='button']"); } catch { return null; }

    let bestEl = null;
    let bestKind = 0;
    let sawCurrentRow = false;
    let sawCurrentBare = false;
    let scanned = 0;

    const targetUrlTokenRe = new RegExp(`(?:^|[/_-])(?:s\\d{1,3}[be]0*${targetEp}|${targetEp}-bolum|bolum-0*${targetEp}|episode-0*${targetEp}|ep-0*${targetEp})(?:$|[/_?#-])`, "i");

    for (const node of candidates) {
      if (++scanned > 1200) break;
      if (!isSelectorButtonUsable(node)) continue;

      const href = node.getAttribute?.("href") || "";
      if (href && targetUrlTokenRe.test(href)) {
        bestEl = node;
        bestKind = 4;
        break;
      }

      const norm = normalizeNavText(
        node.getAttribute?.("aria-label") ||
        node.innerText ||
        node.textContent || ""
      );
      if (!norm || norm.length > 220) continue;

      const curKind = classifyEpisodeItemText(norm, curEp);
      if (curKind >= 2) sawCurrentRow = true;
      else if (curKind === 1) sawCurrentBare = true;

      const tgtKind = classifyEpisodeItemText(norm, targetEp);
      if (tgtKind > bestKind) {
        bestKind = tgtKind;
        bestEl = node;
      }
    }

    if (bestEl && (bestKind >= 3 || (bestKind === 2 && sawCurrentRow) || (bestKind === 1 && sawCurrentBare))) {
      return bestEl;
    }
    return null;
  }

  function findGenericMediaNavControl(direction) {
    const isNext = direction === "next";
    const blocked = [
      "logo", "next-gen", "next gen", "next generation",
      "skip ad", "reklam", "skip intro", "intro", "skip recap", "recap", "skip outro", "outro",
      "ileri sar", "geri sar", "seek", "rewind", "fast forward", "forward 10", "forward 5", "forward 15",
      "back 10", "back 5", "back 15", "10 sn", "5 sn", "15 sn", "10 saniye", "5 saniye", "15 saniye",
      "10s", "5s", "15s", "30s", "sayfa", "page ", "yorum", "comment", "carousel", "slider",
      "banner", "kapat", "close", "ana sayfa", "anasayfa", "homepage", "indir", "download"
    ];
    const strongTerms = isNext
      ? ["sonraki bolum", "sonraki video", "sonraki parca", "sonraki sarki", "next episode", "next video", "next track", "next song", "next chapter", "skip next", "skip forward", "play next"]
      : ["onceki bolum", "onceki video", "onceki parca", "onceki sarki", "previous episode", "prev episode", "previous video", "prev video", "previous track", "prev track", "previous song", "prev song", "previous chapter", "skip previous", "skip back", "play previous"];
    const exactLabels = isNext
      ? new Set(["sonraki", "next", "siguiente", "nachster", "nachstes", "suivant", "следующий", "次へ", "次の", "다음"])
      : new Set(["onceki", "previous", "prev", "anterior", "vorheriger", "vorheriges", "precedent", "предыдущий", "前へ", "前の", "이전"]);
    const idTokens = isNext
      ? ["next-episode", "nextepisode", "next_episode", "next-track", "nexttrack", "next_track", "next-video", "nextvideo", "btn-next", "next-btn", "skip-next", "skip-forward"]
      : ["prev-episode", "prevepisode", "prev_episode", "previous-episode", "prev-track", "prevtrack", "prev_track", "previous-track", "prev-video", "prevvideo", "btn-prev", "prev-btn", "skip-prev", "skip-back"];

    const roots = [document];
    try {
      for (const host of document.querySelectorAll("shreddit-player, shreddit-player-2, reddit-pdp-media, ytmusic-player")) {
        if (host?.shadowRoot) roots.push(host.shadowRoot);
      }
    } catch {}

    let bestEl = null;
    let bestScore = 0;
    let scanned = 0;

    for (const root of roots) {
      let candidates;
      try { candidates = root.querySelectorAll("button, a[href], [role='button']"); } catch { continue; }
      for (const node of candidates) {
        if (++scanned > 800) break;
        if (!isClickableVisible(node)) continue;

        const rawText = (node.innerText || node.textContent || "").trim();
        if (rawText.length > 48) continue;

        const label = normalizeNavText(
          node.getAttribute("aria-label") ||
          node.getAttribute("title") ||
          node.getAttribute("data-tooltip") ||
          node.getAttribute("data-original-title") || ""
        );
        const text = normalizeNavText(rawText);
        const cleanLabel = stripNavDecorations(label);
        const cleanText = stripNavDecorations(text);
        const textMeta = `${cleanLabel} ${cleanText}`.trim();
        const metaId = normalizeNavText(
          `${node.getAttribute("data-testid") || ""} ${node.id || ""} ${typeof node.className === "string" ? node.className : ""}`
        );
        const rel = normalizeNavText(node.getAttribute("rel") || "");
        const combined = `${label} ${text} ${metaId}`.trim();
        if (!combined) continue;

        let isBlocked = false;
        for (const b of blocked) {
          if (combined.includes(b)) { isBlocked = true; break; }
        }
        if (isBlocked) continue;

        let score = 0;
        if ((isNext && rel === "next") || (!isNext && (rel === "prev" || rel === "previous"))) {
          score = 95;
        } else if (textMeta.length <= 48 && strongTerms.some((t) => textMeta.includes(t))) {
          score = 100;
        } else if (exactLabels.has(cleanLabel) || exactLabels.has(cleanText)) {
          score = 85;
        } else if (idTokens.some((t) => metaId.includes(t))) {
          score = 78;
        }

        if (score === 0) continue;

        try {
          if (node.closest?.("[class*='player'], [id*='player'], [class*='video'], [class*='episode'], [class*='bolum'], [class*='controls']")) {
            score += 10;
          }
          const href = node.getAttribute?.("href") || "";
          if (href && /(?:bolum|episode|ep|watch|izle)[\/_-]?\d+/i.test(href)) {
            score += 8;
          }
        } catch {}

        if (score > bestScore) {
          bestScore = score;
          bestEl = node;
        }
      }
      if (scanned > 800) break;
    }

    if (bestScore >= 75 && bestEl) return bestEl;
    return findEpisodeListControl(direction);
  }

  function clickMediaNavControl(direction) {
    if (clickFirst(direction === "next" ? NEXT_SELECTORS : PREV_SELECTORS)) {
      return true;
    }
    const el = findGenericMediaNavControl(direction);
    if (el) {
      el.click();
      return true;
    }
    return false;
  }

  async function executeCommand(action, delta, opts = null) {
    const el = pickPrimaryMediaElement(true) || lastActiveEl || collectMediaElements(true)[0] || null;
    if (el) lastActiveEl = el;

    let playbackSeq = playbackCmdSeq;
    const isPlaybackCmd = action === "play" || action === "pause";
    if (isPlaybackCmd) {
      playbackSeq = ++playbackCmdSeq;
      if (pauseFallbackTimer) { clearTimeout(pauseFallbackTimer); pauseFallbackTimer = 0; }
      if (postCmdReportTimer) { clearTimeout(postCmdReportTimer); postCmdReportTimer = 0; }
    }

    let handled = true;

    switch (action) {
      case "play":
        if (el) {
          try {
            await el.play();
            if (playbackSeq !== playbackCmdSeq) return true;
            if (el.paused) clickFirst(PLAY_PAUSE_SELECTORS);
          } catch {
            if (playbackSeq !== playbackCmdSeq) return true;
            clickFirst(PLAY_PAUSE_SELECTORS);
          }
        } else {
          clickFirst(PLAY_PAUSE_SELECTORS);
        }
        break;

      case "pause":
        if (el) {
          try { el.pause(); } catch {}
          pauseFallbackTimer = setTimeout(() => {
            pauseFallbackTimer = 0;
            if (playbackSeq !== playbackCmdSeq) return;
            if (!el.paused) clickFirst(PLAY_PAUSE_SELECTORS);
            reportState(true);
          }, 40);
        }
        break;

      case "toggle":
        if (el && !el.paused && !el.ended) {
          return await executeCommand("pause", 0, opts);
        } else {
          return await executeCommand("play", 0, opts);
        }

      case "next":
        handled = clickMediaNavControl("next");
        break;

      case "previous":
        handled = clickMediaNavControl("previous");
        if (!handled && !opts?.skipRewindFallback && el) {
          el.currentTime = 0;
          handled = true;
        }
        break;

      case "rewind_zero":
        if (el) {
          el.currentTime = 0;
          handled = true;
        } else {
          handled = false;
        }
        break;

      case "seek":
        if (el && Number.isFinite(delta)) {
          const wasPaused = Boolean(el.paused);
          const prev = Number.isFinite(el.currentTime) ? el.currentTime : 0;
          const maxDur = Number.isFinite(el.duration) && el.duration > 0 ? el.duration : prev + Math.abs(Number(delta));
          const next = Math.max(0, Math.min(maxDur, prev + Number(delta)));
          el.currentTime = next;
          if (Math.abs((el.currentTime || 0) - prev) < 0.05 && Math.abs(next - prev) >= 0.05) {
            const ytPlayer = getYouTubePlayer(el);
            if (ytPlayer && typeof ytPlayer.seekTo === "function") {
              try { ytPlayer.seekTo(next, true); } catch {}
              if (wasPaused) {
                try { ytPlayer.pauseVideo?.(); } catch {}
              }
            }
          }
          if (wasPaused && !el.paused) {
            try { el.pause(); } catch {}
          }
        }
        break;

      case "set_volume":
      case "adjust_volume":
      case "toggle_mute":
        if (!applyYouTubeVolume(action, delta)) {
          applyHtml5Volume(el, action, delta);
        }
        break;
    }

    if (isPlaybackCmd && playbackSeq !== playbackCmdSeq) return true;
    reportState(true);
    if (isPlaybackCmd) {
      postCmdReportTimer = setTimeout(() => {
        postCmdReportTimer = 0;
        if (playbackSeq === playbackCmdSeq) reportState(true);
      }, 150);
    } else {
      setTimeout(() => reportState(true), 150);
    }
    return handled;
  }

  function handleMediaEvent(ev) {
    if (window.__wmrVersion !== WMR_VERSION) return;
    const target = ev.target;
    if (target && (target.tagName === "VIDEO" || target.tagName === "AUDIO")) {
      if (isYouTubeInlinePreview(target)) {
        scheduleReport(false);
        return;
      }
      if (ev.type === "play" || ev.type === "playing" || ev.type === "volumechange") {
        const unmuted = !target.muted && target.volume > 0;
        if (!target.paused && (unmuted || !isFeedSite())) {
          lastActiveEl = target;
          hadMediaOnHost = normalizedHost();
        }
      }
    }
    scheduleReport(false);
  }

  function handleVisibilityChange() {
    if (window.__wmrVersion !== WMR_VERSION) return;
    if (lastMediaSnapshot || watcherId) {
      ensureWatcher(true, Boolean(lastMediaSnapshot?.isPlaying));
    }
    if (!document.hidden && (hadMediaInFrame || lastMediaSnapshot || document.querySelector("video, audio"))) {
      scheduleReport(false);
    }
  }

  function handlePageHide() {
    if (window.__wmrVersion !== WMR_VERSION) return;
    const shouldNotify = hadMediaInFrame || Boolean(lastMediaSnapshot) || Boolean(hadMediaOnHost);
    lastMediaSnapshot = null;
    hadMediaOnHost = "";
    hadMediaInFrame = false;
    missingSince = 0;
    lastActiveEl = null;
    lastSerialized = "";
    lastPageMetaSig = "";
    if (!shouldNotify) return;
    try {
      const res = api.runtime.sendMessage({
        type: "media_state",
        state: { hasMedia: false, isIframe: !IS_TOP_FRAME, url: sanitizeUrl() }
      });
      if (res && typeof res.catch === "function") res.catch(() => {});
    } catch {}
  }

  function handleNavChange() {
    if (window.__wmrVersion !== WMR_VERSION) return;
    scheduleReport(false);
  }

  const events = ["play", "playing", "pause", "ended", "volumechange", "loadedmetadata", "emptied"];
  for (const evt of events) {
    document.addEventListener(evt, handleMediaEvent, true);
  }
  document.addEventListener("visibilitychange", handleVisibilityChange, true);
  window.addEventListener("pagehide", handlePageHide, true);
  window.addEventListener("popstate", handleNavChange, true);
  window.addEventListener("yt-navigate-finish", handleNavChange, true);

  const titleEl = document.querySelector("title");
  if (titleEl && typeof MutationObserver !== "undefined") {
    titleObs = new MutationObserver(() => {
      if (window.__wmrVersion === WMR_VERSION && (hadMediaInFrame || lastMediaSnapshot || document.querySelector("video, audio"))) {
        scheduleReport(false);
      }
    });
    titleObs.observe(titleEl, { childList: true, characterData: true, subtree: true });
  }

  function onRuntimeMessage(msg, _sender, sendResponse) {
    if (window.__wmrVersion !== WMR_VERSION || !msg) return;
    if (msg.type === "query_state") {
      reportState(true, Boolean(msg.needMeta));
      sendResponse({ ok: true });
      return true;
    }
    if (msg.type === "wmr_cmd") {
      executeCommand(msg.action, msg.delta, msg).then((handled) => sendResponse({ ok: true, handled: Boolean(handled) }));
      return true;
    }
  }

  api.runtime.onMessage.addListener(onRuntimeMessage);

  window.__wmrCleanup = () => {
    if (watcherId) { clearInterval(watcherId); watcherId = 0; }
    watcherIntervalMs = 0;
    if (debounceTimer) { clearTimeout(debounceTimer); debounceTimer = 0; }
    if (pauseFallbackTimer) { clearTimeout(pauseFallbackTimer); pauseFallbackTimer = 0; }
    if (postCmdReportTimer) { clearTimeout(postCmdReportTimer); postCmdReportTimer = 0; }
    try { titleObs?.disconnect(); } catch {}
    for (const evt of events) {
      document.removeEventListener(evt, handleMediaEvent, true);
    }
    document.removeEventListener("visibilitychange", handleVisibilityChange, true);
    window.removeEventListener("pagehide", handlePageHide, true);
    window.removeEventListener("popstate", handleNavChange, true);
    window.removeEventListener("yt-navigate-finish", handleNavChange, true);
    try { api.runtime.onMessage.removeListener(onRuntimeMessage); } catch {}
  };

  scheduleReport(false);
})();
