using System;
using TheLongestYear.Core;
using TheLongestYear.Core.Day28;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class YearTwoFarmTests
{
    private const string Clear = "My_Farm_453747836";

    [Theory]
    // never won, or the copy failed at the win
    [InlineData("", false, false, 1, Season.Fall, 11, YearTwoStart.NotYet)]
    [InlineData("", true, false, 2, Season.Spring, 1, YearTwoStart.NotYet)]
    // looped on after the win
    [InlineData(Clear, false, true, 1, Season.Summer, 3, YearTwoStart.FromClearSave)]
    // kept playing: still in the winning year, at the notice, past it
    [InlineData(Clear, true, false, 1, Season.Winter, 28, YearTwoStart.FromClearSave)]
    [InlineData(Clear, true, false, 2, Season.Spring, 1, YearTwoStart.ThisMorning)]
    [InlineData(Clear, true, false, 3, Season.Summer, 5, YearTwoStart.NextSpring1)]
    [InlineData(Clear, true, false, 4, Season.Spring, 1, YearTwoStart.ThisMorning)]
    // won again on a later loop and kept playing: the powers it bought must stay behind
    [InlineData(Clear, true, true, 2, Season.Spring, 1, YearTwoStart.FromClearSave)]
    public void A_Farm_Enters_Year_Two_From_Its_Won_Run(
        string clearSave, bool keptPlaying, bool looped, int year, Season season, int day, YearTwoStart expected)
    {
        var meta = new MetaState { ClearSaveName = clearSave, VictoryAcknowledged = keptPlaying, LoopedAfterWin = looped };
        Assert.Equal(expected, YearTwoFarm.StartFor(meta, year, season, day));
    }

    [Fact]
    public void A_Year_Two_Farm_Never_Makes_A_Clear_Save_Or_Restarts_Year_One()
    {
        var meta = new MetaState();
        Assert.False(YearTwoFarm.Is(meta));
        YearTwoFarm.Mark(meta, Clear);
        Assert.True(YearTwoFarm.Is(meta));
        Assert.Equal(Clear, meta.ClearSaveName);
        Assert.Equal(RestartBlock.YearTwoFarm, VoluntaryRestart.BlockedBy(new RestartSituation(5, false, false, YearTwoFarm: true)));
    }

    [Fact]
    public void The_Second_Farm_Keeps_The_Name_And_Gets_Its_Own_Id()
    {
        Assert.Equal("My_Farm_7", YearTwoFarm.FolderName(Clear, 7));
        Assert.Throws<ArgumentException>(() => YearTwoFarm.FolderName(Clear, 453747836));
        Assert.Throws<FormatException>(() => YearTwoFarm.FolderName("NoId", 7));
    }

    [Fact]
    public void Only_The_Game_Id_Changes_In_The_Save_File()
    {
        const string xml = "<SaveGame><a>453747836</a><uniqueIDForThisGame>453747836</uniqueIDForThisGame><b/></SaveGame>";
        Assert.Equal("<SaveGame><a>453747836</a><uniqueIDForThisGame>7</uniqueIDForThisGame><b/></SaveGame>", YearTwoFarm.WithId(xml, 7));
        Assert.Throws<FormatException>(() => YearTwoFarm.WithId("<SaveGame/>", 7));
        Assert.Throws<FormatException>(() => YearTwoFarm.WithId(xml + xml, 7));
    }
}
