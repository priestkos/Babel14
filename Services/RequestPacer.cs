using System;

namespace Babel14.Services;

/// <summary>
/// Spaces model requests out: each request reserves the next free slot, at least <c>interval</c> after the one before,
/// and is told how long to wait for it. Slots are reserved under a lock, so requests that arrive together queue up
/// one interval apart instead of going out in a burst. A phrasebook or memory answer never asks for a slot.
/// </summary>
public sealed class RequestPacer
{
    private readonly Func<DateTime> now;
    private readonly object gate = new();
    private DateTime nextFree = DateTime.MinValue;

    public RequestPacer(Func<DateTime>? clock = null) => now = clock ?? (() => DateTime.UtcNow);

    /// <summary>Reserves a slot and returns how long to wait before sending (zero when the slot is free now).</summary>
    public TimeSpan Reserve(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero) interval = TimeSpan.Zero;
        lock (gate)
        {
            var t = now();
            var slot = nextFree > t ? nextFree : t;
            nextFree = slot + interval;
            return slot - t;
        }
    }

    /// <summary>How long a request made now would wait. For the window only; reserves nothing.</summary>
    public TimeSpan WaitNow
    {
        get
        {
            lock (gate)
            {
                var wait = nextFree - now();
                return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
            }
        }
    }
}
