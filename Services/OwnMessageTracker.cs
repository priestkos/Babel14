using System;
using System.Collections.Generic;

namespace Babel14.Services;

/// <summary>Bounded, one-shot echo reservations scoped to channel and sender.</summary>
public sealed class OwnMessageTracker
{
    private readonly object gate = new();
    private readonly List<(int Channel, string Sender, string Text, DateTime Expires)> entries = new();
    private readonly int maxEntries;
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(15);

    public OwnMessageTracker(int maxEntries = 256) => this.maxEntries = maxEntries > 0 ? maxEntries : 256;

    public bool TryReserve(int channel, string sender, string text, DateTime now)
    {
        if (string.IsNullOrEmpty(text)) return false;
        lock (gate)
        {
            entries.RemoveAll(entry => entry.Expires <= now);
            if (entries.Count >= maxEntries) return false;
            entries.Add((channel, sender, text, now + Lifetime));
            return true;
        }
    }

    public bool TryConsume(int channel, string sender, string text, DateTime now)
    {
        lock (gate)
        {
            entries.RemoveAll(entry => entry.Expires <= now);
            var index = entries.FindIndex(entry => entry.Channel == channel && entry.Sender == sender && entry.Text == text);
            if (index < 0) return false;
            entries.RemoveAt(index);
            return true;
        }
    }
}
