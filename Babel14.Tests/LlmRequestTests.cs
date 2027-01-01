using System.Net;
using System.Net.Http;
using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

/// <summary>What actually goes over the wire: URL, auth header and body.</summary>
public class LlmRequestTests
{
    [Theory]
    [InlineData("https://api.openai.com/v1/", "gpt-6-luna", true, true)]
    [InlineData("https://api.openai.com/v1", "custom-model", true, false)]
    [InlineData("https://other.invalid/v1", "gpt-6-luna", false, false)]
    public async Task OpenAIRequestOptions(string root, string model, bool openAI, bool luna)
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        llm.Configure(root, "fixture-credential");
        await llm.TranslateAsync(model, "s", "hello");
        Assert.Equal(root.TrimEnd('/') + "/chat/completions", h.Request!.RequestUri!.ToString());
        using var json = System.Text.Json.JsonDocument.Parse(h.Body);
        var body = json.RootElement;
        Assert.Equal(model, body.GetProperty("model").GetString());
        Assert.False(body.TryGetProperty("reasoning", out _));
        Assert.Equal(!openAI, body.TryGetProperty("temperature", out _));
        Assert.Equal(luna, body.TryGetProperty("reasoning_effort", out var effort));
        if (luna) Assert.Equal("none", effort.GetString());
    }

    private sealed class Capture : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string Body = "";
        public HttpStatusCode Status = HttpStatusCode.OK;
        public string Reply = """{"choices":[{"message":{"content":"ok"}}]}""";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(Status) { Content = new StringContent(Reply) };
        }
    }

    [Theory]
    [InlineData("https://openrouter.ai/api/v1", "https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("https://openrouter.ai/api/v1///", "https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("http://localhost:11434/v1", "http://localhost:11434/v1/chat/completions")]
    [InlineData("https://api.commandcode.ai/provider/v1", "https://api.commandcode.ai/provider/v1/chat/completions")]
    public async Task PostsToChatCompletionsUnderTheBaseUrl(string baseUrl, string expected)
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        llm.Configure(baseUrl, "fixture-credential");
        await llm.TranslateAsync("m", "s", "hello");
        Assert.Equal(HttpMethod.Post, h.Request!.Method);
        Assert.Equal(expected, h.Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task KeyGoesOnlyInTheBearerHeader()
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        llm.Configure("https://example.invalid/v1", "sk-secret");
        await llm.TranslateAsync("model-x", "SYS", "hello there");

        Assert.Equal("Bearer", h.Request!.Headers.Authorization!.Scheme);
        Assert.Equal("sk-secret", h.Request.Headers.Authorization.Parameter);
        Assert.DoesNotContain("sk-secret", h.Body);
        Assert.Contains("\"model\":\"model-x\"", h.Body);
        Assert.Contains("\"role\":\"system\",\"content\":\"SYS\"", h.Body);
        Assert.Contains("\"role\":\"user\",\"content\":\"hello there\"", h.Body);
    }

    [Fact]
    public async Task NoKeyMeansNoAuthHeader()
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        llm.Configure("https://example.invalid/v1", "");
        await llm.TranslateAsync("m", "s", "hello");
        Assert.Null(h.Request!.Headers.Authorization);
    }

    [Fact]
    public async Task NonSuccessStatusThrowsWithCodeButNotTheKey()
    {
        var h = new Capture { Status = HttpStatusCode.Unauthorized, Reply = new string('x', 1000) };
        using var llm = new LlmClient(h);
        llm.Configure("https://example.invalid/v1", "sk-secret");
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => llm.TranslateAsync("m", "s", "hello"));
        Assert.StartsWith("LLM API 401: ", ex.Message);
        Assert.DoesNotContain("sk-secret", ex.Message);
        Assert.True(ex.Message.Length < 400, "provider body must be truncated");
    }

    // Reasoning models spent 215-1,255 tokens thinking about one chat line (7-14 s, some past the 20 s timeout);
    // OpenRouter's switch turns that off. Other backends get no unknown field they might reject.
    [Theory]
    [InlineData("https://openrouter.ai/api/v1", true)]
    [InlineData("https://OpenRouter.ai/api/v1/", true)]
    [InlineData("https://api.openai.com/v1", false)]
    [InlineData("http://localhost:11434/v1", false)]
    [InlineData("https://openrouter.ai.example.invalid/v1", false)]
    public async Task ReasoningIsSwitchedOffOnlyForOpenRouter(string baseUrl, bool expected)
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        llm.Configure(baseUrl, "fixture-credential");
        await llm.TranslateAsync("m", "s", "hello");
        if (expected)
            Assert.Contains("\"reasoning\":{\"enabled\":false}", h.Body);
        else
            Assert.DoesNotContain("reasoning", h.Body);
    }

    [Fact]
    public async Task TestWithoutAKeySendsNothing()
    {
        var h = new Capture();
        using var llm = new LlmClient(h);
        await Assert.ThrowsAsync<InvalidOperationException>(() => llm.TestAsync("m"));
        Assert.Null(h.Request);
    }
}
