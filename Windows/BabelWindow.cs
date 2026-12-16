using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Babel14.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace Babel14.Windows;

public class BabelWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private readonly IPluginLog log;

    // Translate tab state
    private string outgoingText = string.Empty;
    private string targetLanguage = string.Empty;
    private string sendStatus = string.Empty;
    private bool sending;

    // Settings tab state
    private string apiKeyBuffer = string.Empty;
    private string testResult = string.Empty;
    private bool testing;
    private bool customModel;
    private string? baseUrlBuffer;
    private string baseUrlError = string.Empty;

    public BabelWindow(Plugin plugin, IPluginLog log) : base("Babel##BabelMainWindow")
    {
        this.plugin = plugin;
        this.log = log;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 340),
            MaximumSize = new Vector2(800, 900),
        };
    }

    public void Dispose() { }

    private string FirstKnownLanguage() =>
        plugin.Configuration.KnownLanguages.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))
        ?? Languages.DefaultKnown;

    public override void Draw()
    {
        if (plugin.Configuration.ShowPrivacyNotice)
        {
            ImGui.TextWrapped("Automatic incoming chat translation is now off. To re-enable it, open Settings, review the provider privacy warning and watched channels, then enable Translate incoming chat.");
            if (ImGui.Button("Dismiss notice"))
            {
                plugin.Configuration.ShowPrivacyNotice = false;
                plugin.Configuration.Save();
            }
            ImGui.Separator();
        }
        if (!ImGui.BeginTabBar("##babelTabs"))
            return;

        if (ImGui.BeginTabItem("Translate"))
        {
            DrawTranslateTab();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Settings"))
        {
            DrawSettingsTab();
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private void DrawTranslateTab()
    {
        ImGui.TextWrapped("Compose a message in your language; it will be translated, printed to local chat, and copied to your clipboard.");
        ImGui.Spacing();

        var target = targetLanguage;
        if (string.IsNullOrWhiteSpace(target))
            target = FirstKnownLanguage();
        var targetIndex = Languages.IndexOf(target);
        ImGui.SetNextItemWidth(220);
        if (ImGui.Combo("Target language", ref targetIndex, Languages.All))
            targetLanguage = Languages.All[targetIndex];

        var toneIndex = Tones.IndexOf(plugin.Configuration.OutgoingTone);
        ImGui.SetNextItemWidth(220);
        if (ImGui.Combo("Tone", ref toneIndex, Tones.Labels))
        {
            plugin.Configuration.OutgoingTone = Tones.All[toneIndex];
            plugin.Configuration.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("How your translation reads. Casual is party chat; Polite and Serious are conversation; Official suits FC notices and event posts; Formal is respectful keigo. Incoming chat always keeps the speaker's own tone.");

        ImGui.Spacing();
        var message = outgoingText;
        var flags = ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.CtrlEnterForNewLine;
        var submitted = ImGui.InputTextMultiline("##outgoing", ref message, 2000, new Vector2(-1, 90), flags);
        outgoingText = message;

        ImGui.BeginDisabled(sending);
        if (ImGui.Button(sending ? "Translating..." : "Translate & Copy to Clipboard", new Vector2(-1, 0)) || (submitted && !sending))
        {
            if (!sending && !string.IsNullOrWhiteSpace(outgoingText))
                _ = SendAsync();
        }
        ImGui.EndDisabled();

        if (!string.IsNullOrEmpty(sendStatus))
        {
            ImGui.Spacing();
            ImGui.TextWrapped(sendStatus);
        }
    }

    private async Task SendAsync()
    {
        sending = true;
        sendStatus = "Translating...";
        var sent = outgoingText;
        try
        {
            var target = string.IsNullOrWhiteSpace(targetLanguage) ? FirstKnownLanguage() : targetLanguage.Trim();

            var result = await plugin.Translator.TranslateOutgoingAsync(sent.Trim(), target, plugin.Configuration.OutgoingTone)
                .ConfigureAwait(false);
            var translated = result.Text;
            var printed = false;
            // Chat and ImGui must be touched on the framework/UI thread.
            await Plugin.Framework.Run(() =>
            {
                printed = plugin.Translator.PublishOutgoing(sent.Trim(), target, translated);
                ImGui.SetClipboardText(translated);
                // Keep anything typed while the translation was running.
                if (outgoingText == sent)
                    outgoingText = string.Empty;
            }).ConfigureAwait(false);

            var from = result.From switch
            {
                TranslationSource.Phrasebook => " (phrasebook, no request)",
                TranslationSource.Memory => " (remembered, no request)",
                _ => string.Empty,
            };
            sendStatus = printed ? $"Copied to clipboard & printed locally{from}: {translated}" : $"Copied to clipboard{from}; local echo unavailable: {translated}";
        }
        catch (OperationCanceledException)
        {
            sendStatus = "Cancelled.";
        }
        catch (Exception ex)
        {
            log.Error(ex, "Babel: outgoing translation failed");
            sendStatus = $"Error: {ex.Message}";
        }
        finally
        {
            sending = false;
        }
    }

    private void DrawSettingsTab()
    {
        var config = plugin.Configuration;
        var dirty = false;

        ImGui.Text("LLM backend (OpenAI-compatible chat completions)");
        ImGui.Spacing();

        var baseUrl = baseUrlBuffer ?? config.ApiBaseUrl;
        ImGui.SetNextItemWidth(320);
        if (ImGui.InputText("Base URL", ref baseUrl, 256))
        {
            baseUrlBuffer = baseUrl;
            try
            {
                LlmClient.ValidateBaseUrl(baseUrl.TrimEnd('/'));
                config.ApiBaseUrl = baseUrl.TrimEnd('/');
                baseUrlError = string.Empty;
                dirty = true;
            }
            catch (ArgumentException ex) { baseUrlError = ex.Message; }
        }
        try { LlmClient.ValidateBaseUrl(config.ApiBaseUrl); }
        catch (ArgumentException ex) { baseUrlError = ex.Message; }
        if (!string.IsNullOrEmpty(baseUrlError))
            ImGui.TextWrapped(baseUrlError);

        var pick = customModel || Models.IndexOf(config.Model) < 0
            ? Models.CustomIndex
            : Models.IndexOf(config.Model);
        ImGui.SetNextItemWidth(320);
        if (ImGui.Combo("Model", ref pick, Models.Labels))
        {
            customModel = pick == Models.CustomIndex;
            if (!customModel)
            {
                config.Model = Models.All[pick].Id;
                dirty = true;
            }
        }

        if (customModel || Models.IndexOf(config.Model) < 0)
        {
            var slug = config.Model;
            ImGui.SetNextItemWidth(320);
            if (ImGui.InputText("Model slug", ref slug, 128))
            {
                config.Model = slug.Trim();
                dirty = true;
            }

            ImGui.TextDisabled("Any OpenRouter model id, e.g. vendor/model or vendor/model:free.");
        }

        // API key is kept in a UI-only buffer until edited; it is never re-displayed.
        if (apiKeyBuffer.Length == 0 && !string.IsNullOrEmpty(config.ApiKey))
            ImGui.TextDisabled("API key is set. Type a new key to replace it.");
        var key = apiKeyBuffer;
        ImGui.SetNextItemWidth(320);
        if (ImGui.InputText("API Key", ref key, 256, ImGuiInputTextFlags.Password))
        {
            apiKeyBuffer = key;
            if (key.Length > 0)
            {
                config.ApiKey = key;
                dirty = true;
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Text("Languages");
        ImGui.Spacing();

        var nativeIndex = Languages.IndexOf(config.NativeLanguage);
        ImGui.SetNextItemWidth(200);
        if (ImGui.Combo("Translate incoming into", ref nativeIndex, Languages.All))
        {
            config.NativeLanguage = Languages.All[nativeIndex];
            dirty = true;
        }

        for (var i = 0; i < config.KnownLanguages.Count; i++)
        {
            ImGui.PushID(i);
            var langIndex = Languages.IndexOf(config.KnownLanguages[i]);
            ImGui.SetNextItemWidth(200);
            if (ImGui.Combo("##lang", ref langIndex, Languages.All))
            {
                config.KnownLanguages[i] = Languages.All[langIndex];
                dirty = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("Remove"))
            {
                config.KnownLanguages.RemoveAt(i);
                dirty = true;
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }
        if (ImGui.Button("+ Add known language"))
        {
            config.KnownLanguages.Add(
                Languages.All.FirstOrDefault(l => !config.KnownLanguages.Contains(l)) ?? Languages.All[0]);
            dirty = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextWrapped("When enabled, messages from selected channels, including private and group chat, are sent to the configured LLM provider. The provider may retain or process them under its privacy policy.");
        var translateIncoming = config.TranslateIncoming;
        if (ImGui.Checkbox("Translate incoming chat", ref translateIncoming))
        {
            config.TranslateIncoming = translateIncoming;
            dirty = true;
        }

        ImGui.Text("Watched channels");
        foreach (var channel in Configuration.DefaultChannels())
        {
            var watched = config.WatchedChannels.Contains(channel);
            if (ImGui.Checkbox($"{(XivChatType)channel}##channel{channel}", ref watched))
            {
                if (watched) config.WatchedChannels.Add(channel);
                else config.WatchedChannels.RemoveAll(value => value == channel);
                dirty = true;
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Text("Phrasebook and memory (fewer requests)");
        ImGui.Spacing();

        var usePhrasebook = config.UsePhrasebook;
        if (ImGui.Checkbox($"Built-in phrasebook ({PhraseBook.Count} common lines)", ref usePhrasebook))
        {
            config.UsePhrasebook = usePhrasebook;
            dirty = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Lines like \"よろしくお願いします\" or \"thanks for the party\" are answered without a request. Game terms in longer lines (零式, 頭割り, tank swap...) are passed to the model so they come out the same every time. Japanese and English only.");

        var useMemory = config.UseMemory;
        var memory = plugin.Translator.Memory;
        if (ImGui.Checkbox($"Remember translations ({memory.Count} saved, {memory.HitsThisSession} reused this session)", ref useMemory))
        {
            config.UseMemory = useMemory;
            dirty = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Every reply from the model is kept on this PC (translation-memory.json in the plugin's config folder) so the same line in the same language and tone is never paid for twice. Lines over {TranslationMemory.MaxSourceLength} characters are not kept; the oldest go first after {TranslationMemory.Capacity}.");
        ImGui.SameLine();
        if (ImGui.Button("Clear memory"))
        {
            memory.Clear();
            memory.Save();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Text("Discord (through the Discord Bridge plugin)");
        ImGui.Spacing();

        var relay = plugin.Translator.Relay;
        var bridge = relay.BridgeVersion();
        ImGui.TextDisabled(bridge is null
            ? "Discord Bridge is not loaded: nothing can be sent."
            : $"Discord Bridge is loaded (API {bridge}). Translations go to its channels set to the \"ipc\" chat type, posted as {DiscordRelay.SenderName}.");

        var relayIn = config.RelayIncomingToDiscord;
        if (ImGui.Checkbox("Send incoming translations to Discord", ref relayIn))
        {
            config.RelayIncomingToDiscord = relayIn;
            dirty = true;
        }
        var relayOut = config.RelayOutgoingToDiscord;
        if (ImGui.Checkbox("Send my outgoing translations to Discord", ref relayOut))
        {
            config.RelayOutgoingToDiscord = relayOut;
            dirty = true;
        }
        if (ImGui.Button("Send a test line"))
            relay.Send(DiscordFormat.Outgoing("Japanese", "テスト", "Babel14 test line"));
        ImGui.SameLine();
        ImGui.TextDisabled(relay.Status);

        ImGui.Spacing();
        ImGui.BeginDisabled(testing);
        if (ImGui.Button("Test connection", new Vector2(140, 0)))
            _ = TestAsync();
        ImGui.EndDisabled();
        if (testing)
            ImGui.TextDisabled("testing...");
        else if (!string.IsNullOrEmpty(testResult))
            ImGui.TextWrapped(testResult);

        if (dirty)
        {
            try { plugin.Llm.Configure(config.ApiBaseUrl, config.ApiKey); }
            catch (ArgumentException ex) { baseUrlError = ex.Message; }
            config.Save();
        }
    }

    private async Task TestAsync()
    {
        var config = plugin.Configuration;
        testing = true;
        testResult = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(config.ApiKey))
                throw new InvalidOperationException("Set your API key first.");

            plugin.Llm.Configure(config.ApiBaseUrl, config.ApiKey);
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
