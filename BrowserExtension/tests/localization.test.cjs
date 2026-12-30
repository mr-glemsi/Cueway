const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.join(__dirname, "..");
const EXPECTED_LOCALES = [
  "de", "en", "es", "fi", "fr", "it", "ja", "ko", "pl", "pt_BR", "ru", "tr", "zh_CN"
];

function read(flavor, file) {
  return fs.readFileSync(path.join(root, flavor, file), "utf8");
}

function listLocales(flavor) {
  return fs.readdirSync(path.join(root, flavor, "_locales"), { withFileTypes: true })
    .filter(d => d.isDirectory())
    .map(d => d.name)
    .sort();
}

function load(flavor, lang) {
  return JSON.parse(read(flavor, "_locales/" + lang + "/messages.json"));
}

// Mirrors WebExtension locale fallback (exact match -> base language -> default_locale "en")
function resolveWebExtensionLocale(requested, availableLocales) {
  const norm = String(requested || "").trim().replace(/-/g, "_");
  const byLower = new Map(availableLocales.map(l => [l.toLowerCase(), l]));
  if (byLower.has(norm.toLowerCase())) return byLower.get(norm.toLowerCase());
  const base = norm.split("_")[0].toLowerCase();
  if (byLower.has(base)) return byLower.get(base);
  if (base === "zh" && byLower.has("zh_cn")) return byLower.get("zh_cn");
  if (base === "pt" && byLower.has("pt_br")) return byLower.get("pt_br");
  return "en";
}

function createGetMessage(messages) {
  return (key, args = []) => {
    assert.ok(messages[key], `Missing key: ${key}`);
    const subs = Array.isArray(args) ? args : [args];
    return messages[key].message.replace(/\$([A-Z0-9_]+)\$/g, (_, name) => {
      const ph = messages[key].placeholders?.[name.toLowerCase()];
      assert.ok(ph, `Missing placeholder definition '${name}' for key '${key}'`);
      return String(subs[Number(ph.content.slice(1)) - 1]);
    });
  };
}

function element() {
  const classes = new Set();
  const el = {
    children: [], className: "", style: {}, textContent: "", disabled: false,
    classList: { add: v => classes.add(v), remove: v => classes.delete(v), has: v => classes.has(v) },
    appendChild(child) { this.children.push(child); },
    replaceChildren() { this.children = []; this.textContent = ""; },
    addEventListener(name, fn) { this[name] = fn; }
  };
  return el;
}

const tick = () => new Promise(resolve => setImmediate(resolve));

test("Chromium and Firefox expose the exact same 13 desktop locales and matching catalogs", () => {
  const crLocales = listLocales("Chromium");
  const ffLocales = listLocales("Firefox");
  assert.deepEqual(crLocales, EXPECTED_LOCALES);
  assert.deepEqual(ffLocales, EXPECTED_LOCALES);

  for (const loc of EXPECTED_LOCALES) {
    assert.deepEqual(load("Chromium", loc), load("Firefox", loc), `Catalog mismatch for ${loc}`);
  }
});

for (const flavor of ["Chromium", "Firefox"]) {
  test(flavor + " all 13 catalogs preserve keys, non-empty values, and placeholder contracts", () => {
    const locales = listLocales(flavor);
    assert.deepEqual(locales, EXPECTED_LOCALES);

    const en = load(flavor, "en");
    const enKeys = Object.keys(en).sort();
    assert.equal(enKeys.length, 11);

    const manifestRaw = read(flavor, "manifest.json");
    const manifest = JSON.parse(manifestRaw);
    assert.equal(manifest.default_locale, "en");
    assert.equal(manifest.description, "__MSG_extensionDescription__");

    const msgRefs = [...manifestRaw.matchAll(/__MSG_([A-Za-z0-9_@]+)__/g)].map(m => m[1]);
    const extractPlaceholders = msg => [...msg.matchAll(/\$([A-Z0-9_]+)\$/g)].map(m => m[1]).sort();

    for (const loc of locales) {
      const cat = load(flavor, loc);
      assert.deepEqual(Object.keys(cat).sort(), enKeys, `${flavor}/${loc} key set mismatch`);
      for (const ref of msgRefs) {
        assert.ok(cat[ref]?.message?.trim(), `${flavor}/${loc} missing __MSG_${ref}__`);
      }
      for (const key of enKeys) {
        assert.equal(typeof cat[key].message, "string", `${flavor}/${loc}.${key}`);
        assert.ok(cat[key].message.trim().length > 0, `${flavor}/${loc}.${key} is empty`);
        assert.deepEqual(cat[key].placeholders ?? {}, en[key].placeholders ?? {}, `${flavor}/${loc}.${key} placeholders`);
        assert.deepEqual(
          extractPlaceholders(cat[key].message),
          extractPlaceholders(en[key].message),
          `${flavor}/${loc}.${key} placeholder tokens`
        );
      }
      assert.ok(
        cat.extensionDescription.message.includes("Cueway"),
        `${flavor}/${loc} must preserve Cueway brand name`
      );
    }
  });

  test(flavor + " regional locale resolution and unsupported fallback to English", () => {
    const locales = listLocales(flavor);
    const cases = [
      ["tr-TR", "tr"],
      ["en-US", "en"],
      ["en-GB", "en"],
      ["zh-CN", "zh_CN"],
      ["zh_CN", "zh_CN"],
      ["es-ES", "es"],
      ["es-419", "es"],
      ["ru-RU", "ru"],
      ["de-DE", "de"],
      ["de-AT", "de"],
      ["fr-FR", "fr"],
      ["fr-CA", "fr"],
      ["ja-JP", "ja"],
      ["ko-KR", "ko"],
      ["ko_KR", "ko"],
      ["pt-BR", "pt_BR"],
      ["pt_BR", "pt_BR"],
      ["it-IT", "it"],
      ["pl-PL", "pl"],
      ["fi-FI", "fi"],
      ["sv-SE", "en"],
      ["nl-NL", "en"],
      ["ar-SA", "en"]
    ];
    for (const [requested, expected] of cases) {
      assert.equal(resolveWebExtensionLocale(requested, locales), expected, `${requested} -> ${expected}`);
    }
  });

  for (const requested of [...EXPECTED_LOCALES, "tr-TR", "zh-CN", "pt-BR", "sv-SE"]) {
    test(flavor + " actual popup script: " + requested, async () => {
      const chosen = resolveWebExtensionLocale(requested, EXPECTED_LOCALES);
      const messages = load(flavor, chosen);
      const text = createGetMessage(messages);

      const elems = Object.fromEntries(["connPill", "connText", "browserMeta", "tabList", "btnReconnect"]
        .map(id => [id, element()]));
      const document = { documentElement: {}, getElementById: id => elems[id], createElement: element };
      let completeReconnect;
      const online = { connected: true, browser: "chrome", tabs: [
        { url: "", title: "", isPlaying: true },
        { url: "https://example.test", title: "<img src=x onerror=alert(1)>", artist: "Artist Name", isPlaying: false }
      ] };
      const api = {
        i18n: { getMessage: text },
        runtime: { sendMessage: request => request.type === "popup_reconnect"
          ? new Promise(resolve => { completeReconnect = resolve; })
          : Promise.resolve({ connected: false, browser: "chrome", tabs: [] }) }
      };
      const context = { document, URL, setTimeout() {}, setInterval() {} };
      context[flavor === "Firefox" ? "browser" : "chrome"] = api;
      vm.runInNewContext(read(flavor, "popup.js"), context);

      assert.equal(document.documentElement.lang, messages.popupLanguage.message);
      assert.equal(elems.connText.textContent, text("offline"));
      assert.equal(elems.browserMeta.textContent, text("browserUnknown"));
      assert.equal(elems.btnReconnect.textContent, text("reconnect"));

      await tick();
      assert.equal(elems.connText.textContent, text("disconnected"));
      assert.equal(elems.tabList.textContent, text("emptyTabs"));
      assert.equal(elems.browserMeta.textContent, text("activeTabs", ["Google Chrome", "0"]));

      const click = elems.btnReconnect.click();
      assert.equal(elems.connText.textContent, text("reconnecting"));
      assert.equal(elems.btnReconnect.disabled, true);
      completeReconnect(online);
      await click;

      assert.equal(elems.connText.textContent, text("connected"));
      assert.equal(elems.browserMeta.textContent, text("activeTabs", ["Google Chrome", "2"]));
      assert.equal(elems.tabList.children[0].children[1].children[0].textContent, text("mediaTab"));
      assert.equal(elems.tabList.children[1].children[1].children[0].textContent, "<img src=x onerror=alert(1)>");
      assert.equal(elems.tabList.children[1].children[1].children[1].textContent, "Artist Name • example.test");
      assert.equal(elems.btnReconnect.disabled, false);
    });
  }

  test(flavor + " popup connection failure keeps localized recovery state", async () => {
    for (const loc of ["tr", "ko", "zh_CN", "pt_BR", "ru"]) {
      const messages = load(flavor, loc);
      const text = createGetMessage(messages);
      const elems = Object.fromEntries(["connPill", "connText", "browserMeta", "tabList", "btnReconnect"]
        .map(id => [id, element()]));
      const document = { documentElement: {}, getElementById: id => elems[id], createElement: element };
      const api = { i18n: { getMessage: text }, runtime: { sendMessage: async () => { throw new Error("offline"); } } };
      const context = { document, URL, setTimeout() {}, setInterval() {} };
      context[flavor === "Firefox" ? "browser" : "chrome"] = api;
      vm.runInNewContext(read(flavor, "popup.js"), context);
      await tick();
      assert.equal(elems.connText.textContent, text("disconnected"));
      assert.equal(elems.tabList.textContent, text("emptyTabs"));
      await elems.btnReconnect.click();
      assert.equal(elems.connText.textContent, text("disconnected"));
      assert.equal(elems.btnReconnect.disabled, false);
    }
  });
}
