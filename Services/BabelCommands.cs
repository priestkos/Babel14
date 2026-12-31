using System;

namespace Babel14.Services;

internal sealed class BabelCommands(Action toggleMain, Action toggleHud)
{
    private const string Name = "/babel";
    private bool registered;

    public void Register(Func<string, Action<string>, bool> add) => registered = add(Name, Dispatch);

    public void Unregister(Action<string> remove)
    {
        if (registered) remove(Name);
        registered = false;
    }

    private void Dispatch(string args)
    {
        args = args.Trim();
        if (args.Length == 0) toggleMain();
        else if (args.Equals("hud", StringComparison.OrdinalIgnoreCase)) toggleHud();
    }
}
