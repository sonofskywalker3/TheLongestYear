using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class HudBarsTests
{
    [Theory]
    [InlineData(720, 392, 270, 100, true, 1272)]    // a new farmer's bars end below the box
    [InlineData(720, 392, 270, 200, true, 1160)]    // the health bar reaches it
    [InlineData(720, 392, 270, 200, false, 1272)]   // but is not on screen
    [InlineData(720, 392, 508, 100, false, 1216)]   // the energy bar reaches it
    [InlineData(720, 392, 508, 100, true, 1160)]    // then it stays clear of both
    [InlineData(1080, 392, 508, 235, true, 1272)]   // room for all of it
    [InlineData(640, 392, 270, 100, false, 1272)]   // just clear of the bar
    [InlineData(640, 392, 270, 100, false, 1216, true)] // but not of the mark over it when exhausted
    public void TheBoxMovesLeftOnlyOfBarsThatReachIt(int height, int bottom, int energy, int health, bool shown, int right, bool exhausted = false)
        => Assert.Equal(right, HudBars.RightEdge(1280, height, bottom, energy, health, shown, exhausted));
}
