// Builds the Babel14 mock-up window from Windows/BabelWindow.cs, so every screenshot and the walkthrough show the
// same thing. Sample settings: incoming translated into English, languages you write in = Japanese, English (so the
// compose box and /babel send target Japanese), 22 of the 24 default channels watched (Yell and Shout off).
// Phrasebook answers are the plugin's own (Services/PhraseBook.cs, read with a scratch console run): 150 lines,
// "よろしくお願いします" -> "Hi, nice to meet you!", "thanks for the party" (Casual) -> "PTありでした！".
(() => {
  const C = { gold: "#f5b041", crimson: "#ff2a44", red: "#ff0000", green: "#00cc22", grey: "#b3b3b3", orange: "#ffb500" };
  const esc = (s) => String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
  const ICON = { lang: "\u6587", trash: "\u2716", plus: "+", check: "\u2713", plug: "\u26a1", eraser: "\u232b", plane: "\u27a4" };

  const btn = (label, kind, icon, off) => `<span class="mb ${kind}${off ? " disabled" : ""}">${icon ? `<span class="ic">${ICON[icon]}</span>` : ""}${esc(label)}</span>`;
  const sw = (label, on) => `<span class="sw ${on ? "on" : "off"}"><span class="track"><span class="thumb"></span></span>${esc(label)}</span>`;
  const chip = (label, on) => `<span class="chip${on ? " on" : ""}">${on ? "\u2713 " : ""}${esc(label)}</span>`;
  const combo = (value, w, label, popup) => `<span class="frame combo" style="width:${w}px">${esc(value)}</span>${label ? `<span>${esc(label)}</span>` : ""}${popup || ""}`;
  const input = (value, w, label, hint) => `<span class="frame${value ? "" : " hint"}" style="width:${w}px">${esc(value || hint || "")}</span>${label ? `<span>${esc(label)}</span>` : ""}`;
  const row = (...xs) => `<div class="row">${xs.join("")}</div>`;
  const t = (s, cls) => `<div class="t${cls ? " " + cls : ""}">${esc(s)}</div>`;
  const help = `<span class="help">(?)</span>`;
  const badge = (s, c) => `<span class="badge" style="background:${c}">${esc(s)}</span>`;
  const callout = (s, c) => `<div class="kcallout" style="border-color:${c};color:${c}">${esc(s)}</div>`;
  const section = (title, num) => `<div class="sec"><span class="dia"></span><span class="num">${num}</span><span class="slash"> / </span><span class="title">${esc(title.toUpperCase())}</span><span class="rule"></span></div>`;
  const slider = (v, min, max, w, label, text) => {
    const x = 2 + ((v - min) / (max - min)) * (w - 16); // grab position from the value and the code's 1-30 s range
    return `<span class="frame center" style="width:${w}px"><span class="grab" style="left:${x}px"></span><span>${esc(text)}</span></span><span>${esc(label)}</span>`;
  };

  const WIN = { left: 700, top: 56, width: 560, height: 620 };
  const win = (tab, unseen, body, opts = {}) => {
    const p = { ...WIN, ...opts };
    const chat = unseen > 0 && tab !== "Chat" ? `Chat (${unseen})` : "Chat";
    const tabs = `<div class="tabs"><span class="tab${tab === "Chat" ? " on" : ""}">${chat}</span><span class="tab${tab === "Settings" ? " on" : ""}">Settings</span></div>`;
    return `<div class="mk-window" style="left:${p.left}px;top:${p.top}px;width:${p.width}px;height:${p.height}px">` +
      `<div class="mk-title"><span class="tri">\u25bc</span><span>Babel14</span><span class="x">\u2715</span></div>` +
      `<div class="mk-body">${tabs}${body}</div></div>`;
  };

  // ---- the feed: one record per FeedEntry (Kind, Channel, Sender, Original, Translated, From)
  const FEED = [
    { time: "21:04", kind: "in", channel: "Party", sender: "Wol Companion", tr: "Hi, nice to meet you!", orig: "よろしくお願いします", from: "phrasebook" },
    { time: "21:05", kind: "in", channel: "Party", sender: "Wol Wanderer", tr: "First time on this Savage fight, so sorry in advance if I slip up.", orig: "この零式初見です、迷惑かけたらすみません" },
    { time: "21:05", kind: "out", channel: "Japanese", tr: "大丈夫、ゆっくり行こう！", orig: "No worries, we'll take it slow!" },
    { time: "21:31", kind: "in", channel: "Tell", sender: "Wol Traveller", tr: "Are you free for a roulette after this?", orig: "このあとルーレット行けますか？" },
    { time: "21:32", kind: "out", channel: "Japanese", tr: "いいよ、クリアしたら誘ってね！", orig: "Sure, invite me once we clear!" },
    { time: "21:58", kind: "in", channel: "Party", sender: "Wol Companion", tr: "Good work, thanks!", orig: "お疲れ様でした", from: "phrasebook" },
    { time: "21:58", kind: "out", channel: "Japanese", tr: "PTありでした！", orig: "thanks for the party", from: "phrasebook" },
  ];
  const entry = (e) => {
    const c = e.kind === "in" ? C.gold : e.kind === "out" ? C.crimson : C.red;
    const head = e.kind === "in" ? `${e.channel}  ${e.sender}` : e.kind === "out" ? `You \u2192 ${e.channel}` : "Error";
    return `<div class="entry" style="--c:${c}"><div class="head"><span class="who">${esc(head)}</span>${e.from && e.kind !== "err" ? `<span class="dis">${e.from}</span>` : ""}<span class="time">${e.time}</span></div>` +
      `<div class="tr">${esc(e.tr)}</div>${e.orig ? `<div class="orig">${esc(e.orig)}</div>` : ""}</div>`;
  };

  // BabelWindow.DrawChatTab: badges, the next-slot note, Clear on the right; the bordered feed; the compose block.
  const chatTab = (o) => {
    const entries = o.entries || FEED;
    const status = row(badge("Incoming on \u00b7 22 channels", C.green), badge("1 request / 4 s", C.gold),
      o.wait ? `<span class="dis">next in ${o.wait} s</span>` : "", `<span style="margin-left:auto">${btn("Clear", "text", "trash", entries.length === 0)}</span>`);
    const feed = entries.length === 0
      ? `<div class="feed"><div class="scroll"><div class="empty-state">No translations yet. Foreign lines in your watched channels appear here.</div></div></div>`
      : `<div class="feed"><div class="scroll">${entries.map(entry).join("")}</div></div>`;
    const half = 263;
    const compose = row(combo("Japanese", half), combo("Casual - party chat", half)) +
      `<div class="multi" style="height:57px${o.text ? "" : ";color:rgba(190,198,220,0.78)"}">${esc(o.text || "Write in your language, Enter to translate...")}</div>` +
      row(btn(o.sending ? "Translating..." : "Translate & copy", "filled", "lang", o.sending), o.status ? `<span class="dis">${esc(o.status)}</span>` : "");
    return status + `<div style="height:4px"></div>` + feed + compose;
  };

  const MODELS = [
    "openrouter/free - free (rotates between free models)", "google/gemma-4-31b-it:free - free",
    "nvidia/nemotron-3.5-lightning:free - free", "inclusionai/ling-3.0-flash - $0.02 / $0.06 per 1M",
    "z-ai/glm-5.3-flash - $0.03 / $0.09 per 1M", "qwen/qwen3.7-flash - $0.03 / $0.13 per 1M - recommended",
    "mistralai/mistral-nemo - $0.03 / $0.03 per 1M", "mistral-small-24b-instruct-2501 - $0.05 / $0.08 per 1M",
    "openai/gpt-5-nano - $0.05 / $0.40 per 1M", "google/gemini-2.5-flash-lite - $0.10 / $0.40 per 1M",
    "anthropic/claude-haiku-5.5 - $0.10 / $0.50 per 1M", "Custom - type any model slug",
  ];
  const CHANNELS = ["Say", "Yell", "Shout", "TellIncoming", "Party", "CrossParty", "Alliance", "NoviceNetwork",
    "Ls1", "Ls2", "Ls3", "Ls4", "Ls5", "Ls6", "Ls7", "Ls8",
    "CrossLinkShell1", "CrossLinkShell2", "CrossLinkShell3", "CrossLinkShell4", "CrossLinkShell5", "CrossLinkShell6", "CrossLinkShell7", "CrossLinkShell8"];
  const OFF = ["Yell", "Shout"];

  // BabelWindow.DrawSettingsTab, sections 01-07 in code order. o.model: "open" shows the Model popup, "custom" the slug.
  const settings = (o = {}) => {
    const model = o.model === "custom" ? MODELS[11] : MODELS[5];
    const popup = o.model === "open" ? `<div class="popup" style="left:0;top:24px;width:350px">${MODELS.map((m, i) => `<div${i === 5 ? ' class="sel"' : ""}>${esc(m)}</div>`).join("")}</div>` : "";
    let h = section("LLM backend", "01") +
      row(input("https://openrouter.ai/api/v1", 320, "Base URL")) +
      row(combo(model, 320, "Model", popup));
    if (o.model === "custom")
      h += row(input("deepseek/deepseek-chat-v3.1", 320, "Model slug")) + t("Any OpenRouter model id, e.g. vendor/model or vendor/model:free.", "dis");
    h += row(input("", 320, "API key"), help) +
      row(btn("Test connection", "tonal", "plug"), `<span style="color:${C.green}">OK - model replied: Hello, nice to meet you!</span>`) +
      section("Rate limit", "02") +
      row(slider(4, 1, 30, 320, "Seconds between requests", "4.0 s")) +
      t("At most 15 requests a minute; lines beyond that wait their turn (up to 8 incoming, the rest are skipped). Phrasebook and memory answers need no request and never wait. OpenRouter allows 20 a minute on free models.", "dis") +
      section("Languages", "03") +
      row(combo("English", 200, "Translate incoming into")) +
      t("Languages you write in (the first is the default target)") +
      row(combo("Japanese", 200), btn("Remove", "text", "trash")) +
      row(combo("English", 200), btn("Remove", "text", "trash")) +
      row(btn("Add language", "tonal", "plus")) +
      section("Incoming chat", "04") +
      callout("When this is on, messages from the channels picked below, private and group chat included, are sent to the configured LLM provider, which may keep or process them under its privacy policy.", C.orange) +
      row(sw("Translate incoming chat", true)) +
      t("Translations appear in the Chat tab of this window only, never in game chat.", "dis") +
      t("Watched channels") +
      `<div class="chips">${CHANNELS.map((c) => chip(c, !OFF.includes(c))).join("")}</div>` +
      section("Phrasebook and memory", "05") +
      row(sw("Built-in phrasebook (150 common lines)", true), help) +
      row(sw("Remember translations (148 saved, 6 reused this session)", true), help) +
      row(btn("Clear memory", "outlined", "eraser")) +
      section("Discord", "06") +
      row(badge("Discord Bridge not loaded", C.grey)) +
      t("Nothing can be sent until the Discord Bridge plugin is loaded.", "dis") +
      row(sw("Send incoming translations to Discord", false)) +
      row(sw("Send my outgoing translations to Discord", false)) +
      row(btn("Send a test line", "tonal", "plane"), `<span class="dis">Nothing sent yet.</span>`) +
      section("Window", "07") +
      row(sw("Frosted window", false), help);
    return `<div class="settings"><div class="inner" style="top:${-(o.scroll || 0)}px">${h}</div></div>`;
  };

  const chatLog = (lines, typed) => `<div class="chatbox"><div class="cap">Game chat (illustration)</div>` +
    lines.map(([cls, who, text]) => `<div class="${cls}">${esc(who)}: ${esc(text)}</div>`).join("") +
    (typed ? `<div class="input">${esc(typed)}</div>` : "") + `</div>`;
  const CHAT = [
    ["party", "(1) Wol Companion", "よろしくお願いします"],
    ["party", "(2) Wol Wanderer", "この零式初見です、迷惑かけたらすみません"],
    ["party", "(3) Wol Adventurer", "大丈夫、ゆっくり行こう！"],
    ["tell", ">> Wol Traveller", "このあとルーレット行けますか？"],
  ];

  // After mounting: the feed follows the newest line (scrolled to the bottom once it overflows, as SetScrollHereY does)
  // and any child whose content is taller than it gets ImGui's scrollbar, its grab sized client / content.
  const finish = (root) => {
    root.querySelectorAll(".feed").forEach((f) => {
      const s = f.querySelector(".scroll");
      if (s.scrollHeight <= s.clientHeight) return;
      f.classList.add("bar");
      s.scrollTop = s.scrollHeight;
      const h = f.clientHeight, grab = Math.max(20, (h * h) / s.scrollHeight);
      f.insertAdjacentHTML("beforeend", `<div class="vscroll"><div class="grab" style="top:${h - grab}px;height:${grab}px"></div></div>`);
    });
    root.querySelectorAll(".settings").forEach((st) => {
      const inner = st.querySelector(".inner"), h = st.clientHeight, full = inner.scrollHeight;
      if (full <= h) return;
      st.classList.add("bar");
      const top = Math.min(-parseFloat(inner.style.top || "0"), full - h + 14), grab = Math.max(20, (h * h) / full); // ImGui never scrolls past the end
      inner.style.top = `${-top}px`;
      st.insertAdjacentHTML("beforeend", `<div class="vscroll"><div class="grab" style="top:${(top / full) * h}px;height:${grab}px"></div></div>`);
    });
  };

  window.BABEL = { FEED, C, win, chatTab, settings, chatLog, CHAT, entry, esc, finish };
})();
