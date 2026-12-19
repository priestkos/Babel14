using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class PhrasebookSelectorTests
{
    [Fact]
    public void EveryPhraseIsInAKnownGroupAndEveryGroupHasPhrases()
    {
        Assert.All(PhraseBook.Phrases, p => Assert.Contains(p.Group, PhraseBook.Groups));
        Assert.All(PhraseBook.Groups, g => Assert.Contains(PhraseBook.Phrases, p => p.Group == g));
    }

    [Fact]
    public void GroupsComeInTheirOrderAndTheMostUsedLinesLead()
    {
        var order = PhraseBook.Phrases.Select(p => Array.IndexOf(PhraseBook.Groups, p.Group)).ToList();
        Assert.Equal(order.OrderBy(i => i), order);
        Assert.Equal("Hi, nice to meet you", PhraseBook.Phrases[0].English);
        Assert.Equal("Good work / gg", PhraseBook.Phrases.First(p => p.Group == "Ending a duty").English);
    }

    [Fact]
    public void EverySelectorLineHasRomajiForBothRegisters() =>
        Assert.All(PhraseBook.Phrases, p =>
        {
            Assert.False(string.IsNullOrEmpty(p.CasualRomaji), p.Casual);
            Assert.False(string.IsNullOrEmpty(p.PoliteRomaji), p.Polite);
            Assert.DoesNotContain(p.CasualRomaji, p.Casual);
        });

    [Fact]
    public void TheSelectorShowsWhatALookupWouldAnswer() =>
        // Picking a phrase copies the same Japanese the phrasebook answers for its spellings.
        Assert.All(PhraseBook.Phrases, p => Assert.All(p.Spellings, s =>
        {
            Assert.Equal(p.Casual, PhraseBook.Lookup(s, "Japanese", Tone.Casual));
            Assert.Equal(p.Polite, PhraseBook.Lookup(s, "Japanese", Tone.Polite));
        }));

    [Fact]
    public void TheSelectorOffersAFullBook()
    {
        Assert.True(PhraseBook.Phrases.Count >= 90, PhraseBook.Phrases.Count.ToString());
        Assert.All(PhraseBook.Groups, g => Assert.True(PhraseBook.Phrases.Count(p => p.Group == g) >= 5, g));
    }

    [Fact]
    public void EveryAnswerAlsoReadsBackInEnglish() =>
        // A Japanese player typing a selector line gets it translated with no request too.
        Assert.All(PhraseBook.Phrases, p =>
        {
            Assert.NotNull(PhraseBook.Lookup(p.Casual, "English", null));
            Assert.NotNull(PhraseBook.Lookup(p.Polite, "English", null));
        });

    [Fact]
    public void RomajiIsLatinOnly() =>
        Assert.All(PhraseBook.Phrases, p =>
        {
            Assert.False(Romaji.HasJapanese(p.CasualRomaji), p.CasualRomaji);
            Assert.False(Romaji.HasJapanese(p.PoliteRomaji), p.PoliteRomaji);
        });

    [Fact]
    public void NoSpellingBelongsToTwoPhrases()
    {
        var keys = PhraseBook.Phrases.SelectMany(p => p.Spellings).Select(PhraseBook.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }
}

public class SavedViewerTests
{
    private static readonly DateTimeOffset T = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void RecentIsNewestSavedFirstAndBounded()
    {
        var m = new TranslationMemory();
        for (var i = 0; i < 150; i++)
            m.Remember($"line {i}", "Japanese", Tone.Casual, $"行 {i}", T.AddSeconds(i));
        m.Lookup("line 0", "Japanese", Tone.Casual, T.AddSeconds(500)); // used, not saved: stays at the back
        var recent = m.Recent(100);
        Assert.Equal(100, recent.Count);
        Assert.Equal("line 149", recent[0].Source);
        Assert.Equal("line 50", recent[^1].Source);
        Assert.DoesNotContain(recent, e => e.Source == "line 0");
    }

    [Fact]
    public void RecentHandsOutCopies()
    {
        var m = new TranslationMemory();
        m.Remember("a line", "Japanese", Tone.Casual, "行", T);
        m.Recent(1)[0].Translation = "changed";
        Assert.Equal("行", m.Lookup("a line", "Japanese", Tone.Casual, T));
    }

    [Fact]
    public void OldEntriesWithoutASavedTimeSortByTheirLastUse()
    {
        var dir = Path.Combine(Path.GetTempPath(), "babel14-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "translation-memory.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, "[{\"Source\":\"older\",\"Target\":\"English\",\"Translation\":\"o\",\"Tone\":-1,\"LastUsedUnix\":100,\"Hits\":0}," +
                                    "{\"Source\":\"newer\",\"Target\":\"English\",\"Translation\":\"n\",\"Tone\":-1,\"LastUsedUnix\":200,\"Hits\":0}]");
            var m = new TranslationMemory(path);
            m.Load();
            Assert.Equal(new[] { "newer", "older" }, m.Recent(10).Select(e => e.Source));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ForgetRemovesOneLineAndEveryChangeBumpsTheVersion()
    {
        var m = new TranslationMemory();
        var v0 = m.Version;
        m.Remember("see you", "Japanese", Tone.Polite, "またね", T);
        m.Remember("今日は零式", "English", null, "Savage today", T);
        Assert.True(m.Version > v0);
        var v1 = m.Version;
        Assert.True(m.Forget("see you", "Japanese", (int)Tone.Polite));
        Assert.True(m.Version > v1);
        Assert.False(m.Forget("see you", "Japanese", (int)Tone.Polite));
        Assert.True(m.Forget("今日は零式", "English", -1));
        Assert.Equal(0, m.Count);
    }
}
