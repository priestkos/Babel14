using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class ModelsTests
{
    [Fact]
    public void ManualEditingSurvivesAPresetPrefix()
    {
        var manual = false;
        var list = Models.OpenRouter;
        foreach (var slug in new[] { "openai/gpt-4o-", "openai/gpt-4o-mini", "openai/gpt-4o-mini:free" })
            Assert.Equal(list.CustomIndex, list.Pick(slug, ref manual));
        manual = false;
        Assert.NotEqual(list.CustomIndex, list.Pick("openai/gpt-4o-mini", ref manual));
    }

    [Fact]
    public void ProviderControlsPricesAndManualEntry()
    {
        Assert.Same(Models.OpenRouter, Models.ForProvider(0));
        Assert.Same(Models.CommandCode, Models.ForProvider(1));
        Assert.Null(Models.ForProvider(2));
        Assert.Equal("Qwen/Qwen3.7-Flash", Models.CommandCode.All[0].Id);
        Assert.Equal(-1, Models.CommandCode.IndexOf("qwen/qwen3.7-flash"));
        Assert.Equal(-1, Models.OpenRouter.IndexOf("Qwen/Qwen3.7-Flash"));
        foreach (var list in new[] { Models.OpenRouter, Models.CommandCode })
        {
            Assert.Equal(10, list.All.Select(x => x.Id).Distinct().Count());
            Assert.Equal(10, list.CustomIndex);
            Assert.Equal(11, list.Labels.Length);
            Assert.StartsWith("Custom", list.Labels[^1]);
            Assert.Single(list.All, x => x.Label.Contains("recommended"));
            foreach (var row in list.All)
            {
                Assert.Equal(row.Label, list.Labels[list.IndexOf(row.Id)]);
                Assert.True(row.Label.Contains("free") || row.Label.Contains("$") && row.Label.Contains(" / $"));
            }
        }
    }

    [Fact]
    public void EveryPresetIsSelectableAndCarriesItsCost()
    {
        Assert.Equal(10, Models.OpenRouter.All.Length);
        foreach (var choice in Models.OpenRouter.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(choice.Id));
            Assert.Contains(" - ", choice.Label);
            Assert.True(
                choice.Label.Contains("free") || choice.Label.Contains("per 1M"),
                $"{choice.Id} label carries no price: {choice.Label}");
        }
    }

    [Fact]
    public void TheShippedDefaultIsAPreset()
    {
        // If the default ever stops being a preset the
        // combo silently shows "Custom" on a fresh install.
        Assert.Equal(0, Models.OpenRouter.IndexOf(new Configuration().Model));
        Assert.Equal(10, Models.OpenRouter.All.Select(m => m.Id).Distinct().Count());
    }

    [Fact]
    public void CustomSitsAfterThePresets()
    {
        Assert.Equal(Models.OpenRouter.All.Length, Models.OpenRouter.CustomIndex);
        Assert.Equal(Models.OpenRouter.All.Length + 1, Models.OpenRouter.Labels.Length);
        Assert.StartsWith("Custom", Models.OpenRouter.Labels[Models.OpenRouter.CustomIndex]);
    }

    [Fact]
    public void AnUnknownSlugIsCustom()
    {
        Assert.Equal(-1, Models.OpenRouter.IndexOf("someone/unknown-model"));
        Assert.Equal(-1, Models.OpenRouter.IndexOf(""));
        Assert.Equal(-1, Models.OpenRouter.IndexOf(null));
        Assert.Equal(1, Models.OpenRouter.IndexOf(Models.OpenRouter.All[1].Id));
    }

    [Fact]
    public void ExactlyOneModelIsRecommended() =>
        Assert.Single(Models.OpenRouter.All, m => m.Label.Contains("recommended"));
}
