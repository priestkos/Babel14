using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

/// <summary>
/// The outgoing translation is pasted into Party/Say by the user, and the game hands that line
/// back as an incoming message from the local player. It must not be sent to the model again.
/// </summary>
public class OwnSenderTests
{
    [Theory]
    [InlineData("Kos Mos", "Kos Mos")]
    [InlineData("\uE090Kos Mos", "Kos Mos")]       // party slot glyph (private use) before the name
    [InlineData("kos mos", "Kos Mos")]
    [InlineData(" Kos Mos ", "Kos Mos")]
    public void TheLocalPlayersOwnLinesAreRecognised(string sender, string local) =>
        Assert.True(TextMatch.IsLocalPlayer(sender, local));

    [Theory]
    [InlineData("Kos Mosa", "Kos Mos")]
    [InlineData("Other Player", "Kos Mos")]
    [InlineData("Kos Mos", null)]                    // not logged in: nothing is skipped
    [InlineData("Kos Mos", "")]
    [InlineData("", "")]
    [InlineData("\uE090", "")]
    public void OtherSendersAreNotSkipped(string sender, string? local) =>
        Assert.False(TextMatch.IsLocalPlayer(sender, local));
}
