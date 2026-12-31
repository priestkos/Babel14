using System;
using System.Numerics;
using Babel14.Services;
using Dalamud.Bindings.ImGui;

using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using KosLib;

namespace Babel14.Windows;

public sealed class TranslationOverlay : Window, IDisposable
{
    private readonly Plugin plugin;
    private KosTheme.Scope? theme;
    private int version = -1;
    private FeedEntry[] lines = Array.Empty<FeedEntry>();

    public TranslationOverlay(Plugin plugin) : base("Translations###BabelCompact", ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoCollapse)
    {
        this.plugin = plugin;
        Size = new Vector2(410, 190);
        SizeCondition = ImGuiCond.FirstUseEver;
        RespectCloseHotkey = false;
        IsOpen = plugin.Configuration.ShowOverlay;
    }

    public override void OnClose()
    {
        if (plugin.Configuration.ShowOverlay) plugin.SetOverlay(false);
    }

    public override void PreDraw()
    {
        Dispose();
        theme = KosTheme.PushWindow(KosAccent.KosMos, material: true, frosted: false);
    }

    public override void PostDraw() => Dispose();

    public void Dispose()
    {
        theme?.Dispose();
        theme = null;
    }

    public override void Draw()
    {
        var feed = plugin.Translator.Feed;
        var changed = version != feed.Version;
        if (changed)
        {
            version = feed.Version;
            lines = feed.Snapshot();
        }
        if (lines.Length == 0)
        {
            ImGui.TextWrapped(plugin.Configuration.TranslateIncoming ? "Waiting for translations..." : "Incoming off. Enable it in /babel > Settings.");
            return;
        }
        foreach (var line in lines)
        {
            if (line.Kind != FeedKind.Error)
            {
                using var color = ImRaii.PushColor(ImGuiCol.Text, KosColor.FoxfireGold);
                ImGui.TextWrapped(line.Kind == FeedKind.Outgoing ? $"You / {line.Channel}" : $"[{line.Channel}] {line.Sender}");
            }
            ImGui.TextWrapped(line.Translated);
            if (line.Romaji.Length > 0) ImGui.TextWrapped(line.Romaji);
            ImGui.Spacing();
        }
        if (changed || ImGui.IsWindowAppearing()) ImGui.SetScrollHereY(1f);
    }
}
