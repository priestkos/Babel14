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
    public void ChangingProviderNeverTransfersCredentialsOrConsent()
    {
        var c = new Configuration { ApiKey = "old", TranslateIncoming = true };
        Assert.Equal(0, Configuration.ProviderIndex(c.ApiBaseUrl));
        Assert.Throws<ArgumentException>(() => c.ApplyBackend("", "m", "", false));
        Assert.True(c.TranslateIncoming);
        Assert.Equal("old", c.ApiKey);
        c.ApplyBackend(Configuration.CommandCode, "Qwen/Qwen3.7-Flash", "", false);
        Assert.Equal(1, Configuration.ProviderIndex(c.ApiBaseUrl));
        Assert.Empty(c.ApiKey);
        Assert.False(c.TranslateIncoming);
        c.ApplyBackend("https://example.invalid/v1", "m", "new", false);
        Assert.Equal(2, Configuration.ProviderIndex(c.ApiBaseUrl));
        c.ApplyBackend("https://example.invalid/v1/", "m2", "", false);
        Assert.Equal("new", c.ApiKey);
        c.ApplyBackend("https://example.invalid/v1", "m2", "", true);
        Assert.Empty(c.ApiKey);
    }

    [Fact]
    public void UnsupportedConfigurationsAreTemporary()
    {
        Assert.False(Configuration.Load(() => new Configuration { Version = 99 }).CanSave());
        Assert.False(Configuration.Load(() => new object()).CanSave());
        Assert.False(Configuration.Load(() => throw new Exception()).CanSave());
        Assert.True(Configuration.Load(() => null).CanSave());
    }

    [Fact]
    public void NewUsersDoNotExportChat()
    {
        Assert.False(new Configuration().TranslateIncoming);
    }
}
