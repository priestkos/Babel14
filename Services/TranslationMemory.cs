using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Babel14.Services;

/// <summary>
/// Every translation the model returned, kept so the same line in the same language and register is never paid
/// for twice. Bounded (least recently used goes first), saved as a JSON file in the plugin's config folder, and
/// thread-safe: incoming translations finish on a background task. Pure apart from the file it is given.
/// </summary>
public sealed class TranslationMemory
{
    public const int Capacity = 20000;

    /// <summary>Lines longer than this are not kept: they rarely repeat, and short lines are where the savings are.</summary>
    public const int MaxSourceLength = 120;

    public sealed class Entry
    {
        public string Source { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public string Translation { get; set; } = string.Empty;
        public int Tone { get; set; } = -1; // -1 = the speaker's own tone (incoming)

        /// <summary>Romaji of the Japanese side; "" when there is none. Null only in entries saved before romaji
        /// existed: a line that needs romaji then counts as not remembered, so it is asked for once more.</summary>
        public string? Romaji { get; set; }
        public long LastUsedUnix { get; set; }
        public int Hits { get; set; }

        /// <summary>When the model's reply was saved. 0 in files from before this field; those count their last use instead.</summary>
        public long SavedUnix { get; set; }

        internal long SavedOrLastUsed => SavedUnix > 0 ? SavedUnix : LastUsedUnix;

        internal Entry Copy() => (Entry)MemberwiseClone();
    }

    private readonly object gate = new();

    // Held for a whole save, from the snapshot to the finished file, so saves run one after the other and the last one
    // has the newest entries. Always taken before gate, and never by Clear, Forget or a lookup: those do not wait for the disk.
    private readonly object saveGate = new();
    private readonly Dictionary<string, Entry> entries = new();
    private readonly string? path;
    private bool dirty;

    public TranslationMemory(string? path = null) => this.path = path;

    public int Count
    {
        get { lock (gate) return entries.Count; }
    }

    /// <summary>Bumped on every change (save, use, clear, load), so the window rebuilds its list only when needed.</summary>
    public int Version { get { lock (gate) return version; } }

    private int version;

    /// <summary>
    /// The <paramref name="count"/> most recently saved entries, newest first, as copies that are safe to draw while
    /// background translations keep writing. Only the message text is stored: no sender, world or channel.
    /// </summary>
    public IReadOnlyList<Entry> Recent(int count)
    {
        lock (gate)
            return entries.Values.OrderByDescending(e => e.SavedOrLastUsed).Take(Math.Max(0, count)).Select(e => e.Copy()).ToList();
    }

    /// <summary>Removes one entry (the window's Forget). True when it was there.</summary>
    public bool Forget(string source, string target, int tone)
    {
        Tone? t = tone >= 0 && Enum.IsDefined(typeof(Tone), tone) ? (Tone)tone : null;
        lock (gate)
        {
            if (!entries.Remove(KeyOf(source, target, t))) return false;
            dirty = true;
            version++;
            return true;
        }
    }

    /// <summary>Requests saved by memory hits since the plugin loaded.</summary>
    public int HitsThisSession { get; private set; }

    private static string KeyOf(string source, string target, Tone? tone) =>
        KeyFromNormalized(PhraseBook.Key(source), target, tone);

    private static string KeyFromNormalized(string normalized, string target, Tone? tone) =>
        $"{target.Trim().ToLowerInvariant()}|{(tone is { } t ? (int)t : -1)}|{normalized}";

    public string? Lookup(string source, string target, Tone? tone, DateTimeOffset now) =>
        Recall(source, target, tone, now, needRomaji: false)?.Translation;

    /// <summary>
    /// The remembered translation and its romaji. With <paramref name="needRomaji"/>, an entry saved before romaji
    /// existed is a miss (and not counted), so the model is asked once and the reply replaces it.
    /// </summary>
    public (string Translation, string Romaji)? Recall(string source, string target, Tone? tone, DateTimeOffset now, bool needRomaji)
    {
        var key = KeyOf(source, target, tone);
        lock (gate)
        {
            if (!entries.TryGetValue(key, out var e)) return null;
            if (needRomaji && e.Romaji is null) return null;
            e.LastUsedUnix = now.ToUnixTimeSeconds();
            e.Hits++;
            HitsThisSession++;
            dirty = true;
            version++;
            return (e.Translation, e.Romaji ?? string.Empty);
        }
    }

    /// <summary>Keeps a model reply, with its romaji ("" when the line has none). Empty, too long or pass-through replies are not kept.</summary>
    public bool Remember(string source, string target, Tone? tone, string translation, DateTimeOffset now, string romaji = "")
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translation)) return false;
        var trimmed = source.Trim();
        if (trimmed.Length > MaxSourceLength) return false;
        var normalized = PhraseBook.Key(source);
        if (normalized.Length == 0) return false;

        var key = KeyFromNormalized(normalized, target, tone);
        var timestamp = now.ToUnixTimeSeconds();
        lock (gate)
        {
            entries[key] = new Entry
            {
                Source = trimmed,
                Target = target.Trim(),
                Translation = translation.Trim(),
                Tone = tone is { } t ? (int)t : -1,
                LastUsedUnix = timestamp,
                SavedUnix = timestamp,
                Romaji = (romaji ?? string.Empty).Trim(),
            };

            // One new entry pushes out at most one old one: a linear scan for the least recently used, not a sort
            // of all 20,000 under the lock the framework thread's lookups wait on.
            while (entries.Count > Capacity)
                entries.Remove(entries.MinBy(p => p.Value.LastUsedUnix).Key);

            dirty = true;
            version++;
            return true;
        }
    }

    /// <summary>Empties the memory at once. Call <see cref="Save"/> (off the draw thread) to empty the file too.</summary>
    public void Clear()
    {
        lock (gate)
        {
            entries.Clear();
            dirty = true;
            version++;
        }
    }

    /// <summary>Reads the file; a missing or unreadable file starts empty (the file is a cache, never a source of truth).</summary>
    public void Load()
    {
        if (path is null || !File.Exists(path)) return;
        try
        {
            var list = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? new List<Entry>();
            lock (gate)
            {
                entries.Clear();
                foreach (var e in list.Where(e => e is not null && e.Source.Length > 0 && e.Translation.Length > 0)
                             .OrderByDescending(e => e.LastUsedUnix).Take(Capacity))
                {
                    Tone? tone = e.Tone >= 0 && Enum.IsDefined(typeof(Tone), e.Tone) ? (Tone)e.Tone : null;
                    entries[KeyOf(e.Source, e.Target, tone)] = e;
                }

                dirty = false;
                version++;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Unreadable cache: start empty; the next save replaces it.
        }
    }

    /// <summary>Writes the file when something changed. Write-then-move, so a crash mid-save cannot leave half a file.</summary>
    public void Save()
    {
        if (path is null) return;
        lock (saveGate)
        {
            List<Entry> snapshot;
            lock (gate)
            {
                if (!dirty) return;
                snapshot = entries.Values.OrderByDescending(e => e.LastUsedUnix).ToList();
                dirty = false;
            }

            var tmp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(tmp, JsonSerializer.Serialize(snapshot));
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lock (gate) dirty = true; // try again next time
                try { File.Delete(tmp); } // it holds chat text that a Clear may be about to remove
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
