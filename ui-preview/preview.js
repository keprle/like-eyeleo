"use strict";

const page = document.body.dataset.page;
const params = new URLSearchParams(location.search);
const byId = (id) => document.getElementById(id);
const shortFirst = 20 * 60;
const shortSecond = 40 * 60;
const longDue = 50 * 60;
const focusSample = 32 * 60 + 36;
const warningSample = longDue - 60;
const isLong = params.get("kind") === "long";
let focusBackground = params.get("bg") === "portraits" ? "portraits" : "courtyard";
const characters = {
  sora: { name: "新海天", file: "新海天（终.png", background: "#f2eafa" },
  miyako: { name: "喵都", file: "喵都（终.png", background: "#f9edea" },
  shia: { name: "希亚", file: "希亚（终.png", background: "#edf3ef" },
  senpai: { name: "学姐", file: "学姐（终.png", background: "#ecebf8" },
};
const form = byId("settings-form");

function readNumber(key, fallback, max) {
  const value = params.get(key);
  if (value === null || !/^\d+$/.test(value)) return fallback;
  return Math.min(max, Number(value));
}

function validatedPreferences(values) {
  const minutes = Number(values.get("minutes"));
  const character = values.get("character");
  return {
    minutes: [3, 5, 10].includes(minutes) ? minutes : 5,
    character: character === "random" || Object.hasOwn(characters, character) ? character : "sora",
    sound: values.has("sound"),
    startup: values.has("startup"),
  };
}

function preferences() {
  return validatedPreferences(form ? new FormData(form) : params);
}

function previewUrl(href, state = {}) {
  const url = new URL(href, location.href);
  const selected = preferences();
  if (selected.minutes !== 5) url.searchParams.set("minutes", selected.minutes);
  if (selected.character !== "sora") url.searchParams.set("character", selected.character);
  if (selected.sound) url.searchParams.set("sound", "1");
  if (selected.startup) url.searchParams.set("startup", "1");
  if (focusBackground === "portraits") url.searchParams.set("bg", focusBackground);
  for (const [key, value] of Object.entries(state)) {
    if (value !== undefined) url.searchParams.set(key, value);
  }
  return url;
}

function go(href, state) {
  location.href = previewUrl(href, state).href;
}

function format(seconds) {
  const total = Math.max(0, Math.ceil(seconds));
  const minutes = String(Math.floor(total / 60)).padStart(2, "0");
  const remainder = String(total % 60).padStart(2, "0");
  return minutes + ":" + remainder;
}

function setText(id, value) {
  const element = byId(id);
  if (element && element.textContent !== value) element.textContent = value;
}

function setProgress(id, fraction) {
  const bar = byId(id);
  if (bar) bar.style.width = Math.max(0, Math.min(100, fraction * 100)) + "%";
}

function renderWorkTime(seconds, longDeadline) {
  setText("elapsed", format(seconds) + " / " + format(longDue));
  setText("next-long", format(longDeadline - seconds));
  setProgress("focus-progress", seconds / longDue);
}

function startCountdown(duration, update, finish) {
  const started = performance.now();
  let timer;
  function tick() {
    const remaining = Math.max(0, duration - (performance.now() - started) / 1000);
    setText("timer", format(remaining));
    update(remaining);
    if (remaining === 0 && finish) {
      clearInterval(timer);
      finish();
    }
  }
  timer = setInterval(tick, 200);
  tick();
  return () => clearInterval(timer);
}

function progressCountdown(seconds, finish) {
  return startCountdown(seconds, (remaining) => setProgress("remaining-progress", remaining / seconds), finish);
}

function randomCharacter() {
  const options = Object.values(characters);
  return options[Math.floor(Math.random() * options.length)];
}

function renderCharacter() {
  const random = preferences().character === "random";
  const groupPreview = random && page === "settings";
  const current = groupPreview
    ? { name: "每次短休随机", file: "1.png", background: "#f2eafa" }
    : random ? randomCharacter() : characters[preferences().character];
  for (const image of document.querySelectorAll("[data-character-image]")) {
    image.src = "../9nine动画bd图/" + current.file;
    image.classList.toggle("random-preview", groupPreview);
  }
  setText("character-name", current.name);
  if (byId("character-preview")) byId("character-preview").style.backgroundColor = current.background;
}

function selectVariant() {
  for (const link of document.querySelectorAll("[data-variant]")) {
    if (link.dataset.variant === (isLong ? "long" : "short")) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
  }
}

const saved = validatedPreferences(params);
const defaults = {
  focus: focusSample,
  tray: focusSample,
  short: shortFirst,
  warning: warningSample,
  long: longDue,
  snoozed: longDue,
  paused: focusSample,
  complete: isLong ? 0 : shortFirst,
};
let elapsed = readNumber("at", defaults[page] ?? 0, 36000);
const longDeadline = readNumber("longAt", longDue, 36000);
const inferredShort = elapsed < shortFirst ? shortFirst : elapsed < shortSecond ? shortSecond : 0;
let nextShort = readNumber("shortAt", inferredShort, 36000);
const workState = () => ({ at: elapsed, shortAt: nextShort, longAt: longDeadline });
const settingsReturnState = () => params.has("at") ? workState() : {};

function nextTarget() {
  if (elapsed >= longDeadline) return ["05-long-break.html", longDeadline];
  const warnAt = longDeadline === longDue ? warningSample : longDeadline;
  if (nextShort && nextShort < warnAt) return ["03-short-break.html", nextShort];
  if (elapsed < warnAt && warnAt < longDeadline) return ["04-long-warning.html", warnAt];
  return ["05-long-break.html", longDeadline];
}

function consumeShort() {
  if (nextShort && elapsed >= nextShort) nextShort = nextShort < shortSecond ? shortSecond : 0;
}

function playSample() {
  if (!window.AudioContext) return;
  const audio = new AudioContext();
  const tone = audio.createOscillator();
  const volume = audio.createGain();
  tone.type = "sine";
  tone.frequency.value = 520;
  volume.gain.setValueAtTime(0.0001, audio.currentTime);
  volume.gain.exponentialRampToValueAtTime(0.08, audio.currentTime + 0.035);
  volume.gain.exponentialRampToValueAtTime(0.0001, audio.currentTime + 0.4);
  tone.connect(volume);
  volume.connect(audio.destination);
  tone.addEventListener("ended", () => audio.close());
  tone.start();
  tone.stop(audio.currentTime + 0.42);
}

if (form) {
  const radios = form.elements;
  radios.minutes.value = String(saved.minutes);
  radios.character.value = saved.character;
  radios.sound.checked = saved.sound;
  radios.startup.checked = saved.startup;
  if (params.has("saved")) setText("settings-status", "已应用到本次预览");
  form.addEventListener("change", (event) => {
    renderCharacter();
    if (event.target === radios.sound && radios.sound.checked) playSample();
  });
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    go("09-settings.html", { ...settingsReturnState(), saved: 1 });
  });
}
renderCharacter();
const popupPortrait = document.querySelector("[data-random-character]");
if (popupPortrait) popupPortrait.src = "../9nine动画bd图/" + randomCharacter().file;
if (page === "focus") {
  document.body.dataset.focusBackground = focusBackground;
  for (const option of document.querySelectorAll('input[name="focus-background"]')) {
    option.checked = option.value === focusBackground;
    option.addEventListener("change", () => {
      focusBackground = option.value;
      document.body.dataset.focusBackground = focusBackground;
    });
  }
}
selectVariant();
setText("focus-long-minutes", String(saved.minutes));
setText("warning-long-minutes", String(saved.minutes));

let stopClock;
if (page === "focus" || page === "tray") {
  const [href, deadline] = nextTarget();
  if (href !== "03-short-break.html") setText("focus-heading", "距离下次长休");
  const trayLabel = byId("tray-reminder-label");
  if (trayLabel && href !== "03-short-break.html") trayLabel.textContent = "下次长休还有";
  const initialElapsed = elapsed;
  stopClock = startCountdown(Math.max(0, deadline - elapsed), (remaining) => {
    elapsed = Math.max(initialElapsed, deadline - Math.ceil(remaining));
    if (href !== "03-short-break.html") setText("timer", format(longDeadline - elapsed));
    renderWorkTime(elapsed, longDeadline);
  }, () => go(href, workState()));
}

if (page === "tray") {
  const toggle = byId("tray-toggle");
  const menu = byId("tray-menu");
  const message = byId("tray-closed");
  const dnd = byId("dnd-options");
  let exited = false;
  function showMenu(open) {
    menu.hidden = !open;
    message.hidden = open;
    toggle.setAttribute("aria-expanded", String(open));
  }
  toggle.addEventListener("click", () => {
    if (exited) location.reload();
    else showMenu(menu.hidden);
  });
  byId("tray-exit").addEventListener("click", () => {
    stopClock();
    exited = true;
    showMenu(false);
    setText("tray-status", "已退出预览。点击托盘图标可重新打开。");
    toggle.focus();
  });
  byId("dnd-form").addEventListener("submit", (event) => {
    event.preventDefault();
    const [hours, minutes] = byId("dnd-time").value.split(":").map(Number);
    const now = new Date();
    const resumeAt = new Date(now);
    resumeAt.setHours(hours, minutes, 0, 0);
    if (resumeAt <= now) resumeAt.setDate(resumeAt.getDate() + 1);
    go("07-paused.html", { ...workState(), pauseUntil: resumeAt.getTime() });
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !menu.hidden) {
      if (dnd.open) {
        dnd.open = false;
        dnd.querySelector("summary").focus();
        return;
      }
      showMenu(false);
      toggle.focus();
    }
  });
}

if (page === "short") {
  if (!params.has("shortAt")) nextShort = elapsed <= shortFirst ? shortFirst : elapsed <= shortSecond ? shortSecond : 0;
  progressCountdown(20, () => {
    consumeShort();
    go("08-complete.html", workState());
  });
}

if (page === "warning") {
  const initialElapsed = elapsed;
  const duration = Math.max(0, longDeadline - elapsed);
  startCountdown(duration, (remaining) => {
    elapsed = Math.max(initialElapsed, longDeadline - Math.ceil(remaining));
    setProgress("remaining-progress", duration ? remaining / duration : 0);
  }, () => go("05-long-break.html", workState()));
}

if (page === "long") {
  startCountdown(saved.minutes * 60, () => {}, () => go("08-complete.html?kind=long", { at: 0 }));
}

if (page === "snoozed") {
  const initialElapsed = elapsed;
  const duration = 5 * 60;
  const deadline = initialElapsed + duration;
  startCountdown(duration, (remaining) => {
    elapsed = Math.max(initialElapsed, deadline - Math.ceil(remaining));
  }, () => go("05-long-break.html", { at: elapsed }));
}

if (page === "paused") {
  renderWorkTime(elapsed, longDeadline);
  if (params.get("pauseUntil") === "manual") {
    setText("pause-detail", "等待手动恢复，用屏进度已保留。");
    byId("timer").hidden = true;
  } else {
    const requested = readNumber("pauseUntil", 0, 8.64e15);
    const resumeAt = new Date(requested || Date.now() + 30 * 60 * 1000);
    const day = resumeAt.toDateString() === new Date().toDateString() ? "今天" : "明天";
    const time = new Intl.DateTimeFormat("zh-CN", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }).format(resumeAt);
    setText("pause-detail", day + " " + time + " 自动恢复");
    startCountdown(Math.max(0, (resumeAt.getTime() - Date.now()) / 1000), () => {}, () => go("01-focus.html", workState()));
  }
}

if (page === "complete") {
  const notice = byId("completion-notice");
  const replay = byId("replay-completion");
  replay.hidden = isLong;
  byId("completion-home").hidden = isLong;
  notice.classList.toggle("short-finish", !isLong);
  if (isLong) {
    setText("complete-title", saved.minutes + " 分钟长休已完成");
    setText("complete-detail", "新一轮开始，下次短休还有 20 分钟。");
    progressCountdown(8, () => go("01-focus.html", workState()));
  } else {
    setText("complete-detail", "继续用屏计时");
    const initialElapsed = elapsed;
    const [nextPage, deadline] = nextTarget();
    startCountdown(Math.max(0, deadline - initialElapsed), (remaining) => {
      elapsed = Math.max(initialElapsed, deadline - Math.ceil(remaining));
    }, () => go(nextPage, workState()));
    let stopDismissal;
    function showShortCompletion() {
      if (stopDismissal) stopDismissal();
      notice.hidden = false;
      stopDismissal = startCountdown(3, () => {}, () => { notice.hidden = true; });
    }
    replay.addEventListener("click", showShortCompletion);
    showShortCompletion();
  }
}

document.addEventListener("click", (event) => {
  const link = event.target.closest("a[href]");
  if (!link) return;
  const original = link.getAttribute("href");
  const file = new URL(original, location.href).pathname.split("/").pop();
  const state = {};
  const carriesTime = !link.hasAttribute("data-variant") && page !== "index" && page !== "settings";
  if (carriesTime && /^(01-focus|03-short-break|05-long-break|06-snoozed|07-paused)\.html$/.test(file)) {
    Object.assign(state, workState());
  }
  if ((page === "focus" || page === "tray") && file === "09-settings.html") {
    Object.assign(state, workState());
  }
  if (page === "settings" && file === "01-focus.html") {
    Object.assign(state, settingsReturnState());
  }
  if (page === "short" && file === "01-focus.html" && carriesTime) {
    const next = nextShort && elapsed >= nextShort ? (nextShort < shortSecond ? shortSecond : 0) : nextShort;
    state.shortAt = next;
  }
  if (page === "long" && file === "01-focus.html") {
    Object.assign(state, { at: 0, shortAt: shortFirst, longAt: longDue });
  }
  if (file === "07-paused.html") {
    state.pauseUntil = link.hasAttribute("data-pause-manual")
      ? "manual"
      : Date.now() + Number(link.dataset.pauseMinutes || 30) * 60 * 1000;
  }
  const target = original.split("?")[0];
  if (link.dataset.variant === "long") state.kind = "long";
  const url = previewUrl(target, state);
  // Leave browser shortcuts and new-tab navigation available.
  if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
    link.href = url.href;
    return;
  }
  event.preventDefault();
  location.href = url.href;
});
