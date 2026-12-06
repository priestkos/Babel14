using Xunit;

namespace Babel14.Tests;

public class ConfigurationPrivacyTests
{
    [Fact]
    public void OldConfigurationRequiresConsentAgainAndNotice()
    {
        var config = new Configuration { Version = 2, TranslateIncoming = true };
        config.Migrate();
        Assert.False(config.TranslateIncoming);
        Assert.True(config.ShowPrivacyNotice);
        Assert.Equal(3, config.Version);
        config.TranslateIncoming = true;
        config.ShowPrivacyNotice = false;
        config.Migrate();
        Assert.True(config.TranslateIncoming);
        Assert.False(config.ShowPrivacyNotice);
    }

    [Fact]
    public void MissingVersionFromLegacyJsonIsMigrated()
    {
        var config = Newtonsoft.Json.JsonConvert.DeserializeObject<Configuration>("{\"TranslateIncoming\":true}")!;
        config.Migrate();
        Assert.False(config.TranslateIncoming);
        Assert.True(config.ShowPrivacyNotice);
    }

    [Fact]
    public void NewUsersDoNotExportChat()
    {
        Assert.False(new Configuration().TranslateIncoming);
    }
}
