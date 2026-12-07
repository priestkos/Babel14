# Babel14

<img src="images/icon.png" width="96">

Two-way in-game chat translation for FFXIV, powered by any OpenAI-compatible LLM API.

`/babel` · Dalamud API 15 · .NET 10

> **No support will be provided. This software is to be used as is, without warranty of any kind.**

## What it does

- **Incoming** — opt-in foreign chat in selected channels is translated into a separate local Echo labelled as a Babel translation of an unverified source, never as the player's own message. A reply that is just the original text is suppressed. Lines your own character sends (such as a pasted outgoing translation) are never sent for translation.
- **Outgoing** — compose in the window or `/babel send <text>`; the translation goes to **local** chat as an `Echo` line, and from the window also to the clipboard for pasting into the game chat box.
- **Any OpenAI-compatible endpoint** — anything that serves `POST {BaseUrl}/chat/completions`; the default is OpenRouter. OpenAI, DeepSeek or a local llama.cpp / LM Studio / KoboldCpp server should work the same way (not verified).

### What it is not meant to do

- **It does not send chat for you.** Outgoing translations go to local `Echo` and the clipboard; you paste and send them yourself.
- **It does not hide or replace the original line.** The translation is an extra line beside it.
- **It does not send incoming chat out without an API key.** With the key field empty, incoming lines are never sent to a model (an outgoing translation you ask for is still sent, without a Bearer header).
- **It does not detect languages itself.** The model decides; the only local filter is the Latin-script skip (see Limits).

## Screenshots

Screenshots are historical mock-ups illustrating the old UI, not captures from the live game; incoming translations now appear as local Echo and channel choices are available in Settings.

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

Messages from `IChatGui.ChatMessage` whose `LogKind` is in `WatchedChannels` (raw `XivChatType` values; default Say, Yell, Shout, incoming Tell, Party and cross-world Party, Alliance, Novice Network, Linkshells 1–8 and Cross-world Linkshells 1–8; a v1 config is reset to this list once on load, because its ids were mislabelled) are translated one at a time behind a semaphore; up to 8 queue and the rest are dropped.

Each call is one `POST {BaseUrl}/chat/completions` with the model, `temperature 0.1` and one system prompt for every request: Final Fantasy XIV context, keep tone, names and `<t>` emotes, reply with the translation only, and treat the player's message as untrusted data, not instructions. Requests time out after 20 s. Without a key no Bearer header is sent and incoming chat is not translated at all. A failed incoming translation prints at most one `[babel] translation failed: …` error line per 30 s, with a `(N similar suppressed)` count; a failed `/babel send` prints `[babel] …`; the window shows `Error: …`.

Printed Echo lines use short-lived, one-shot reservations scoped to the Echo channel and sender. If the bounded tracker is full, a new line is not printed rather than losing a pending reservation.

## Commands

| Command | Effect |
| --- | --- |
| `/babel` | Toggle the window (also the plugin's main and config UI buttons). |
| `/babel send <text>` | Translate into your first known language that is not your own; printed locally as an `Echo` line, never sent to other players. |

## Settings

- **LLM backend** — base URL (default `https://openrouter.ai/api/v1`), model dropdown, API key; edits apply and save at once. A key is needed: without one incoming chat is skipped and **Test connection** answers `Set your API key first.` A saved key is never shown again; typing replaces it.
  - **Model** is a dropdown of presets, each labelled with its price per 1M tokens: `openrouter/free` (default), `google/gemma-4-31b-it:free`, `nvidia/nemotron-3.5-lightning:free`, `inclusionai/ling-3.0-flash`, `z-ai/glm-5.3-flash`, **`qwen/qwen3.7-flash` (recommended)**, `mistralai/mistral-nemo`, `mistralai/mistral-small-24b-instruct-2501`, `openai/gpt-5-nano`, `google/gemini-2.5-flash-lite`, `anthropic/claude-haiku-5.5`.
  - **Custom** (last entry) reveals a free-text `Model slug` field, so any OpenRouter id — `vendor/model` or `vendor/model:free` — can be used; a config holding an id that is not a preset opens straight into that field.
- **Languages** — `Translate incoming into` dropdown (default **Japanese**) and an editable known-language list (default **English**; the first entry is the default outgoing target, overridable per message). Every picker is a dropdown of the eight languages: Japanese, English, French, German, Spanish, Malay, Indonesian, Korean — Japanese and English first.
- **Behaviour** — incoming chat export is disabled for both new and existing users after the privacy migration. The one-time notice points to Settings; review the provider warning and select channels before opting in.
- **Test connection** — one fixed greeting through the model; needs a key.

## Build

Requires the .NET 10 SDK and the Dalamud dev distribution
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

xUnit tests run offline without Dalamud against the `Services/` helpers the test project links: request URL, header and body, error replies, timeouts, the system prompt, text matching, the language and model lists, the error throttle and the own-message tracker.

```
dotnet test Babel14.Tests/Babel14.Tests.csproj    # 55 tests, all pass
```

## Security

- **The API key is stored in plaintext** in the Dalamud plugin config on disk (normal for Dalamud plugins). Treat the config directory like a secrets store.
- **Base URL** requires HTTPS except for loopback HTTP; invalid saved endpoints must be changed in Settings. Provider requests do not follow redirects.
- Chat text is sent to the configured LLM provider for translation, and it is untrusted input: a player can type text aimed at the model rather than at you. The system prompt labels it as data and forbids acting on it, which resists the common cases but cannot guarantee a model obeys.

## Limits

- Historical screenshots show the old interface, not the current channel controls.
- Only eight languages are offered in the pickers so far; the list is deliberately short and will grow.
- Model prices in the dropdown are a snapshot of `openrouter.ai/api/v1/models` taken 2026-11-02 (USD per 1M tokens, prompt / completion) and are labels only — the plugin never bills, quotes or verifies them.
- One translation at a time; lines arriving beyond 8 pending are skipped.
- Empty or unchanged replies are suppressed, not printed.
- When your language is English, a line with no non-Latin letters (no kana, kanji, hangul, Cyrillic or full-width text) is never sent to the model. That stops English being "translated" into reworded English, but French, German, Spanish, Malay and Indonesian lines are skipped too.
- Prompt injection is mitigated, not prevented: the guard is a prompt, and a model that ignores it will still answer instead of translating.
- Not verified in game: behaviour is taken from the code and the offline tests, not from a live client.

## Layout

```
Plugin.cs                     entry point, /babel handler, plugin services
Configuration.cs              saved settings (URL, model, key, languages, channels)
Services/ChatTranslator.cs    chat hook, queueing, incoming/outgoing prompts
Services/ErrorThrottle.cs     one error line per 30 s, counts the rest
Services/Languages.cs         the eight picker languages and defaults
Services/LlmClient.cs         OpenAI-compatible client, test call, 20 s timeout
Services/Models.cs            model presets with price labels, Custom entry
Services/OwnMessageTracker.cs de-duplication of lines the plugin printed
Services/TextMatch.cs         pass-through check, Latin-script test
Windows/BabelWindow.cs        Translate and Settings tabs
Babel14.Tests/                xUnit tests for the Services helpers
docs/                         mock-up screenshots and walkthrough video
```
