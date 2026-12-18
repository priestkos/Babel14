# Babel14

<img src="images/icon.png" width="96">

Two-way in-game chat translation for FFXIV, powered by any OpenAI-compatible LLM API.

`/babel` · Dalamud API 15 · .NET 10

> **No support will be provided. This software is to be used as is, without warranty of any kind.**

## What it does

- **Incoming** — opt-in foreign chat in selected channels is translated into the **Chat tab of the Babel14 window**: channel, speaker, time, the translation and the original under it. Nothing is printed to game chat. A reply that is just the original text is suppressed. Lines your own character sends (such as a pasted outgoing translation) are never sent for translation.
- **Outgoing** — write in the compose box under the feed or use `/babel send <text>`; the translation is added to the feed and copied to the clipboard for pasting into the game chat box.
- **Rate limit** — model requests go out at most one per **4 s** by default (1–30 s in Settings), so a busy channel is translated slowly instead of in a burst.
- **Tone** — outgoing translations are written in the register you pick beside the compose box: **Casual** (party chat, the default), **Polite** or **Serious** conversation, **Official** (FC notices, event posts) or **Formal** (keigo). Incoming chat always keeps the speaker's own tone.
- **Fewer requests** — a built-in phrasebook answers the lines chat repeats all day (`よろしくお願いします`, `お疲れ様でした`, `thanks for the party`, `brb` …) with no request at all, and passes game terms found in longer lines (`零式`, `頭割り`, `tank swap` …) to the model so they always come out the same. Every reply the model gives is remembered, so the same line in the same language and tone is never paid for twice.
- **Discord** — optionally hands incoming and/or outgoing translations to the [Discord Bridge](https://github.com/reiichi001/Dalamud.DiscordBridge) plugin, which posts them as `Babel14` to its channels set to the `ipc` chat type.
- **Any OpenAI-compatible endpoint** — anything that serves `POST {BaseUrl}/chat/completions`; the default is OpenRouter. OpenAI, DeepSeek or a local llama.cpp / LM Studio / KoboldCpp server should work the same way (not verified).

### Where translations appear (deliberate — do not change)

> [!IMPORTANT]
> **Every translation, incoming and outgoing, and every translation error appears only in the Babel14 window. Babel14 prints nothing to game chat: no `Echo` line, no follow-up in the original channel, no `(Babel)` or "unverified source" label.** This is the owner's deliberate decision (2026-12-18), so translations do not clutter the chat log. Do not move them back into chat, add a "print to chat" option or reintroduce a Babel label in a future change. The optional Discord relay is separate and stays.

### What it is not meant to do

- **It does not send chat for you.** Outgoing translations go to the window and the clipboard; you paste and send them yourself.
- **It does not print to game chat, or hide or replace the original line.** The original stays in chat untouched; the translation is in the window.
- **It does not send incoming chat out without an API key.** With the key field empty, incoming lines are never sent to a model (an outgoing translation you ask for is still sent, without a Bearer header). Phrasebook and memory answers still appear, since they need no request.
- **It does not post to Discord by itself.** Nothing goes to Discord unless you tick one of the two Discord boxes, and then only through the Discord Bridge plugin you already run; Babel14 makes no Discord connection of its own.
- **It does not detect languages itself.** The model decides; the only local filter is the Latin-script skip (see Limits).

## Screenshots

Screenshots are historical mock-ups illustrating the old UI, not captures from the live game; translations now appear only in the Babel14 window (Chat tab), the window uses the family's MaterialKos look, and channel choices are available in Settings.

| | |
| --- | --- |
| ![Translate tab — outgoing compose, target language, and success status](docs/screenshots/01-translate-tab.png) | **Translate tab** — after **Translate & Copy to Clipboard**: the Echo line is printed, the translation copied, the compose box cleared and the status line shows the result. |
| ![Settings tab — LLM backend, languages, translate incoming chat, test connection](docs/screenshots/02-settings-tab.png) | **Settings tab** — Base URL, Model, API Key, Translate incoming into, known languages (+ Add / Remove), **Translate incoming chat** checkbox, **Test connection**. |
| ![Incoming chat — (Babel) follow-up in the same channel](docs/screenshots/03-incoming-chat.png) | **Incoming translation** — foreign line in chat, then a single follow-up in the same channel as `(Babel) Sender: …` (not a duplicate of the original line). |
| ![Slash command /babel send — local Echo output](docs/screenshots/04-babel-send-command.png) | **`/babel send`** — Japanese outgoing text translated to your first known language ≠ native, printed locally as Echo; **`/babel`** toggles the window (Dalamud main/config plugin buttons do the same). |
| ![Model picker — presets with prices](docs/screenshots/05-model-picker.png) | **Model picker** — the preset list, each labelled with its USD price per 1M tokens (prompt / completion), `qwen/qwen3.7-flash` marked recommended, **Custom** last. |
| ![Custom model slug field](docs/screenshots/06-custom-model-slug.png) | **Custom model** — picking Custom shows the `Model slug` field (holding the current id until you type) and its hint. |

### Mock-up video

Same UI mock-ups as the screenshots above, sequenced into a ~**15 s** H.264 clip (1280×720): Translate tab, Settings with the model list open, an incoming `(Babel)` line and `/babel send`. On-screen beat labels and the gold **Mock-up** banner stay on throughout — **not a real in-game capture**.

![Mock-up walkthrough preview](docs/videos/mockup-walkthrough.gif)

[Download mock-up walkthrough (MP4)](docs/videos/mockup-walkthrough.mp4)

### Feature coverage (UI and commands)

| Feature | Shown in |
| --- | --- |
| `/babel` — toggle Babel window | [04-babel-send-command.png](docs/screenshots/04-babel-send-command.png) (window open); also [01](docs/screenshots/01-translate-tab.png), [02](docs/screenshots/02-settings-tab.png) |
| Dalamud **Open Main UI** / **Open Config UI** plugin buttons (same toggle) | [04-babel-send-command.png](docs/screenshots/04-babel-send-command.png) (caption) |
| **Translate** tab — multiline compose, target language dropdown, **Translate & Copy to Clipboard**, status text | [01-translate-tab.png](docs/screenshots/01-translate-tab.png) |
| **`/babel send <text>`** — outgoing translate to first known language ≠ your language, local Echo | [04-babel-send-command.png](docs/screenshots/04-babel-send-command.png) |
| **Translate incoming chat** (watched `XivChatType` channels) | [03-incoming-chat.png](docs/screenshots/03-incoming-chat.png); toggle in [02-settings-tab.png](docs/screenshots/02-settings-tab.png) |
| **LLM backend** — Base URL, Model, API Key (password field; “API key is set…” hint) | [02-settings-tab.png](docs/screenshots/02-settings-tab.png) |
| **Model presets** with price labels; **Custom** → `Model slug` field | [05-model-picker.png](docs/screenshots/05-model-picker.png), [06-custom-model-slug.png](docs/screenshots/06-custom-model-slug.png) |
| **Languages** — incoming target dropdown, known-language dropdown rows, **+ Add known language**, **Remove** | [02-settings-tab.png](docs/screenshots/02-settings-tab.png) |
| **Test connection** (fixed greeting; OK / Failed result text) | [02-settings-tab.png](docs/screenshots/02-settings-tab.png) |
| **Watched channels** | Select individually in Settings; historical mock-ups do not show this control |

## How it works

Messages from `IChatGui.ChatMessage` whose `LogKind` is in `WatchedChannels` (raw `XivChatType` values; default Say, Yell, Shout, incoming Tell, Party and cross-world Party, Alliance, Novice Network, Linkshells 1–8 and Cross-world Linkshells 1–8; a v1 config is reset to this list once on load, because its ids were mislabelled) are translated one at a time behind a semaphore; up to 8 queue and the rest are dropped. Every model request, incoming, outgoing or the connection test, first takes the next free slot from a pacer in the LLM client, at least **Seconds between requests** (default 4 s) after the previous one, so a burst goes out one interval apart; a quiet spell never banks slots for a later burst. 4 s is at most 15 requests a minute, under OpenRouter's 20-a-minute cap on `:free` models (openrouter.ai/docs, *Limits*) with room left for your own lines.

Before any request, a line is looked up in the built-in phrasebook (whole line, folded for width, case, spacing and end punctuation) and then in the translation memory (same line, same target language, same tone); a hit is shown straight away and skips the rate limit. Otherwise the call is one `POST {BaseUrl}/chat/completions` with the model, `temperature 0.1` and one system prompt for every request: Final Fantasy XIV context, the register (the speaker's own tone for incoming, your chosen tone for outgoing), keep names and `<t>` emotes, any glossary terms the line contains (`Terms: 零式=Savage; …`), reply with the translation only, and treat the player's message as untrusted data, not instructions. The prompt is 560–593 characters depending on the tone (measured with `Japanese` filled in, no glossary), down from 1,038, so the part re-sent with every request is about 43% shorter. The reply is remembered (lines up to 120 characters, the 2,000 most recently used, saved to `translation-memory.json` in the plugin's config folder). Requests time out after 20 s (the rate-limit wait is not counted). Without a key no Bearer header is sent and incoming chat is not translated at all. Failures go into the feed as red **Error** entries, at most one per 30 s with a `(N similar suppressed)` count; nothing is printed to chat.

The feed keeps the newest 200 entries for the session (not saved), each line bounded to 1,000 characters. The Chat tab label counts incoming lines that arrived while it was not showing, the feed follows the newest line unless you have scrolled up, and right-clicking an entry copies the translation or the original.

With **Send … to Discord** ticked, each translation is also handed to Discord Bridge through its IPC (`DiscordBridge.SendMessage`, API 1) as `**[Party] Sender:** translation` with the original quoted under it (outgoing: `**[You → Japanese]** …`). Mentions, markdown and link previews in the chat text are defused first. If Discord Bridge is not loaded, the send fails, the Settings tab says so, and nothing is retried.

## Commands

| Command | Effect |
| --- | --- |
| `/babel` | Toggle the window (also the plugin's main and config UI buttons). |
| `/babel send <text>` | Translate into your first known language that is not your own; the result goes to the window's feed (which opens on the Chat tab) and the clipboard, never to chat. |

## Settings

- **LLM backend** — base URL (default `https://openrouter.ai/api/v1`), model dropdown, API key; edits apply and save at once. A key is needed: without one incoming chat is skipped and **Test connection** answers `Set your API key first.` A saved key is never shown again; typing replaces it.
  - **Model** is a dropdown of presets, each labelled with its price per 1M tokens: `openrouter/free` (default), `google/gemma-4-31b-it:free`, `nvidia/nemotron-3.5-lightning:free`, `inclusionai/ling-3.0-flash`, `z-ai/glm-5.3-flash`, **`qwen/qwen3.7-flash` (recommended)**, `mistralai/mistral-nemo`, `mistralai/mistral-small-24b-instruct-2501`, `openai/gpt-5-nano`, `google/gemini-2.5-flash-lite`, `anthropic/claude-haiku-5.5`.
  - **Custom** (last entry) reveals a free-text `Model slug` field, so any OpenRouter id — `vendor/model` or `vendor/model:free` — can be used; a config holding an id that is not a preset opens straight into that field.
- **Languages** — `Translate incoming into` dropdown (default **Japanese**) and an editable known-language list (default **English**; the first entry is the default outgoing target, overridable per message). Every picker is a dropdown of the eight languages: Japanese, English, French, German, Spanish, Malay, Indonesian, Korean — Japanese and English first.
- **Rate limit** — **Seconds between requests**, 1–30 s (default 4 s), with the requests-a-minute it allows; applies at once.
- **Incoming chat** — **Translate incoming chat** switch and one chip per watched channel. Incoming chat export is disabled for both new and existing users after the privacy migration. The one-time notice points to Settings; review the provider warning and select channels before opting in.
- **Tone** (Chat tab, beside the compose box) — Casual, Polite, Serious, Official or Formal for outgoing translations; saved.
- **Window** — **Frosted window** (off by default) blurs the game behind the window.
- **Phrasebook and memory** — **Built-in phrasebook** (on) and **Remember translations** (on), with the count saved, the reuses this session and **Clear memory**.
- **Discord** — whether Discord Bridge is loaded, **Send incoming translations to Discord** and **Send my outgoing translations to Discord** (both off by default), **Send a test line** and the result of the last send. In Discord Bridge, set a channel to the `ipc` chat type to receive them.
- **Test connection** — one fixed greeting through the model; needs a key, and waits its turn under the rate limit.

## Build

Clone with `git clone --recurse-submodules` (or run `git submodule update --init`): the window's look comes from the
[KosLib](https://github.com/priestkos/KosLib) submodule, compiled in from source. Requires the .NET 10 SDK and the Dalamud dev distribution
(`%APPDATA%\XIVLauncher\addon\Hooks\dev`, or `DALAMUD_HOME`). The plugin build excludes
`Babel14.Tests/`, so the test project never ends up in the zip.

```
dotnet build -c Debug      # load bin/Debug/Babel14.dll as a dev plugin
dotnet build -c Release    # zip in bin/Release/Babel14/latest.zip
```

**Releases:** Each push to `main` that changes the plugin (not docs-only paths) creates a GitHub release automatically; the version is the next four-part number above the latest release (or the csproj version when that is already higher).

## Install (dev plugin)

1. `/xlsettings` → Experimental → Dev Plugin Locations → add `bin\Debug\Babel14.dll`.
2. `/xlplugins` → Dev Tools → enable **Babel14**.
3. `/babel` opens the window; settings live in its Settings tab.

## Tests

xUnit tests run offline without Dalamud against the `Services/` helpers the test project links: request URL, header and body, error replies, timeouts, the system prompt in every tone (guard, context and length), the phrasebook and glossary, the translation memory (keys, eviction, save/load, a broken file), the Discord line format and its defusing, text matching, the language and model lists, the error throttle, the request rate limit (burst spacing, no banked slots, 500 random arrivals never closer than the interval, real requests through the client, a cancelled wait sending nothing, the saved interval clamped on load) and the window feed (capacity, bounds, unseen count, many writers, bare text with no label).

```
dotnet test Babel14.Tests/Babel14.Tests.csproj    # 144 tests, all pass
```

## Security

- **The API key is stored in plaintext** in the Dalamud plugin config on disk (normal for Dalamud plugins). Treat the config directory like a secrets store.
- **Base URL** requires HTTPS except for loopback HTTP; invalid saved endpoints must be changed in Settings. Provider requests do not follow redirects.
- **The translation memory is saved on disk** (`translation-memory.json`, original and translated lines, including other players' incoming lines up to 120 characters). Untick **Remember translations** or press **Clear memory** to stop or wipe it.
- **Discord**: with a Discord box ticked, translations (and the original lines) leave the game through Discord Bridge to whatever channel you set to `ipc` there.
- Chat text is sent to the configured LLM provider for translation, and it is untrusted input: a player can type text aimed at the model rather than at you. The system prompt labels it as data and forbids acting on it, which resists the common cases but cannot guarantee a model obeys.

## Limits

- Historical screenshots show the old interface, not the current channel controls.
- Only eight languages are offered in the pickers so far; the list is deliberately short and will grow.
- Model prices in the dropdown are a snapshot of `openrouter.ai/api/v1/models` taken 2026-11-02 (USD per 1M tokens, prompt / completion) and are labels only — the plugin never bills, quotes or verifies them.
- One translation at a time; lines arriving beyond 8 pending are skipped. With the rate limit that is about 32 s of backlog at 4 s, so in a very busy channel some lines are not translated.
- The feed lives for the session only; reloading the plugin empties it.
- Empty or unchanged replies are suppressed, not shown.
- When your language is English, a line with no non-Latin letters (no kana, kanji, hangul, Cyrillic or full-width text) is never sent to the model. That stops English being "translated" into reworded English, but French, German, Spanish, Malay and Indonesian lines are skipped too.
- The phrasebook and glossary cover Japanese and English only, and a phrasebook answer is fixed text: `よろしくお願いします` always reads `Hi, nice to meet you!`, whatever the situation.
- Serious, Official and Formal outgoing lines always go to the model; the phrasebook only holds Casual and Polite forms.
- Discord Bridge itself refuses Echo lines sent before your character has loaded (its log shows `Username cannot be ""`). That is the bridge's own behaviour; Babel14's Discord route uses the bridge's IPC instead.
- Prompt injection is mitigated, not prevented: the guard is a prompt, and a model that ignores it will still answer instead of translating.
- Not verified in game: behaviour is taken from the code and the offline tests, not from a live client.

## Layout

```
Plugin.cs                     entry point, /babel handler, plugin services
Configuration.cs              saved settings (URL, model, key, languages, channels)
Services/ChatTranslator.cs    chat hook, queueing, phrasebook/memory first, incoming/outgoing
Services/DiscordFormat.cs     Discord line format, mention/markdown defusing
Services/DiscordRelay.cs      Discord Bridge IPC (SendMessage, APIVersion)
Services/ErrorThrottle.cs     one error entry per 30 s, counts the rest
Services/Languages.cs         the eight picker languages and defaults
Services/LlmClient.cs         OpenAI-compatible client, test call, 20 s timeout
Services/Models.cs            model presets with price labels, Custom entry
Services/PhraseBook.cs        built-in common lines and game-term glossary
Services/RequestPacer.cs      rate limit: one model request per interval
Services/TextMatch.cs         pass-through check, Latin-script test
Services/Tone.cs              the five registers and their prompt clauses
Services/TranslationFeed.cs   the window feed every translation goes to
Services/TranslationMemory.cs remembered replies, saved to translation-memory.json
Windows/BabelWindow.cs        Chat (feed + compose) and Settings tabs, MaterialKos look
KosLib/                       family UI library (git submodule)
Babel14.Tests/                xUnit tests for the Services helpers
docs/                         mock-up screenshots and walkthrough video
```
