const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.join(__dirname, "..");
function read(flavor, file) {
  return fs.readFileSync(path.join(root, flavor, file), "utf8");
}
function load(flavor, lang) {
  return JSON.parse(read(flavor, "_locales/" + lang + "/messages.json"));
}
function element() {
  const classes = new Set();
  const el = {
    children: [], className: "", style: {}, textContent: "", disabled: false,
    classList: { add: v => classes.add(v), remove: v => classes.delete(v) },
    appendChild(child) { this.children.push(child); },
    replaceChildren() { this.children = []; this.textContent = ""; },
    addEventListener(name, fn) { this[name] = fn; }
  };
  return el;
}
const tick = () => new Promise(resolve => setImmediate(resolve));

for (const flavor of ["Chromium", "Firefox"]) {
  test(flavor + " catalogs preserve keys and substitution contracts", () => {
    const en = load(flavor, "en");
    const ko = load(flavor, "ko");
    assert.deepEqual(Object.keys(ko).sort(), Object.keys(en).sort());
    assert.equal(Object.keys(en).length, 11);
    for (const key of Object.keys(en)) {
      assert.ok(ko[key].message.trim(), key);
      assert.deepEqual(ko[key].placeholders ?? {}, en[key].placeholders ?? {});
      const placeholders = message => [...message.matchAll(/\$([A-Z]+)\$/g)].map(m => m[1]).sort();
      assert.deepEqual(placeholders(ko[key].message), placeholders(en[key].message));
    }
    const manifest = JSON.parse(read(flavor, "manifest.json"));
    assert.equal(manifest.default_locale, "en");
    assert.equal(manifest.description, "__MSG_extensionDescription__");
  });

  for (const requested of ["ko", "en", "fr"]) {
    test(flavor + " actual popup script: " + requested, async () => {
      const chosen = requested === "ko" ? "ko" : "en";
      const messages = load(flavor, chosen);
      const text = (key, args = []) => {
        assert.ok(messages[key], key);
        return messages[key].message.replace(/\$([A-Z]+)\$/g, (_, name) => {
          const slot = messages[key].placeholders[name.toLowerCase()].content;
          return args[Number(slot.slice(1)) - 1];
        });
      };
      const elems = Object.fromEntries(["connPill", "connText", "browserMeta", "tabList", "btnReconnect"]
        .map(id => [id, element()]));
      const document = { documentElement: {}, getElementById: id => elems[id], createElement: element };
      let completeReconnect;
      const online = { connected: true, browser: "chrome", tabs: [
        { url: "", title: "", isPlaying: true },
        { url: "https://example.test", title: "<img src=x onerror=alert(1)>", isPlaying: false }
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
      assert.equal(document.documentElement.lang, chosen);
      assert.equal(elems.connText.textContent, text("offline"));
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
      assert.equal(elems.btnReconnect.disabled, false);
    });
  }
  test(flavor + " popup connection failure keeps localized recovery state", async () => {
    const messages = load(flavor, "ko");
    const text = (key, args = []) => messages[key].message.replace(/\$([A-Z]+)\$/g, (_, name) => {
      const slot = messages[key].placeholders[name.toLowerCase()].content;
      return args[Number(slot.slice(1)) - 1];
    });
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
  });
}
