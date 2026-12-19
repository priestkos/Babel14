# Babel14

<img src="images/icon.png" width="96">

Two-way in-game chat translation for FFXIV, powered by any OpenAI-compatible LLM API.

`/babel` · Dalamud API 15 · .NET 10

> **No support will be provided. This software is to be used as is, without warranty of any kind.**

## What it does

- **Incoming** — opt-in foreign chat in selected channels is translated into the **Chat tab of the Babel14 window**: channel, speaker (`Name@World` for a player from another world, as the game shows it), time, the translation and the original under it. Nothing is printed to game chat. A reply that is just the original text is suppressed. Lines your own character sends (such as a pasted outgoing translation) are never sent for translation.
- **Outgoing** — write in the compose box under the feed or use `/babel send <text>`; the translation is added to the feed and copied to the clipboard for pasting into the game chat box.
- **Romaji** — whenever one side is Japanese, the window shows its romaji (Hepburn, `ou`/`uu`, no macrons): under the original for incoming Japanese, under the translation when you translate into Japanese. It comes in the same reply as the translation, so it costs no extra request, and it is remembered with the line. **Translate & copy** and `/babel send` copy the Japanese only, never the romaji; right-click an entry for **Copy romaji**.
- **Phrasebook tab** — every built-in English → Japanese line, 97 phrases grouped by what they are for (**Starting a duty**, **Mechanics and calls**, **Deaths, wipes and raises**, **Ending a duty**, **Quick replies**, **Party Finder and loot**, **Away and back**, **Greetings and goodbyes**, **Friends and social**) with the most used first, in **Casual** and **Polite** side by side with their romaji, and a filter box. Click a Japanese line to copy it (Japanese only) and add it to the Chat feed; no request is made. The order within a group is our judgement of FFXIV party chat, not a measured count.
- **Saved tab** — the last 100 lines the translation memory saved, newest first: original, translation, romaji under the Japanese side, target language and tone, how often each was reused. Filter them, or right-click one to copy the original, translation or romaji, or forget it.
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

Mock-ups built from the plugin's window code, not captures from the live game.

| | |
| --- | --- |
| ![Chat tab: the feed above the compose box](docs/screenshots/01-translate-tab.png) | **Chat tab** — the feed (gold bar = incoming, crimson = your own lines, each with the original in grey under it and `phrasebook` / `remembered` when no request was needed), then the target language and tone, the compose box and **Translate & copy**. |
| ![Incoming: chat keeps only the originals, the translations are in the window](docs/screenshots/03-incoming-chat.png) | **Incoming** — game chat shows only what players typed; every translation is in the Babel14 window, with the channel, speaker and time. |
| ![/babel send: translated into the feed and copied](docs/screenshots/04-babel-send-command.png) | **`/babel send`** — `thanks for the party` becomes `PTありでした！` from the phrasebook (no request), lands in the feed and on the clipboard; nothing is printed to chat. |
| ![Settings: backend, rate limit, languages](docs/screenshots/02-settings-tab.png) | **Settings** — LLM backend (Base URL, Model, API key, **Test connection**), **Rate limit** (one request every 4 s by default, 1–30 s) and Languages. |
| ![Settings scrolled: incoming chat, channel chips, phrasebook, Discord, window](docs/screenshots/07-settings-incoming-discord.png) | **Settings, scrolled** — **Translate incoming chat** with one chip per watched channel, phrasebook and memory, Discord, **Frosted window**; the `Chat (2)` tab counts incoming lines you have not seen. |
| ![Model picker — presets with prices](docs/screenshots/05-model-picker.png) | **Model picker** — the preset list, each labelled with its USD price per 1M tokens (prompt / completion), `qwen/qwen3.7-flash` marked recommended, **Custom** last. |
| ![Custom model slug field](docs/screenshots/06-custom-model-slug.png) | **Custom model** — picking Custom shows the `Model slug` field and its hint. |

### Mock-up video

The same mock-up window sequenced into a ~**15 s** H.264 clip (1280×720): incoming lines arriving in the feed while chat keeps the originals, writing and **Translate & copy**, `/babel send`, then Settings scrolling from the rate limit to the channel chips. On-screen captions and the gold **Mock-up** banner stay on throughout — **not a real in-game capture**.

![Mock-up walkthrough preview](docs/videos/mockup-walkthrough.gif)

[Download mock-up walkthrough (MP4)](docs/videos/mockup-walkthrough.mp4)

## How it works

Messages from `IChatGui.ChatMessage` whose `LogKind` is in `WatchedChannels` (raw `XivChatType` values; default Say, Yell, Shout, incoming Tell, Party and cross-world Party, Alliance, Novice Network, Linkshells 1–8 and Cross-world Linkshells 1–8; a v1 config is reset to this list once on load, because its ids were mislabelled) are translated one at a time behind a semaphore; up to 8 queue and the rest are dropped. Every model request, incoming, outgoing or the connection test, first takes the next free slot from a pacer in the LLM client, at least **Seconds between requests** (default 4 s) after the previous one, so a burst goes out one interval apart; a quiet spell never banks slots for a later burst. 4 s is at most 15 requests a minute, under OpenRouter's 20-a-minute cap on `:free` models (openrouter.ai/docs, *Limits*) with room left for your own lines.

Before any request, a line is looked up in the built-in phrasebook (whole line, folded for width, case, spacing and end punctuation) and then in the translation memory (same line, same target language, same tone); a hit is shown straight away and skips the rate limit. Otherwise the call is one `POST {BaseUrl}/chat/completions` with the model, `temperature 0.1`, reasoning switched off (`"reasoning":{"enabled":false}`, sent only when the Base URL host is `openrouter.ai`) and one system prompt for every request: Final Fantasy XIV context, the register (the speaker's own tone for incoming, your chosen tone for outgoing), keep names and `<t>` emotes, any glossary terms the line contains (`Terms: 零式=Savage; …`), reply with the translation only (plus a last `Romaji:` line when one side is Japanese, split off before anything is shown or copied), and treat the player's message as untrusted data, not instructions. Reasoning is off because a chat line needs none: measured on 2026-12-19 with `openrouter/free`, reasoning models spent 215–1,255 tokens thinking before a one-line answer (7–14 s, and 2 of 8 requests ran past the 20 s timeout, the `LLM request timed out` error), while 10 of 10 requests with it off answered in 0.8–2.4 s. Other backends get no `reasoning` field, since one that does not know it may reject the request; a local reasoning model there still thinks at its own pace. The prompt is 556–589 characters depending on the tone (measured with `Japanese` filled in, no glossary), down from 1,038, so the part re-sent with every request is about 43% shorter; the romaji clause adds 81–88 characters when one side is Japanese. The reply is remembered (lines up to 120 characters, the 20,000 most recently used, with romaji where one side is Japanese, saved to `translation-memory.json` in the plugin's config folder). Requests time out after 20 s (the rate-limit wait is not counted). Without a key no Bearer header is sent and incoming chat is not translated at all. Failures go into the feed as red **Error** entries, at most one per 30 s with a `(N similar suppressed)` count; nothing is printed to chat.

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

xUnit tests run offline without Dalamud against the `Services/` helpers the test project links: request URL, header and body (reasoning off for OpenRouter only), error replies, timeouts, the system prompt in every tone (guard, context and length), the phrasebook and glossary, the translation memory (keys, eviction at 20,000, save/load with romaji, files saved before romaji, a broken file), romaji (when it is asked for, splitting it off the reply, nothing of it in what is copied, every phrasebook line covered), the phrasebook selector (groups in order, both registers with romaji, each phrase copies what a lookup answers, no spelling in two phrases), the Saved viewer (newest saved first, 100 shown, copies not live entries, older files sorted by last use, forget), sender names (`Name@World`, slot glyphs dropped), the Discord line format and its defusing, text matching, the language and model lists, the error throttle, the request rate limit (burst spacing, no banked slots, 500 random arrivals never closer than the interval, real requests through the client, a cancelled wait sending nothing, the saved interval clamped on load) and the window feed (capacity, bounds, unseen count, many writers, bare text with no label).

```
dotnet test Babel14.Tests/Babel14.Tests.csproj    # 149 tests, all pass
```

## Security

- **The API key is stored in plaintext** in the Dalamud plugin config on disk (normal for Dalamud plugins). Treat the config directory like a secrets store.
- **Base URL** requires HTTPS except for loopback HTTP; invalid saved endpoints must be changed in Settings. Provider requests do not follow redirects.
- **The translation memory is saved on disk** (`translation-memory.json`, original and translated lines with their romaji, including other players' incoming lines up to 120 characters; only the message text is stored, never the sender's name, world or the chat channel). Untick **Remember translations** or press **Clear memory** to stop or wipe it.
- **Discord**: with a Discord box ticked, translations (and the original lines) leave the game through Discord Bridge to whatever channel you set to `ipc` there.
- Chat text is sent to the configured LLM provider for translation, and it is untrusted input: a player can type text aimed at the model rather than at you. The system prompt labels it as data and forbids acting on it, which resists the common cases but cannot guarantee a model obeys.

## Limits

- Only eight languages are offered in the pickers so far; the list is deliberately short and will grow.
- Model prices in the dropdown are a snapshot of `openrouter.ai/api/v1/models` taken 2026-11-02 (USD per 1M tokens, prompt / completion) and are labels only — the plugin never bills, quotes or verifies them.
- One translation at a time; lines arriving beyond 8 pending are skipped. With the rate limit that is about 32 s of backlog at 4 s, so in a very busy channel some lines are not translated.
- The feed lives for the session only; reloading the plugin empties it.
- Empty or unchanged replies are suppressed, not shown.
- When your language is English, a line with no non-Latin letters (no kana, kanji, hangul, Cyrillic or full-width text) is never sent to the model. That stops English being "translated" into reworded English, but French, German, Spanish, Malay and Indonesian lines are skipped too.
- The phrasebook and glossary cover Japanese and English only, and a phrasebook answer is fixed text: `よろしくお願いします` always reads `Hi, nice to meet you!`, whatever the situation.
- Serious, Official and Formal outgoing lines always go to the model; the phrasebook only holds Casual and Polite forms.
- Discord Bridge itself refuses Echo lines sent before your character has loaded (its log shows `Username cannot be ""`). That is the bridge's own behaviour; Babel14's Discord route uses the bridge's IPC instead.
- Romaji is written by the model and can misread kanji (seen: `頭割り` given as `atariwari` instead of `atamawari`); a weak free model may also leave the `Romaji:` line out, and the entry then shows none. Phrasebook lines carry hand-checked romaji. Lines remembered before romaji existed are asked for once more the first time they need it.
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
Services/PhraseBook.cs        built-in common lines, their romaji, game-term glossary
Services/Romaji.cs            when to ask for romaji, splitting it off the reply
Services/RequestPacer.cs      rate limit: one model request per interval
Services/TextMatch.cs         pass-through check, Latin-script test, Name@World sender
Services/Tone.cs              the five registers and their prompt clauses
Services/TranslationFeed.cs   the window feed every translation goes to
Services/TranslationMemory.cs remembered replies, saved to translation-memory.json
Windows/BabelWindow.cs        Chat (feed + compose), Phrasebook, Saved and Settings tabs, MaterialKos look
KosLib/                       family UI library (git submodule)
Babel14.Tests/                xUnit tests for the Services helpers
docs/                         mock-up screenshots and walkthrough video
```
