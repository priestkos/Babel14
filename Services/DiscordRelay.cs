using System;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using Dalamud.Plugin.Services;

namespace Babel14.Services;

/// <summary>
/// Sends translations to Discord through the Discord Bridge plugin's own IPC (<c>DiscordBridge.SendMessage</c>,
/// API version 1, read from its source at v1.6.2.1). The bridge posts them as "Babel14" to every channel set to its
/// "ipc" chat type. No hook, no network call of our own: when the bridge is not loaded the call fails and is
/// reported, nothing is retried.
/// </summary>
public sealed class DiscordRelay
{
    public const string SenderName = "Babel14";

    private readonly ICallGateSubscriber<int> apiVersion;
    private readonly ICallGateSubscriber<string, string, string, object> sendMessage;
    private readonly IPluginLog log;

    public DiscordRelay(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.log = log;
        apiVersion = pluginInterface.GetIpcSubscriber<int>("DiscordBridge.APIVersion");
        sendMessage = pluginInterface.GetIpcSubscriber<string, string, string, object>("DiscordBridge.SendMessage");
    }

    /// <summary>What the last send did, for the settings page.</summary>
    public string Status { get; private set; } = "Nothing sent yet.";

    private (DateTime At, int? Version) lastCheck = (DateTime.MinValue, null);

    /// <summary>
    /// The bridge's API version, or null when it is not loaded. Asked at most every 2 s: the settings page calls this
    /// every frame, and a missing bridge answers with an exception.
    /// </summary>
    public int? BridgeVersion()
    {
        var now = DateTime.UtcNow;
        if (now - lastCheck.At < TimeSpan.FromSeconds(2)) return lastCheck.Version;
        int? version;
        try { version = apiVersion.InvokeFunc(); }
        catch (IpcNotReadyError) { version = null; }
        catch (Exception ex)
        {
            log.Warning(ex, "Babel: Discord Bridge version check failed");
            version = null;
        }

        lastCheck = (now, version);
        return version;
    }

    /// <summary>Hands one line to the bridge. Never throws: a chat path must not fail because Discord did.</summary>
    public bool Send(string message)
    {
        try
        {
            sendMessage.InvokeAction(SenderName, string.Empty, message);
            Status = $"Sent to Discord Bridge at {DateTime.Now:HH:mm:ss}.";
            return true;
        }
        catch (IpcNotReadyError)
        {
            Status = "Discord Bridge is not loaded, so nothing was sent.";
            return false;
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Babel: Discord Bridge send failed");
            Status = $"Discord Bridge refused it: {ex.Message}";
            return false;
        }
    }
}
