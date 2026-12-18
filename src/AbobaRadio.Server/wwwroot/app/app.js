// AbobaRadio Mini App (D-030): one page with four tabs over the /api endpoints.
import { pick } from "./i18n.js";

const tg = window.Telegram?.WebApp;
const initData = tg?.initData || "";
const t = pick(tg?.initDataUnsafe?.user?.language_code || navigator.language);
document.documentElement.lang = t === pick("uk") ? "uk" : "en";

const view = document.getElementById("view");
const tabsEl = document.getElementById("tabs");
const sheetEl = document.getElementById("sheet");
const toastEl = document.getElementById("toast");
const player = document.getElementById("player");

const state = {
  tab: "air",
  me: null,
  air: null,
  mine: null,
  stats: null,
  members: null,
  statsRange: "week",
  playing: false,
  listenOpen: false,
  form: newForm(),
};

// ---------- helpers ----------

const ICONS = {
  air: "M12 10a2 2 0 1 0 0 4 2 2 0 0 0 0-4Zm-5.66-3.66 1.42 1.42a6 6 0 0 0 0 8.48l-1.42 1.42a8 8 0 0 1 0-11.32Zm11.32 0a8 8 0 0 1 0 11.32l-1.42-1.42a6 6 0 0 0 0-8.48l1.42-1.42ZM3.51 3.51l1.42 1.42a10 10 0 0 0 0 14.14l-1.42 1.42a12 12 0 0 1 0-16.98Zm16.98 0a12 12 0 0 1 0 16.98l-1.42-1.42a10 10 0 0 0 0-14.14l1.42-1.42Z",
  add: "M11 5h2v6h6v2h-6v6h-2v-6H5v-2h6V5Z",
  mine: "M12 3v10.55A4 4 0 1 0 14 17V7h4V3h-6Z",
  stats: "M5 13h3v7H5v-7Zm5.5-9h3v16h-3V4ZM16 9h3v11h-3V9Z",
  play: "M8 5.14v13.72a1 1 0 0 0 1.5.86l11-6.86a1 1 0 0 0 0-1.72l-11-6.86A1 1 0 0 0 8 5.14Z",
  pause: "M7 5h3.5v14H7V5Zm6.5 0H17v14h-3.5V5Z",
  skip: "M5 5.5v13a1 1 0 0 0 1.55.83L15 13.7V18.5h2.5v-13H15v4.8L6.55 4.67A1 1 0 0 0 5 5.5Z",
  more: "M12 7a2 2 0 1 1 0-4 2 2 0 0 1 0 4Zm0 7a2 2 0 1 1 0-4 2 2 0 0 1 0 4Zm0 7a2 2 0 1 1 0-4 2 2 0 0 1 0 4Z",
  mic: "M12 14a3 3 0 0 0 3-3V5a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3Zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.92V21h2v-3.08A7 7 0 0 0 19 11h-2Z",
  shuffle: "M17 3l4 4-4 4V8h-2.6l-2.2 2.9-1.25-1.66L13.4 6H17V3ZM3 6h4.6l9.8 12H17v-3l4 4-4 4v-3h-1.6L5.6 8H3V6Zm0 10h2.6l2.2-2.9 1.25 1.66L7.6 18H3v-2Z",
};

function icon(name, cls) {
  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  if (cls) svg.setAttribute("class", cls);
  const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
  path.setAttribute("d", ICONS[name]);
  svg.append(path);
  return svg;
}

/** Builds an element; strings become text nodes, so user data never turns into markup. */
function h(tag, props = {}, ...children) {
  const el = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key.startsWith("on")) el.addEventListener(key.slice(2), value);
    else if (key === "class") el.className = value;
    else if (key === "style") el.style.cssText = value;
    else if (key === "value") el.value = value;
    else if (key in el && typeof value !== "string") el[key] = value;
    else el.setAttribute(key, value === true ? "" : value);
  }
  for (const child of children.flat()) {
    if (child === null || child === undefined || child === false) continue;
    el.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
  return el;
}

function haptic(kind = "light") {
  if (kind === "success" || kind === "error") tg?.HapticFeedback?.notificationOccurred(kind);
  else tg?.HapticFeedback?.impactOccurred(kind);
}

let toastTimer;
function toast(message) {
  toastEl.textContent = message;
  toastEl.classList.add("show");
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2600);
}

class ApiError extends Error {
  constructor(code) {
    super(code);
    this.code = code;
  }
}

function errorText(error) {
  const code = error instanceof ApiError ? error.code : "network";
  return t.errors[code] || t.errors.unknown;
}

async function api(method, path, body) {
  const headers = { Authorization: `tma ${initData}` };
  let payload;
  if (body instanceof FormData) payload = body;
  else if (body !== undefined) {
    headers["Content-Type"] = "application/json";
    payload = JSON.stringify(body);
  }
  let response;
  try {
    response = await fetch(`../api${path}`, { method, headers, body: payload });
  } catch {
    throw new ApiError("network");
  }
  if (response.status === 204) return null;
  const data = await response.json().catch(() => null);
  if (!response.ok) throw new ApiError(data?.error || "unknown");
  return data;
}

/** Upload with progress (fetch has no upload progress). */
function upload(path, form, onProgress) {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open("POST", `../api${path}`);
    xhr.setRequestHeader("Authorization", `tma ${initData}`);
    xhr.responseType = "json";
    xhr.upload.onprogress = (e) => e.lengthComputable && onProgress(Math.round((e.loaded / e.total) * 100));
    xhr.onload = () => (xhr.status < 300 ? resolve(xhr.response) : reject(new ApiError(xhr.response?.error || (xhr.status === 413 ? "fileTooBig" : "unknown"))));
    xhr.onerror = () => reject(new ApiError("network"));
    xhr.send(form);
  });
}

/** Server times are UTC; older serializers drop the zone, so add it when missing. */
function utc(value) {
  return new Date(/[zZ]|[+-]\d\d:\d\d$/.test(value) ? value : `${value}Z`).getTime();
}

function clock(ms) {
  const s = Math.max(0, Math.floor(ms / 1000));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}

function trackSub(track) {
  const parts = [];
  if (track.artist) parts.push(track.artist);
  parts.push(track.addedBy ? track.addedBy : t.baseTrack);
  return parts.join(" · ");
}

// ---------- shell ----------

const TABS = ["air", "add", "mine", "stats"];

function renderTabs() {
  tabsEl.replaceChildren(
    ...TABS.map((tab) =>
      h("button", { type: "button", "aria-current": state.tab === tab ? "page" : null, onclick: () => go(tab) }, icon(tab), t.tabs[tab]),
    ),
  );
  tabsEl.hidden = false;
}

function go(tab) {
  if (state.tab === tab) return;
  haptic("light");
  state.tab = tab;
  window.scrollTo(0, 0);
  renderTabs();
  render();
  refresh();
}

function render() {
  const screens = { air: renderAir, add: renderAdd, mine: renderMine, stats: renderStats };
  view.replaceChildren(...[].concat(screens[state.tab]()));
}

async function refresh() {
  try {
    if (state.tab === "air") state.air = await api("GET", "/state");
    if (state.tab === "mine") state.mine = await api("GET", "/tracks/mine");
    if (state.tab === "stats") {
      state.stats = await api("GET", "/stats");
      if (state.me.isOwner) state.members = await api("GET", "/members");
    }
  } catch (error) {
    if (error.code === "unauthorized") toast(errorText(error));
    return;
  }
  // Do not rebuild the form while someone is filling it.
  if (state.tab !== "add") render();
}

// ---------- on air ----------

function renderAir() {
  const air = state.air;
  if (!air) return h("section", { class: "section" }, h("p", { class: "hint" }, t.loading));
  return [renderNow(air), renderQueue(air)];
}

function renderNow(air) {
  const now = air.now;
  const listenButton = h(
    "button",
    { class: "btn grow", type: "button", onclick: togglePlay, "aria-pressed": state.playing ? "true" : "false" },
    icon(state.playing ? "pause" : "play"),
    state.playing ? t.pause : t.listen,
  );

  const head = h(
    "div",
    { class: "now-meta" },
    h("span", { class: now ? "live" : "live off" }, now ? t.onAir : t.silence),
    h("span", {}, t.listeners(air.listeners)),
  );

  const body = now
    ? [
        h("div", {}, h("h1", { class: "now-title" }, now.track.title), now.track.artist && h("div", { class: "now-artist" }, now.track.artist)),
        h(
          "div",
          { class: "now-by" },
          now.track.addedBy ? t.addedBy(now.track.addedBy) : t.baseTrack,
          now.withIntro ? ` · ${t.withIntro}` : "",
        ),
        renderProgress(now),
      ]
    : [h("p", { class: "hint" }, t.silenceHint)];

  const actions = h("div", { class: "row" }, listenButton, now && renderSkip(air));

  return h("section", { class: "section now" }, head, ...body, actions, renderListenLink());
}

function renderProgress(now) {
  const started = utc(now.startedAt);
  const elapsed = h("span", { "data-elapsed": started });
  const total = now.track.durationMs;
  const fill = h("i", { "data-fill": total || "" });
  updateProgress(elapsed, fill);
  return h("div", { class: "progress" }, elapsed, h("div", { class: "bar" }, fill), h("span", {}, total ? clock(total) : ""));
}

function updateProgress(elapsedEl, fillEl) {
  const ms = Date.now() - Number(elapsedEl.dataset.elapsed);
  elapsedEl.textContent = clock(ms);
  const total = Number(fillEl.dataset.fill);
  fillEl.style.width = total ? `${Math.min(100, (ms / total) * 100)}%` : "0";
}

setInterval(() => {
  const elapsed = view.querySelector("[data-elapsed]");
  const fill = view.querySelector("[data-fill]");
  if (elapsed && fill) updateProgress(elapsed, fill);
}, 1000);

function renderSkip(air) {
  const skip = air.skip;
  if (state.me.isAdmin) {
    return h("button", { class: "btn soft", type: "button", onclick: doSkip }, icon("skip"), t.skipNow);
  }
  return h(
    "button",
    { class: "btn soft", type: "button", onclick: doSkip, disabled: skip?.voted, title: skip?.voted ? t.voted : null },
    icon("skip"),
    t.skip,
    skip ? h("span", { class: "count" }, t.skipVotes(skip.votes, skip.needed)) : null,
  );
}

async function doSkip() {
  haptic("medium");
  try {
    const result = await api("POST", "/skip");
    if (result.status === "alreadyVoted" || result.status === "counted") toast(`${t.voted}: ${t.skipVotes(result.votes, result.needed)}`);
    else haptic("success");
  } catch (error) {
    toast(errorText(error));
  }
  refresh();
}

function renderListenLink() {
  const link = state.me.streamLink;
  return h(
    "details",
    { class: "listen", open: state.listenOpen, ontoggle: (e) => (state.listenOpen = e.target.open) },
    h("summary", {}, t.backgroundTitle),
    h("p", { class: "hint" }, t.backgroundHint),
    h("div", { class: "link-box" }, link),
    h(
      "div",
      { class: "row" },
      h("button", { class: "btn soft small", type: "button", onclick: () => copy(link) }, t.copyLink),
      h("button", { class: "btn plain small", type: "button", onclick: rotateLink }, t.newLink),
    ),
  );
}

async function copy(text) {
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    const area = h("textarea", { style: "position:fixed;opacity:0" }, text);
    document.body.append(area);
    area.select();
    document.execCommand("copy");
    area.remove();
  }
  haptic("success");
  toast(t.copied);
}

async function rotateLink() {
  try {
    const result = await api("POST", "/stream-link");
    state.me.streamLink = result.streamLink;
    if (state.playing) startPlayer();
    toast(t.newLinkDone);
    render();
  } catch (error) {
    toast(errorText(error));
  }
}

function togglePlay() {
  haptic("medium");
  if (state.playing) {
    player.pause();
    player.removeAttribute("src");
    player.load();
    state.playing = false;
  } else {
    startPlayer();
  }
  render();
}

function startPlayer() {
  // A fresh URL each time: live streams must not resume from a stale buffer.
  player.src = `${state.me.streamLink}&t=${Date.now()}`;
  state.playing = true;
  player.play().catch(() => {
    state.playing = false;
    render();
  });
}

player.addEventListener("error", () => {
  if (state.playing) {
    state.playing = false;
    render();
  }
});

function renderQueue(air) {
  const admin = state.me.isAdmin;
  const head = h(
    "div",
    { class: "section-head" },
    h("h2", {}, t.upNext),
    admin && air.upcoming.length > 1
      ? h("button", { class: "btn plain small", type: "button", onclick: shuffle }, icon("shuffle"), t.shuffle)
      : null,
  );

  if (air.upcoming.length === 0) {
    return h("section", { class: "section" }, head, h("p", { class: "hint" }, t.queueEmpty));
  }

  const items = air.upcoming.map((track, index) =>
    h(
      "li",
      { class: "item" },
      h("span", { class: "num" }, index + 1),
      h(
        "div",
        { class: "body" },
        h("div", { class: "title" }, track.intro ? icon("mic", "mic") : null, track.title),
        h("div", { class: "sub" }, trackSub(track)),
      ),
      admin || track.mine
        ? h("button", { class: "icon-btn", type: "button", "aria-label": track.title, onclick: () => queueMenu(track, index, air.upcoming.length) }, icon("more"))
        : h("span"),
    ),
  );

  const rest = air.upcomingCount - air.upcoming.length;
  return h("section", { class: "section" }, head, h("ol", { class: "list" }, items), rest > 0 ? h("p", { class: "hint" }, t.more(rest)) : null);
}

function queueMenu(track, index, total) {
  const admin = state.me.isAdmin;
  const actions = [];
  if (admin && index > 0) actions.push([t.makeNext, () => move(track, 1)]);
  if (admin && index > 1) actions.push([t.moveUp, () => move(track, index)]);
  if (admin && index < total - 1) actions.push([t.moveDown, () => move(track, index + 2)]);
  if (track.canEdit) actions.push([t.remove, () => confirmRemove(track), "danger"]);
  openSheet(
    h("h3", {}, track.title),
    ...actions.map(([label, run, kind]) =>
      h("button", { class: `btn wide ${kind || "soft"}`, type: "button", onclick: () => { closeSheet(); run(); } }, label),
    ),
    h("button", { class: "btn wide plain", type: "button", onclick: closeSheet }, t.cancel),
  );
}

async function move(track, place) {
  try {
    await api("POST", `/queue/${track.id}/move`, { place });
    haptic("success");
    toast(t.moved);
  } catch (error) {
    toast(errorText(error));
  }
  refresh();
}

async function shuffle() {
  try {
    await api("POST", "/queue/shuffle");
    haptic("success");
    toast(t.shuffled);
  } catch (error) {
    toast(errorText(error));
  }
  refresh();
}

function confirmRemove(track) {
  openSheet(
    h("h3", {}, t.removeConfirm(track.title)),
    h(
      "button",
      {
        class: "btn wide danger",
        type: "button",
        onclick: async () => {
          closeSheet();
          try {
            await api("DELETE", `/tracks/${track.id}`);
            haptic("success");
            toast(t.removed);
          } catch (error) {
            toast(errorText(error));
          }
          refresh();
        },
      },
      t.remove,
    ),
    h("button", { class: "btn wide plain", type: "button", onclick: closeSheet }, t.cancel),
  );
}

// ---------- sheet ----------

function openSheet(...children) {
  sheetEl.replaceChildren(h("div", { class: "sheet-panel", role: "dialog", "aria-modal": "true" }, ...children));
  sheetEl.hidden = false;
  sheetEl.querySelector("button")?.focus();
  tg?.BackButton?.show();
}

function closeSheet() {
  sheetEl.hidden = true;
  sheetEl.replaceChildren();
  tg?.BackButton?.hide();
}

sheetEl.addEventListener("click", (e) => e.target === sheetEl && closeSheet());
document.addEventListener("keydown", (e) => e.key === "Escape" && !sheetEl.hidden && closeSheet());
tg?.BackButton?.onClick(closeSheet);

// ---------- add ----------

function newForm() {
  return { source: "file", file: null, title: "", artist: "", link: "", intro: introForm(), busy: null };
}

function introForm(intro) {
  return {
    kind: intro?.kind === "Voice" ? "voice" : intro?.kind === "Tts" ? "text" : "none",
    text: intro?.text || "",
    placement: intro?.placement || "BeforeTrack",
    voice: null,
    voiceUrl: null,
    recording: null,
    keepVoice: intro?.kind === "Voice",
  };
}

function segmented(options, value, onChange) {
  return h(
    "div",
    { class: "segmented", role: "group" },
    options.map(([key, label]) =>
      h("button", { type: "button", "aria-pressed": key === value ? "true" : "false", onclick: () => { haptic("light"); onChange(key); } }, label),
    ),
  );
}

function guessNames(fileName) {
  const base = fileName.replace(/\.[^.]+$/, "").replace(/_/g, " ").trim();
  const dash = base.indexOf(" - ");
  return dash > 0 ? { artist: base.slice(0, dash).trim(), title: base.slice(dash + 3).trim() } : { artist: "", title: base };
}

function renderAdd() {
  const form = state.form;
  const rerender = () => render();

  const source = h(
    "section",
    { class: "section" },
    h("h2", {}, t.addTitle),
    segmented([["file", t.sourceFile], ["link", t.sourceLink]], form.source, (key) => { form.source = key; rerender(); }),
    form.source === "file" ? renderFilePicker(form) : renderLinkInput(form),
  );

  const intro = renderIntroEditor(form.intro, rerender);

  const submit = h(
    "div",
    { class: "submit-bar" },
    h("button", { class: "btn wide", type: "button", onclick: submitAdd, disabled: Boolean(form.busy) }, form.busy || t.submit),
  );

  return [source, intro, submit];
}

function renderFilePicker(form) {
  const input = h("input", {
    type: "file",
    accept: "audio/*,.mp3,.m4a,.aac,.ogg,.oga,.opus,.flac,.wav",
    hidden: true,
    onchange: () => {
      const file = input.files?.[0];
      if (!file) return;
      form.file = file;
      const guess = guessNames(file.name);
      form.title = guess.title;
      form.artist = guess.artist;
      render();
    },
  });

  const drop = h(
    "label",
    { class: form.file ? "drop has-file" : "drop" },
    input,
    form.file
      ? [h("strong", {}, form.file.name), h("small", {}, `${(form.file.size / 1048576).toFixed(1)} MB · ${t.changeFile}`)]
      : [h("strong", {}, t.pickFile), h("small", {}, t.pickFileHint(state.me.maxUploadMegabytes))],
  );

  if (!form.file) return drop;

  return [
    drop,
    h("label", { class: "field" }, h("span", {}, t.trackTitle), h("input", { class: "input", value: form.title, maxlength: 200, oninput: (e) => (form.title = e.target.value) })),
    h("label", { class: "field" }, h("span", {}, t.trackArtist), h("input", { class: "input", value: form.artist, maxlength: 200, oninput: (e) => (form.artist = e.target.value) })),
  ];
}

function renderLinkInput(form) {
  const hosts = state.me.allowedLinkHosts.join(", ");
  return h(
    "label",
    { class: "field" },
    h("span", {}, t.linkLabel),
    h("input", {
      class: "input",
      type: "url",
      inputmode: "url",
      placeholder: "https://youtu.be/…",
      value: form.link,
      oninput: (e) => (form.link = e.target.value),
    }),
    h("p", { class: "hint" }, t.linkHint(hosts)),
  );
}

/** The intro part, shared by the add form and the "edit intro" sheet. */
function renderIntroEditor(intro, rerender) {
  const parts = [
    h("h2", {}, t.introTitle),
    segmented([["none", t.introNone], ["voice", t.introVoice], ["text", t.introText]], intro.kind, (key) => { intro.kind = key; rerender(); }),
  ];

  if (intro.kind === "none") parts.push(h("p", { class: "hint" }, t.introNoneHint));
  if (intro.kind === "voice") parts.push(renderRecorder(intro, rerender));
  if (intro.kind === "text") {
    const max = state.me.maxIntroLength;
    const counter = h("div", { class: "counter" }, `${intro.text.length} / ${max}`);
    parts.push(
      h("p", { class: "hint" }, t.introTextHint),
      h("textarea", {
        class: "textarea",
        placeholder: t.introTextPlaceholder,
        maxlength: max,
        value: intro.text,
        oninput: (e) => {
          intro.text = e.target.value;
          counter.textContent = `${intro.text.length} / ${max}`;
          counter.classList.toggle("over", intro.text.length > max);
        },
      }),
      counter,
    );
  }

  if (intro.kind !== "none") {
    parts.push(
      h("h2", {}, t.placementTitle),
      segmented([["BeforeTrack", t.placementBefore], ["OverTrackStart", t.placementOver]], intro.placement, (key) => { intro.placement = key; rerender(); }),
    );
  }

  return h("section", { class: "section" }, parts);
}

function renderRecorder(intro, rerender) {
  const fileInput = h("input", {
    type: "file",
    accept: "audio/*",
    hidden: true,
    onchange: () => {
      const file = fileInput.files?.[0];
      if (file) setVoice(intro, file, file.name);
      rerender();
    },
  });
  const uploadLink = h("button", { class: "file-link", type: "button", onclick: () => fileInput.click() }, t.uploadVoice);

  if (intro.recording) {
    const timer = h("span", { class: "timer", "data-rec": intro.recording.started }, "0:00");
    return h(
      "div",
      { class: "recorder" },
      h("div", { class: "row" }, h("span", { class: "rec-dot" }), timer, h("button", { class: "btn grow", type: "button", onclick: () => stopRecording(intro) }, t.stopRecording)),
    );
  }

  const recordButton = h(
    "button",
    { class: intro.voice || intro.keepVoice ? "btn soft grow" : "btn grow", type: "button", onclick: () => startRecording(intro, rerender) },
    icon("mic"),
    intro.voice || intro.keepVoice ? t.rerecord : t.record,
  );

  return h(
    "div",
    { class: "recorder" },
    intro.voiceUrl ? h("audio", { class: "preview", controls: true, src: intro.voiceUrl }) : null,
    h("div", { class: "row" }, recordButton),
    fileInput,
    uploadLink,
  );
}

setInterval(() => {
  const timer = view.querySelector("[data-rec]") || sheetEl.querySelector("[data-rec]");
  if (timer) timer.textContent = clock(Date.now() - Number(timer.dataset.rec));
}, 250);

function setVoice(intro, blob, name) {
  if (intro.voiceUrl) URL.revokeObjectURL(intro.voiceUrl);
  intro.voice = { blob, name };
  intro.voiceUrl = URL.createObjectURL(blob);
  intro.keepVoice = false;
}

async function startRecording(intro, rerender) {
  haptic("medium");
  let stream;
  try {
    stream = await navigator.mediaDevices.getUserMedia({ audio: true });
  } catch {
    toast(t.recordingFailed);
    return;
  }
  const type = ["audio/webm;codecs=opus", "audio/mp4", "audio/ogg;codecs=opus"].find((m) => window.MediaRecorder?.isTypeSupported?.(m));
  const recorder = new MediaRecorder(stream, type ? { mimeType: type } : undefined);
  const chunks = [];
  recorder.ondataavailable = (e) => e.data.size && chunks.push(e.data);
  recorder.onstop = () => {
    stream.getTracks().forEach((track) => track.stop());
    const mime = recorder.mimeType || type || "audio/webm";
    const extension = mime.includes("mp4") ? "m4a" : mime.includes("ogg") ? "ogg" : "webm";
    setVoice(intro, new Blob(chunks, { type: mime }), `intro.${extension}`);
    intro.recording = null;
    rerender();
  };
  recorder.start();
  intro.recording = { recorder, started: Date.now() };
  rerender();
}

function stopRecording(intro) {
  haptic("light");
  intro.recording?.recorder.stop();
}

/** Checks the intro part; returns an error text or null. */
function introProblem(intro) {
  if (intro.recording) return t.stopRecording;
  if (intro.kind === "voice" && !intro.voice && !intro.keepVoice) return t.recordFirst;
  if (intro.kind === "text" && !intro.text.trim()) return t.writeText;
  return null;
}

/** Saves the intro of a track; returns true when the host voice could not be rendered yet. */
async function saveIntro(trackId, intro, existing) {
  if (intro.kind === "none") {
    if (existing) await api("DELETE", `/tracks/${trackId}/intro`);
    return false;
  }
  if (intro.kind === "text") {
    const saved = await api("PUT", `/tracks/${trackId}/intro/text`, { text: intro.text.trim(), placement: intro.placement });
    return !saved.intro?.hasAudio;
  }
  if (intro.voice) {
    const body = new FormData();
    body.append("file", intro.voice.blob, intro.voice.name);
    body.append("placement", intro.placement);
    await api("PUT", `/tracks/${trackId}/intro/voice`, body);
  } else if (existing) {
    await api("PUT", `/tracks/${trackId}/intro/placement`, { placement: intro.placement });
  }
  return false;
}

async function submitAdd() {
  const form = state.form;
  const problem =
    form.source === "file" && !form.file ? t.chooseFile :
    form.source === "link" && !form.link.trim() ? t.enterLink :
    introProblem(form.intro);
  if (problem) {
    haptic("error");
    toast(problem);
    return;
  }

  const setBusy = (text) => {
    form.busy = text;
    render();
  };

  try {
    let track;
    if (form.source === "file") {
      const body = new FormData();
      body.append("file", form.file, form.file.name);
      body.append("title", form.title);
      body.append("artist", form.artist);
      setBusy(t.uploading(0));
      track = await upload("/tracks/file", body, (p) => {
        form.busy = t.uploading(p);
        const button = view.querySelector(".submit-bar .btn");
        if (button) button.textContent = form.busy;
      });
    } else {
      setBusy(t.saving);
      track = await api("POST", "/tracks/link", { url: form.link.trim() });
    }

    setBusy(t.saving);
    const noSpeech = await saveIntro(track.id, form.intro, false);
    haptic("success");
    toast(noSpeech ? t.introSavedNoSpeech : form.source === "file" ? t.addedFile : t.addedLink);
    if (form.intro.voiceUrl) URL.revokeObjectURL(form.intro.voiceUrl);
    state.form = newForm();
    state.tab = "mine";
    renderTabs();
    render();
    refresh();
  } catch (error) {
    haptic("error");
    toast(errorText(error));
    form.busy = null;
    render();
  }
}

// ---------- my tracks ----------

function renderMine() {
  if (!state.mine) return h("section", { class: "section" }, h("p", { class: "hint" }, t.loading));
  if (state.mine.length === 0) return h("section", { class: "section" }, h("p", { class: "hint" }, t.mineEmpty));

  const lifetime = state.me.trackLifetimeDays;
  const items = state.mine.map((track) => {
    const status = track.state === "Pending"
      ? t.statePending
      : `${t.stateReady}, ${t.archiveIn(Math.max(0, lifetime - Math.floor((Date.now() - utc(track.addedAt)) / 86400000)))}`;
    const intro = track.intro
      ? `${t.introLine[track.intro.kind]}, ${t.placementLine[track.intro.placement]}`
      : t.introLine.None;
    return h(
      "li",
      { class: "item no-num" },
      h(
        "div",
        { class: "body" },
        h("div", { class: "title" }, track.title),
        h("div", { class: "sub" }, [track.artist, status].filter(Boolean).join(" · ")),
        h("div", { class: "sub" }, intro),
      ),
      h("button", { class: "icon-btn", type: "button", "aria-label": track.title, onclick: () => mineMenu(track) }, icon("more")),
    );
  });

  return h("section", { class: "section" }, h("ul", { class: "list" }, items));
}

function mineMenu(track) {
  openSheet(
    h("h3", {}, track.title),
    h("button", { class: "btn wide soft", type: "button", onclick: () => editIntro(track) }, t.editIntro),
    h("button", { class: "btn wide danger", type: "button", onclick: () => confirmRemove(track) }, t.remove),
    h("button", { class: "btn wide plain", type: "button", onclick: closeSheet }, t.cancel),
  );
}

function editIntro(track) {
  const intro = introForm(track.intro);
  let busy = false;
  const draw = () => {
    const editor = renderIntroEditor(intro, draw);
    editor.classList.remove("section");
    editor.style.cssText = "display:grid;gap:12px";
    sheetEl.querySelector(".sheet-panel").replaceChildren(
      h("h3", {}, track.title),
      editor,
      h("button", { class: "btn wide", type: "button", disabled: busy, onclick: save }, busy ? t.saving : t.save),
      h("button", { class: "btn wide plain", type: "button", onclick: closeSheet }, t.cancel),
    );
  };
  const save = async () => {
    const problem = introProblem(intro);
    if (problem) {
      haptic("error");
      toast(problem);
      return;
    }
    busy = true;
    draw();
    try {
      const noSpeech = await saveIntro(track.id, intro, Boolean(track.intro));
      haptic("success");
      toast(noSpeech ? t.introSavedNoSpeech : t.introSaved);
      closeSheet();
      refresh();
    } catch (error) {
      haptic("error");
      toast(errorText(error));
      busy = false;
      draw();
    }
  };
  openSheet(h("div"));
  draw();
}

// ---------- stats ----------

function renderStats() {
  const stats = state.stats;
  if (!stats) return h("section", { class: "section" }, h("p", { class: "hint" }, t.loading));

  const rows = state.statsRange === "week" ? stats.week : stats.allTime;
  const top = rows[0]?.seconds || 1;
  const list = rows.length
    ? h(
        "div",
        {},
        rows.map((row) =>
          h(
            "div",
            { class: "rank" },
            h("span", {}, row.name),
            h("span", { class: "time" }, t.duration(row.seconds)),
            h("div", { class: "bar" }, h("i", { style: `width:${Math.max(2, (row.seconds / top) * 100)}%` })),
          ),
        ),
      )
    : h("p", { class: "hint" }, t.statsEmpty);

  const sections = [
    h(
      "section",
      { class: "section" },
      segmented([["week", t.week], ["all", t.allTime]], state.statsRange, (key) => { state.statsRange = key; render(); }),
      list,
    ),
  ];

  if (state.me.isOwner && state.members) sections.push(renderMembers(state.members));
  return sections;
}

function renderMembers(members) {
  const items = members.map((member) =>
    h(
      "li",
      { class: "item no-num" },
      h(
        "div",
        { class: "body" },
        h("div", { class: "title" }, member.name),
        h("div", { class: "sub" }, [member.username && `@${member.username}`, member.isOwner && t.owner].filter(Boolean).join(" · ")),
      ),
      h(
        "label",
        { class: "switch", title: t.admin },
        h("input", {
          type: "checkbox",
          role: "switch",
          "aria-label": `${t.admin}: ${member.name}`,
          checked: member.isAdmin,
          disabled: member.isOwner,
          onchange: async (e) => {
            try {
              await api("PUT", `/members/${member.telegramId}/admin`, { isAdmin: e.target.checked });
              haptic("success");
              toast(t.adminChanged);
            } catch (error) {
              e.target.checked = !e.target.checked;
              toast(errorText(error));
            }
          },
        }),
        h("i"),
      ),
    ),
  );
  return h("section", { class: "section" }, h("div", { class: "section-head" }, h("h2", {}, t.members), h("span", { class: "hint" }, t.admin)), h("ul", { class: "list" }, items));
}

// ---------- start ----------

function showMessage(text, retry) {
  document.getElementById("app").removeAttribute("aria-busy");
  view.replaceChildren(
    h(
      "div",
      { class: "center" },
      h("div", {}, h("div", { class: "brand" }, "AbobaRadio"), h("p", { class: "hint" }, text), retry && h("p", {}, h("button", { class: "btn soft", type: "button", onclick: retry }, t.retry))),
    ),
  );
}

async function start() {
  tg?.ready();
  tg?.expand();
  if (!initData) {
    showMessage(t.openInTelegram);
    return;
  }

  showMessage(t.loading);
  try {
    state.me = await api("GET", "/me");
  } catch (error) {
    showMessage(error.code === "unauthorized" ? errorText(error) : t.loadFailed, error.code === "unauthorized" ? null : start);
    return;
  }

  document.getElementById("app").removeAttribute("aria-busy");
  renderTabs();
  render();
  await refresh();

  // Keep the air fresh while the page is visible.
  setInterval(() => {
    if (!document.hidden && state.tab === "air" && sheetEl.hidden) refresh();
  }, 5000);
  document.addEventListener("visibilitychange", () => !document.hidden && refresh());
}

start();
