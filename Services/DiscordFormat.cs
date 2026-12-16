using System;
using System.Text;

namespace Babel14.Services;

/// <summary>
/// The text a translation is sent to Discord with, through the Discord Bridge plugin. Pure: the tests link it.
/// Chat text is other players' input, so it is defused before it reaches Discord: no mentions, no link embeds,
/// no markdown that could hide or restyle the line.
/// </summary>
public static class DiscordFormat
{
    /// <summary>Discord refuses messages over 2,000 characters; leave room for the bridge's own prefix.</summary>
    public const int MaxLength = 1800;

    /// <summary>"[Party] Sender: translation" with the original quoted under it.</summary>
    public static string Incoming(string channel, string sender, string translation, string original)
    {
        var who = string.IsNullOrWhiteSpace(sender) ? "?" : Clean(sender);
        return Cap($"**[{Clean(channel)}] {who}:** {Clean(translation)}\n> {Clean(original)}");
    }

    /// <summary>"[You -> Japanese] translation" with what you typed quoted under it.</summary>
    public static string Outgoing(string targetLanguage, string translation, string original) =>
        Cap($"**[You \u2192 {Clean(targetLanguage)}]** {Clean(translation)}\n> {Clean(original)}");

    /// <summary>
    /// One line, with everything Discord would act on neutralised: @everyone/@here and &lt;@id&gt; mentions (a
    /// zero-width space after "@"), markdown characters escaped, link embeds suppressed by wrapping in &lt;&gt;.
    /// FFXIV's private-use glyphs (party numbers, icons) are dropped.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (c is >= '\uE000' and <= '\uF8FF') continue;
            if (char.IsControl(c)) { sb.Append(' '); continue; }
            switch (c)
            {
                case '@': sb.Append("@\u200B"); break;
                case '*' or '_' or '~' or '`' or '|' or '>' or '#' or '[' or ']' or '\\': sb.Append('\\').Append(c); break;
                default: sb.Append(c); break;
            }
        }

        var s = sb.ToString().Trim();
        // A bare link would unfurl into an embed; <url> keeps it as text.
        return System.Text.RegularExpressions.Regex.Replace(s, @"https?://\S+", m => $"<{m.Value}>");
    }

    private static string Cap(string s) => s.Length <= MaxLength ? s : s[..(MaxLength - 1)] + "\u2026";

    /// <summary>A chat channel's short name for the Discord line ("Party", "LS3", "CWLS2", "Tell").</summary>
    public static string ChannelName(int chatType) => chatType switch
    {
        10 => "Say",
        11 => "Shout",
        13 => "Tell",
        14 or 32 => "Party",
        15 => "Alliance",
        >= 16 and <= 23 => $"LS{chatType - 15}",
        24 => "FC",
        27 => "Novice",
        30 => "Yell",
        37 => "CWLS1",
        >= 101 and <= 107 => $"CWLS{chatType - 99}",
        _ => "Chat",
    };
}
