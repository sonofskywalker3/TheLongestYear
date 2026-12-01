using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class UpgradePurchaseTests
{
    private static UpgradeDefinition Def(string id, long cost = 100, string? prereq = null, string? meta = null)
        => new UpgradeDefinition(id, UpgradeCategory.Loadout, cost, prereq, meta);

    [Fact]
    public void Success_deducts_cost_and_records_ownership()
    {
        var state = new MetaState { JunimoPoints = 250 };
        UpgradePurchase.PurchaseResult result = UpgradePurchase.TryPurchase(state, Def("backpack_1", 100));

        Assert.Equal(UpgradePurchase.PurchaseResult.Success, result);
        Assert.Equal(150, state.JunimoPoints);
        Assert.Contains("backpack_1", state.OwnedUpgrades);
    }

    [Fact]
    public void NotEnoughJp_leaves_state_unchanged()
    {
        var state = new MetaState { JunimoPoints = 50 };
        UpgradePurchase.PurchaseResult result = UpgradePurchase.TryPurchase(state, Def("backpack_1", 100));

        Assert.Equal(UpgradePurchase.PurchaseResult.NotEnoughJp, result);
        Assert.Equal(50, state.JunimoPoints);
        Assert.Empty(state.OwnedUpgrades);
    }

    [Fact]
    public void AlreadyOwned_leaves_state_unchanged()
    {
        var state = new MetaState { JunimoPoints = 500, OwnedUpgrades = { "backpack_1" } };
        UpgradePurchase.PurchaseResult result = UpgradePurchase.TryPurchase(state, Def("backpack_1", 100));

        Assert.Equal(UpgradePurchase.PurchaseResult.AlreadyOwned, result);
        Assert.Equal(500, state.JunimoPoints);
        Assert.Single(state.OwnedUpgrades);
    }

    [Fact]
    public void PrerequisiteMissing_leaves_state_unchanged()
    {
        var state = new MetaState { JunimoPoints = 500 };
        UpgradePurchase.PurchaseResult result =
            UpgradePurchase.TryPurchase(state, Def("backpack_2", 250, prereq: "backpack_1"));

        Assert.Equal(UpgradePurchase.PurchaseResult.PrerequisiteMissing, result);
        Assert.Equal(500, state.JunimoPoints);
        Assert.Empty(state.OwnedUpgrades);
    }

    [Fact]
    public void PrerequisiteOwned_lets_purchase_succeed()
    {
        var state = new MetaState { JunimoPoints = 500, OwnedUpgrades = { "backpack_1" } };
        UpgradePurchase.PurchaseResult result =
            UpgradePurchase.TryPurchase(state, Def("backpack_2", 250, prereq: "backpack_1"));

        Assert.Equal(UpgradePurchase.PurchaseResult.Success, result);
        Assert.Equal(250, state.JunimoPoints);
        Assert.Contains("backpack_2", state.OwnedUpgrades);
    }

    [Fact]
    public void Null_definition_returns_NotInCatalog()
        => Assert.Equal(UpgradePurchase.PurchaseResult.NotInCatalog,
            UpgradePurchase.TryPurchase(new MetaState { JunimoPoints = 100 }, null));

    [Fact]
    public void Exactly_enough_jp_succeeds()
    {
        var state = new MetaState { JunimoPoints = 100 };
        Assert.Equal(UpgradePurchase.PurchaseResult.Success,
            UpgradePurchase.TryPurchase(state, Def("backpack_1", 100)));
        Assert.Equal(0, state.JunimoPoints);
    }

    [Fact]
    public void MetaRequirementMissing_when_species_not_ever_owned()
    {
        var state = new MetaState { JunimoPoints = 500 };
        var result = UpgradePurchase.TryPurchase(
            state, Def("start_chicken", 400, meta: "species:Chicken"));
        Assert.Equal(UpgradePurchase.PurchaseResult.MetaRequirementMissing, result);
        Assert.Equal(500, state.JunimoPoints);
    }

    [Fact]
    public void MetaRequirementMet_lets_purchase_succeed()
    {
        var state = new MetaState
        {
            JunimoPoints = 500,
            AnimalSpeciesEverOwned = { "Chicken" },
            OwnedUpgrades = { "keep_coop" },   // room for the chicken (AnimalCapacityRule)
        };
        var result = UpgradePurchase.TryPurchase(
            state, Def("start_chicken", 400, meta: "species:Chicken"));
        Assert.Equal(UpgradePurchase.PurchaseResult.Success, result);
        Assert.Equal(100, state.JunimoPoints);
        Assert.Contains("start_chicken", state.OwnedUpgrades);
    }

    [Fact]
    public void Meta_species_match_is_case_insensitive()
    {
        var state = new MetaState
        {
            JunimoPoints = 500,
            AnimalSpeciesEverOwned = { "chicken" },   // lowercase
            OwnedUpgrades = { "keep_coop" },          // room for the chicken (AnimalCapacityRule)
        };
        var result = UpgradePurchase.TryPurchase(
            state, Def("start_chicken", 400, meta: "species:Chicken"));   // mixed case requirement
        Assert.Equal(UpgradePurchase.PurchaseResult.Success, result);
    }

    [Fact]
    public void Prerequisite_checked_before_meta_requirement()
    {
        // No coop owned yet AND no chicken ever owned -> the missing prerequisite reports first.
        var state = new MetaState { JunimoPoints = 500 };
        var def = Def("start_chicken", 400, prereq: "keep_coop", meta: "species:Chicken");
        Assert.Equal(UpgradePurchase.PurchaseResult.PrerequisiteMissing,
            UpgradePurchase.TryPurchase(state, def));
    }

    [Fact]
    public void Unknown_meta_namespace_treats_requirement_as_unmet()
    {
        var state = new MetaState { JunimoPoints = 500 };
        var def = Def("future_upgrade", 400, meta: "completed:GingerIsland");
        Assert.Equal(UpgradePurchase.PurchaseResult.MetaRequirementMissing,
            UpgradePurchase.TryPurchase(state, def));
    }

    /// <summary>While a loan is owed, a keep whose original is bought with gold is refused; one earned
    /// without gold is sold as ever, and so is everything once the loan is paid.</summary>
    [Theory]
    [InlineData("keep_bus_unlocked", true)]
    [InlineData("keep_axe_2", true)]
    [InlineData("keep_fishing_rod_1", true)]
    [InlineData("keep_deluxe_barn", true)]
    [InlineData("backpack_1", true)]
    [InlineData("keep_greenhouse", false)]
    [InlineData("keep_farming_level_3", false)]
    [InlineData("keep_wallet_rustykey", false)]
    [InlineData("cookbook_1", false)]
    public void An_unpaid_loan_locks_the_keeps_gold_buys(string id, bool locked)
    {
        var before = LoanLock.HasUnpaidLoan;
        try
        {
            LoanLock.HasUnpaidLoan = () => true;
            Assert.Equal(locked ? UpgradePurchase.PurchaseResult.LoanUnpaid : UpgradePurchase.PurchaseResult.Success,
                UpgradePurchase.TryPurchase(new MetaState { JunimoPoints = 500 }, Def(id, 400)));
            LoanLock.HasUnpaidLoan = () => false;
            Assert.Equal(UpgradePurchase.PurchaseResult.Success,
                UpgradePurchase.TryPurchase(new MetaState { JunimoPoints = 500 }, Def(id, 400)));
        }
        finally { LoanLock.HasUnpaidLoan = before; }
    }

    /// <summary>A focus card that would grant such a keep is refused the same way.</summary>
    [Fact]
    public void An_unpaid_loan_locks_a_focus_card_that_grants_such_a_keep()
    {
        var before = LoanLock.HasUnpaidLoan;
        try
        {
            LoanLock.HasUnpaidLoan = () => true;
            var hand = new FocusHand { Chosen = "axe" };
            var quote = new FocusQuote("axe", FocusQuoteKind.Offer, 1, "keep_axe_1", new[] { "keep_axe_1" }, 100);
            Assert.Equal(FocusBuyResult.Locked, FocusPurchase.TryBuy(new MetaState { JunimoPoints = 500 }, hand, quote));
        }
        finally { LoanLock.HasUnpaidLoan = before; }
    }

    /// <summary>Every keep the lock names is a real row, so a renamed row cannot slip out of it.</summary>
    [Fact]
    public void Every_locked_keep_is_in_the_catalog()
    {
        string[] named = { "keep_bus_unlocked", "keep_shortcuts", "keep_kitchen", "keep_basement", "keep_coop", "keep_big_coop",
            "keep_deluxe_coop", "keep_barn", "keep_big_barn", "keep_deluxe_barn", "keep_silo", "keep_fish_pond", "early_horse",
            "backpack_1", "backpack_2", "keep_sds_cliff_road", "keep_sds_old_mine" };
        foreach (string id in named)
        {
            Assert.True(LoanLock.Covers(id), id);
            Assert.Contains(UpgradeCatalog.All, d => d.Id == id);
        }
        // Four tools of four tiers, four trash cans, three rods.
        Assert.Equal(named.Length + 4 * 4 + 4 + 3, UpgradeCatalog.All.Count(d => LoanLock.Covers(d.Id)));
    }

    [Fact]
    public void Undo_takes_the_upgrade_back_for_what_was_paid_not_todays_price()
    {
        var state = new MetaState { JunimoPoints = 100 };
        UpgradeDefinition def = UpgradeCatalog.TryGet("keep_farming_level_1")!;
        long paid = UpgradePricing.EffectiveCost(def, 1.0, state);
        Assert.Equal(UpgradePurchase.PurchaseResult.Success, UpgradePurchase.TryPurchase(state, def));
        var receipt = new UpgradePurchase.Receipt(def.Id, paid);

        Assert.True(UpgradePurchase.Undo(state, receipt));
        Assert.False(state.HasUpgrade(def.Id));
        Assert.Equal(100, state.JunimoPoints);
        // Once undone there is nothing left to undo.
        Assert.False(UpgradePurchase.Undo(state, receipt));
        Assert.Equal(100, state.JunimoPoints);
    }

    [Fact]
    public void Undo_is_refused_once_something_is_bought_on_top_and_for_an_item_handed_over()
    {
        var state = new MetaState { JunimoPoints = 100000 };
        state.OwnedUpgrades.Add("keep_farming_level_1");
        state.OwnedUpgrades.Add("keep_farming_level_2");
        Assert.False(UpgradePurchase.CanUndo(state, new UpgradePurchase.Receipt("keep_farming_level_1", 75)));
        Assert.True(UpgradePurchase.CanUndo(state, new UpgradePurchase.Receipt("keep_farming_level_2", 150)));

        // Given on the spot: a Circle of Warding in the inventory, a refill of every watering can.
        foreach (string prefix in new[] { "ward_circle_", "gear_can_" })
        {
            string id = UpgradeCatalog.All.Last(u => u.Id.StartsWith(prefix)).Id;
            state.OwnedUpgrades.Add(id);
            Assert.False(UpgradePurchase.CanUndo(state, new UpgradePurchase.Receipt(id, 1)));
        }
        Assert.False(UpgradePurchase.CanUndo(state, null));
        Assert.Equal(100000, state.JunimoPoints);
    }
}
