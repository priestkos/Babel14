using System.Text;

namespace Babel14.Services;

/// <summary>
/// Decides whether a reply is just the original text again, so same-language chat is not
/// echoed back as a "translation". Models routinely strip quotes, padding or punctuation and
/// change case when they pass a message through unchanged, which a raw string compare misses.
/// </summary>
public static class TextMatch
{
    /// <summary>
    /// True when a chat sender is the logged-in character. The game prefixes party lines with a
    /// private-use slot glyph, so those are dropped before comparing. No local name (logged out)
    /// means nothing matches.
    /// </summary>
    public static bool IsLocalPlayer(string sender, string? localPlayerName)
    {
        if (string.IsNullOrWhiteSpace(localPlayerName))
            return false;

        var sb = new StringBuilder(sender.Length);
        foreach (var c in sender)
        {
            if (c is < '\uE000' or > '\uF8FF')
                sb.Append(c);
        }

        return string.Equals(sb.ToString().Trim(), localPlayerName.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The sender as the window shows it: "Name@World" for a player from another world, the bare name otherwise.
    /// The raw sender text glues the world onto the name ("Forzenmushroom OtterBahamut") and carries the game's
    /// private-use glyphs (party/alliance slot, cross-world icon), so the name and world come from the sender's
    /// player link when it has one, and the world is shown only when the game itself showed it.
    /// </summary>
    public static string DisplaySender(string? playerName, string? world, string? rawSender)
    {
        var raw = StripGameGlyphs(rawSender ?? string.Empty);
        var name = playerName?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return raw;

        var home = world?.Trim() ?? string.Empty;
        var shownWorld = home.Length > 0 && !string.Equals(raw, name, System.StringComparison.Ordinal)
                         && raw.EndsWith(home, System.StringComparison.Ordinal);
        return shownWorld ? $"{name}@{home}" : name;
    }

    /// <summary>Drops FFXIV's private-use glyphs (U+E000-U+F8FF) and trims.</summary>
    public static string StripGameGlyphs(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is < '\uE000' or > '\uF8FF')
                sb.Append(c);
        }

        return sb.ToString().Trim();
    }

    public static bool Same(string left, string right) =>
        Normalise(left) is { Length: > 0 } a && a == Normalise(right);

    /// <summary>
    /// True when every letter is Latin script (ASCII through Latin Extended, incl. Vietnamese).
    /// Kana, kanji, hangul, Cyrillic and full-width letters (JP "ｗｗ") make it false; FFXIV's
    /// auto-translate brackets and icons are private-use, not letters, so they are ignored.
    /// </summary>
    public static bool IsLatinOnly(string text)
    {
        foreach (var c in text)
        {
            if (char.IsLetter(c) && c > '\u024F' && c is < '\u1E00' or > '\u1EFF')
                return false;
        }

        return true;
    }

    /// <summary>Only letters and digits survive, lowercased: punctuation, quotes and emoji are noise here.</summary>
    private static string Normalise(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }
}
