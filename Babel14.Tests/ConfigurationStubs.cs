namespace Dalamud.Configuration { public interface IPluginConfiguration { int Version { get; set; } } }
namespace Dalamud.Game.Text
{
    public enum XivChatType
    {
        Say, Yell, Shout, TellIncoming, Party, CrossParty, Alliance, NoviceNetwork,
        Ls1, Ls2, Ls3, Ls4, Ls5, Ls6, Ls7, Ls8,
        CrossLinkShell1, CrossLinkShell2, CrossLinkShell3, CrossLinkShell4,
        CrossLinkShell5, CrossLinkShell6, CrossLinkShell7, CrossLinkShell8
    }
}
namespace Babel14
{
    public static class Plugin
    {
        public static FakeInterface PluginInterface { get; } = new();
        public sealed class FakeInterface { public void SavePluginConfig(object config) { } }
    }
}
