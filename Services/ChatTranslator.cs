using System;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace Babel14.Services;

/// <summary>
/// Watches incoming chat and translates foreign messages via the LLM,
/// printing the result as a follow-up line. Outgoing translation is exposed for the window/command.
/// </summary>
public sealed class ChatTranslator : IDisposable
{
    private readonly Plugin plugin;
    private readonly LlmClient llm;
    private readonly IChatGui chat;
    private readonly IPluginLog log;
    private readonly OwnMessageTracker ownMessages = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
    private readonly ErrorThrottle errorThrottle = new(TimeSpan.FromSeconds(30));
    private int pendingIncoming;
    private const int MaxPendingIncoming = 8;

    public ChatTranslator(Plugin plugin, LlmClient llm, IChatGui chat, IPluginLog log)
    {
        this.plugin = plugin;
        this.llm = llm;
        this.chat = chat;
        this.log = log;

        chat.ChatMessage += OnChatMessage;
    }

    public bool PrintEcho(string text)
    {
        if (!ownMessages.TryReserve((int)XivChatType.Echo, string.Empty, text, DateTime.UtcNow))
            return false;
        chat.Print(new XivChatEntry { Type = XivChatType.Echo, Message = text });
        return true;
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
        if (!config.TranslateIncoming || string.IsNullOrWhiteSpace(config.ApiKey))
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

        if (Volatile.Read(ref pendingIncoming) >= MaxPendingIncoming)
            return;

        // Copy locals so they can cross into the background task; the message object
        // is only valid during this callback.
        var type = msg.LogKind;
        var token = lifetime.Token;
        Interlocked.Increment(ref pendingIncoming);
        _ = Task.Run(() => TranslateIncomingAsync(type, senderName, text, token));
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
            LlmClient.ValidateBaseUrl(config.ApiBaseUrl);
            var translated = await llm.TranslateAsync(
                config.Model,
                LlmClient.SystemPrompt(config.NativeLanguage),
                text,
                cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
                return;

            if (string.IsNullOrEmpty(translated) || TextMatch.Same(translated, text))
                return;

            await Plugin.Framework.RunOnFrameworkThread(() => PrintEcho(TextMatch.FormatIncoming(senderName, translated))).ConfigureAwait(false);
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

    /// <summary>Translate text for outgoing chat into the target language.</summary>
    public async Task<string> TranslateOutgoingAsync(
        string text,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellationToken);
        var token = linked.Token;

        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var config = plugin.Configuration;
            LlmClient.ValidateBaseUrl(config.ApiBaseUrl);
            var prompt = LlmClient.SystemPrompt(targetLanguage);

            return await llm.TranslateAsync(config.Model, prompt, text, token).ConfigureAwait(false);
        }
        finally
        {
            try { gate.Release(); }
            catch (ObjectDisposedException) { }
        }
    }

    public void Dispose()
    {
        chat.ChatMessage -= OnChatMessage;
        lifetime.Cancel();
        lifetime.Dispose();
        gate.Dispose();
    }
}
