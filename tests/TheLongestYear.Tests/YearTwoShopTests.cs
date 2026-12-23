using System.Linq;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class YearTwoShopTests
{
    private static readonly HeartKeepEntry Willy = new("willy", new VillagerInfo("Willy", "Willy", CanDate: false));

    [Theory]
    [InlineData("keep_hoe_1", false)]
    [InlineData("keep_mine_elevator_10", false)]
    [InlineData("keep_mastery_1", false)]
    [InlineData("backpack_1", false)]
    [InlineData("starter_gold_1", false)]
    [InlineData("start_chicken", false)]
    [InlineData("early_horse", false)]
    [InlineData("herdbook_1", false)]
    [InlineData("cart_slot_2", false)]
    [InlineData("pierre_year2_seeds", false)]
    [InlineData("cult_garlic", false)]
    [InlineData("cult_red_cabbage", false)]
    [InlineData("cart_whisper_1", false)]
    [InlineData("horse_swift", true)]
    [InlineData("keep_farming_level_1", true)]
    [InlineData("keep_combat_level_10", true)]
    [InlineData("jp_boost_1", true)]
    [InlineData("cookbook_1", true)]
    [InlineData("stash_1", true)]
    public void YearTwoLeavesOutWhatRebuildsAYearOneFarm(string id, bool sold)
    {
        UpgradeDefinition row = UpgradeCatalog.TryGet(id)!;
        Assert.NotNull(row);
        Assert.True(YearTwoShop.Sells(row, new MetaState()));
        Assert.Equal(sold, YearTwoShop.Sells(row, new MetaState { Year2Started = true }));
    }

    [Theory]
    [InlineData("keep_way_boat", true)]
    [InlineData("keep_parrot_turtle", true)]
    [InlineData("keep_cavern_100", true)]
    [InlineData("walnut_finder", true)]
    [InlineData("keep_wallet_skullkey", false)]
    [InlineData("keep_farming_level_1", false)]
    [InlineData("jp_boost_1", false)]
    public void TheYearTwoFilterLeavesTheRowsYearOneNeverSells(string id, bool left)
        => Assert.Equal(left, YearTwoShop.OnlyInYearTwo(UpgradeCatalog.TryGet(id)!));

    [Theory]
    [InlineData(BoostId.YearTwoSeeds, false)]
    [InlineData(BoostId.SneakPeek, false)]
    [InlineData(BoostId.Haggler, true)]
    public void YearTwoLeavesOutTheBoostsThatGiveWhatItHasAnyway(BoostId id, bool sold)
    {
        BoostPurchase.Result In(bool yearTwo) => BoostPurchase.StateOf(
            new MetaState { Year2Started = yearTwo, JunimoPoints = 1000 }, new RunState(), id, BoostContext.Simple(6));
        Assert.Equal(BoostPurchase.Result.Success, In(false));
        Assert.Equal(sold ? BoostPurchase.Result.Success : BoostPurchase.Result.NotAvailable, In(true));
    }

    [Theory]
    [InlineData(UpgradeCategory.Gifts)]
    [InlineData(UpgradeCategory.Wards)]
    [InlineData(UpgradeCategory.AfterWin)]
    public void YearTwoHasNoRowsFromTheseTabs(UpgradeCategory category)
    {
        var state = new MetaState { Year2Started = true };
        Assert.NotEmpty(UpgradeCatalog.ByCategory(category));
        Assert.DoesNotContain(UpgradeCatalog.ByCategory(category), r => YearTwoShop.Sells(r, state));
        Assert.Equal((0, 0), KeepShopFilter.CategoryProgress(category, state));
        Assert.DoesNotContain(category, KeepShopFilter.Tabs(state));
        Assert.Equal(category != UpgradeCategory.AfterWin, KeepShopFilter.Tabs(new MetaState()).Contains(category));
    }

    [Fact]
    public void ARowYearTwoLeavesOutCannotBeBoughtAndCostsNothing()
    {
        var state = new MetaState { Year2Started = true, JunimoPoints = 10000 };
        UpgradeDefinition row = UpgradeCatalog.TryGet("backpack_1")!;
        Assert.False(KeepShopFilter.IsBuyable(row, state, _ => true));
        Assert.Equal(UpgradePurchase.PurchaseResult.NotInCatalog, UpgradePurchase.TryPurchase(state, row));
        Assert.Equal(10000, state.JunimoPoints);
    }

    [Fact]
    public void ARowWhosePrerequisiteYearTwoLeavesOutCanStillBeBought()
    {
        UpgradeDefinition row = UpgradeCatalog.TryGet(AnimalPowers.SwiftHorse)!;
        Assert.False(YearTwoShop.HasPrerequisite(row, new MetaState()));
        Assert.True(YearTwoShop.HasPrerequisite(row, new MetaState { Year2Started = true }));
        Assert.False(YearTwoShop.HasPrerequisite(UpgradeCatalog.TryGet("stash_2")!, new MetaState { Year2Started = true }));
    }

    [Fact]
    public void AWayInIsSoldOnlyWhenTheFirstMorningLackedIt()
    {
        var state = new MetaState();
        UpgradeDefinition boat = UpgradeCatalog.TryGet(WayKeeps.BoatId)!, key = UpgradeCatalog.TryGet(WayKeeps.SkullKeyId)!;
        Assert.False(YearTwoShop.Sells(boat, state));
        Assert.True(YearTwoShop.Sells(key, state));

        state.Year2Started = true;
        WayKeeps.NoteStart(state, mail => mail == "HasSkullKey");
        Assert.True(YearTwoShop.Sells(boat, state));
        Assert.False(YearTwoShop.Sells(key, state));
        Assert.False(KeepShopFilter.IsBuyable(boat, state, _ => false));
        Assert.Empty(WayKeeps.MailFor(state));
        state.OwnedUpgrades.Add(WayKeeps.BoatId);
        Assert.Contains("willyBoatFixed", WayKeeps.MailFor(state));
    }

    [Fact]
    public void EveryParrotJobHasAKeepAtFifteenJpAWalnut()
    {
        Assert.Equal(ParrotJobs.All.Keys.OrderBy(j => j), ParrotKeeps.All.Select(k => k.Job).OrderBy(j => j));
        Assert.Equal(300, UpgradeCatalog.TryGet("keep_parrot_resort")!.Cost);
        var state = new MetaState { Year2Started = true, OwnedUpgrades = { "keep_parrot_turtle", "keep_parrot_mailbox" } };
        Assert.Contains("Island_Turtle", WayKeeps.MailFor(state));
    }

    [Theory]
    [InlineData(false, false, 5)]
    [InlineData(false, true, 4)]
    [InlineData(true, false, 3)]
    [InlineData(true, true, 3)]
    public void WalnutsPaidCountsAJobAtThisFarmsPriceAndAKeptOneAtWhatItTook(bool kept, bool cheap, int paid)
    {
        var state = new MetaState { Year2Started = true };
        if (kept)
        {
            state.OwnedUpgrades.Add("keep_parrot_volcano_bridge");
            state.WalnutsKept["keep_parrot_volcano_bridge"] = 3;
        }
        if (cheap) state.OwnedUpgrades.Add(YearTwoPowers.CheapParrots);
        Assert.Equal(paid, ParrotKeeps.WalnutsPaid(state, mail => mail == "Island_VolcanoBridge"));
        Assert.Equal(paid + 1, ParrotKeeps.WalnutsPaid(state, mail => mail is "Island_VolcanoBridge" or "Island_FirstParrot"));
    }

    [Theory]
    [InlineData(YearTwoPowers.Holes)]
    [InlineData(YearTwoPowers.HeartsStay)]
    [InlineData(YearTwoPowers.CheapParrots)]
    [InlineData(YearTwoPowers.WalnutFinder)]
    [InlineData(YearTwoPowers.SolvedPuzzles)]
    [InlineData("keep_cavern_50")]
    public void AYearTwoPowerIsSoldInYearTwoOnly(string id)
    {
        Assert.False(YearTwoShop.Sells(UpgradeCatalog.TryGet(id)!, new MetaState()));
        Assert.True(YearTwoShop.Sells(UpgradeCatalog.TryGet(id)!, new MetaState { Year2Started = true }));
    }

    [Theory]
    [InlineData(1, 30, 15)]
    [InlineData(10, 300, 150)]
    public void AHeartCostsHalfInYearTwo(int heart, long yearOne, long yearTwo)
    {
        UpgradeDefinition row = HeartKeeps.Rows(new[] { Willy }).Single(r => r.Id == HeartKeeps.KeepId("willy", heart));
        Assert.True(YearTwoShop.Sells(row, new MetaState { Year2Started = true }));
        Assert.Equal(yearOne, UpgradePricing.EffectiveCost(row, 1.0, new MetaState()));
        Assert.Equal(yearTwo, UpgradePricing.EffectiveCost(row, 1.0, new MetaState { Year2Started = true }));
    }
}
