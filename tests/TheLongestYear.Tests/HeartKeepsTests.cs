using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

[Collection(nameof(CatalogMutation))]
public class HeartKeepsTests
{
    private static readonly VillagerInfo Emily = new("Emily", "Emily", CanDate: true);
    private static readonly VillagerInfo Willy = new("Willy", "Willy", CanDate: false);
    private static readonly VillagerInfo Leah = new("Leah", "Leah", CanDate: true);

    private static Dictionary<string, int> Points(params (string Name, int Points)[] live)
        => live.ToDictionary(l => l.Name, l => l.Points);

    [Fact]
    public void Record_keeps_the_most_hearts_ever_reached_and_never_lowers_it()
    {
        var meta = new MetaState();

        Assert.True(HeartKeeps.Record(meta, Points(("Emily", 1100), ("Willy", 249))));
        Assert.Equal(4, meta.MostHearts["Emily"]);
        Assert.False(meta.MostHearts.ContainsKey("Willy"));

        Assert.False(HeartKeeps.Record(meta, Points(("Emily", 500))));
        Assert.Equal(4, meta.MostHearts["Emily"]);
        Assert.Equal(4, HeartKeeps.Reached(meta, "Emily", livePoints: 0));
        Assert.Equal(6, HeartKeeps.Reached(meta, "Emily", livePoints: 1500));
    }

    [Fact]
    public void Only_villagers_with_a_heart_on_record_get_rows_and_each_name_once()
    {
        var meta = new MetaState { MostHearts = { ["Emily"] = 4, ["Leah"] = 0 } };

        var entries = HeartKeeps.Select(new[] { Emily, Willy, Leah, Emily, new VillagerInfo("", "", false) }, meta);

        Assert.Equal(new[] { "emily" }, entries.Select(e => e.Slug));
    }

    [Fact]
    public void Rows_are_one_chain_per_villager_and_stop_at_8_when_dateable_and_10_otherwise()
    {
        var meta = new MetaState { MostHearts = { ["Emily"] = 10, ["Willy"] = 10 } };
        var rows = HeartKeeps.Rows(HeartKeeps.Select(new[] { Emily, Willy }, meta)).ToList();

        Assert.Equal(18, rows.Count);
        Assert.Equal("keep_heart_emily_8", rows[7].Id);
        Assert.Equal("keep_heart_willy_10", rows[17].Id);
        Assert.Null(rows[0].PrerequisiteId);
        Assert.Equal("keep_heart_emily_2", rows[2].PrerequisiteId);
        Assert.Equal("heart:emily:3", rows[2].RunReachRequirement);
        Assert.Equal(UpgradeCategory.Carryover, rows[2].Category);
        Assert.Equal(new long[] { 30, 60, 240 }, new[] { rows[0].Cost, rows[1].Cost, rows[7].Cost });
    }

    [Fact]
    public void Kept_points_come_from_the_highest_heart_bought_for_each_villager()
    {
        var meta = new MetaState
        {
            MostHearts = { ["Emily"] = 4, ["Willy"] = 3 },
            OwnedUpgrades = { "keep_heart_emily_1", "keep_heart_emily_2", "keep_farming_level_3" },
        };
        var entries = HeartKeeps.Select(new[] { Emily, Willy }, meta);

        var kept = HeartKeeps.KeptPoints(meta, entries);

        Assert.Equal(500, kept["Emily"]);
        Assert.False(kept.ContainsKey("Willy"));
    }

    [Fact]
    public void A_shop_offers_the_next_heart_up_to_the_most_reached_and_no_further()
    {
        var meta = new MetaState { MostHearts = { ["Emily"] = 4, ["Leah"] = 10 }, OwnedUpgrades = { "keep_heart_emily_1" } };
        var entries = HeartKeeps.Select(new[] { Emily, Leah }, meta);
        bool Reach(string? req)
        {
            RunReachRequirement? r = RunReachRequirement.Parse(req);
            if (r?.Metric != HeartKeeps.ReachMetric) return false;
            return r.IsMet(HeartKeeps.Reached(meta, HeartKeeps.BySlug(r.Key)!.Villager.Name, livePoints: 0));
        }
        try
        {
            HeartKeeps.SetCurrent(entries);
            UpgradeCatalog.SetHeartRows(HeartKeeps.Rows(entries));

            var offered = KeepShopFilter.BuyableInCategory(UpgradeCategory.Carryover, meta, Reach)
                .Select(d => d.Id).Where(id => id.StartsWith(HeartKeeps.IdPrefix)).ToList();
            Assert.Equal(new[] { "keep_heart_emily_2", "keep_heart_leah_1" }, offered);

            meta.OwnedUpgrades.AddRange(new[] { "keep_heart_emily_2", "keep_heart_emily_3", "keep_heart_emily_4" });
            Assert.DoesNotContain("keep_heart_emily_5",
                KeepShopFilter.BuyableInCategory(UpgradeCategory.Carryover, meta, Reach).Select(d => d.Id));
            Assert.Null(UpgradeCatalog.TryGet("keep_heart_leah_9"));
            I18nFixture.InstallGlobalProvider();
            Assert.Contains("unlocked at heart 5 with Emily", ReachText.Describe("heart:emily:5"));

            // The rows sit after every built-in Carryover row.
            var ids = UpgradeCatalog.All.Select(u => u.Id).ToList();
            int firstHeart = ids.FindIndex(id => id.StartsWith(HeartKeeps.IdPrefix));
            Assert.All(UpgradeCatalog.All.Take(firstHeart).Where(u => u.Category == UpgradeCategory.Carryover),
                u => Assert.False(u.Id.StartsWith(HeartKeeps.IdPrefix)));
            Assert.DoesNotContain(UpgradeCatalog.All.Skip(firstHeart + 16),
                u => u.Category == UpgradeCategory.Carryover);
        }
        finally
        {
            HeartKeeps.SetCurrent(System.Array.Empty<HeartKeepEntry>());
            UpgradeCatalog.SetHeartRows(System.Array.Empty<UpgradeDefinition>());
        }
    }
}
