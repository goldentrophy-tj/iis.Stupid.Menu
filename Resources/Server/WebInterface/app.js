"use strict";

const q = new URLSearchParams(location.search);
const key = q.get("t") || sessionStorage.getItem("k") || "";
sessionStorage.setItem("k", key);
history.replaceState(null, "", location.pathname);

const $ = id => document.getElementById(id);
let menu = [];
let enabled = new Set();
let current = sessionStorage.getItem("cat") || "";
let lastEnabledJson = "";

async function api(path, method = "GET") {
  const response = await fetch(path, { method, headers: { "X-Key": key }, cache: "no-store" });
  if (!response.ok) throw new Error(response.status);
  return response.json();
}

function setStatus(text, bad) {
  const el = $("status");
  el.textContent = text;
  el.classList.toggle("bad", !!bad);
}

function applyTheme(theme) {
  const root = document.documentElement;
  root.style.setProperty("--bg", theme.background);
  root.style.setProperty("--menu", theme.menu);
  root.style.setProperty("--btn", theme.button);
  root.style.setProperty("--btn-on", theme.buttonOn);
  root.style.setProperty("--text", theme.text);
  root.style.setProperty("--btn-text", theme.buttonText);
  root.dataset.retro = theme.retro || "";
}

function refreshStates() {
  for (const button of document.querySelectorAll("[data-name]"))
    button.classList.toggle("on", enabled.has(button.dataset.name));
  $("count").textContent = enabled.size + " enabled";
}

function post(path) {
  return api(path, "POST").then(sync).catch(() => {});
}

function modButton(mod) {
  const row = document.createElement("div");
  row.className = "mod";
  row.setAttribute("role", "listitem");

  if (mod.l) {
    row.className = "label";
    row.textContent = mod.d;
    return row;
  }

  const main = document.createElement("button");
  main.className = "main";
  main.type = "button";
  main.textContent = mod.d;
  main.title = mod.t;
  if (mod.g && !mod.i) main.dataset.name = mod.n;

  if (mod.w || mod.x) {
    const tag = document.createElement("span");
    tag.className = "tag";
    tag.textContent = mod.x ? "detected" : "warning";
    main.appendChild(tag);
  }

  row.appendChild(main);

  if (mod.i) {
    main.onclick = () => post("/api/toggle?name=" + encodeURIComponent(mod.n));
    for (const [label, dir] of [["-", -1], ["+", 1]]) {
      const step = document.createElement("button");
      step.className = "step";
      step.type = "button";
      step.textContent = label;
      step.onclick = () => post("/api/step?name=" + encodeURIComponent(mod.n) + "&dir=" + dir);
      row.appendChild(step);
    }
  } else {
    main.onclick = () => {
      if (mod.g) {
        if (enabled.has(mod.n)) enabled.delete(mod.n); else enabled.add(mod.n);
        refreshStates();
      }
      post("/api/toggle?name=" + encodeURIComponent(mod.n));
    };
  }

  return row;
}

function renderCategories() {
  const list = $("cats");
  list.textContent = "";
  for (const category of [{ name: "Enabled Mods" }, ...menu]) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "cat" + (category.name === current ? " active" : "");
    button.textContent = category.name;
    button.onclick = () => {
      current = category.name;
      sessionStorage.setItem("cat", current);
      $("search").value = "";
      renderCategories();
      renderMods();
    };
    list.appendChild(button);
  }
}

function renderMods() {
  const grid = $("grid");
  grid.textContent = "";

  const term = $("search").value.trim().toLowerCase();
  const mods = [];
  const seen = new Set();

  if (term) {
    for (const category of menu)
      for (const mod of category.mods)
        if (!mod.l && !seen.has(mod.n) && (mod.d.toLowerCase().includes(term) || mod.n.toLowerCase().includes(term))) {
          seen.add(mod.n);
          mods.push(mod);
        }
  } else if (current === "Enabled Mods") {
    for (const category of menu)
      for (const mod of category.mods)
        if (enabled.has(mod.n) && !seen.has(mod.n)) {
          seen.add(mod.n);
          mods.push(mod);
        }
  } else {
    const category = menu.find(c => c.name === current);
    if (category) mods.push(...category.mods);
  }

  if (!mods.length) {
    const empty = document.createElement("div");
    empty.className = "empty";
    empty.textContent = term ? "No results found." : current === "Enabled Mods" ? "No mods are enabled." : "Pick a category.";
    grid.appendChild(empty);
  }

  const fragment = document.createDocumentFragment();
  for (const mod of mods) fragment.appendChild(modButton(mod));
  grid.appendChild(fragment);
  refreshStates();
}

async function loadMenu() {
  const data = await api("/api/menu");
  const signature = JSON.stringify(data.categories.map(c => [c.name, c.mods.length]));
  const changed = signature !== loadMenu.last;
  loadMenu.last = signature;
  menu = data.categories;

  if (!current || (current !== "Enabled Mods" && !menu.some(c => c.name === current)))
    current = menu.length ? menu[0].name : "Enabled Mods";

  if (changed) {
    renderCategories();
    renderMods();
  }
}

async function sync() {
  try {
    const state = await api("/api/state");
    applyTheme(state.theme);
    document.title = state.title;
    $("title").textContent = state.title;

    const json = JSON.stringify(state.enabled);
    if (json !== lastEnabledJson) {
      lastEnabledJson = json;
      enabled = new Set(state.enabled);
      if (current === "Enabled Mods") renderMods(); else refreshStates();
    }

    setStatus("connected", false);
  } catch (error) {
    setStatus(String(error.message) === "401" ? "wrong key, reopen the address from the menu" : "disconnected", true);
  }
}

function tick() {
  $("clock").textContent = new Date().toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
}

$("search").addEventListener("input", renderMods);

sync().then(loadMenu).catch(() => {});
setInterval(sync, 600);
setInterval(() => loadMenu().catch(() => {}), 6000);
setInterval(tick, 10000);
tick();
