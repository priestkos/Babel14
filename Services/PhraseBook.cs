using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Babel14.Services;

/// <summary>
/// Built-in answers for the lines FFXIV chat repeats all day, and a short glossary of game terms. A whole line found
/// here is translated with no request at all; glossary terms found inside a longer line are handed to the model in
/// the prompt ("Terms: ...") so the same word is always translated the same way. Pure: the tests link this file.
///
/// Only Japanese and English are covered so far: the two languages the plugin's user reads and writes.
/// </summary>
public static class PhraseBook
{
    public const string English = "English";
    public const string Japanese = "Japanese";

    /// <summary>
    /// The key a line is looked up by: width-folded (full-width "ｗ" is "w"), lowercased, inner spaces collapsed, and
    /// the punctuation and emphasis at either end dropped ("ありがとう！！" and "ありがとう" are one line).
    /// </summary>
    public static string Key(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var s = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        s = Regex.Replace(s, @"\s+", " ").Trim();
        s = s.Trim('!', '?', '.', ',', '~', '。', '、', '…', '♪', '☆', '★', '・', ' ', '-', 'ー', '〜');
        return s;
    }

    // Japanese chat -> English (what an English reader sees). Several spellings share one answer.
    private static readonly (string[] Sources, string English)[] JapaneseToEnglish =
    {
        (new[] { "よろしくお願いします", "よろしくおねがいします", "宜しくお願いします", "よろしくお願いいたします", "よろしくです", "よろです", "よろしく" }, "Hi, nice to meet you!"),
        (new[] { "お疲れ様でした", "お疲れさまでした", "おつかれさまでした", "お疲れ様です", "おつかれさまです", "お疲れ様", "おつかれさま", "お疲れ", "おつかれ", "おつ", "乙" }, "Good work, thanks!"),
        (new[] { "ありがとうございました", "ありがとうございます", "ありがとう", "ありでした", "ありです", "あざす", "あざっす" }, "Thank you!"),
        (new[] { "ptありがとうございました", "ptありでした" }, "Thanks for the party!"),
        (new[] { "すみません", "すいません", "ごめんなさい", "ごめん", "すまん", "申し訳ありません" }, "Sorry!"),
        (new[] { "了解です", "了解しました", "了解", "りょうかい", "りょ", "かしこまりました" }, "Got it."),
        (new[] { "大丈夫です", "大丈夫", "だいじょうぶ" }, "It's fine, no problem."),
        (new[] { "ドンマイ", "どんまい", "ドンマイです" }, "Don't worry about it!"),
        (new[] { "初見です", "初見" }, "First time doing this fight."),
        (new[] { "予習済みです", "予習済み", "予習してきました" }, "I've studied the fight."),
        (new[] { "少々お待ちください", "少々お待ちを", "少々", "ちょっと待って", "待って" }, "One moment, please."),
        (new[] { "離席します", "ちょっと離席", "離席" }, "Going AFK for a moment."),
        (new[] { "戻りました", "ただいま" }, "I'm back."),
        (new[] { "おかえりなさい", "おかえり" }, "Welcome back!"),
        (new[] { "落ちます", "そろそろ落ちます" }, "Logging off now."),
        (new[] { "おやすみなさい", "おやすみ" }, "Good night!"),
        (new[] { "こんにちは" }, "Hello!"),
        (new[] { "こんばんは" }, "Good evening!"),
        (new[] { "おはようございます", "おはよう" }, "Good morning!"),
        (new[] { "楽しかったです", "楽しかった" }, "That was fun!"),
        (new[] { "またよろしくお願いします", "またよろしく" }, "Hope to party with you again!"),
        (new[] { "おめでとうございます", "おめでとう", "おめ" }, "Congratulations!"),
        (new[] { "ナイス", "ないす", "ナイスです" }, "Nice!"),
        (new[] { "草" }, "lol"),
        (new[] { "はい" }, "Yes."),
        (new[] { "いいえ" }, "No."),
    };

    // English -> Japanese by register: Casual, then Polite. Serious/Official/Formal always go to the model.
    private static readonly (string[] Sources, string Casual, string Polite)[] EnglishToJapanese =
    {
        (new[] { "hi", "hello", "nice to meet you", "hi all", "hello all", "hi everyone", "hello everyone" }, "よろしく！", "よろしくお願いします！"),
        (new[] { "thanks", "thank you", "ty", "thx", "tyvm", "thank you so much" }, "ありがとう！", "ありがとうございます！"),
        (new[] { "thanks for the party", "ty for the party", "thanks for the run", "ty for the run" }, "PTありでした！", "PTありがとうございました！"),
        (new[] { "gg", "good game", "good work", "good job", "great job" }, "お疲れ！", "お疲れ様でした！"),
        (new[] { "sorry", "my bad", "sry" }, "ごめん！", "すみません！"),
        (new[] { "ok", "okay", "got it", "understood", "roger" }, "了解！", "了解です！"),
        (new[] { "no problem", "np", "no worries", "it's fine", "its fine" }, "大丈夫！", "大丈夫です！"),
        (new[] { "wait", "wait a moment", "one moment", "one sec", "just a moment" }, "ちょっと待って", "少々お待ちください"),
        (new[] { "first time", "first time here", "it's my first time", "its my first time" }, "初見です", "初見です"),
        (new[] { "brb" }, "ちょっと離席", "少し離席します"),
        (new[] { "back", "i'm back", "im back" }, "ただいま！", "戻りました"),
        (new[] { "welcome back", "wb" }, "おかえり！", "おかえりなさい！"),
        (new[] { "good night", "gn", "night" }, "おやすみ！", "おやすみなさい！"),
        (new[] { "good morning" }, "おはよう！", "おはようございます！"),
        (new[] { "good evening" }, "こんばんは！", "こんばんは！"),
        (new[] { "congrats", "congratulations", "grats", "gratz" }, "おめでとう！", "おめでとうございます！"),
        (new[] { "nice" }, "ナイス！", "ナイスです！"),
        (new[] { "that was fun" }, "楽しかった！", "楽しかったです！"),
        (new[] { "don't worry", "dont worry", "don't worry about it" }, "ドンマイ！", "気にしないでください！"),
        (new[] { "logging off", "i'm logging off", "heading off" }, "落ちるね", "落ちます"),
    };

    /// <summary>
    /// Game terms: Japanese = English. Matched inside a line and passed to the model as "Terms: ...". A false
    /// <c>FromJapanese</c> marks a term used only English -> Japanese, because as a substring of Japanese it is part of
    /// common words (極 in 究極, 絶 in 絶対).
    /// </summary>
    private static readonly (string Japanese, string English, bool FromJapanese)[] Glossary = Terms(
        ("零式", "Savage"), ("頭割り", "stack"), ("散開", "spread"),
        ("タンスイ", "tank swap"), ("タンクスイッチ", "tank swap"), ("蘇生", "raise"), ("ギミック", "mechanics"),
        ("予習", "studying the fight"), ("初見", "first time"), ("固定", "static"), ("野良", "PUG"), ("募集", "party listing"),
        ("消化", "weekly clear"), ("練習", "practice"), ("視線", "gaze"), ("ノックバック", "knockback"),
        ("全体攻撃", "raidwide"), ("強攻撃", "tankbuster"), ("ヒラ", "healer"), ("タンク", "tank"),
        ("近接", "melee"), ("遠隔", "ranged"), ("キャスター", "caster"), ("詠唱", "cast"), ("ワイプ", "wipe"),
        ("全滅", "wipe"), ("クリア", "clear"), ("周回", "farm"), ("マケボ", "market board"), ("ギル", "gil"),
        ("ハウジング", "housing"), ("FC", "free company"), ("PT", "party"))
        .Concat(new[] { ("極", "Extreme", false), ("絶", "Ultimate", false) }).ToArray();

    private static IEnumerable<(string, string, bool)> Terms(params (string Japanese, string English)[] both) =>
        both.Select(t => (t.Japanese, t.English, true));

    private static readonly Dictionary<string, string> JapaneseEnglish = Build(JapaneseToEnglish.SelectMany(e => e.Sources.Select(s => (s, e.English))));
    private static readonly Dictionary<string, (string Casual, string Polite)> EnglishJapanese =
        EnglishToJapanese.SelectMany(e => e.Sources.Select(s => (Key: Key(s), Value: (e.Casual, e.Polite))))
            .GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Value);

    private static Dictionary<string, string> Build(IEnumerable<(string Source, string Target)> pairs) =>
        pairs.GroupBy(p => Key(p.Source)).ToDictionary(g => g.Key, g => g.First().Target);

    /// <summary>Number of built-in lines (every spelling counted), for the settings page.</summary>
    public static int Count => JapaneseEnglish.Count + EnglishJapanese.Count;

    /// <summary>
    /// The built-in translation of a whole line, or null. Japanese lines answer only an English reader, English lines
    /// only a Japanese target; outgoing English uses the Casual or Polite form and leaves the other registers to the model.
    /// </summary>
    public static string? Lookup(string text, string targetLanguage, Tone? tone)
    {
        var key = Key(text);
        if (key.Length == 0) return null;

        if (string.Equals(targetLanguage, English, StringComparison.OrdinalIgnoreCase))
            return JapaneseEnglish.TryGetValue(key, out var en) ? en : null;

        if (string.Equals(targetLanguage, Japanese, StringComparison.OrdinalIgnoreCase) && EnglishJapanese.TryGetValue(key, out var ja))
        {
            return tone switch
            {
                null or Tone.Casual => ja.Casual,
                Tone.Polite => ja.Polite,
                _ => null,
            };
        }

        return null;
    }

    /// <summary>
    /// "source=target" pairs for the glossary terms in this line, joined for the prompt, or null when none appear.
    /// Japanese terms are matched as substrings, English ones as whole words. At most <paramref name="max"/> terms.
    /// </summary>
    public static string? GlossaryFor(string text, string targetLanguage, int max = 6)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var found = new List<string>();
        var toEnglish = string.Equals(targetLanguage, English, StringComparison.OrdinalIgnoreCase);
        var toJapanese = string.Equals(targetLanguage, Japanese, StringComparison.OrdinalIgnoreCase);
        if (!toEnglish && !toJapanese) return null;

        var folded = text.Normalize(NormalizationForm.FormKC);
        foreach (var (ja, en, fromJapanese) in Glossary)
        {
            if (found.Count >= max) break;
            var hit = toEnglish
                ? fromJapanese && !IsLatin(ja) && folded.Contains(ja, StringComparison.Ordinal)
                : Regex.IsMatch(folded, $@"(?<![A-Za-z]){Regex.Escape(en)}(?![A-Za-z])", RegexOptions.IgnoreCase);
            var pair = toEnglish ? $"{ja}={en}" : $"{en}={ja}";
            if (hit && !found.Contains(pair)) found.Add(pair);
        }

        return found.Count == 0 ? null : string.Join("; ", found);
    }

    private static bool IsLatin(string s) => s.All(c => c < 0x250);
}
