using System;
using System.IO;
using Babel14.Services;
using Babel14.Windows;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Interface.Windowing;
using KosLib;

namespace Babel14;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;

    private readonly BabelCommands commands;

    public Configuration Configuration { get; init; }
    public LlmClient Llm { get; }
    public ChatTranslator Translator { get; }

    public readonly WindowSystem WindowSystem = new("Babel14");
    private readonly BabelWindow window;
    private readonly TranslationOverlay overlay;

    public void SetOverlay(bool visible)
    {
        overlay.IsOpen = visible;
        Configuration.ShowOverlay = visible;
        Configuration.Save();
    }
    private (string Text, System.Threading.CancellationToken Delivery)? pendingCopy;

    public Plugin()
    {
        Configuration = Configuration.Load(() => PluginInterface.GetPluginConfig());
        var priorVersion = Configuration.Version;
        Configuration.Migrate();
        if (priorVersion != Configuration.Version)
            Configuration.Save();

        Llm = new LlmClient();
        try { Llm.Configure(Configuration.ApiBaseUrl, Configuration.ApiKey); }
        catch (ArgumentException ex) { Log.Warning($"Babel: {ex.Message} Update the Base URL in settings."); }
        ApplyRateLimit();
        // The memory is a cache file next to the config, not part of it: clearing it never touches settings.
        var memory = new TranslationMemory(Path.Combine(PluginInterface.ConfigDirectory.FullName, "translation-memory.json"));
        memory.Load();
        Translator = new ChatTranslator(this, Llm, ChatGui, Log, memory, new DiscordRelay(PluginInterface, Log));

        window = new BabelWindow(this, Log);
        if (Configuration.ShowPrivacyNotice)
            window.IsOpen = true;
        overlay = new TranslationOverlay(this);
        WindowSystem.AddWindow(window);
        WindowSystem.AddWindow(overlay);

        commands = new BabelCommands(ToggleMain, () => SetOverlay(!overlay.IsOpen));
        commands.Register((name, run) => CommandManager.AddHandler(name, new CommandInfo((_, args) => run(args))
        {
            HelpMessage = $"Toggle Babel14. {name} hud toggles the translation overlay."
        }));

        Kos.Mono = PluginInterface.UiBuilder.MonoFontHandle; // section tags; Dalamud owns the handle
        PluginInterface.UiBuilder.Draw += OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleMain;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMain;

        Log.Information("Babel14 loaded");
    }

    public void Dispose()
    {
        commands.Unregister(name => CommandManager.RemoveHandler(name));
        PluginInterface.UiBuilder.Draw -= OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleMain;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMain;

        WindowSystem.RemoveAllWindows();
        overlay.Dispose();
        window.Dispose();
        Translator.Dispose();
        Llm.Dispose();
        Kos.Mono = null; // not disposed: the handle is Dalamud's
    }

    private void ToggleMain() => window.Toggle();

    /// <summary>Pushes the saved request interval into the client. Call after the setting changes.</summary>
    public void ApplyRateLimit() =>
        Llm.RequestInterval = TimeSpan.FromSeconds(Configuration.RequestIntervalSeconds);

    /// <summary>Copies on the next frame, inside the draw handler.</summary>
    public void QueueCopy(string text) => pendingCopy = (text, Translator.Requests.Outgoing);

    private void OnDraw()
    {
        MaterialKos.Motion = !PluginInterface.UiBuilder.ShouldUseReducedMotion;
        if (pendingCopy is { } copy)
        {
            pendingCopy = null;
            if (!copy.Delivery.IsCancellationRequested)
                Dalamud.Bindings.ImGui.ImGui.SetClipboardText(copy.Text);
        }
        WindowSystem.Draw();
    }
}
