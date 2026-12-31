using System.Diagnostics;
using System.Net;
using System.Net.Http;
using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

/// <summary>The request rate limit, and the window feed every translation now goes to instead of game chat.</summary>
public class RateLimitAndFeedTests
{
    [Fact]
    public void CompactDisplayIsOptInAndPersistsIndependently()
    {
        var c = Newtonsoft.Json.JsonConvert.DeserializeObject<Configuration>("{\"Version\":3,\"ShowOverlay\":true}")!;
        Assert.Contains("\"ShowOverlay\":true", Newtonsoft.Json.JsonConvert.SerializeObject(c));
        Assert.DoesNotContain("\"ShowOverlay\":true", Newtonsoft.Json.JsonConvert.SerializeObject(new Configuration()));
        Assert.False(c.TranslateIncoming);
    }

    [Fact]
    public void KnownLanguageEditInvalidatesComposeAndClipboardTokens()
    {
        using var requests = new TranslationRequests();
        var compose = requests.Outgoing;
        var clipboard = requests.Outgoing;
        var incoming = requests.Incoming;
        requests.CancelOutgoing();
        Assert.True(compose.IsCancellationRequested);
        Assert.True(clipboard.IsCancellationRequested);
        Assert.False(incoming.IsCancellationRequested);
        Assert.False(requests.Outgoing.IsCancellationRequested);
    }

    [Fact]
    public void IncomingChangesPreserveOutgoingButSwitchAndUnloadInvalidateDelivery()
    {
        var requests = new TranslationRequests();
        var incoming = requests.Incoming;
        var outgoing = requests.Outgoing;
        requests.CancelIncoming();
        Assert.True(incoming.IsCancellationRequested);
        Assert.False(outgoing.IsCancellationRequested);
        requests.CancelPending();
        Assert.True(outgoing.IsCancellationRequested);
        var current = requests.Outgoing;
        Assert.False(current.IsCancellationRequested);
        requests.Dispose();
        Assert.True(current.IsCancellationRequested);
    }

    private sealed class Clock
    {
        public DateTime Now = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
    }

    [Fact]
    public void FirstRequestGoesAtOnceAndABurstQueuesOneIntervalApart()
    {
        var clock = new Clock();
        var pacer = new RequestPacer(() => clock.Now);
        var gap = TimeSpan.FromSeconds(4);
        Assert.Equal(TimeSpan.Zero, pacer.Reserve(gap));
        Assert.Equal(TimeSpan.FromSeconds(4), pacer.Reserve(gap));
        Assert.Equal(TimeSpan.FromSeconds(8), pacer.Reserve(gap));
        Assert.Equal(TimeSpan.FromSeconds(12), pacer.WaitNow);
    }

    [Fact]
    public void AQuietSpellDoesNotBankSlotsForALaterBurst()
    {
        var clock = new Clock();
        var pacer = new RequestPacer(() => clock.Now);
        var gap = TimeSpan.FromSeconds(4);
        pacer.Reserve(gap);
        clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(TimeSpan.Zero, pacer.Reserve(gap));
        Assert.Equal(TimeSpan.FromSeconds(4), pacer.Reserve(gap)); // the second of the burst still waits a full gap
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Equal(TimeSpan.FromSeconds(7), pacer.Reserve(gap));
    }

    [Fact]
    public void NoRequestEverStartsLessThanOneIntervalAfterThePrevious()
    {
        var clock = new Clock();
        var pacer = new RequestPacer(() => clock.Now);
        var gap = TimeSpan.FromSeconds(3);
        var rng = new Random(18);
        var starts = new List<DateTime>();
        for (var i = 0; i < 500; i++)
        {
            clock.Now += TimeSpan.FromMilliseconds(rng.Next(0, 6000));
            starts.Add(clock.Now + pacer.Reserve(gap));
        }
        for (var i = 1; i < starts.Count; i++)
            Assert.True(starts[i] - starts[i - 1] >= gap, $"request {i} started {(starts[i] - starts[i - 1]).TotalSeconds} s after the one before");
    }

    [Fact]
    public void ANegativeIntervalIsTreatedAsNone()
    {
        var pacer = new RequestPacer();
        Assert.Equal(TimeSpan.Zero, pacer.Reserve(TimeSpan.FromSeconds(-5)));
        Assert.Equal(TimeSpan.Zero, pacer.Reserve(TimeSpan.FromSeconds(-5)));
    }

    private sealed class Ok : HttpMessageHandler
    {
        public readonly List<long> SentAtMs = new();
        public readonly Stopwatch watch = Stopwatch.StartNew();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            lock (SentAtMs) SentAtMs.Add(watch.ElapsedMilliseconds);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"choices":[{"message":{"content":"ok"}}]}"""),
            });
        }
    }

    [Fact]
    public async Task TheClientWaitsTheIntervalBetweenRealRequests()
    {
        var h = new Ok();
        using var llm = new LlmClient(h);
        llm.Configure("https://example.invalid/v1", "fixture-credential");
        llm.RequestInterval = TimeSpan.FromMilliseconds(300);
        // Slots are reserved when each call starts, so the k-th request may not leave before k intervals have passed.
        // Measured from the start, not between sends: a slow first send (JIT, a busy CI runner) shortens the gap after
        // it without the limit being broken.
        h.watch.Restart();
        await Task.WhenAll(llm.TranslateAsync("m", "s", "a"), llm.TranslateAsync("m", "s", "b"), llm.TranslateAsync("m", "s", "c"));
        var sent = h.SentAtMs.Order().ToList();
        Assert.Equal(3, sent.Count);
        Assert.True(sent[1] >= 300 - 20, $"second request left after {sent[1]} ms");
        Assert.True(sent[2] >= 600 - 20, $"third request left after {sent[2]} ms");
    }

    [Fact]
    public async Task ACancelledWaitSendsNothing()
    {
        var h = new Ok();
        using var llm = new LlmClient(h);
        llm.Configure("https://example.invalid/v1", "fixture-credential");
        llm.RequestInterval = TimeSpan.FromSeconds(30);
        await llm.TranslateAsync("m", "s", "first");
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => llm.TranslateAsync("m", "s", "second", cts.Token));
        Assert.Single(h.SentAtMs);
    }

    [Fact]
    public void TheClientSendsAtOnceUntilAnIntervalIsSet()
    {
        using var llm = new LlmClient(new Ok());
        Assert.Equal(TimeSpan.Zero, llm.RequestInterval);
        llm.RequestInterval = TimeSpan.FromSeconds(-1);
        Assert.Equal(TimeSpan.Zero, llm.RequestInterval);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(-3f, 1f)]
    [InlineData(4f, 4f)]
    [InlineData(99f, 30f)]
    [InlineData(float.NaN, 4f)]
    [InlineData(float.PositiveInfinity, 4f)]
    public void TheSavedIntervalIsClampedOnLoad(float saved, float expected)
    {
        var config = new Configuration { Version = 3, RequestIntervalSeconds = saved };
        config.Migrate();
        Assert.Equal(expected, config.RequestIntervalSeconds);
    }

    [Fact]
    public void NewAndOldConfigsGetTheFourSecondDefault()
    {
        Assert.Equal(4f, new Configuration().RequestIntervalSeconds);
        var old = Newtonsoft.Json.JsonConvert.DeserializeObject<Configuration>("{\"Version\":3}")!;
        old.Migrate();
        Assert.Equal(4f, old.RequestIntervalSeconds);
        Assert.False(old.FrostedWindow);
    }

    private static FeedEntry Entry(FeedKind kind, string text = "hi") =>
        new(DateTimeOffset.Now, kind, "Party", "Alice", "やあ", text, TranslationSource.Model);

    [Fact]
    public void TheFeedKeepsTheNewestLinesUpToItsCapacity()
    {
        var feed = new TranslationFeed();
        for (var i = 0; i < TranslationFeed.Capacity + 25; i++)
            feed.Add(Entry(FeedKind.Incoming, $"line {i}"));
        var lines = feed.Snapshot();
        Assert.Equal(TranslationFeed.Capacity, lines.Length);
        Assert.Equal("line 25", lines[0].Translated);
        Assert.Equal($"line {TranslationFeed.Capacity + 24}", lines[^1].Translated);
    }

    [Fact]
    public void TheFeedBoundsLongTextAndNames()
    {
        var feed = new TranslationFeed();
        feed.Add(new FeedEntry(DateTimeOffset.Now, FeedKind.Incoming, new string('c', 500), new string('s', 500),
            new string('o', 5000), new string('x', 5000), TranslationSource.Model));
        var e = feed.Snapshot()[0];
        Assert.Equal(TranslationFeed.MaxTextLength + 3, e.Translated.Length);
        Assert.Equal(TranslationFeed.MaxTextLength + 3, e.Original.Length);
        Assert.Equal(TranslationFeed.MaxNameLength + 3, e.Sender.Length);
        Assert.Equal(TranslationFeed.MaxNameLength + 3, e.Channel.Length);
    }

    [Fact]
    public void OnlyIncomingLinesCountAsUnseen()
    {
        var feed = new TranslationFeed();
        feed.Add(Entry(FeedKind.Incoming));
        feed.Add(Entry(FeedKind.Outgoing));
        feed.Add(Entry(FeedKind.Error));
        feed.Add(Entry(FeedKind.Incoming));
        Assert.Equal(2, feed.Unseen);
        feed.MarkSeen();
        Assert.Equal(0, feed.Unseen);
        Assert.Equal(4, feed.Count);
    }

    [Fact]
    public void EveryChangeMovesTheVersionAndClearEmptiesTheFeed()
    {
        var feed = new TranslationFeed();
        var v0 = feed.Version;
        feed.Add(Entry(FeedKind.Incoming));
        Assert.NotEqual(v0, feed.Version);
        var v1 = feed.Version;
        feed.Clear();
        Assert.NotEqual(v1, feed.Version);
        Assert.Equal(0, feed.Count);
        Assert.Equal(0, feed.Unseen);
    }

    [Fact]
    public void TheFeedTakesWritesFromManyThreads()
    {
        var feed = new TranslationFeed();
        Parallel.For(0, 1000, i => feed.Add(Entry(FeedKind.Incoming, i.ToString())));
        Assert.Equal(TranslationFeed.Capacity, feed.Count);
        Assert.Equal(1000, feed.Unseen);
    }

    [Fact]
    public void ATranslationIsStoredBareWithNoBabelLabel()
    {
        var feed = new TranslationFeed();
        feed.Add(Entry(FeedKind.Incoming, "Hello!"));
        var e = feed.Snapshot()[0];
        Assert.Equal("Hello!", e.Translated);
        Assert.Equal("Alice", e.Sender);
        Assert.DoesNotContain("Babel", e.Translated);
    }
}
