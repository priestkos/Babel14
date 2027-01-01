using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Babel14.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using KosLib;

namespace Babel14.Windows;

/// <summary>
/// Main window for chat, phrasebook, saved translations and settings.
/// </summary>
public sealed class BabelWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private readonly IPluginLog log;
    private KosTheme.Scope? windowTheme;

    // Chat tab state
    private string outgoingText = string.Empty;
    private string targetLanguage = string.Empty;
    private string sendStatus = string.Empty;
    private bool sending;
    private int shownVersion = -1;

    // Phrasebook tab state
    private string phraseFilter = string.Empty;
    private string phraseStatus = string.Empty;

    // Saved tab state: the list is rebuilt only when the memory changes.
    public const int SavedShown = 100;
    private string savedFilter = string.Empty;
    private int savedVersion = -1;
    private IReadOnlyList<TranslationMemory.Entry> saved = Array.Empty<TranslationMemory.Entry>();
    private TranslationMemory.Entry? savedMenuEntry;

    // Settings tab state
    private string apiKeyBuffer = string.Empty;
    private string testResult = string.Empty;
    private bool testing;
    private bool customModel;
    private int provider = -1;
    private int effortDraft;
    private static readonly string[] EffortLabels = { "Auto", "None", "Low", "Medium", "High", "Provider default" };
    private string? modelBuffer;
    private bool clearKey;

    private void ResetDraft()
    {
        provider = -1;
        baseUrlBuffer = modelBuffer = null;
        apiKeyBuffer = baseUrlError = testResult = string.Empty;
        clearKey = customModel = false;
    }

    public override void OnClose() => ResetDraft();
    private string? baseUrlBuffer;
    private string baseUrlError = string.Empty;

    public BabelWindow(Plugin plugin, IPluginLog log) : base("Babel14###BabelMainWindow")
    {
        this.plugin = plugin;
        this.log = log;
        Size = new Vector2(560, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 400),
            MaximumSize = new Vector2(1400, 1400),
        };
    }

    public void Dispose() => ClearTheme();

    private void ClearTheme()
    {
        windowTheme?.Dispose();
        windowTheme = null;
    }

    public override void PreDraw()
    {
        ClearTheme();
        var frosted = plugin.Configuration.FrostedWindow;
        AllowBackgroundBlur = !frosted;
        windowTheme = KosTheme.PushWindow(KosAccent.KosMos, material: true, frosted: frosted);
    }

    public override void PostDraw() => ClearTheme();



    public override void Draw()
    {
        KosTheme.Frost();
        var config = plugin.Configuration;
        if (config.ShowPrivacyNotice)
        {
            Kos.Callout("Automatic incoming chat translation is now off. To turn it back on, open Settings, read the provider privacy note and pick the watched channels, then switch on Translate incoming chat.", ImGuiColors.DalamudOrange);
            if (MaterialKos.Button("Dismiss notice", MaterialButton.Text, FontAwesomeIcon.Check))
            {
                config.ShowPrivacyNotice = false;
                config.Save();
            }
            ImGui.Spacing();
        }

        using var bar = ImRaii.TabBar("##babelTabs");
        if (!bar) return;

        var feed = plugin.Translator.Feed;
        var unseen = feed.Unseen;
        var chatLabel = unseen > 0 ? $"Chat ({unseen})###chat" : "Chat###chat";
        if (ImGui.BeginTabItem(chatLabel))
        {
            DrawChatTab(feed);
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Phrasebook###phrasebook"))
        {
            DrawPhrasebookTab();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Saved###saved"))
        {
            DrawSavedTab();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Settings###settings"))
        {
            DrawSettingsTab();
            ImGui.EndTabItem();
        }
    }

    // ---------------------------------------------------------------- Chat tab

    private void DrawChatTab(TranslationFeed feed)
    {
        var config = plugin.Configuration;
        var scale = ImGuiHelpers.GlobalScale;

        // Status row: what is being watched, the pace, and Clear on the right.
        if (config.TranslateIncoming)
            Kos.Badge($"Incoming on · {config.WatchedChannels.Count} channels", ImGuiColors.HealerGreen);
        else
            Kos.Badge("Incoming off", ImGuiColors.DalamudGrey);
        ImGui.SameLine();
        Kos.Badge($"1 request / {config.RequestIntervalSeconds:0.#} s", KosColor.FoxfireGold);
        var wait = plugin.Llm.Pacer.WaitNow;
        if (wait > TimeSpan.Zero)
        {
            ImGui.SameLine();
            ImGui.TextDisabled($"next in {wait.TotalSeconds:0} s");
        }
        var clearW = ImGui.CalcTextSize("Clear").X + ImGui.GetFrameHeight() * 2.2f;
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0, ImGui.GetContentRegionAvail().X - clearW));
        using (ImRaii.Disabled(feed.Count == 0))
            if (MaterialKos.Button("Clear##feed", MaterialButton.Text, FontAwesomeIcon.Trash))
                feed.Clear();

        ImGui.Spacing();

        // Feed fills the tab, leaving room for the compose block below.
        var style = ImGui.GetStyle();
        var inputH = ImGui.GetTextLineHeight() * 3 + style.FramePadding.Y * 2;
        var composeH = ImGui.GetFrameHeightWithSpacing() * 2 + inputH + style.ItemSpacing.Y * 3 + ImGui.GetTextLineHeightWithSpacing() * 2;
        using (var child = ImRaii.Child("##feed", new Vector2(-1, -composeH), true))
        {
            if (child)
                DrawFeed(feed, scale);
        }
        feed.MarkSeen();

        DrawCompose(inputH);
    }

    private void DrawFeed(TranslationFeed feed, float scale)
    {
        var entries = feed.Snapshot();
        if (entries.Length == 0)
        {
            Kos.EmptyState(plugin.Configuration.TranslateIncoming
                ? "No translations yet. Foreign lines in your watched channels appear here."
                : "No translations yet. Write below, or switch on incoming chat in Settings.");
            return;
        }

        var stick = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 4 * scale;
        var draw = ImGui.GetWindowDrawList();
        var bar = 3 * scale;
        var indent = bar + 8 * scale;
        for (var i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            var color = e.Kind switch
            {
                FeedKind.Incoming => KosColor.FoxfireGold,
                FeedKind.Outgoing => KosColor.Crimson,
                _ => ImGuiColors.DalamudRed,
            };
            using var id = ImRaii.PushId(i);
            var start = ImGui.GetCursorScreenPos();
            var right = start.X + ImGui.GetContentRegionAvail().X;
            using (ImRaii.Group())
            {
                ImGui.Indent(indent);
                // Header: channel or target, the speaker, and the time at the right edge.
                var head = e.Kind switch
                {
                    FeedKind.Incoming => $"{e.Channel}  {e.Sender}",
                    FeedKind.Outgoing => $"You → {e.Channel}",
                    _ => "Error",
                };
                using (ImRaii.PushColor(ImGuiCol.Text, color)) ImGui.TextUnformatted(head);
                var tag = e.From switch
                {
                    TranslationSource.Phrasebook => "phrasebook",
                    TranslationSource.Memory => "remembered",
                    _ => null,
                };
                if (tag is not null && e.Kind != FeedKind.Error)
                {
                    ImGui.SameLine();
                    ImGui.TextDisabled(tag);
                }
                var time = e.Time.ToLocalTime().ToString("HH:mm");
                var timeW = ImGui.CalcTextSize(time).X;
                draw.AddText(new Vector2(right - timeW, start.Y), ImGui.GetColorU32(ImGuiCol.TextDisabled), time);

                // Romaji sits under whichever side is Japanese: the translation (into Japanese) or the original.
                var romajiUnderTranslation = e.Romaji.Length > 0 && Romaji.HasJapanese(e.Translated);
                ImGui.TextWrapped(e.Translated);
                if (romajiUnderTranslation)
                    DrawRomaji(e.Romaji);
                if (e.Original.Length > 0)
                    using (ImRaii.PushColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled)))
                        ImGui.TextWrapped(e.Original);
                if (e.Romaji.Length > 0 && !romajiUnderTranslation)
                    DrawRomaji(e.Romaji);
                ImGui.Unindent(indent);
            }
            var end = ImGui.GetItemRectMax();
            draw.AddRectFilled(start, new Vector2(start.X + bar, end.Y), ImGui.GetColorU32(color), bar / 2);
            using (var menu = ImRaii.ContextPopupItem("##entry"))
            {
                if (menu)
                {
                    if (ImGui.Selectable("Copy translation")) ImGui.SetClipboardText(e.Translated);
                    if (e.Original.Length > 0 && ImGui.Selectable("Copy original")) ImGui.SetClipboardText(e.Original);
                    if (e.Romaji.Length > 0 && ImGui.Selectable("Copy romaji")) ImGui.SetClipboardText(e.Romaji);
                }
            }
            ImGui.Spacing();
        }

        if (feed.Version != shownVersion)
        {
            if (stick || shownVersion < 0)
                ImGui.SetScrollHereY(1f);
            shownVersion = feed.Version;
        }
    }

    /// <summary>Romaji in the accent colour, so it reads as a reading aid and not as a third message.</summary>
    private static void DrawRomaji(string romaji)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, KosColor.FoxfireGold with { W = 0.75f }))
            ImGui.TextWrapped(romaji);
    }

    private void DrawCompose(float inputH)
    {
        var config = plugin.Configuration;
        var avail = ImGui.GetContentRegionAvail().X;
        var half = (avail - ImGui.GetStyle().ItemSpacing.X) / 2;

        var targets = config.Targets();
        if (targets.Length == 0)
        {
            ImGui.TextWrapped("All languages are known. Remove a target from Known languages in Settings to translate.");
            return;
        }
        var targetIndex = Math.Max(0, Array.IndexOf(targets, targetLanguage));
        ImGui.SetNextItemWidth(half);
        ImGui.Combo("##target", ref targetIndex, targets);
        targetLanguage = targets[targetIndex];
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Translate into");
        ImGui.SameLine();
        var toneIndex = Tones.IndexOf(config.OutgoingTone);
        ImGui.SetNextItemWidth(half);
        if (ImGui.Combo("##tone", ref toneIndex, Tones.Labels))
        {
            config.OutgoingTone = Tones.All[toneIndex];
            config.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Tone. Casual is party chat; Polite and Serious are conversation; Official suits FC notices and event posts; Formal is respectful keigo. Incoming chat always keeps the speaker's own tone.");

        var flags = ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.CtrlEnterForNewLine;
        var submitted = ImGui.InputTextMultiline("##outgoing", ref outgoingText, 2000, new Vector2(-1, inputH), flags);
        if (string.IsNullOrEmpty(outgoingText) && !ImGui.IsItemActive())
        {
            var min = ImGui.GetItemRectMin() + ImGui.GetStyle().FramePadding;
            ImGui.GetWindowDrawList().AddText(min, ImGui.GetColorU32(ImGuiCol.TextDisabled), "Write in your language, Enter to translate...");
        }

        using (ImRaii.Disabled(sending))
        {
            if ((MaterialKos.Button(sending ? "Translating...##go" : "Translate & copy##go", MaterialButton.Filled, FontAwesomeIcon.Language)
                 || submitted) && !sending && !string.IsNullOrWhiteSpace(outgoingText))
                _ = SendAsync();
        }
        if (!string.IsNullOrEmpty(sendStatus))
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(sendStatus);
        }
    }

    private async Task SendAsync()
    {
        sending = true;
        sendStatus = plugin.Llm.Pacer.WaitNow > TimeSpan.Zero ? "Waiting for the rate limit..." : "Translating...";
        var sent = outgoingText;
        var delivery = plugin.Translator.Requests.Outgoing;
        try
        {
            var target = plugin.Configuration.Target(targetLanguage) ?? throw new InvalidOperationException("No target language available.");
            var result = await plugin.Translator.TranslateOutgoingAsync(sent.Trim(), target, plugin.Configuration.OutgoingTone)
                .ConfigureAwait(false);
            await Plugin.Framework.Run(() =>
            {
                delivery.ThrowIfCancellationRequested();
                plugin.Translator.PublishOutgoing(sent.Trim(), target, result);
                plugin.QueueCopy(result.Text);
                // Keep anything typed while the translation was running.
                if (outgoingText == sent)
                    outgoingText = string.Empty;
            }).ConfigureAwait(false);

            sendStatus = result.From switch
            {
                TranslationSource.Phrasebook => "Copy queued (phrasebook, no request).",
                TranslationSource.Memory => "Copy queued (remembered, no request).",
                _ => "Clipboard copy queued.",
            };
        }
        catch (OperationCanceledException)
        {
            sendStatus = "Cancelled.";
        }
        catch (Exception ex)
        {
            sendStatus = "Cancelled.";
            if (delivery.IsCancellationRequested) return;
            await Plugin.Framework.Run(() =>
            {
                if (delivery.IsCancellationRequested) return;
                log.Error(ex, "Babel: outgoing translation failed");
                sendStatus = "Failed, see the feed.";
                plugin.Translator.ReportError($"Translation failed: {ex.Message}");
            }).ConfigureAwait(false);
        }
        finally
        {
            sending = false;
        }
    }

    // ---------------------------------------------------------------- Phrasebook tab

    /// <summary>
    /// The built-in English -> Japanese lines, grouped by what they are for, most used first. Clicking a Japanese line
    /// copies it (the Japanese only) and adds it to the Chat feed, exactly like Translate &amp; copy; no request is made.
    /// </summary>
    private void DrawPhrasebookTab()
    {
        Hint("Click a Japanese line to copy it and add it to the Chat feed (no request). Casual suits party chat, Polite strangers and PF parties. The romaji is shown, never copied.");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##phraseFilter", "Filter (English, Japanese or romaji)...", ref phraseFilter, 64);
        if (!string.IsNullOrEmpty(phraseStatus))
            ImGui.TextDisabled(phraseStatus);

        using var child = ImRaii.Child("##phrases", new Vector2(-1, -1), false);
        if (!child) return;

        var filter = phraseFilter.Trim();
        var shown = 0;
        foreach (var group in PhraseBook.Groups)
        {
            var rows = PhraseBook.Phrases.Where(p => p.Group == group && PhraseMatches(p, filter)).ToList();
            if (rows.Count == 0) continue;
            shown += rows.Count;
            if (!ImGui.CollapsingHeader($"{group} ({rows.Count})###grp{group}", ImGuiTreeNodeFlags.DefaultOpen))
                continue;

            using var table = ImRaii.Table($"##tbl{group}", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingStretchProp);
            if (!table) continue;
            ImGui.TableSetupColumn("Meaning", ImGuiTableColumnFlags.WidthStretch, 0.34f);
            ImGui.TableSetupColumn("Casual", ImGuiTableColumnFlags.WidthStretch, 0.33f);
            ImGui.TableSetupColumn("Polite", ImGuiTableColumnFlags.WidthStretch, 0.33f);
            ImGui.TableHeadersRow();
            foreach (var p in rows)
            {
                using var id = ImRaii.PushId(p.English);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextWrapped(p.English);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Also matches: " + string.Join(", ", p.Spellings));
                ImGui.TableNextColumn();
                DrawPhraseCell(p, p.Casual, p.CasualRomaji, "casual");
                ImGui.TableNextColumn();
                DrawPhraseCell(p, p.Polite, p.PoliteRomaji, "polite");
            }
        }

        if (shown == 0)
            Kos.EmptyState("No phrase matches the filter.");
    }

    private static bool PhraseMatches(PhraseBook.Phrase p, string filter) =>
        filter.Length == 0
        || p.English.Contains(filter, StringComparison.OrdinalIgnoreCase)
        || p.Spellings.Any(s => s.Contains(filter, StringComparison.OrdinalIgnoreCase))
        || p.Casual.Contains(filter, StringComparison.Ordinal) || p.Polite.Contains(filter, StringComparison.Ordinal)
        || p.CasualRomaji.Contains(filter, StringComparison.OrdinalIgnoreCase) || p.PoliteRomaji.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private void DrawPhraseCell(PhraseBook.Phrase p, string japanese, string romaji, string register)
    {
        if (ImGui.Selectable($"{japanese}##{register}"))
        {
            plugin.Translator.PublishOutgoing(p.English, PhraseBook.Japanese, new Translation(japanese, TranslationSource.Phrasebook, romaji));
            plugin.QueueCopy(japanese);
            phraseStatus = $"Copy queued: {japanese}";
        }
        if (romaji.Length > 0)
            DrawRomaji(romaji);
    }

    // ---------------------------------------------------------------- Saved tab

    /// <summary>The last <see cref="SavedShown"/> lines the memory saved, newest first: original, translation, romaji.</summary>
    private void DrawSavedTab()
    {
        var memory = plugin.Translator.Memory;
        var version = memory.Version;
        if (version != savedVersion)
        {
            saved = memory.Recent(SavedShown);
            savedVersion = version;
        }

        ImGui.TextDisabled($"{memory.Count:N0} saved, the last {saved.Count} shown, newest first. Only the message text is stored: no name, world or channel. Right-click a line to copy or forget it.");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##savedFilter", "Filter these lines...", ref savedFilter, 64);

        if (saved.Count == 0)
        {
            Kos.EmptyState(plugin.Configuration.UseMemory
                ? "Nothing saved yet. Every reply from the model is kept here."
                : "Remember translations is off in Settings.");
            return;
        }

        var filter = savedFilter.Trim();
        using var table = ImRaii.Table("##savedTbl", 4,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.Resizable,
            new Vector2(-1, -1));
        if (!table) return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Saved", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("Dec 20 23:59").X);
        ImGui.TableSetupColumn("Original", ImGuiTableColumnFlags.WidthStretch, 0.4f);
        ImGui.TableSetupColumn("Translation", ImGuiTableColumnFlags.WidthStretch, 0.4f);
        ImGui.TableSetupColumn("Into", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("Japanese · Official").X);
        ImGui.TableHeadersRow();

        TranslationMemory.Entry? forget = null;
        var openMenu = false;
        for (var i = 0; i < saved.Count; i++)
        {
            var e = saved[i];
            if (filter.Length > 0 && !(e.Source.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                       || e.Translation.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                       || (e.Romaji ?? string.Empty).Contains(filter, StringComparison.OrdinalIgnoreCase)))
                continue;

            using var id = ImRaii.PushId(i);
            var romaji = e.Romaji ?? string.Empty;
            var underTranslation = romaji.Length > 0 && Romaji.HasJapanese(e.Translation);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var top = ImGui.GetCursorScreenPos().Y;
            ImGui.TextDisabled(DateTimeOffset.FromUnixTimeSeconds(e.SavedOrLastUsed).ToLocalTime().ToString("MMM d HH:mm"));
            var bottom = ImGui.GetItemRectMax().Y;
            ImGui.TableNextColumn();
            ImGui.TextWrapped(e.Source);
            if (romaji.Length > 0 && !underTranslation)
                DrawRomaji(romaji);
            bottom = MathF.Max(bottom, ImGui.GetItemRectMax().Y);
            ImGui.TableNextColumn();
            ImGui.TextWrapped(e.Translation);
            if (underTranslation)
                DrawRomaji(romaji);
            bottom = MathF.Max(bottom, ImGui.GetItemRectMax().Y);
            ImGui.TableNextColumn();
            var tone = e.Tone >= 0 && Enum.IsDefined(typeof(Tone), e.Tone) ? ((Tone)e.Tone).ToString() : "their tone";
            ImGui.TextDisabled($"{e.Target} · {tone}");
            if (e.Hits > 0)
                ImGui.TextDisabled($"reused {e.Hits}×");
            bottom = MathF.Max(bottom, ImGui.GetItemRectMax().Y);

            // Rows are several lines tall, so the row's own rectangle decides hover; right-click opens the menu.
            var mouse = ImGui.GetMousePos();
            if (ImGui.IsWindowHovered() && mouse.Y >= top && mouse.Y <= bottom + ImGui.GetStyle().CellPadding.Y * 2)
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.GetColorU32(ImGuiCol.HeaderHovered));
                if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
                {
                    savedMenuEntry = e;
                    openMenu = true;
                }
            }
        }

        if (openMenu)
            ImGui.OpenPopup("##savedMenu");
        using (var menu = ImRaii.Popup("##savedMenu"))
        {
            if ((bool)menu && savedMenuEntry is { } m)
            {
                if (ImGui.Selectable("Copy original")) ImGui.SetClipboardText(m.Source);
                if (ImGui.Selectable("Copy translation")) ImGui.SetClipboardText(m.Translation);
                if (!string.IsNullOrEmpty(m.Romaji) && ImGui.Selectable("Copy romaji")) ImGui.SetClipboardText(m.Romaji);
                if (ImGui.Selectable("Forget this line")) forget = m;
            }
        }

        // Saved off the draw thread: the file can hold 20,000 lines.
        if (forget is not null && memory.Forget(forget.Source, forget.Target, forget.Tone))
            _ = Task.Run(memory.Save);
    }

    // ---------------------------------------------------------------- Settings tab

    private static void Hint(string text)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled)))
            ImGui.TextWrapped(text);
    }

    private void DrawSettingsTab()
    {
        using var child = ImRaii.Child("##settings", new Vector2(-1, -1), false);
        if (!child) return;

        var config = plugin.Configuration;
        var dirty = false;
        const float field = 320;

        Kos.Section("Translation provider");
        if (!config.CanSave()) Kos.Callout("Could not load settings. Changes are temporary.", ImGuiColors.DalamudOrange);
        baseUrlBuffer ??= config.ApiBaseUrl ?? string.Empty;
        modelBuffer ??= config.Model ?? string.Empty;
        if (provider < 0)
        {
            provider = Configuration.ProviderIndex(baseUrlBuffer);
            effortDraft = (int)config.Effort;
        }
        var width = MathF.Max(100, ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("Model slug     ").X);
        using (ImRaii.Disabled(testing))
        {
            var previousRoot = baseUrlBuffer;
            var previousModel = modelBuffer;
            ImGui.SetNextItemWidth(width);
            if (ImGui.Combo("Provider", ref provider, Configuration.Providers))
            {
                baseUrlBuffer = provider switch { 0 => Configuration.Router, 1 => Configuration.CommandCode, 3 => Configuration.OpenAI, _ => string.Empty };
                modelBuffer = Models.ForProvider(provider)?.All[0].Id ?? string.Empty;
                apiKeyBuffer = testResult = baseUrlError = string.Empty;
                customModel = clearKey = false;
            }
            if (provider == 2)
            {
                ImGui.SetNextItemWidth(width);
                if (ImGui.InputText("Base URL", ref baseUrlBuffer, 512))
                    apiKeyBuffer = baseUrlError = testResult = string.Empty;
                Hint("OpenAI-compatible API root, e.g. https://host/v1. Do not include /chat/completions.");
            }
            else Hint(baseUrlBuffer);

            var models = Models.ForProvider(provider);
            if (models != null)
            {
                var pick = models.Pick(modelBuffer, ref customModel);
                ImGui.SetNextItemWidth(width);
                if (ImGui.Combo("Model", ref pick, models.Labels))
                {
                    customModel = pick == models.CustomIndex;
                    if (!customModel) modelBuffer = models.All[pick].Id;
                }
                Hint("USD per million input / output tokens. Prices can change.");
                if (!customModel && models == Models.CommandCode && modelBuffer == "deepseek/deepseek-v4.1-flash")
                    Hint("Peak: $0.30 / $1.20 per 1M, Mon-Fri 01-04 and 06-10 UTC.");
            }
            if (models == null || customModel)
            {
                ImGui.SetNextItemWidth(width);
                ImGui.InputText("Model slug", ref modelBuffer, 200);
                if (provider is 1 or 3) Hint("Use a model that supports /chat/completions.");
            }
            if (previousRoot != baseUrlBuffer || previousModel != modelBuffer)
                effortDraft = (int)Reasoning.Auto;
            ImGui.SetNextItemWidth(width);
            ImGui.Combo("Reasoning", ref effortDraft, EffortLabels);
            var draft = (Reasoning)effortDraft;
            var effective = LlmClient.ResolveReasoning(baseUrlBuffer.Trim().TrimEnd('/'), modelBuffer.Trim(), draft);
            if (effective != draft)
                Hint(draft == Reasoning.None ? "None unavailable for this preset. Requesting Low."
                    : $"Auto: {EffortLabels[(int)effective]}");
            Hint("Models may ignore or reject levels. Provider default sends no reasoning option.");
            var same = baseUrlBuffer.Trim().TrimEnd('/') == (config.ApiBaseUrl ?? string.Empty).TrimEnd('/');
            if (same && !string.IsNullOrEmpty(config.ApiKey))
                ImGui.Checkbox("Remove saved key", ref clearKey);
            else clearKey = false;
            using (ImRaii.Disabled(clearKey))
            {
                ImGui.SetNextItemWidth(width);
                ImGui.InputText("API key", ref apiKeyBuffer, 512, ImGuiInputTextFlags.Password);
            }
            Hint(same && !string.IsNullOrEmpty(config.ApiKey) ? "Leave blank to keep the saved key." : "Enter a key for this endpoint. Keys are not transferred.");
            var pending = draft != config.Effort || !same || config.Model != modelBuffer.Trim() || clearKey || apiKeyBuffer.Length > 0;
            if (pending)
            {
                testResult = string.Empty;
                ImGui.TextWrapped($"Still active: {config.ApiBaseUrl} / {config.Model}. Applying pauses incoming translation.");
                if (ImGui.Button("Apply provider"))
                {
                    try
                    {
                        config.ApplyBackend(baseUrlBuffer, modelBuffer, apiKeyBuffer, clearKey, draft);
                        plugin.Translator.Requests.CancelPending();
                        plugin.Llm.Configure(baseUrlBuffer.Trim(), config.ApiKey, config.Effort);
                        dirty = true;
                        ResetDraft();
                    }
                    catch (ArgumentException ex) { baseUrlError = ex.Message; }
                }
                ImGui.SameLine();
                if (ImGui.Button("Discard changes")) ResetDraft();
                if (baseUrlError.Length > 0) Kos.Callout(baseUrlError, ImGuiColors.DalamudRed);
            }
            else if (MaterialKos.Button(testing ? "Testing...##test" : "Test connection##test", MaterialButton.Tonal, FontAwesomeIcon.PlugCircleCheck))
                _ = TestAsync();
        }
        if (!testing && testResult.Length > 0) ImGui.TextWrapped(testResult);

        Kos.Section("Rate limit");
        var interval = config.RequestIntervalSeconds;
        ImGui.SetNextItemWidth(field);
        if (ImGui.SliderFloat("Seconds between requests", ref interval, Configuration.MinRequestInterval, Configuration.MaxRequestInterval, "%.1f s"))
        {
            config.RequestIntervalSeconds = Math.Clamp(interval, Configuration.MinRequestInterval, Configuration.MaxRequestInterval);
            plugin.ApplyRateLimit();
            dirty = true;
        }
        Hint($"At most {60f / config.RequestIntervalSeconds:0.#} requests a minute; lines beyond that wait their turn (up to 8 incoming, the rest are skipped). Phrasebook and memory answers need no request and never wait. OpenRouter allows 20 a minute on free models.");

        Kos.Section("Languages");
        var nativeIndex = Languages.IndexOf(config.NativeLanguage);
        ImGui.SetNextItemWidth(200);
        if (ImGui.Combo("Translate incoming into", ref nativeIndex, Languages.All))
        {
            plugin.Translator.Requests.CancelPending();
            config.NativeLanguage = Languages.All[nativeIndex];
            dirty = true;
        }
        ImGui.TextUnformatted("Known languages (excluded from outgoing targets)");
        for (var i = 0; i < config.KnownLanguages.Count; i++)
        {
            using var lid = ImRaii.PushId(i);
            var langIndex = Languages.IndexOf(config.KnownLanguages[i]);
            ImGui.SetNextItemWidth(200);
            if (ImGui.Combo("##lang", ref langIndex, Languages.All))
            {
                plugin.Translator.Requests.CancelOutgoing();
                config.KnownLanguages[i] = Languages.All[langIndex];
                dirty = true;
            }
            ImGui.SameLine();
            if (MaterialKos.Button("Remove##rm", MaterialButton.Text, FontAwesomeIcon.Trash))
            {
                config.KnownLanguages.RemoveAt(i);
                dirty = true;
                break;
            }
        }
        var nextLanguage = Languages.All.FirstOrDefault(l => !config.KnownLanguages.Contains(l));
        if (nextLanguage != null && MaterialKos.Button("Add language##add", MaterialButton.Tonal, FontAwesomeIcon.Plus))
        {
            plugin.Translator.Requests.CancelOutgoing();
            config.KnownLanguages.Add(nextLanguage);
            dirty = true;
        }

        Kos.Section("Incoming chat");
        Kos.Callout("When this is on, messages from the channels picked below, private and group chat included, are sent to the configured LLM provider, which may keep or process them under its privacy policy.", ImGuiColors.DalamudOrange);
        var translateIncoming = config.TranslateIncoming;
        if (MaterialKos.Switch("Translate incoming chat", ref translateIncoming))
        {
            plugin.Translator.Requests.CancelIncoming();
            config.TranslateIncoming = translateIncoming;
            dirty = true;
        }
        Hint("Translations appear in Babel14 and its optional overlay, never in game chat.");
        ImGui.TextUnformatted("Watched channels");
        if (DrawChannelChips(config))
        {
            plugin.Translator.Requests.CancelIncoming();
            dirty = true;
        }

        Kos.Section("Phrasebook and memory");
        var usePhrasebook = config.UsePhrasebook;
        if (MaterialKos.Switch($"Built-in phrasebook ({PhraseBook.Count} common lines)", ref usePhrasebook))
        {
            config.UsePhrasebook = usePhrasebook;
            dirty = true;
        }
        Kos.HelpMarker("Lines like \"よろしくお願いします\" or \"thanks for the party\" are answered without a request. Game terms in longer lines (零式, 頭割り, tank swap...) are passed to the model so they come out the same every time. Japanese and English only.");

        var useMemory = config.UseMemory;
        var memory = plugin.Translator.Memory;
        if (MaterialKos.Switch($"Remember translations ({memory.Count} saved, {memory.HitsThisSession} reused this session)", ref useMemory))
        {
            config.UseMemory = useMemory;
            dirty = true;
        }
        Kos.HelpMarker($"Every reply from the model is kept on this PC (translation-memory.json in the plugin's config folder) so the same line in the same language and tone is never paid for twice. Lines over {TranslationMemory.MaxSourceLength} characters are not kept; the oldest go first after {TranslationMemory.Capacity:N0}. Romaji is kept with each Japanese line.");
        if (MaterialKos.Button("Clear memory##mem", MaterialButton.Outlined, FontAwesomeIcon.Eraser))
        {
            memory.Clear();
            _ = Task.Run(memory.Save); // off the draw thread: it may have to wait for a save already running
        }

        Kos.Section("Discord");
        var relay = plugin.Translator.Relay;
        var bridge = relay.BridgeVersion();
        if (bridge is null)
            Kos.Badge("Discord Bridge not loaded", ImGuiColors.DalamudGrey);
        else
            Kos.Badge($"Discord Bridge loaded · API {bridge}", ImGuiColors.HealerGreen);
        Hint(bridge is null
            ? "Nothing can be sent until the Discord Bridge plugin is loaded."
            : $"Translations go to its channels set to the \"ipc\" chat type, posted as {DiscordRelay.SenderName}.");

        var relayIn = config.RelayIncomingToDiscord;
        if (MaterialKos.Switch("Send incoming translations to Discord", ref relayIn))
        {
            config.RelayIncomingToDiscord = relayIn;
            dirty = true;
        }
        var relayOut = config.RelayOutgoingToDiscord;
        if (MaterialKos.Switch("Send my outgoing translations to Discord", ref relayOut))
        {
            config.RelayOutgoingToDiscord = relayOut;
            dirty = true;
        }
        if (MaterialKos.Button("Send a test line##discord", MaterialButton.Tonal, FontAwesomeIcon.PaperPlane))
            relay.Send(DiscordFormat.Outgoing("Japanese", "テスト", "Babel14 test line"));
        if (!string.IsNullOrEmpty(relay.Status))
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(relay.Status);
        }

        Kos.Section("Window");
        var visible = config.ShowOverlay;
        if (MaterialKos.Switch("Always show translations", ref visible)) plugin.SetOverlay(visible);
        Hint("Keeps a separate translation window open when you close /babel. Does not enable incoming chat.");
        var frosted = config.FrostedWindow;
        if (MaterialKos.Switch("Frosted window", ref frosted))
        {
            config.FrostedWindow = frosted;
            dirty = true;
        }
        Kos.HelpMarker("Blurs the game behind this window. Off by default.");

        if (dirty) config.Save();
    }

    /// <summary>One chip per channel, flowing onto new lines at the window edge. True when the set changed.</summary>
    private static bool DrawChannelChips(Configuration config)
    {
        var changed = false;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        var first = true;
        foreach (var channel in Configuration.DefaultChannels())
        {
            var name = ((XivChatType)channel).ToString();
            var watched = config.WatchedChannels.Contains(channel);
            // Chip width as MaterialKos draws it: text + 2 x half a frame of padding + the tick when selected.
            var h = ImGui.GetFrameHeight();
            var w = ImGui.CalcTextSize(name).X + h + (watched ? MathF.Round(h * 0.55f) : 0);
            if (!first && ImGui.GetItemRectMax().X + spacing + w <= right)
                ImGui.SameLine();
            first = false;
            if (MaterialKos.Chip($"{name}##ch{channel}", ref watched))
            {
                if (watched) config.WatchedChannels.Add(channel);
                else config.WatchedChannels.RemoveAll(value => value == channel);
                changed = true;
            }
        }
        return changed;
    }

    private async Task TestAsync()
    {
        var config = plugin.Configuration;
        testing = true;
        testResult = string.Empty;
        try
        {
            LlmClient.ValidateBaseUrl(config.ApiBaseUrl);
            if (string.IsNullOrWhiteSpace(config.ApiKey))
                throw new InvalidOperationException("Set your API key first.");

            plugin.Llm.Configure(config.ApiBaseUrl, config.ApiKey, config.Effort);
            var reply = await plugin.Llm.TestAsync(config.Model).ConfigureAwait(false);
            testResult = $"OK - model replied: {reply}";
        }
        catch (Exception ex)
        {
            log.Error(ex, "Babel: connection test failed");
            testResult = $"Failed: {ex.Message}";
        }
        finally
        {
            testing = false;
        }
    }
}
