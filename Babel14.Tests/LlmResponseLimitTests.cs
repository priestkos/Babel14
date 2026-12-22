using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class LlmResponseLimitTests
{
    private const string Reply = """{"choices":[{"message":{"content":"olá"}}]}""";

    private sealed class StubHandler(HttpResponseMessage reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(reply);
    }

    /// <summary>A body of unknown length that counts what is read; with no size it never sends anything.</summary>
    private sealed class BodyStream(long? size) : Stream
    {
        public long Sent { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (size is null) await Task.Delay(Timeout.Infinite, ct);
            var count = (int)Math.Min(buffer.Length, size!.Value - Sent);
            buffer.Span[..count].Fill((byte)' ');
            Sent += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] b, int o, int c, CancellationToken ct) => ReadAsync(b.AsMemory(o, c), ct).AsTask();
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    private static LlmClient Client(HttpStatusCode status, HttpContent body, TimeSpan? timeout = null) =>
        new(new StubHandler(new HttpResponseMessage(status) { Content = body }), timeout);

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task AHugeBodyIsNotReadToTheEnd(HttpStatusCode status)
    {
        var body = new BodyStream(64L * 1024 * 1024);
        using var llm = Client(status, new StreamContent(body));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => llm.TranslateAsync("m", "s", "hello"));
        Assert.InRange(body.Sent, 1, LlmClient.MaxResponseBytes * 2);
        Assert.Contains(status == HttpStatusCode.OK ? "too large" : "502", ex.Message);
        Assert.True(ex.Message.Length < 400);
    }

    [Fact]
    public async Task AReplyOfExactlyTheLimitIsRead()
    {
        var text = Reply.Replace("olá", "ola");
        using var llm = Client(HttpStatusCode.OK, new ByteArrayContent(Encoding.ASCII.GetBytes(text.PadRight(LlmClient.MaxResponseBytes))));
        Assert.Equal("ola", await llm.TranslateAsync("m", "s", "hello"));
        using var over = Client(HttpStatusCode.OK, new ByteArrayContent(Encoding.ASCII.GetBytes(text.PadRight(LlmClient.MaxResponseBytes + 1))));
        await Assert.ThrowsAsync<HttpRequestException>(() => over.TranslateAsync("m", "s", "hello"));
    }

    [Fact]
    public async Task ABodyThatNeverArrivesStillTimesOut()
    {
        using var llm = Client(HttpStatusCode.OK, new StreamContent(new BodyStream(null)), TimeSpan.FromMilliseconds(200));
        var call = llm.TranslateAsync("m", "s", "hello");
        Assert.Same(call, await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10))));
        await Assert.ThrowsAsync<TimeoutException>(() => call);
    }

    [Fact]
    public async Task CancellingWhileTheBodyIsReadStaysACancellation()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        using var llm = Client(HttpStatusCode.OK, new StreamContent(new BodyStream(null)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => llm.TranslateAsync("m", "s", "hello", cts.Token));
    }

    [Theory]
    [InlineData("iso-8859-1", false)]
    [InlineData("\"utf-8\"", false)]
    [InlineData("utf-16", false)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    public async Task TheDeclaredCharsetOrByteOrderMarkIsUsed(string? charset, bool mark)
    {
        var encoding = mark ? Encoding.Unicode : Encoding.GetEncoding(charset?.Trim('"') ?? "utf-8");
        var bytes = (mark ? encoding.GetPreamble() : []).Concat(encoding.GetBytes(Reply)).ToArray();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = charset };
        using var llm = Client(HttpStatusCode.OK, content);
        Assert.Equal("olá", await llm.TranslateAsync("m", "s", "hello"));
    }
}
