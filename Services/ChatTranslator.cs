using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;

namespace Babel14.Services;

/// <summary>
/// Watches incoming chat and translates foreign messages via the LLM, adding the result to the window's
/// <see cref="TranslationFeed"/>; nothing is printed to game chat. Outgoing translation is exposed for the window/command.
/// Every translation is looked up in the phrasebook and the memory first, so a common or repeated line costs
/// no request; replies from the model are remembered.
/// </summary>
public sealed class ChatTranslator : IDisposable
{
    private static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(30);

    private readonly Plugin plugin;
    private readonly LlmClient llm;
    private readonly IChatGui chat;
    private readonly IPluginLog log;
    private readonly TranslationMemory memory;
    private readonly DiscordRelay relay;
    private readonly SemaphoreSlim gate = new(1, 1);
    internal TranslationRequests Requests { get; } = new();
    private readonly ErrorThrottle errorThrottle = new(TimeSpan.FromSeconds(30));
    private readonly object saveGate = new();
    private DateTime lastSaveUtc = DateTime.UtcNow;
    private int pendingIncoming;
    private const int MaxPendingIncoming = 8;

    public ChatTranslator(Plugin plugin, LlmClient llm, IChatGui chat, IPluginLog log, TranslationMemory memory, DiscordRelay relay)
    {
        this.plugin = plugin;
        this.llm = llm;
        this.chat = chat;
        this.log = log;
        this.memory = memory;
        this.relay = relay;

        chat.ChatMessage += OnChatMessage;
    }

    public TranslationMemory Memory => memory;

    public DiscordRelay Relay => relay;

    /// <summary>Every translation and error, for the window. Babel14 prints nothing to game chat (README: Where translations appear).</summary>
    public TranslationFeed Feed { get; } = new();

    /// <summary>A translation with no request: the phrasebook first, then the memory. Null when neither has it.</summary>
    public Translation? Cached(string text, string targetLanguage, Tone? tone)
    {
        var config = plugin.Configuration;
        var romaji = Romaji.For(text, targetLanguage);
        if (config.UsePhrasebook && PhraseBook.Lookup(text, targetLanguage, tone) is { } phrase)
        {
            var r = romaji switch
            {
                RomajiOf.Message => PhraseBook.RomajiOf(text),
                RomajiOf.Translation => PhraseBook.RomajiOf(phrase),
                _ => null,
            };
            return new Translation(phrase, TranslationSource.Phrasebook, r ?? string.Empty);
        }
        if (config.UseMemory && memory.Recall(text, targetLanguage, tone, DateTimeOffset.UtcNow, romaji != RomajiOf.None) is { } remembered)
            return new Translation(remembered.Translation, TranslationSource.Memory, remembered.Romaji);
        return null;
    }

    private void OnChatMessage(IHandleableChatMessage msg)
    {
        var config = plugin.Configuration;
        if (msg.IsHandled)
            return;

        if (!config.TranslateIncoming)
            return;
        if (!config.WatchedChannels.Contains((int)(ushort)msg.LogKind))
            return;

        var text = msg.Message.TextValue;
        var rawSender = msg.Sender.TextValue;
        if (string.IsNullOrWhiteSpace(text))
            return;

        // The user's own lines (e.g. a pasted outgoing translation) come back on the watched
        // channel; never send them to the model again.
        var player = msg.Sender.Payloads.OfType<PlayerPayload>().FirstOrDefault();
        var localName = Plugin.ObjectTable.LocalPlayer?.Name.TextValue;
        if (TextMatch.IsLocalPlayer(rawSender, localName) || TextMatch.IsLocalPlayer(player?.PlayerName ?? string.Empty, localName))
            return;

        // "Name@World" from the player link, not the raw text that glues the world onto the name.
        var senderName = TextMatch.DisplaySender(player?.PlayerName, player?.World.ValueNullable?.Name.ExtractText(), rawSender);

        // shortcut: an English reader skips every Latin-script line, so French/German/Spanish/Malay go
        // untranslated too (user's choice); upgrade to a language detector if those are ever wanted.
        if (string.Equals(config.NativeLanguage, "English", StringComparison.OrdinalIgnoreCase) && TextMatch.IsLatinOnly(text))
            return;

        var type = msg.LogKind;

        // A phrasebook or memory hit is answered here, on the framework thread, with no request.
        try
        {
            if (Cached(text, config.NativeLanguage, null) is { } hit)
            {
                if (!TextMatch.Same(hit.Text, text))
                    DeliverIncoming(type, senderName, text, hit);
                return;
            }
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Babel: phrasebook/memory lookup failed");
        }

        // No key: every request would just 401, so do not send chat out at all.
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            return;

        if (Volatile.Read(ref pendingIncoming) >= MaxPendingIncoming)
            return;

        // Copy locals so they can cross into the background task; the message object
        // is only valid during this callback.
        var token = Requests.Incoming;
        Interlocked.Increment(ref pendingIncoming);
        _ = Task.Run(() => TranslateIncomingAsync(type, senderName, text, token));
    }

    /// <summary>Adds an incoming translation to the window's feed and, when switched on, hands it to Discord Bridge. Framework thread.</summary>
    private void DeliverIncoming(XivChatType type, string senderName, string original, Translation translated)
    {
        var channel = DiscordFormat.ChannelName((int)(ushort)type);
        Feed.Add(new FeedEntry(DateTimeOffset.Now, FeedKind.Incoming, channel, senderName, original, translated.Text, translated.From, translated.Romaji));
        var config = plugin.Configuration;
        if (config.RelayIncomingToDiscord)
            relay.Send(DiscordFormat.Incoming(channel, senderName, translated.Text, original));
    }

    /// <summary>A failure, shown in the feed (at most one per 30 s, counting the rest) instead of game chat.</summary>
    public void ReportError(string message)
    {
        var line = errorThrottle.Next(message, DateTime.UtcNow);
        if (line != null)
            Feed.Add(new FeedEntry(DateTimeOffset.Now, FeedKind.Error, string.Empty, string.Empty, string.Empty, line, TranslationSource.Model));
    }

    private async Task TranslateIncomingAsync(
        XivChatType type,
        string senderName,
        string text,
        CancellationToken cancellationToken)
    {
        var acquired = false;
        try
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;

            if (cancellationToken.IsCancellationRequested)
                return;

            var config = plugin.Configuration;
            if (!config.TranslateIncoming || !config.WatchedChannels.Contains((int)(ushort)type))
                return;
            var result = await TranslateCoreAsync(text, config.NativeLanguage, null, cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
                return;

            if (string.IsNullOrEmpty(result.Text) || TextMatch.Same(result.Text, text))
                return;

            await Plugin.Framework.RunOnFrameworkThread(() =>
            {
                if (!cancellationToken.IsCancellationRequested && config.TranslateIncoming)
                    DeliverIncoming(type, senderName, text, result);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (ObjectDisposedException)
        {
            // Gate/client disposed during unload.
        }
        catch (Exception ex)
        {
            log.Error(ex, "Babel: incoming translation failed");
            if (!cancellationToken.IsCancellationRequested)
                ReportError($"Incoming translation failed: {ex.Message}");
        }
        finally
        {
            if (acquired)
            {
                try { gate.Release(); }
                catch (ObjectDisposedException) { }
            }

            Interlocked.Decrement(ref pendingIncoming);
        }
    }

    /// <summary>Phrasebook, then memory, then one model request (with the glossary terms the line contains).</summary>
    private async Task<Translation> TranslateCoreAsync(string text, string targetLanguage, Tone? tone, CancellationToken token)
    {
        if (Cached(text, targetLanguage, tone) is { } hit)
            return hit;

        var config = plugin.Configuration;
        LlmClient.ValidateBaseUrl(config.ApiBaseUrl);
        var glossary = config.UsePhrasebook ? PhraseBook.GlossaryFor(text, targetLanguage) : null;
        var romajiOf = Romaji.For(text, targetLanguage);
        var reply = await llm.TranslateAsync(config.Model, LlmClient.SystemPrompt(targetLanguage, tone, glossary, romajiOf), text, token)
            .ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        // The romaji line is split off here, so the translation (what is copied) is the Japanese alone.
        var (translated, romaji) = romajiOf == RomajiOf.None ? (reply, string.Empty) : Romaji.Split(reply);

        if (config.UseMemory && !TextMatch.Same(translated, text) && memory.Remember(text, targetLanguage, tone, translated, DateTimeOffset.UtcNow, romaji))
            SaveMemorySoon();

        return new Translation(translated, TranslationSource.Model, romaji);
    }

    private void SaveMemorySoon()
    {
        lock (saveGate)
        {
            if (DateTime.UtcNow - lastSaveUtc < SaveEvery) return;
            lastSaveUtc = DateTime.UtcNow;
            memory.Save();
        }
    }

    /// <summary>Translate text for outgoing chat into the target language, in the chosen register.</summary>
    public async Task<Translation> TranslateOutgoingAsync(
        string text,
        string targetLanguage,
        Tone tone,
        CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(Requests.Outgoing, cancellationToken);
        var token = linked.Token;

        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return await TranslateCoreAsync(text, targetLanguage, tone, token).ConfigureAwait(false);
        }
        finally
        {
            try { gate.Release(); }
            catch (ObjectDisposedException) { }
        }
    }

    /// <summary>Your own translation, added to the feed and (when switched on) sent to Discord. Framework thread only.</summary>
    public void PublishOutgoing(string original, string targetLanguage, Translation translated)
    {
        Feed.Add(new FeedEntry(DateTimeOffset.Now, FeedKind.Outgoing, targetLanguage, string.Empty, original, translated.Text, translated.From, translated.Romaji));
        if (plugin.Configuration.RelayOutgoingToDiscord)
            relay.Send(DiscordFormat.Outgoing(targetLanguage, translated.Text, original));
    }

    public void Dispose()
    {
        chat.ChatMessage -= OnChatMessage;
        Requests.Dispose();
        gate.Dispose();
        lock (saveGate)
            memory.Save();
    }
}
