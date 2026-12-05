using TuneVault.Views;
using Xunit;

namespace TuneVault.Tests.Views;

public class LyricsViewTests
{
    [Fact]
    public void AnchorOffset_KeepsActiveLineAtAnchor_AndClamps()
    {
        Assert.Equal(60, LyricsView.AnchorOffset(0, 100, 40, 400));
        Assert.Equal(0, LyricsView.AnchorOffset(0, 10, 40, 400));
        Assert.Equal(400, LyricsView.AnchorOffset(0, 900, 40, 400));
    }

    [Fact]
    public void ShouldCenterActiveLine_CentersOnlyMiddleLines()
    {
        // start: natural
        Assert.False(LyricsView.ShouldCenterActiveLine(0, 4));
        // middle: centered
        Assert.True(LyricsView.ShouldCenterActiveLine(1, 4));
        Assert.True(LyricsView.ShouldCenterActiveLine(2, 4));
        // end: natural
        Assert.False(LyricsView.ShouldCenterActiveLine(3, 4));

        // small lists
        Assert.False(LyricsView.ShouldCenterActiveLine(0, 1));
        Assert.False(LyricsView.ShouldCenterActiveLine(0, 2));
        Assert.False(LyricsView.ShouldCenterActiveLine(1, 2));
        Assert.False(LyricsView.ShouldCenterActiveLine(-1, 3));
    }
}
