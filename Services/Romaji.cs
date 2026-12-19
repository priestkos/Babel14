using System;
using System.Text.RegularExpressions;

namespace Babel14.Services;

/// <summary>Which side of a translation is Japanese, and so gets romaji in the window.</summary>
public enum RomajiOf
{
    /// <summary>Neither side is Japanese: no romaji.</summary>
    None = 0,

    /// <summary>The original message is Japanese (incoming JP chat, read in English).</summary>
    Message = 1,

    /// <summary>The translation is Japanese (anything translated into Japanese).</summary>
    Translation = 2,
}

/// <summary>
/// Romaji for the window. The model writes it as a last "Romaji: ..." line in the same reply, so it costs no extra
/// request; this file decides when to ask and splits it back off. The romaji is only ever shown, never copied with the
/// translation (Translate &amp; copy and /babel send copy the Japanese alone). Pure: the tests link it.
/// </summary>
public static class Romaji
{
    private static readonly Regex Line = new(@"^\s*\**\s*(?:romaji|r[oō]maji|ローマ字)\s*\**\s*[:：]\s*\**\s*(?<r>.*?)\s*\**\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>A Japanese target gets the romaji of the translation; otherwise Japanese source text gets its own.</summary>
    public static RomajiOf For(string? text, string? targetLanguage)
    {
        if (string.Equals(targetLanguage?.Trim(), PhraseBook.Japanese, StringComparison.OrdinalIgnoreCase))
            return RomajiOf.Translation;
        return HasJapanese(text) ? RomajiOf.Message : RomajiOf.None;
    }

    /// <summary>True when the text holds kana or kanji (half-width katakana included).</summary>
    public static bool HasJapanese(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var c in text)
        {
            if (c is >= '\u3040' and <= '\u30FF'     // hiragana, katakana
                or >= '\u31F0' and <= '\u31FF'       // katakana phonetic extensions
                or >= '\u3400' and <= '\u4DBF'       // CJK extension A
                or >= '\u4E00' and <= '\u9FFF'       // CJK unified ideographs
                or >= '\uFF66' and <= '\uFF9F')      // half-width katakana
                return true;
        }

        return false;
    }

    /// <summary>
    /// Splits a model reply into the translation and its romaji line. The last line that starts "Romaji:" is taken;
    /// a reply without one keeps its whole text and an empty romaji. A reply that is only a romaji line keeps the
    /// whole reply as the translation, so nothing is lost.
    /// </summary>
    public static (string Text, string Romaji) Split(string? reply)
    {
        var text = (reply ?? string.Empty).Trim();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = lines.Length - 1; i >= 0; i--)
        {
            var m = Line.Match(lines[i]);
            if (!m.Success) continue;
            var rest = string.Join("\n", lines[..i]).Trim();
            if (rest.Length == 0) return (text, string.Empty);
            var tail = string.Join("\n", lines[(i + 1)..]).Trim();
            if (tail.Length > 0) rest = rest + "\n" + tail;
            return (rest, m.Groups["r"].Value.Trim());
        }

        return (text, string.Empty);
    }
}
