using System;
using System.Collections.Generic;

namespace Babel14.Services;

/// <summary>Where a translation came from: the built-in phrasebook, the memory of earlier replies, or a model request.</summary>
public enum TranslationSource
{
    Phrasebook,
    Memory,
    Model,
}

/// <summary>A translation and, when one side is Japanese, its romaji (shown in the window, never copied).</summary>
public readonly record struct Translation(string Text, TranslationSource From, string Romaji = "");

public enum FeedKind
{
    Incoming = 0,
    Outgoing = 1,
    Error = 2,
}

/// <summary>One line in the Babel14 window: who said it, where, the original, the translation and the romaji of
/// whichever side is Japanese (empty when neither is).</summary>
public sealed record FeedEntry(
    DateTimeOffset Time,
    FeedKind Kind,
    string Channel,
    string Sender,
    string Original,
    string Translated,
    TranslationSource From,
    string Romaji = "");

/// <summary>
/// Where every translation goes: a bounded list shown in the Babel14 window, never game chat (the user's decision,
/// see README "Where translations appear"). Written from background tasks, read by the window, so every member locks.
/// </summary>
public sealed class TranslationFeed
{
    public const int Capacity = 200;
    public const int MaxTextLength = 1000;
    public const int MaxNameLength = 100;

    private readonly object gate = new();
    private readonly List<FeedEntry> entries = new();
    private int unseen;

    /// <summary>Bumped on every change, so the window can tell when to scroll to the newest line.</summary>
    public int Version { get; private set; }

    public int Count { get { lock (gate) return entries.Count; } }

    /// <summary>Incoming lines added since the window last showed the feed.</summary>
    public int Unseen { get { lock (gate) return unseen; } }

    public void Add(FeedEntry entry)
    {
        var bounded = entry with
        {
            Channel = Bound(entry.Channel, MaxNameLength),
            Sender = Bound(entry.Sender, MaxNameLength),
            Original = Bound(entry.Original, MaxTextLength),
            Translated = Bound(entry.Translated, MaxTextLength),
            Romaji = Bound(entry.Romaji, MaxTextLength),
        };
        lock (gate)
        {
            entries.Add(bounded);
            if (entries.Count > Capacity)
                entries.RemoveRange(0, entries.Count - Capacity);
            if (bounded.Kind == FeedKind.Incoming)
                unseen++;
            Version++;
        }
    }

    /// <summary>A copy, oldest first, safe to draw while background tasks keep adding.</summary>
    public FeedEntry[] Snapshot()
    {
        lock (gate) return entries.ToArray();
    }

    public void MarkSeen()
    {
        lock (gate) unseen = 0;
    }

    public void Clear()
    {
        lock (gate)
        {
            entries.Clear();
            unseen = 0;
            Version++;
        }
    }

    private static string Bound(string? text, int max)
    {
        text ??= string.Empty;
        return text.Length > max ? text[..max] + "..." : text;
    }
}
