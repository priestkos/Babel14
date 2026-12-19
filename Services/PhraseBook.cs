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

    /// <summary>The phrasebook's utility groups, in the order the selector shows them (most used first).</summary>
    public static readonly string[] Groups = { "Starting a duty", "Mechanics and calls", "Deaths, wipes and raises", "Ending a duty", "Quick replies", "Party Finder and loot", "Away and back", "Greetings and goodbyes", "Friends and social" };

    // English -> Japanese by register: Casual, then Polite. Serious/Official/Formal always go to the model.
    // Grouped by what the line is for, and within a group in the order players use them most (our judgement of
    // FFXIV party chat, not a measured count). The selector shows this order as it is; lookups do not depend on it.
    // Every Japanese answer here also reads back as its label for an English reader, unless the Japanese -> English
    // table above already has that line.
    private static readonly (string Group, string Label, string[] Sources, string Casual, string Polite)[] EnglishToJapanese =
    {
        ("Starting a duty", "Hi, nice to meet you", new[] { "hi", "hello", "nice to meet you", "hi all", "hello all", "hi everyone", "hello everyone" }, "よろしく！", "よろしくお願いします！"),
        ("Starting a duty", "First time here", new[] { "first time", "first time here", "it's my first time", "its my first time" }, "初見です", "初見です"),
        ("Starting a duty", "First time, please be patient", new[] { "first time please be patient", "first time sorry in advance", "first time please go easy" }, "初見です、お手柔らかに！", "初見です、よろしくお願いします！"),
        ("Starting a duty", "I've studied the fight", new[] { "i've studied", "ive studied", "studied the fight", "i watched a guide", "watched the guide" }, "予習してきた！", "予習済みです"),
        ("Starting a duty", "I haven't studied it", new[] { "haven't studied", "havent studied", "i haven't studied", "no guide", "i haven't watched a guide" }, "予習してない", "未予習です"),
        ("Starting a duty", "I'm still learning this", new[] { "still learning", "i'm still learning", "im still learning" }, "まだ練習中！", "まだ練習中です"),
        ("Starting a duty", "Ready", new[] { "ready", "i'm ready", "im ready", "rdy" }, "準備OK！", "準備できました"),
        ("Starting a duty", "Is everyone ready?", new[] { "ready check", "everyone ready", "is everyone ready" }, "準備いい？", "準備はよろしいですか？"),
        ("Starting a duty", "Pulling now", new[] { "pulling", "pulling now", "pull", "starting" }, "行くよ！", "始めます！"),
        ("Starting a duty", "Please wait for the tank", new[] { "wait for tank", "wait for the tank", "let the tank pull" }, "タンク待ってね", "タンクさんを待ってください"),
        ("Starting a duty", "Is there a strat macro?", new[] { "macro", "strat macro", "which strat", "what strat" }, "マクロある？", "マクロはありますか？"),
        ("Starting a duty", "Strat as in the PF listing", new[] { "pf strat", "following pf strat", "as written in pf", "strat in pf" }, "募集文通りで！", "募集文の通りでお願いします"),
        ("Mechanics and calls", "Stack", new[] { "stack", "stack up" }, "頭割り！", "頭割りです"),
        ("Mechanics and calls", "Spread", new[] { "spread", "spread out" }, "散開！", "散開です"),
        ("Mechanics and calls", "Heal please", new[] { "heal please", "heals please", "heal pls", "need heal", "heal" }, "回復お願い！", "回復お願いします！"),
        ("Mechanics and calls", "Limit break please", new[] { "lb", "limit break", "use lb", "lb please" }, "LBお願い！", "LBお願いします！"),
        ("Mechanics and calls", "Tank LB", new[] { "tank lb" }, "タンクLB！", "タンクLBお願いします"),
        ("Mechanics and calls", "Mitigation please", new[] { "mit", "mitigation", "mitigation please", "use mitigation" }, "軽減お願い！", "軽減お願いします"),
        ("Mechanics and calls", "Look away", new[] { "look away", "gaze" }, "視線！", "視線に注意です"),
        ("Mechanics and calls", "Knockback", new[] { "knockback", "kb" }, "ノックバック！", "ノックバックです"),
        ("Mechanics and calls", "Tank swap", new[] { "tank swap", "swap tanks" }, "タンスイ！", "タンクスイッチお願いします"),
        ("Mechanics and calls", "Adds are up", new[] { "adds", "adds up", "adds spawned" }, "雑魚出た！", "雑魚が出ました"),
        ("Mechanics and calls", "Use markers please", new[] { "use markers", "markers please", "please mark", "mark please" }, "マーカーお願い！", "マーカーをお願いします"),
        ("Mechanics and calls", "Out of MP", new[] { "oom", "out of mana", "out of mp", "no mp" }, "MPない！", "MPがありません"),
        ("Mechanics and calls", "Careful", new[] { "careful", "be careful" }, "気をつけて！", "気をつけてください"),
        ("Deaths, wipes and raises", "Raise please", new[] { "raise please", "rez please", "rez pls", "raise pls", "res please", "rez" }, "蘇生お願い！", "蘇生お願いします！"),
        ("Deaths, wipes and raises", "Thanks for the raise", new[] { "thanks for the raise", "thanks for the rez", "ty for rez", "ty for the rez", "ty for raise", "ty for the raise" }, "蘇生ありがとう！", "蘇生ありがとうございます！"),
        ("Deaths, wipes and raises", "Sorry, I died", new[] { "sorry i died", "i died", "sorry died" }, "死んだ、ごめん！", "死んでしまいました、すみません"),
        ("Deaths, wipes and raises", "That was my mistake", new[] { "my fault", "that was my fault", "that was my mistake", "on me" }, "今のミスった、ごめん", "今のは私のミスです、すみません"),
        ("Deaths, wipes and raises", "So close!", new[] { "so close", "almost", "almost had it", "close one" }, "惜しい！", "惜しかったです！"),
        ("Deaths, wipes and raises", "We'll get it next time", new[] { "next time", "we'll get it next time", "well get it next time", "we got this" }, "次いける！", "次はいけます！"),
        ("Deaths, wipes and raises", "One more try", new[] { "one more", "one more pull", "again", "one more try" }, "もう一回！", "もう一回お願いします"),
        ("Deaths, wipes and raises", "Let's wipe", new[] { "wipe", "let's wipe", "lets wipe", "wipe it" }, "ワイプしよう", "一度ワイプしましょう"),
        ("Deaths, wipes and raises", "Let's take a break", new[] { "break", "let's take a break", "lets take a break", "short break" }, "休憩しよう", "休憩しましょう"),
        ("Deaths, wipes and raises", "Sorry, I disconnected", new[] { "dc", "sorry dc", "i dc'd", "disconnected", "i disconnected" }, "落ちてた、ごめん！", "回線落ちしました、すみません"),
        ("Deaths, wipes and raises", "I'm lagging", new[] { "lag", "lagging", "i'm lagging", "im lagging" }, "ラグい…", "ラグがひどいです"),
        ("Ending a duty", "Good work / gg", new[] { "gg", "good game", "good work", "good job", "great job" }, "お疲れ！", "お疲れ様でした！"),
        ("Ending a duty", "Thanks for the party", new[] { "thanks for the party", "ty for the party", "thanks for the run", "ty for the run" }, "PTありでした！", "PTありがとうございました！"),
        ("Ending a duty", "Cleared!", new[] { "clear", "cleared", "we cleared", "we did it" }, "クリア！", "クリアです！"),
        ("Ending a duty", "Congrats on the clear", new[] { "congrats on the clear", "congrats on clear", "gz on the clear", "nice clear" }, "クリアおめでとう！", "クリアおめでとうございます！"),
        ("Ending a duty", "First clear!", new[] { "first clear", "my first clear" }, "初クリア！", "初クリアです！"),
        ("Ending a duty", "That was fun", new[] { "that was fun" }, "楽しかった！", "楽しかったです！"),
        ("Ending a duty", "Hope to party with you again", new[] { "let's party again", "lets party again", "hope to see you again", "see you again" }, "またよろしく！", "またよろしくお願いします！"),
        ("Ending a duty", "Thanks for the carry", new[] { "thanks for carrying", "thanks for the carry", "ty for the carry", "ty for carry" }, "キャリーありがとう！", "キャリーしていただきありがとうございました！"),
        ("Ending a duty", "Thanks for explaining", new[] { "thanks for explaining", "thanks for teaching", "ty for explaining", "thanks for the explanation" }, "教えてくれてありがとう！", "教えていただきありがとうございました！"),
        ("Ending a duty", "I'm leaving now", new[] { "leaving", "i'm leaving", "im leaving", "heading out" }, "抜けるね！", "抜けます、ありがとうございました！"),
        ("Ending a duty", "Good luck", new[] { "good luck", "gl" }, "頑張って！", "頑張ってください！"),
        ("Quick replies", "Thanks", new[] { "thanks", "thank you", "ty", "thx", "tyvm", "thank you so much" }, "ありがとう！", "ありがとうございます！"),
        ("Quick replies", "Got it / OK", new[] { "ok", "okay", "got it", "understood", "roger" }, "了解！", "了解です！"),
        ("Quick replies", "Sorry", new[] { "sorry", "my bad", "sry" }, "ごめん！", "すみません！"),
        ("Quick replies", "Yes", new[] { "yes", "yeah", "yep", "sure" }, "うん！", "はい！"),
        ("Quick replies", "No", new[] { "no", "nope", "nah" }, "ううん", "いいえ"),
        ("Quick replies", "Please", new[] { "please", "pls", "plz" }, "お願い！", "お願いします！"),
        ("Quick replies", "No problem", new[] { "no problem", "np", "no worries", "it's fine", "its fine" }, "大丈夫！", "大丈夫です！"),
        ("Quick replies", "Don't worry about it", new[] { "don't worry", "dont worry", "don't worry about it" }, "ドンマイ！", "気にしないでください！"),
        ("Quick replies", "Nice", new[] { "nice" }, "ナイス！", "ナイスです！"),
        ("Quick replies", "Amazing", new[] { "wow", "amazing", "awesome", "impressive" }, "すごい！", "すごいです！"),
        ("Quick replies", "Sounds good", new[] { "sounds good", "good idea", "sure thing" }, "いいね！", "いいですね！"),
        ("Quick replies", "Are you OK?", new[] { "are you ok", "you ok", "u ok", "are you okay" }, "大丈夫？", "大丈夫ですか？"),
        ("Quick replies", "You're welcome", new[] { "you're welcome", "youre welcome", "yw", "my pleasure" }, "どういたしまして！", "どういたしまして！"),
        ("Quick replies", "I don't know", new[] { "i don't know", "i dont know", "idk", "not sure" }, "わからない", "わかりません"),
        ("Quick replies", "Congratulations", new[] { "congrats", "congratulations", "grats", "gratz" }, "おめでとう！", "おめでとうございます！"),
        ("Party Finder and loot", "Can I join?", new[] { "can i join", "may i join", "room for one more" }, "入っていい？", "参加してもよろしいですか？"),
        ("Party Finder and loot", "Inviting you now", new[] { "inviting", "sending invite", "inv sent", "invite sent" }, "誘うね！", "お誘いします"),
        ("Party Finder and loot", "Invite me please", new[] { "inv please", "invite please", "inv pls", "invite me" }, "誘って！", "誘っていただけますか？"),
        ("Party Finder and loot", "Need one more", new[] { "need one more", "need 1 more", "one more needed" }, "あと一人！", "あと一人募集中です"),
        ("Party Finder and loot", "Party's full", new[] { "party is full", "party's full", "partys full", "we're full" }, "埋まった！", "満員になりました"),
        ("Party Finder and loot", "Starting soon", new[] { "starting soon", "about to start", "start soon" }, "もうすぐ始めるよ", "まもなく開始します"),
        ("Party Finder and loot", "Can I roll Need?", new[] { "can i need", "can i roll need", "mind if i need" }, "ニードしていい？", "ニードしてもいいですか？"),
        ("Party Finder and loot", "Go ahead", new[] { "go ahead", "take it", "go for it" }, "どうぞ！", "どうぞ！"),
        ("Party Finder and loot", "Sorry, I have to go", new[] { "sorry i have to go", "i have to go", "gotta go", "sorry gotta go" }, "ごめん、もう行かなきゃ", "すみません、そろそろ抜けます"),
        ("Away and back", "Wait a moment", new[] { "wait", "wait a moment", "one moment", "one sec", "just a moment" }, "ちょっと待って", "少々お待ちください"),
        ("Away and back", "Be right back", new[] { "brb" }, "ちょっと離席", "少し離席します"),
        ("Away and back", "Going AFK", new[] { "afk", "going afk" }, "離席！", "離席します"),
        ("Away and back", "Bio break", new[] { "bio", "bio break", "toilet" }, "トイレ行ってくる！", "お手洗いに行ってきます"),
        ("Away and back", "I'm back", new[] { "back", "i'm back", "im back" }, "ただいま！", "戻りました"),
        ("Away and back", "Sorry for the wait", new[] { "sorry for the wait", "sorry for waiting", "sorry to keep you waiting" }, "お待たせ！", "お待たせしました"),
        ("Away and back", "Welcome back", new[] { "welcome back", "wb" }, "おかえり！", "おかえりなさい！"),
        ("Away and back", "No rush", new[] { "no rush", "take your time" }, "ゆっくりでいいよ", "ごゆっくりどうぞ"),
        ("Greetings and goodbyes", "Good evening", new[] { "good evening" }, "こんばんは！", "こんばんは！"),
        ("Greetings and goodbyes", "Good morning", new[] { "good morning" }, "おはよう！", "おはようございます！"),
        ("Greetings and goodbyes", "Good afternoon", new[] { "good afternoon" }, "こんにちは！", "こんにちは！"),
        ("Greetings and goodbyes", "See you", new[] { "see you", "see ya", "cya", "bye", "later" }, "またね！", "また会いましょう！"),
        ("Greetings and goodbyes", "Logging off", new[] { "logging off", "i'm logging off", "heading off" }, "落ちるね", "落ちます"),
        ("Greetings and goodbyes", "Good night", new[] { "good night", "gn", "night" }, "おやすみ！", "おやすみなさい！"),
        ("Greetings and goodbyes", "Long time no see", new[] { "long time no see" }, "久しぶり！", "お久しぶりです！"),
        ("Greetings and goodbyes", "How are you?", new[] { "how are you", "how are you doing", "hru" }, "元気？", "お元気ですか？"),
        ("Greetings and goodbyes", "Happy New Year", new[] { "happy new year", "hny" }, "あけおめ！", "あけましておめでとうございます！"),
        ("Greetings and goodbyes", "Merry Christmas", new[] { "merry christmas", "merry xmas" }, "メリクリ！", "メリークリスマス！"),
        ("Friends and social", "Let's go together", new[] { "want to go together", "wanna go together", "let's go together", "lets go together" }, "一緒に行こう！", "一緒に行きませんか？"),
        ("Friends and social", "Can I add you as a friend?", new[] { "can i add you", "can i add you as a friend", "friend request", "add me" }, "フレンドなろう！", "フレンド登録してもいいですか？"),
        ("Friends and social", "I'm using a translator", new[] { "using a translator", "i'm using a translator", "im using a translator" }, "翻訳使ってる！", "翻訳ツールを使っています"),
        ("Friends and social", "Sorry, my Japanese is bad", new[] { "sorry my japanese is bad", "my japanese is bad", "i don't speak japanese", "i dont speak japanese" }, "日本語下手でごめん！", "日本語が苦手ですみません"),
        ("Friends and social", "I'm learning Japanese", new[] { "i'm learning japanese", "im learning japanese", "learning japanese" }, "日本語勉強中！", "日本語を勉強中です"),
        ("Friends and social", "Is English OK?", new[] { "english ok", "english okay", "do you speak english" }, "英語大丈夫？", "英語は大丈夫ですか？"),
        ("Friends and social", "Nice glamour!", new[] { "nice glam", "nice glamour", "nice outfit", "love your glam" }, "ミラプリ可愛い！", "ミラプリ素敵ですね！"),
        ("Friends and social", "Cute!", new[] { "cute", "so cute" }, "かわいい！", "かわいいですね！"),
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

    /// <summary>
    /// Romaji for every Japanese line above (sources and answers), keyed like the lines themselves, so a phrasebook
    /// answer shows romaji in the window too. Hepburn as players type it: ou/uu for long vowels, no macrons.
    /// A test asserts every Japanese line here has an entry.
    /// </summary>
    private static readonly Dictionary<string, string> RomajiTable = new[]
    {
        ("よろしくお願いします", "yoroshiku onegaishimasu"), ("よろしくおねがいします", "yoroshiku onegaishimasu"),
        ("宜しくお願いします", "yoroshiku onegaishimasu"), ("よろしくお願いいたします", "yoroshiku onegai itashimasu"),
        ("よろしくです", "yoroshiku desu"), ("よろです", "yoro desu"), ("よろしく", "yoroshiku"),
        ("お疲れ様でした", "otsukaresama deshita"), ("お疲れさまでした", "otsukaresama deshita"),
        ("おつかれさまでした", "otsukaresama deshita"), ("お疲れ様です", "otsukaresama desu"),
        ("おつかれさまです", "otsukaresama desu"), ("お疲れ様", "otsukaresama"), ("おつかれさま", "otsukaresama"),
        ("お疲れ", "otsukare"), ("おつかれ", "otsukare"), ("おつ", "otsu"), ("乙", "otsu"),
        ("ありがとうございました", "arigatou gozaimashita"), ("ありがとうございます", "arigatou gozaimasu"),
        ("ありがとう", "arigatou"), ("ありでした", "ari deshita"), ("ありです", "ari desu"),
        ("あざす", "azasu"), ("あざっす", "azassu"),
        ("PTありがとうございました", "PT arigatou gozaimashita"), ("PTありでした", "PT ari deshita"),
        ("すみません", "sumimasen"), ("すいません", "suimasen"), ("ごめんなさい", "gomen nasai"), ("ごめん", "gomen"),
        ("すまん", "suman"), ("申し訳ありません", "moushiwake arimasen"),
        ("了解です", "ryoukai desu"), ("了解しました", "ryoukai shimashita"), ("了解", "ryoukai"),
        ("りょうかい", "ryoukai"), ("りょ", "ryo"), ("かしこまりました", "kashikomarimashita"),
        ("大丈夫です", "daijoubu desu"), ("大丈夫", "daijoubu"), ("だいじょうぶ", "daijoubu"),
        ("ドンマイ", "donmai"), ("どんまい", "donmai"), ("ドンマイです", "donmai desu"),
        ("初見です", "shoken desu"), ("初見", "shoken"),
        ("予習済みです", "yoshuu-zumi desu"), ("予習済み", "yoshuu-zumi"), ("予習してきました", "yoshuu shite kimashita"),
        ("少々お待ちください", "shoushou omachi kudasai"), ("少々お待ちを", "shoushou omachi wo"), ("少々", "shoushou"),
        ("ちょっと待って", "chotto matte"), ("待って", "matte"),
        ("離席します", "riseki shimasu"), ("ちょっと離席", "chotto riseki"), ("離席", "riseki"),
        ("少し離席します", "sukoshi riseki shimasu"),
        ("戻りました", "modorimashita"), ("ただいま", "tadaima"), ("おかえりなさい", "okaeri nasai"), ("おかえり", "okaeri"),
        ("落ちます", "ochimasu"), ("そろそろ落ちます", "sorosoro ochimasu"), ("落ちるね", "ochiru ne"),
        ("おやすみなさい", "oyasumi nasai"), ("おやすみ", "oyasumi"),
        ("こんにちは", "konnichiwa"), ("こんばんは", "konbanwa"), ("おはようございます", "ohayou gozaimasu"), ("おはよう", "ohayou"),
        ("楽しかったです", "tanoshikatta desu"), ("楽しかった", "tanoshikatta"),
        ("またよろしくお願いします", "mata yoroshiku onegaishimasu"), ("またよろしく", "mata yoroshiku"),
        ("おめでとうございます", "omedetou gozaimasu"), ("おめでとう", "omedetou"), ("おめ", "ome"),
        ("ナイス", "naisu"), ("ないす", "naisu"), ("ナイスです", "naisu desu"),
        ("気にしないでください", "ki ni shinaide kudasai"),
        ("草", "kusa"), ("はい", "hai"), ("いいえ", "iie"),
        // The answers added for the selector (2026-12-20).
        ("初見です、お手柔らかに", "shoken desu, oteyawaraka ni"), ("初見です、よろしくお願いします", "shoken desu, yoroshiku onegaishimasu"),
        ("予習してきた", "yoshuu shite kita"), ("予習してない", "yoshuu shitenai"), ("未予習です", "miyoshuu desu"),
        ("まだ練習中", "mada renshuu-chuu"), ("まだ練習中です", "mada renshuu-chuu desu"), ("準備OK", "junbi OK"),
        ("準備できました", "junbi dekimashita"), ("準備いい", "junbi ii"), ("準備はよろしいですか", "junbi wa yoroshii desu ka"),
        ("行くよ", "iku yo"), ("始めます", "hajimemasu"), ("タンク待ってね", "tanku matte ne"),
        ("タンクさんを待ってください", "tanku-san wo matte kudasai"), ("マクロある", "makuro aru"),
        ("マクロはありますか", "makuro wa arimasu ka"), ("募集文通りで", "boshuubun doori de"),
        ("募集文の通りでお願いします", "boshuubun no toori de onegaishimasu"), ("頭割り", "atamawari"), ("頭割りです", "atamawari desu"),
        ("散開", "sankai"), ("散開です", "sankai desu"), ("回復お願い", "kaifuku onegai"), ("回復お願いします", "kaifuku onegaishimasu"),
        ("LBお願い", "LB onegai"), ("LBお願いします", "LB onegaishimasu"), ("タンクLB", "tanku LB"),
        ("タンクLBお願いします", "tanku LB onegaishimasu"), ("軽減お願い", "keigen onegai"), ("軽減お願いします", "keigen onegaishimasu"),
        ("視線", "shisen"), ("視線に注意です", "shisen ni chuui desu"), ("ノックバック", "nokkubakku"),
        ("ノックバックです", "nokkubakku desu"), ("タンスイ", "tansui"), ("タンクスイッチお願いします", "tanku suitchi onegaishimasu"),
        ("雑魚出た", "zako deta"), ("雑魚が出ました", "zako ga demashita"), ("マーカーお願い", "maakaa onegai"),
        ("マーカーをお願いします", "maakaa wo onegaishimasu"), ("MPない", "MP nai"), ("MPがありません", "MP ga arimasen"),
        ("気をつけて", "ki wo tsukete"), ("気をつけてください", "ki wo tsukete kudasai"), ("蘇生お願い", "sosei onegai"),
        ("蘇生お願いします", "sosei onegaishimasu"), ("蘇生ありがとう", "sosei arigatou"),
        ("蘇生ありがとうございます", "sosei arigatou gozaimasu"), ("死んだ、ごめん", "shinda, gomen"),
        ("死んでしまいました、すみません", "shinde shimaimashita, sumimasen"), ("今のミスった、ごめん", "ima no misutta, gomen"),
        ("今のは私のミスです、すみません", "ima no wa watashi no misu desu, sumimasen"), ("惜しい", "oshii"),
        ("惜しかったです", "oshikatta desu"), ("次いける", "tsugi ikeru"), ("次はいけます", "tsugi wa ikemasu"), ("もう一回", "mou ikkai"),
        ("もう一回お願いします", "mou ikkai onegaishimasu"), ("ワイプしよう", "waipu shiyou"),
        ("一度ワイプしましょう", "ichido waipu shimashou"), ("休憩しよう", "kyuukei shiyou"), ("休憩しましょう", "kyuukei shimashou"),
        ("落ちてた、ごめん", "ochiteta, gomen"), ("回線落ちしました、すみません", "kaisen ochi shimashita, sumimasen"), ("ラグい", "ragui"),
        ("ラグがひどいです", "ragu ga hidoi desu"), ("クリア", "kuria"), ("クリアです", "kuria desu"), ("クリアおめでとう", "kuria omedetou"),
        ("クリアおめでとうございます", "kuria omedetou gozaimasu"), ("初クリア", "hatsu kuria"), ("初クリアです", "hatsu kuria desu"),
        ("キャリーありがとう", "kyarii arigatou"), ("キャリーしていただきありがとうございました", "kyarii shite itadaki arigatou gozaimashita"),
        ("教えてくれてありがとう", "oshiete kurete arigatou"), ("教えていただきありがとうございました", "oshiete itadaki arigatou gozaimashita"),
        ("抜けるね", "nukeru ne"), ("抜けます、ありがとうございました", "nukemasu, arigatou gozaimashita"), ("頑張って", "ganbatte"),
        ("頑張ってください", "ganbatte kudasai"), ("うん", "un"), ("ううん", "uun"), ("お願い", "onegai"),
        ("お願いします", "onegaishimasu"), ("すごい", "sugoi"), ("すごいです", "sugoi desu"), ("いいね", "ii ne"),
        ("いいですね", "ii desu ne"), ("大丈夫ですか", "daijoubu desu ka"), ("どういたしまして", "dou itashimashite"),
        ("わからない", "wakaranai"), ("わかりません", "wakarimasen"), ("入っていい", "haitte ii"),
        ("参加してもよろしいですか", "sanka shite mo yoroshii desu ka"), ("誘うね", "sasou ne"), ("お誘いします", "osasoi shimasu"),
        ("誘って", "sasotte"), ("誘っていただけますか", "sasotte itadakemasu ka"), ("あと一人", "ato hitori"),
        ("あと一人募集中です", "ato hitori boshuu-chuu desu"), ("埋まった", "umatta"), ("満員になりました", "man'in ni narimashita"),
        ("もうすぐ始めるよ", "mousugu hajimeru yo"), ("まもなく開始します", "mamonaku kaishi shimasu"), ("ニードしていい", "niido shite ii"),
        ("ニードしてもいいですか", "niido shite mo ii desu ka"), ("どうぞ", "douzo"), ("ごめん、もう行かなきゃ", "gomen, mou ikanakya"),
        ("すみません、そろそろ抜けます", "sumimasen, sorosoro nukemasu"), ("トイレ行ってくる", "toire itte kuru"),
        ("お手洗いに行ってきます", "otearai ni itte kimasu"), ("お待たせ", "omatase"), ("お待たせしました", "omatase shimashita"),
        ("ゆっくりでいいよ", "yukkuri de ii yo"), ("ごゆっくりどうぞ", "goyukkuri douzo"), ("またね", "mata ne"),
        ("また会いましょう", "mata aimashou"), ("久しぶり", "hisashiburi"), ("お久しぶりです", "ohisashiburi desu"), ("元気", "genki"),
        ("お元気ですか", "ogenki desu ka"), ("あけおめ", "akeome"), ("あけましておめでとうございます", "akemashite omedetou gozaimasu"),
        ("メリクリ", "merikuri"), ("メリークリスマス", "merii kurisumasu"), ("一緒に行こう", "issho ni ikou"),
        ("一緒に行きませんか", "issho ni ikimasen ka"), ("フレンドなろう", "furendo narou"),
        ("フレンド登録してもいいですか", "furendo touroku shite mo ii desu ka"), ("翻訳使ってる", "hon'yaku tsukatteru"),
        ("翻訳ツールを使っています", "hon'yaku tsuuru wo tsukatte imasu"), ("日本語下手でごめん", "nihongo heta de gomen"),
        ("日本語が苦手ですみません", "nihongo ga nigate de sumimasen"), ("日本語勉強中", "nihongo benkyou-chuu"),
        ("日本語を勉強中です", "nihongo wo benkyou-chuu desu"), ("英語大丈夫", "eigo daijoubu"),
        ("英語は大丈夫ですか", "eigo wa daijoubu desu ka"), ("ミラプリ可愛い", "mirapuri kawaii"),
        ("ミラプリ素敵ですね", "mirapuri suteki desu ne"), ("かわいい", "kawaii"), ("かわいいですね", "kawaii desu ne"),
    }.GroupBy(p => Key(p.Item1)).ToDictionary(g => g.Key, g => g.First().Item2);

    /// <summary>
    /// The romaji of a Japanese phrasebook line (a source spelling or an answer), or null for any other text. The
    /// line's own end punctuation is kept on the romaji, so "ありがとう！" reads "arigatou!".
    /// </summary>
    public static string? RomajiOf(string? japanese)
    {
        var key = Key(japanese);
        if (key.Length == 0 || !RomajiTable.TryGetValue(key, out var romaji)) return null;
        var trimmed = (japanese ?? string.Empty).Trim();
        var end = trimmed.Length > 0 && trimmed[^1] is '!' or '！' ? "!" : trimmed.Length > 0 && trimmed[^1] is '?' or '？' ? "?" : string.Empty;
        return romaji + end;
    }

    /// <summary>Every Japanese line in the phrasebook, sources and answers, for the romaji coverage test.</summary>
    public static IEnumerable<string> JapaneseLines =>
        JapaneseToEnglish.SelectMany(e => e.Sources)
            .Concat(EnglishToJapanese.SelectMany(e => new[] { e.Casual, e.Polite }));

    /// <summary>One line of the phrasebook selector: what you mean, and the Japanese for it in two registers.</summary>
    public sealed record Phrase(string Group, string English, string[] Spellings, string Casual, string CasualRomaji, string Polite, string PoliteRomaji);

    /// <summary>Every English -> Japanese phrase, grouped by <see cref="Groups"/> and most used first within each group.</summary>
    public static IReadOnlyList<Phrase> Phrases { get; } = EnglishToJapanese
        .OrderBy(e => Array.IndexOf(Groups, e.Group)) // stable: keeps the table's order inside a group
        .Select(e => new Phrase(e.Group, e.Label, e.Sources, e.Casual, RomajiOf(e.Casual) ?? string.Empty, e.Polite, RomajiOf(e.Polite) ?? string.Empty))
        .ToArray();

    private static IEnumerable<(string, string, bool)> Terms(params (string Japanese, string English)[] both) =>
        both.Select(t => (t.Japanese, t.English, true));

    private static readonly Dictionary<string, string> JapaneseEnglish = Build(
        JapaneseToEnglish.SelectMany(e => e.Sources.Select(s => (s, e.English)))
            .Concat(EnglishToJapanese.SelectMany(e => new[] { (e.Casual, ReadingOf(e.Label)), (e.Polite, ReadingOf(e.Label)) })));

    /// <summary>A selector label as an English reader sees it: the first of "A / B", ending in punctuation.</summary>
    private static string ReadingOf(string label)
    {
        var first = label.Split(" / ")[0].Trim();
        return first.Length > 0 && first[^1] is '!' or '?' or '.' ? first : first + ".";
    }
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
