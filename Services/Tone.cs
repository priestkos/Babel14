namespace Babel14.Services;

/// <summary>The register an outgoing translation is written in. Saved as a number: append only, never renumber.</summary>
public enum Tone
{
    Casual = 0,
    Polite = 1,
    Serious = 2,
    Official = 3,
    Formal = 4,
}

public static class Tones
{
    public static readonly Tone[] All = { Tone.Casual, Tone.Polite, Tone.Serious, Tone.Official, Tone.Formal };

    /// <summary>Combo labels, in <see cref="All"/> order.</summary>
    public static readonly string[] Labels =
    {
        "Casual - party chat",
        "Polite - friendly conversation",
        "Serious - plain conversation",
        "Official - notices and announcements",
        "Formal - respectful, keigo",
    };

    public static int IndexOf(Tone tone)
    {
        var i = System.Array.IndexOf(All, tone);
        return i < 0 ? 0 : i;
    }

    /// <summary>
    /// The register clause the prompt carries: a few words, because it is re-sent with every request. The Japanese
    /// cue names the grammar each register uses, so a model writing Japanese picks the right politeness level.
    /// </summary>
    public static string Clause(Tone tone) => tone switch
    {
        Tone.Polite => "polite, friendly conversation (Japanese: desu/masu)",
        Tone.Serious => "serious, plain conversation; no jokes, slang or emoticons",
        Tone.Official => "an official notice or announcement; clear complete sentences",
        Tone.Formal => "formal and respectful (Japanese: keigo)",
        _ => "casual party chat, as the speaker wrote it",
    };
}
