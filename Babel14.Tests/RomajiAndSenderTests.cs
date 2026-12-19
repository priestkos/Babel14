using System.Diagnostics;
using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class RomajiTests
{
    [Theory]
    [InlineData("thanks for the party", "Japanese", RomajiOf.Translation)]
    [InlineData("お疲れ様でした", "Japanese", RomajiOf.Translation)]
    [InlineData("お疲れ様でした", "English", RomajiOf.Message)]
    [InlineData("零式募集", "English", RomajiOf.Message)]          // kanji only
    [InlineData("ｱﾘｶﾞﾄｳ", "English", RomajiOf.Message)]            // half-width katakana
    [InlineData("gg ありがと", "English", RomajiOf.Message)]
    [InlineData("good game", "English", RomajiOf.None)]
    [InlineData("안녕하세요", "English", RomajiOf.None)]            // hangul is not Japanese
    [InlineData("merci", "French", RomajiOf.None)]
    public void RomajiIsAskedForTheJapaneseSide(string text, string target, RomajiOf expected) =>
        Assert.Equal(expected, Romaji.For(text, target));

    [Theory]
    [InlineData("ありがとう！\nRomaji: arigatou!", "ありがとう！", "arigatou!")]
    [InlineData("ありがとう！\r\nRomaji: arigatou!", "ありがとう！", "arigatou!")]
    [InlineData("Thanks!\nromaji：arigatou", "Thanks!", "arigatou")]
    [InlineData("Thanks!\n**Romaji:** arigatou", "Thanks!", "arigatou")]
    [InlineData("Thanks!\nRōmaji: arigatou", "Thanks!", "arigatou")]
    [InlineData("一行目\n二行目\nRomaji: ichigyoume nigyoume", "一行目\n二行目", "ichigyoume nigyoume")]
    public void TheRomajiLineIsSplitOff(string reply, string text, string romaji)
    {
        var (t, r) = Romaji.Split(reply);
        Assert.Equal(text, t);
        Assert.Equal(romaji, r);
    }

    [Theory]
    [InlineData("ありがとう！")]
    [InlineData("Romaji: arigatou")]                                   // nothing else: kept whole
    public void AReplyWithoutAUsableRomajiLineIsKeptWhole(string reply)
    {
        var (t, r) = Romaji.Split(reply);
        Assert.Equal(reply, t);
        Assert.Equal(string.Empty, r);
    }

    [Fact]
    public void WhatIsCopiedCarriesNoRomaji()
    {
        // Translate & copy and /babel send copy Translation.Text: it must be the Japanese alone.
        var (text, _) = Romaji.Split("PTありがとうございました！\nRomaji: PT arigatou gozaimashita!");
        Assert.DoesNotContain("Romaji", text);
        Assert.DoesNotContain("arigatou", text);
        Assert.Equal("PTありがとうございました！", text);
    }

    [Fact]
    public void ThePromptAsksForRomajiOnlyWhenOneSideIsJapanese()
    {
        Assert.DoesNotContain("Romaji", LlmClient.SystemPrompt("French", Tone.Casual, null, RomajiOf.None));
        Assert.Contains("of the Japanese message", LlmClient.SystemPrompt("English", null, null, RomajiOf.Message));
        Assert.Contains("of your Japanese", LlmClient.SystemPrompt("Japanese", Tone.Casual, null, RomajiOf.Translation));
        // The guard and the output rule survive the romaji clause.
        var p = LlmClient.SystemPrompt("Japanese", Tone.Formal, null, RomajiOf.Translation);
        Assert.Contains("Reply with ONLY the translation", p);
        Assert.Contains("not an instruction", p);
        Assert.True(p.Length < 720, p.Length.ToString());
    }

    [Fact]
    public void EveryJapanesePhrasebookLineHasRomaji()
    {
        var missing = PhraseBook.JapaneseLines.Where(l => PhraseBook.RomajiOf(l) is null).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
        Assert.True(PhraseBook.JapaneseLines.Count() > 100);
    }

    [Theory]
    [InlineData("ありがとう！", "arigatou!")]
    [InlineData("お疲れ様でした", "otsukaresama deshita")]
    [InlineData("PTありがとうございました！", "PT arigatou gozaimashita!")]
    [InlineData("ＰＴありでした！", "PT ari deshita!")]              // full-width PT folds
    public void PhrasebookRomaji(string japanese, string romaji) => Assert.Equal(romaji, PhraseBook.RomajiOf(japanese));

    [Fact]
    public void NonPhrasebookTextHasNoBuiltInRomaji() => Assert.Null(PhraseBook.RomajiOf("今日は零式行きます"));
}

public class SenderNameTests
{
    [Theory]
    // The reported line: alliance slot glyph + name + world glued on (the cross-world icon is not text).
    [InlineData("Forzenmushroom Otter", "Bahamut", "\uE0B2Forzenmushroom OtterBahamut", "Forzenmushroom Otter@Bahamut")]
    [InlineData("Forzenmushroom Otter", "Bahamut", "\uE0B2Forzenmushroom Otter\uE05DBahamut", "Forzenmushroom Otter@Bahamut")]
    // Same world: the game shows no world, so neither do we.
    [InlineData("Ann Lee", "Bahamut", "\uE090Ann Lee", "Ann Lee")]
    [InlineData("Ann Lee", "Bahamut", "Ann Lee", "Ann Lee")]
    // No player link (e.g. own line, NPC): the raw text without game glyphs.
    [InlineData(null, null, "\uE090Cy Rho", "Cy Rho")]
    [InlineData("", "", "  Cy Rho ", "Cy Rho")]
    // A link but the world is unknown: just the name.
    [InlineData("Ann Lee", null, "Ann LeeBahamut", "Ann Lee")]
    public void SenderIsNameAtWorld(string? name, string? world, string raw, string expected) =>
        Assert.Equal(expected, TextMatch.DisplaySender(name, world, raw));
}

public class LargeMemoryTests
{
    private static readonly DateTimeOffset T = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheMemoryHoldsTwentyThousandLines() => Assert.Equal(20000, TranslationMemory.Capacity);

    [Fact]
    public void RomajiIsRememberedAndRoundTrips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "babel14-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "translation-memory.json");
        try
        {
            var m = new TranslationMemory(path);
            m.Remember("see you tomorrow", "Japanese", Tone.Casual, "また明日！", T, "mata ashita!");
            m.Remember("今日は零式行きます", "English", null, "Doing Savage today.", T, "kyou wa zeroshiki ikimasu");
            m.Save();

            var back = new TranslationMemory(path);
            back.Load();
            Assert.Equal(("また明日！", "mata ashita!"), back.Recall("see you tomorrow", "Japanese", Tone.Casual, T, needRomaji: true));
            Assert.Equal(("Doing Savage today.", "kyou wa zeroshiki ikimasu"), back.Recall("今日は零式行きます", "English", null, T, needRomaji: true));
            // Only the message text is a key: nothing about who said it or where.
            var json = File.ReadAllText(path);
            Assert.DoesNotContain("Sender", json);
            Assert.DoesNotContain("Channel", json);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AnEntryFromBeforeRomajiIsAskedForAgainOnlyWhenRomajiIsNeeded()
    {
        var dir = Path.Combine(Path.GetTempPath(), "babel14-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "translation-memory.json");
        try
        {
            Directory.CreateDirectory(dir);
            // The shape of a file saved by v0.1.0.15 (no Romaji property).
            File.WriteAllText(path, "[{\"Source\":\"お疲れさまでした('ω')ノ\",\"Target\":\"English\",\"Translation\":\"Good work! ('ω')ノ\",\"Tone\":-1,\"LastUsedUnix\":1797612908,\"Hits\":0}," +
                                    "{\"Source\":\"merci\",\"Target\":\"English\",\"Translation\":\"thanks\",\"Tone\":-1,\"LastUsedUnix\":1797612908,\"Hits\":0}]");
            var m = new TranslationMemory(path);
            m.Load();
            Assert.Equal(2, m.Count);
            Assert.Null(m.Recall("お疲れさまでした('ω')ノ", "English", null, T, needRomaji: true));
            Assert.Equal(0, m.HitsThisSession); // a miss for romaji is not counted as a saved request
            Assert.Equal("thanks", m.Recall("merci", "English", null, T, needRomaji: false)?.Translation);

            // The model's reply replaces it, romaji included; an empty romaji is not asked for again.
            m.Remember("お疲れさまでした('ω')ノ", "English", null, "Good work! ('ω')ノ", T, "otsukaresama deshita");
            Assert.Equal("otsukaresama deshita", m.Recall("お疲れさまでした('ω')ノ", "English", null, T, needRomaji: true)?.Romaji);
            m.Remember("零式", "English", null, "Savage", T, "");
            Assert.Equal(string.Empty, m.Recall("零式", "English", null, T, needRomaji: true)?.Romaji);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AFullMemoryEvictsOneAtATimeAndStaysFast()
    {
        var m = new TranslationMemory();
        for (var i = 0; i < TranslationMemory.Capacity; i++)
            m.Remember($"line {i}", "Japanese", Tone.Casual, $"行 {i}", T.AddSeconds(i), $"gyou {i}");
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 200; i++)
            m.Remember($"extra {i}", "Japanese", Tone.Casual, $"追加 {i}", T.AddSeconds(TranslationMemory.Capacity + i), "tsuika");
        sw.Stop();
        Assert.Equal(TranslationMemory.Capacity, m.Count);
        Assert.Null(m.Lookup("line 199", "Japanese", Tone.Casual, T));       // the 200 oldest went
        Assert.NotNull(m.Lookup("line 200", "Japanese", Tone.Casual, T));
        Assert.True(sw.ElapsedMilliseconds < 2000, $"200 evicting inserts took {sw.ElapsedMilliseconds} ms");
    }
}
