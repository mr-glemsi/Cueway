const api = globalThis.browser ?? globalThis.chrome;
const message = (key, substitutions) => api.i18n.getMessage(key, substitutions);

document.documentElement.lang = message("popupLanguage");
document.getElementById("connText").textContent = message("offline");
document.getElementById("browserMeta").textContent = message("browserUnknown");
document.getElementById("btnReconnect").textContent = message("reconnect");

const NAMES = {
  msedge: "Microsoft Edge",
  chrome: "Google Chrome",
  brave: "Brave",
  opera: "Opera",
  vivaldi: "Vivaldi",
  zen: "Zen Browser",
  firefox: "Firefox / Zen"
};

function renderStatus(status) {
  const pill = document.getElementById("connPill");
  const connText = document.getElementById("connText");
  const browserMeta = document.getElementById("browserMeta");
  const tabList = document.getElementById("tabList");

  if (status?.connected) {
    pill.classList.add("ok");
    connText.textContent = message("connected");
  } else {
    pill.classList.remove("ok");
    connText.textContent = message("disconnected");
  }

  const bName = NAMES[status?.browser] || status?.browser || "-";
  const tabs = Array.isArray(status?.tabs) ? status.tabs : [];
  browserMeta.textContent = message("activeTabs", [bName, String(tabs.length)]);

  tabList.replaceChildren();
  if (tabs.length === 0) {
    tabList.className = "empty";
    tabList.textContent = message("emptyTabs");
    return;
  }

  tabList.className = "list";
  for (const t of tabs) {
    let host = "";
    try { host = new URL(t.url).hostname.replace(/^www\./, ""); } catch {}
    const subText = [t.artist, host].filter(Boolean).join(" • ") || String(t.url || "");

    const row = document.createElement("div");
    row.className = "tab-row";

    const dot = document.createElement("span");
    dot.className = "dot";
    dot.style.background = t.isPlaying ? "#22C55E" : "#9CA3AF";
    dot.style.flexShrink = "0";

    const info = document.createElement("div");
    info.className = "tab-info";

    const titleEl = document.createElement("div");
    titleEl.className = "tab-title";
    titleEl.textContent = String(t.title || host || message("mediaTab"));

    const subEl = document.createElement("div");
    subEl.className = "tab-sub";
    subEl.textContent = subText;

    info.appendChild(titleEl);
    info.appendChild(subEl);
    row.appendChild(dot);
    row.appendChild(info);
    tabList.appendChild(row);
  }
}

async function refreshPopup() {
  let status;
  try {
    status = await api.runtime.sendMessage({ type: "popup_get_status" });
  } catch {
    status = { connected: false, browser: "-", tabs: [] };
  }
  renderStatus(status);
}

const btnReconnect = document.getElementById("btnReconnect");
btnReconnect.addEventListener("click", async () => {
  const pill = document.getElementById("connPill");
  const connText = document.getElementById("connText");
  btnReconnect.disabled = true;
  pill.classList.remove("ok");
  connText.textContent = message("reconnecting");

  try {
    const res = await api.runtime.sendMessage({ type: "popup_reconnect" });
    if (res && typeof res.connected === "boolean") {
      renderStatus(res);
    } else {
      await refreshPopup();
    }
  } catch {
    await refreshPopup();
  } finally {
    btnReconnect.disabled = false;
  }

  setTimeout(refreshPopup, 300);
  setTimeout(refreshPopup, 900);
});

refreshPopup();
setInterval(refreshPopup, 1000);
