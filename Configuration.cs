using Dalamud.Configuration;
using Babel14.Services;
using Dalamud.Game.Text;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Babel14;

public enum Reasoning { Auto, None, Low, Medium, High, ProviderDefault }

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; }
    public bool ShowOverlay { get; set; }
    [NonSerialized] private bool readOnly;

    public static Configuration Load(Func<object?> read)
    {
        try
        {
            var raw = read();
            if (raw == null) return new Configuration();
            if (raw is Configuration { Version: >= 0 and <= 3 } config) return config;
        }
        catch (Exception) { }
        return new Configuration { readOnly = true };
    }

    public bool CanSave() => !readOnly;

    // --- LLM backend ---
    /// <summary>Base URL of an OpenAI-compatible chat completions endpoint.</summary>
    public string ApiBaseUrl { get; set; } = Router;

    /// <summary>Model name, e.g. openrouter/free, openai/gpt-4o-mini, deepseek-chat, llama3...</summary>
    public string Model { get; set; } = Models.OpenRouter.All[0].Id;

    public const string Router = "https://openrouter.ai/api/v1";
    public const string CommandCode = "https://api.commandcode.ai/provider/v1";
    public const string OpenAI = "https://api.openai.com/v1";
    public static readonly string[] Providers = { "OpenRouter", "Command Code", "Custom", "OpenAI" };

    public static int ProviderIndex(string? url) => url?.TrimEnd('/') switch
    {
        Router => 0,
        CommandCode => 1,
        OpenAI => 3,
        _ => 2,
    };

    public Reasoning Effort { get; set; }

    public void ApplyBackend(string url, string model, string replacementKey, bool clearKey, Reasoning effort = Reasoning.Auto)
    {
        var root = url.Trim().TrimEnd('/');
        LlmClient.ValidateBaseUrl(root);
        if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("Enter a model ID.");
        var modelId = model.Trim();
        var replaceKey = !string.Equals(ApiBaseUrl?.TrimEnd('/'), root, StringComparison.Ordinal)
                         || clearKey || replacementKey.Length > 0;
        if (!Enum.IsDefined(effort)) throw new ArgumentException("Select a reasoning level.");
        if (replaceKey || modelId != Model || Effort != effort)
            TranslateIncoming = false;
        if (replaceKey)
            ApiKey = clearKey ? string.Empty : replacementKey.Trim();
        ApiBaseUrl = root;
        Model = modelId;
        Effort = effort;
    }

    /// <summary>API key. Stored locally in plugin config.</summary>
    public string ApiKey { get; set; } = string.Empty;

    // --- Translation behaviour ---
    /// <summary>Language incoming chat is translated into (what YOU read).</summary>
    public string NativeLanguage { get; set; } = Languages.DefaultNative;

    /// <summary>Languages you can speak. Outgoing chat is translated into the chosen target.</summary>
    // Json.NET reuses an initialised list and appends the JSON items to it, so every
    // plugin load re-added the defaults (one "English" per session). Replace instead.
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> KnownLanguages { get; set; } = new() { Languages.DefaultKnown };

    /// <summary>Translate incoming chat messages.</summary>
    public bool TranslateIncoming { get; set; } = false;

    /// <summary>Chat channel IDs (XivChatType raw values) to watch for incoming messages.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<int> WatchedChannels { get; set; } = DefaultChannels();

    // Named, not numbered: the v1 list was hand-typed ids that meant TellIncoming/Party/SystemError/LS3/LS5.
    public static List<int> DefaultChannels() => new()
    {
        (int)XivChatType.Say, (int)XivChatType.Yell, (int)XivChatType.Shout, (int)XivChatType.TellIncoming,
        (int)XivChatType.Party, (int)XivChatType.CrossParty, (int)XivChatType.Alliance, (int)XivChatType.NoviceNetwork,
        (int)XivChatType.Ls1, (int)XivChatType.Ls2, (int)XivChatType.Ls3, (int)XivChatType.Ls4,
        (int)XivChatType.Ls5, (int)XivChatType.Ls6, (int)XivChatType.Ls7, (int)XivChatType.Ls8,
        (int)XivChatType.CrossLinkShell1, (int)XivChatType.CrossLinkShell2, (int)XivChatType.CrossLinkShell3,
        (int)XivChatType.CrossLinkShell4, (int)XivChatType.CrossLinkShell5, (int)XivChatType.CrossLinkShell6,
        (int)XivChatType.CrossLinkShell7, (int)XivChatType.CrossLinkShell8,
    };

    public bool ShowPrivacyNotice { get; set; } = true;

    /// <summary>The register outgoing translations are written in. Incoming chat always keeps the speaker's tone.</summary>
    public Tone OutgoingTone { get; set; } = Tone.Casual;

    /// <summary>Answer common chat lines from the built-in phrasebook, and pass game terms to the model.</summary>
    public bool UsePhrasebook { get; set; } = true;

    /// <summary>Remember model replies (saved on this PC) so a repeated line costs no second request.</summary>
    public bool UseMemory { get; set; } = true;

    /// <summary>Hand incoming translations to the Discord Bridge plugin (its "ipc" chat type). Off by default.</summary>
    public bool RelayIncomingToDiscord { get; set; }

    /// <summary>Hand your own outgoing translations to the Discord Bridge plugin. Off by default.</summary>
    public bool RelayOutgoingToDiscord { get; set; }

    public const float MinRequestInterval = 1f;
    public const float MaxRequestInterval = 30f;

    /// <summary>
    /// Least seconds between two model requests (rate limit). 4 s is at most 15 a minute, under OpenRouter's
    /// 20-a-minute cap on free models with room left for an outgoing line. Phrasebook and memory answers are not paced.
    /// </summary>
    public float RequestIntervalSeconds { get; set; } = 4f;

    /// <summary>Frosted glass behind the window (KosLib). Off by default.</summary>
    public bool FrostedWindow { get; set; }

    public string[] Targets() => Array.FindAll(Languages.All, language =>
        !language.Equals(NativeLanguage?.Trim(), StringComparison.OrdinalIgnoreCase) &&
        !KnownLanguages.Exists(known => language.Equals(known?.Trim(), StringComparison.OrdinalIgnoreCase)));

    public string? Target(string? selection = null)
    {
        var eligible = Targets();
        if (eligible.Length == 0) return null;
        return Array.IndexOf(eligible, selection) >= 0 ? selection : eligible[0];
    }

    public void Migrate()
    {
        if (!Enum.IsDefined(Effort)) Effort = Reasoning.Auto;
        if (KnownLanguages == null || (Version < 3 && KnownLanguages.Count == 0))
            KnownLanguages = new() { Languages.DefaultKnown };
        if (Version < 2)
            WatchedChannels = DefaultChannels();
        if (Version < 3)
        {
            TranslateIncoming = false;
            ShowPrivacyNotice = true;
            Version = 3;
        }

        // A hand-edited or future value the picker does not offer reads as the default.
        if (!Enum.IsDefined(typeof(Tone), OutgoingTone))
            OutgoingTone = Tone.Casual;

        // A hand-edited interval outside the slider (or NaN) would disable the rate limit or stall every request.
        RequestIntervalSeconds = float.IsFinite(RequestIntervalSeconds)
            ? Math.Clamp(RequestIntervalSeconds, MinRequestInterval, MaxRequestInterval)
            : 4f;
    }

    public void Save()
    {
        if (!readOnly) Plugin.PluginInterface.SavePluginConfig(this);
    }
}
