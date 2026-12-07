using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

public class OwnMessageTrackerTests
{
    [Fact]
    public void FullTrackerRejectsNewReservationsWithoutLosingPendingEchoes()
    {
        var now = DateTime.UtcNow;
        var tracker = new OwnMessageTracker(maxEntries: 2);
        Assert.True(tracker.TryReserve(1, "Babel", "a", now));
        Assert.True(tracker.TryReserve(1, "Babel", "b", now));
        Assert.False(tracker.TryReserve(1, "Babel", "c", now));
        Assert.True(tracker.TryConsume(1, "Babel", "a", now));
        Assert.True(tracker.TryConsume(1, "Babel", "b", now));
    }

    [Fact]
    public void EchoConsumptionIsScopedCountedAndExpires()
    {
        var now = DateTime.UtcNow;
        var tracker = new OwnMessageTracker();
        Assert.True(tracker.TryReserve(1, "Babel", "hello", now));
        Assert.False(tracker.TryConsume(1, "Other", "hello", now));
        Assert.False(tracker.TryConsume(2, "Babel", "hello", now));
        Assert.True(tracker.TryConsume(1, "Babel", "hello", now));
        Assert.False(tracker.TryConsume(1, "Babel", "hello", now));
        Assert.True(tracker.TryReserve(1, "Babel", "hello", now));
        Assert.False(tracker.TryConsume(1, "Babel", "hello", now.AddMinutes(1)));
    }
}
