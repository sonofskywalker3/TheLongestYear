using System.Linq;
using System.Text.Json;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class AfterWinPowersTests
{
    private static MetaState Owning(params string[] ids)
    {
        var meta = new MetaState();
        foreach (string id in ids) meta.OwnedUpgrades.Add(id);
        return meta;
    }

    [Fact]
    public void Every_row_waits_for_a_win_and_a_loop()
    {
        var rows = AfterWinPowers.Rows().ToList();
        Assert.Equal(14, rows.Count);
        Assert.All(rows, r => Assert.False(new MetaState().MeetsMetaRequirement(r.MetaRequirement)));
        Assert.All(rows, r => Assert.True(new MetaState { LoopedAfterWin = true }.MeetsMetaRequirement(r.MetaRequirement)));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Farm_123", true)]
    public void Powers_unlock_only_with_a_clear_save(string clearSave, bool expected)
    {
        var meta = new MetaState { ClearSaveName = clearSave };
        Assert.Equal(expected, AfterWinPowers.TryUnlock(meta));
        Assert.Equal(expected, meta.LoopedAfterWin);
    }

    [Fact]
    public void A_power_is_on_when_owned_and_its_switch_survives_a_save()
    {
        MetaState meta = Owning(AfterWinPowers.Evergreen);
        Assert.True(AfterWinPowers.IsOn(meta, AfterWinPowers.Evergreen));
        Assert.False(AfterWinPowers.IsOn(meta, AfterWinPowers.Tireless));
        Assert.False(AfterWinPowers.Toggle(meta, AfterWinPowers.Evergreen));

        MetaState loaded = JsonSerializer.Deserialize<MetaState>(JsonSerializer.Serialize(meta))!;
        Assert.False(AfterWinPowers.IsOn(loaded, AfterWinPowers.Evergreen));
        Assert.True(AfterWinPowers.Toggle(loaded, AfterWinPowers.Evergreen));
    }

    [Fact]
    public void An_unowned_power_cannot_be_switched()
    {
        var meta = new MetaState();
        Assert.False(AfterWinPowers.Toggle(meta, AfterWinPowers.HalfPrice));
        Assert.Empty(meta.SwitchedOffPowers);
    }

    [Fact]
    public void Half_price_halves_the_difficulty_factor()
    {
        Assert.Equal(1.5, AfterWinPowers.PriceFactor(new MetaState(), 1.5));
        Assert.Equal(0.75, AfterWinPowers.PriceFactor(Owning(AfterWinPowers.HalfPrice), 1.5));
    }

    [Theory]
    [InlineData(2500, true, 2000)]
    [InlineData(1100, true, 1100)]
    [InlineData(3500, false, 2500)]
    [InlineData(-20, false, 0)]
    public void Kept_friendship_stops_at_the_not_dating_cap(int points, bool canDate, int expected)
        => Assert.Equal(expected, AfterWinPowers.KeptFriendship(points, canDate));

    [Theory]
    [InlineData(10000, 1600, 1600)]
    [InlineData(30, 1600, 30)]
    public void Overnight_only_ever_shortens(int minutes, int untilMorning, int expected)
        => Assert.Equal(expected, AfterWinPowers.OvernightMinutes(minutes, untilMorning));

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Doubled_extra_chance_doubles_the_average_extra(double chance)
    {
        double doubled = AfterWinPowers.DoubledExtraChance(chance);
        Assert.Equal(2 * chance / (1 - chance), doubled / (1 - doubled), 6);
    }

    [Fact]
    public void Double_jp_multiplies_on_top_of_favor()
    {
        Assert.Equal(200, JpBoostHelper.Apply(Owning(AfterWinPowers.DoubleJp), 100));
        Assert.Equal(250, JpBoostHelper.Apply(Owning(AfterWinPowers.DoubleJp, "jp_boost_5"), 100));
    }
}
