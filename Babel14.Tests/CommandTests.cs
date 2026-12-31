using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class CommandTests
{
    [Fact]
    public void OnlyBabelRegistersAndHudTogglesIndependently()
    {
        var handlers = new Dictionary<string, Action<string>>();
        var main = false;
        var hud = false;
        var commands = new BabelCommands(() => main = !main, () => hud = !hud);
        commands.Register((name, handler) => handlers.TryAdd(name, handler));
        Assert.Equal("/babel", Assert.Single(handlers).Key);
        var run = handlers["/babel"];
        run("hud");
        Assert.True(hud);
        Assert.False(main);
        run("");
        Assert.True(main);
        run(" HUD ");
        Assert.False(hud);
        Assert.True(main);
        run("send hello");
        run("hud extra");
        Assert.True(main);
        Assert.False(hud);
        commands.Unregister(name => handlers.Remove(name));
        Assert.Empty(handlers);
    }

    [Fact]
    public void UnloadLeavesAnotherPluginsCommandAlone()
    {
        var commands = new BabelCommands(() => { }, () => { });
        commands.Register((_, _) => false);
        commands.Unregister(name => Assert.Fail(name));
    }
}
