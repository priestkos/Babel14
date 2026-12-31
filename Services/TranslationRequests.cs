using System;
using System.Threading;

namespace Babel14.Services;

// Capture on the framework thread and retain through queued delivery, not just HTTP completion.
internal sealed class TranslationRequests : IDisposable
{
    private CancellationTokenSource incoming = new();
    private CancellationTokenSource outgoing = new();
    public CancellationToken Incoming => incoming.Token;
    public CancellationToken Outgoing => outgoing.Token;

    public void CancelIncoming() => Renew(ref incoming);
    public void CancelOutgoing() => Renew(ref outgoing);

    public void CancelPending()
    {
        CancelIncoming();
        CancelOutgoing();
    }

    private static void Renew(ref CancellationTokenSource source)
    {
        using var old = source;
        source = new();
        old.Cancel();
    }

    public void Dispose()
    {
        incoming.Cancel();
        outgoing.Cancel();
        incoming.Dispose();
        outgoing.Dispose();
    }
}