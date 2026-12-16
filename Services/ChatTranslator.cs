using System;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace Babel14.Services;

/// <summary>Where a translation came from: the built-in phrasebook, the memory of earlier replies, or a model request.</summary>
public enum TranslationSource
{
    Phrasebook,
    Memory,
    Model,
}

public readonly record struct Translation(string Text, TranslationSource From);

/// <summary>
/// Watches incoming chat and translates foreign messages via the LLM,
/// printing the result as a follow-up line. Outgoing translation is exposed for the window/command.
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
    private readonly OwnMessageTracker ownMessages = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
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

    public bool PrintEcho(string text)
    {
        if (!ownMessages.TryReserve((int)XivChatType.Echo, string.Empty, text, DateTime.UtcNow))
            return false;
        chat.Print(new XivChatEntry { Type = XivChatType.Echo, Message = text });
        return true;
    }

    /// <summary>A translation with no request: the phrasebook first, then the memory. Null when neither has it.</summary>
    public Translation? Cached(string text, string targetLanguage, Tone? tone)
    {
        var config = plugin.Configuration;
        if (config.UsePhrasebook && PhraseBook.Lookup(text, targetLanguage, tone) is { } phrase)
            return new Translation(phrase, TranslationSource.Phrasebook);
        if (config.UseMemory && memory.Lookup(text, targetLanguage, tone, DateTimeOffset.UtcNow) is { } remembered)
            return new Translation(remembered, TranslationSource.Memory);
        return null;
    }

    private void OnChatMessage(IHandleableChatMessage msg)
    {
        var config = plugin.Configuration;
        if (msg.IsHandled)
            return;

        // Plugin output is always local Echo, never an incoming player channel.
        if (msg.LogKind == XivChatType.Echo)
        {
            ownMessages.TryConsume((int)msg.LogKind, msg.Sender.TextValue, msg.Message.TextValue, DateTime.UtcNow);
            return;
        }
        if (!config.TranslateIncoming)
            return;
        if (!config.WatchedChannels.Contains((int)(ushort)msg.LogKind))
            return;

        var text = msg.Message.TextValue;
        var senderName = msg.Sender.TextValue;
        if (string.IsNullOrWhiteSpace(text) || ownMessages.TryConsume((int)msg.LogKind, senderName, text, DateTime.UtcNow))
            return;

        // The user's own lines (e.g. a pasted outgoing translation) come back on the watched
        // channel; never send them to the model again.
        if (TextMatch.IsLocalPlayer(senderName, Plugin.ObjectTable.LocalPlayer?.Name.TextValue))
            return;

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
                    DeliverIncoming(type, senderName, text, hit.Text);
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
        var token = lifetime.Token;
        Interlocked.Increment(ref pendingIncoming);
        _ = Task.Run(() => TranslateIncomingAsync(type, senderName, text, token));
    }

    /// <summary>Prints an incoming translation locally and, when switched on, hands it to Discord Bridge.</summary>
    private void DeliverIncoming(XivChatType type, string senderName, string original, string translated)
    {
        PrintEcho(TextMatch.FormatIncoming(senderName, translated));
        var config = plugin.Configuration;
        if (config.RelayIncomingToDiscord)
            relay.Send(DiscordFormat.Incoming(DiscordFormat.ChannelName((int)(ushort)type), senderName, translated, original));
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

            await Plugin.Framework.RunOnFrameworkThread(() => DeliverIncoming(type, senderName, text, result.Text)).ConfigureAwait(false);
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
            var line = cancellationToken.IsCancellationRequested
                ? null
                : errorThrottle.Next($"[babel] translation failed: {ex.Message}", DateTime.UtcNow);
            if (line != null)
                await Plugin.Framework.RunOnFrameworkThread(() => chat.PrintError(line)).ConfigureAwait(false);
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
        var translated = await llm.TranslateAsync(config.Model, LlmClient.SystemPrompt(targetLanguage, tone, glossary), text, token)
            .ConfigureAwait(false);

        if (config.UseMemory && !TextMatch.Same(translated, text) && memory.Remember(text, targetLanguage, tone, translated, DateTimeOffset.UtcNow))
            SaveMemorySoon();

        return new Translation(translated, TranslationSource.Model);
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
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellationToken);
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

    /// <summary>Your own translation, printed locally and (when switched on) sent to Discord. Framework thread only.</summary>
    public bool PublishOutgoing(string original, string targetLanguage, string translated)
    {
        var printed = PrintEcho(translated);
        if (plugin.Configuration.RelayOutgoingToDiscord)
            relay.Send(DiscordFormat.Outgoing(targetLanguage, translated, original));
        return printed;
    }

    public void Dispose()
    {
        chat.ChatMessage -= OnChatMessage;
        lifetime.Cancel();
        lifetime.Dispose();
        gate.Dispose();
        lock (saveGate)
            memory.Save();
    }
}
