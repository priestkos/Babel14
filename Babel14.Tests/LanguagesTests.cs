using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class LanguagesTests
{
    [Fact]
    public void JapaneseAndEnglishLeadTheList()
    {
        Assert.Equal(new[]
        {
            "Japanese", "English", "French", "German", "Spanish", "Malay", "Indonesian", "Korean",
        }, Languages.All);
    }

    [Fact]
    public void DefaultsAreEnglishIncomingAndEnglishKnown()
    {
        Assert.Equal("English", Languages.DefaultNative);
        Assert.Equal("English", Languages.DefaultKnown);
        Assert.Equal("Japanese", Languages.All[0]);
        Assert.Equal(Languages.DefaultKnown, Languages.All[1]);
    }

    [Fact]
    public void OutgoingExcludesOwnLanguagesEvenAfterSettingsChange()
    {
        var c = new Configuration { Version = 3, KnownLanguages = new() };
        c.Migrate();
        Assert.Empty(c.KnownLanguages);
        Assert.Equal("English", Assert.Single(new Configuration().KnownLanguages));
        Assert.Equal("Japanese", c.Target("English"));
        Assert.Equal("German", c.Target("German"));
        foreach (var native in Languages.All)
        {
            c.NativeLanguage = native;
            Assert.DoesNotContain(native, c.Targets());
            Assert.NotEqual(native, c.Target(native));
        }
        c.KnownLanguages = new(Languages.All);
        Assert.Null(c.Target());
    }

    [Theory]
    [InlineData("Korean", 7)]
    [InlineData("japanese", 0)] // config values are exact; an unknown spelling falls back rather than throwing
    [InlineData(null, 0)]
    [InlineData("", 0)]
    public void IndexOfFallsBackToTheFirstEntry(string? language, int expected) =>
        Assert.Equal(expected, Languages.IndexOf(language));
}
