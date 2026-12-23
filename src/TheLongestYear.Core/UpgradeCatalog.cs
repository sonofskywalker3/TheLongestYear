using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Hand-authored starter set of permanent upgrades for v1 (spec §11). Effects are applied in a later
/// plan; here we only model the shop-side metadata: id, category, name, description, cost, prerequisite.
///
/// Cost tuning (2026-05-26): every entry was bumped ~1.5× and rounded to the nearest 25. The late-game
/// JP multiplier curve (Fall 2.5×, Winter 4.0×) means a player who reaches Fall/Winter banks JP much
/// faster than the linear ramp implied — bumping costs keeps unlock pacing in line with progression.
/// </summary>
public static class UpgradeCatalog
{
    // Herd Book tier prices, herdbook_1..17 (spec 2026-09-25 slot ladder, levels 2..18; level 1 is
    // the free Chicken slot). MUST stay above _builtIn: Build() reads it during static initialization.
    private static readonly long[] HerdBookCosts =
        { 750, 600, 750, 750, 950, 750, 950, 1050, 1300, 900, 1150, 1050, 1300, 900, 1500, 1350, 2250 };

    private static readonly IReadOnlyList<UpgradeDefinition> _builtIn = Build();
    private static IReadOnlyList<UpgradeDefinition> _all = _builtIn;
    private static IReadOnlyDictionary<string, UpgradeDefinition> _byId = _all.ToDictionary(u => u.Id);

    public static IReadOnlyList<UpgradeDefinition> All => _all;

    /// <summary>Bumped whenever the row set changes (<see cref="SetCustomSkillRows"/>,
    /// <see cref="SetCustomBookRows"/>). Caches built
    /// from <see cref="All"/> (KeepLadder, KeepSuggestions) rebuild when it moves.</summary>
    public static int Version { get; private set; }

    /// <summary>The last vanilla skill keep; rows for other mods' skills follow it in catalog order.</summary>
    private const string LastVanillaSkillKeepId = "keep_combat_level_10";

    /// <summary>Replace the rows for skills other mods add (<see cref="CustomSkillKeeps"/>) with
    /// <paramref name="rows"/>, placed straight after the vanilla skill keeps. Called on every save load
    /// from what SpaceCore reports; empty removes them. A row whose id clashes with a built-in one is
    /// dropped (it cannot, given the keep_modskill_ prefix, but the catalog must stay unique).</summary>
    public static void SetCustomSkillRows(IEnumerable<UpgradeDefinition> rows)
    {
        _customSkillRows = Unique(rows);
        Rebuild();
    }

    /// <summary>The last vanilla book keep; rows for other mods' books follow it in catalog order.</summary>
    private static readonly string LastVanillaBookKeepId = BookKeepTable.Entries[^1].UpgradeId;

    /// <summary>Replace the rows for books other mods add (<see cref="CustomBookKeeps"/>) with
    /// <paramref name="rows"/>, placed straight after the vanilla book keeps. Called on every save load
    /// from the loaded object data; empty removes them.</summary>
    public static void SetCustomBookRows(IEnumerable<UpgradeDefinition> rows)
    {
        _customBookRows = Unique(rows);
        Rebuild();
    }

    private static IReadOnlyList<UpgradeDefinition> _customSkillRows = Array.Empty<UpgradeDefinition>();
    private static IReadOnlyList<UpgradeDefinition> _customBookRows = Array.Empty<UpgradeDefinition>();
    private static IReadOnlyList<UpgradeDefinition> _heartRows = Array.Empty<UpgradeDefinition>();

    /// <summary>The last built-in Carryover row; the heart keeps (<see cref="HeartKeeps"/>) follow it.</summary>
    private static readonly string LastCarryoverId = _builtIn.Last(u => u.Category == UpgradeCategory.Carryover).Id;

    /// <summary>Replace the heart keep rows with <paramref name="rows"/>, placed after every built-in
    /// Carryover row. Called when the villagers with a heart on record change; empty removes them.</summary>
    public static void SetHeartRows(IEnumerable<UpgradeDefinition> rows)
    {
        IReadOnlyList<UpgradeDefinition> next = Unique(rows);
        if (next.Count == _heartRows.Count && next.Select(r => r.Id).SequenceEqual(_heartRows.Select(r => r.Id)))
            return;
        _heartRows = next;
        Rebuild();
    }

    /// <summary>Rows with ids no built-in row has, each id once.</summary>
    private static IReadOnlyList<UpgradeDefinition> Unique(IEnumerable<UpgradeDefinition> rows)
    {
        var builtInIds = new HashSet<string>(_builtIn.Select(u => u.Id), StringComparer.Ordinal);
        var extra = new List<UpgradeDefinition>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (UpgradeDefinition row in rows ?? Array.Empty<UpgradeDefinition>())
            if (!builtInIds.Contains(row.Id) && seen.Add(row.Id))
                extra.Add(row);
        return extra;
    }

    private static void Rebuild()
    {
        IReadOnlyList<UpgradeDefinition> next = _builtIn;
        if (_customSkillRows.Count == 0 && _customBookRows.Count == 0 && _heartRows.Count == 0)
        {
            if (ReferenceEquals(_all, _builtIn))
                return;
        }
        else
        {
            // An id is taken once across both groups, so the lookup below can always be built.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var all = new List<UpgradeDefinition>(_builtIn.Count + _customSkillRows.Count + _customBookRows.Count + _heartRows.Count);
            foreach (UpgradeDefinition row in _builtIn)
            {
                all.Add(row);
                if (row.Id == LastVanillaSkillKeepId) all.AddRange(_customSkillRows.Where(r => seen.Add(r.Id)));
                else if (row.Id == LastVanillaBookKeepId) all.AddRange(_customBookRows.Where(r => seen.Add(r.Id)));
                if (row.Id == LastCarryoverId) all.AddRange(_heartRows.Where(r => seen.Add(r.Id)));
            }
            next = all;
        }
        _byId = next.ToDictionary(u => u.Id);
        _all = next;
        Version++;
    }

    /// <summary>Whether a mod is installed; set by ModEntry. A row that needs a mod
    /// (<see cref="WalletKeepTable.RequiredModFor"/>) is left out of every category list without it.</summary>
    public static Func<string, bool> IsModLoaded { get; set; } = _ => false;

    public static IReadOnlyList<UpgradeDefinition> ByCategory(UpgradeCategory category)
        => _all.Where(u => u.Category == category && IsOffered(u)).ToList();

    internal static bool IsOffered(UpgradeDefinition u)
        => WalletKeepTable.RequiredModFor(u.Id) is not string mod || IsModLoaded(mod);

    public static UpgradeDefinition? TryGet(string id)
        => id != null && _byId.TryGetValue(id, out UpgradeDefinition? u) ? u : null;

    /// <summary>Free recipe slots every book has from day one, before any tier is bought.
    /// Same ladder as the Junimo Stash (<c>MetaState.StashSlotCount</c>, 4 + 4 per tier):
    /// Jeff, 2026-09-16, a book handed over with no pages "doesn't fit".</summary>
    public const int BookBaseSlots = 4;

    /// <summary>Highest Junimo Stash tier the shrine sells (4 free slots, 4 more per tier, so 24).</summary>
    public const int StashMaxTier = 5;

    /// <summary>Slots each owned Cookbook / Craftbook tier adds on top of the free ones.</summary>
    public const int BookSlotsPerTier = 4;

    /// <summary>Highest Cookbook / Craftbook tier the shrine sells. Tier 4 (Jeff, 2026-09-17,
    /// 1200 JP) puts the ceiling back at the 20 slots tier 3 used to give.</summary>
    public const int BookMaxTier = 4;

    /// <summary>
    /// Total cooking recipe slots for the highest owned Cookbook tier: 4 free, then 8 / 12 / 16 / 20
    /// for tiers 1 / 2 / 3 / 4. The highest tier wins (owning II gives 12, not 8 + 12).
    /// Before 0.18.17 the ladder was 0 / 5 / 10 / 20; a book already holding more than the new
    /// cap keeps its recipes (see <c>RecipeBanking.IsOverCap</c>).
    /// </summary>
    public static int CookbookSlotCount(int highestOwnedTier) => BookSlotCount(highestOwnedTier);

    /// <summary>
    /// Total crafting recipe slots for the highest owned Craftbook tier.
    /// Same ladder as <see cref="CookbookSlotCount"/>, the two books mirror each other by design.
    /// </summary>
    public static int CraftbookSlotCount(int highestOwnedTier) => BookSlotCount(highestOwnedTier);

    private static int BookSlotCount(int highestOwnedTier)
    {
        int tier = Math.Clamp(highestOwnedTier, 0, BookMaxTier);
        return BookBaseSlots + tier * BookSlotsPerTier;
    }

    /// <summary>Id prefix of the Herd Book tiers: herdbook_N adds Herd Book slot N.</summary>
    public const string HerdBookPrefix = "herdbook_";

    /// <summary>Herd Book tiers sold: 17, one per slot after the free first one (18 slots).</summary>
    public const int HerdBookMaxTier = 17;

    /// <summary>The Herd Book slots for the highest owned herdbook tier (0 = only the free slot).</summary>
    public static IReadOnlyList<HerdSlotKind> HerdBookSlots(int highestOwnedTier) => HerdSlotRules.SlotsFor(highestOwnedTier);

    private static IReadOnlyList<UpgradeDefinition> Build()
    {
        var entries = new List<UpgradeDefinition>
        {
        // Loadout
        new UpgradeDefinition("backpack_1", UpgradeCategory.Loadout, 150,
            metaRequirement: null, runReachRequirement: "backpack:1"),
        new UpgradeDefinition("backpack_2", UpgradeCategory.Loadout, 375, "backpack_1",
            metaRequirement: null, runReachRequirement: "backpack:2"),

        // Golden Scythe — a convenience keep. Reach-gated on having obtained the Golden
        // Scythe this run (mail "gotGoldenScythe"); once owned it is a permanent floor —
        // FarmerReset grants the Golden Scythe instead of the basic scythe every loop.
        new UpgradeDefinition("keep_golden_scythe", UpgradeCategory.Loadout, 250,
            metaRequirement: null, runReachRequirement: "scythe:golden"),

        // Keep Worn Gear (spec 2026-10-01, sarahwinchester97): worn boots, rings and trinkets stay
        // on through the rewind. Priced well above Keep Golden Scythe: rings and trinkets are power.
        new UpgradeDefinition(WornGearKeep.UpgradeId, UpgradeCategory.Loadout, WornGearKeep.Cost),

        // Seed Money — 5-tier chain (2026-05-29 rebalance: was 2-tier +500g/+1500g, now
        // 5-tier with a more generous floor and ceiling per user feedback). Each tier
        // sets the TOTAL starting-gold bonus to its amount (not additive — owning II
        // means +2500g, not +1000+2500). Highest owned tier wins, same as backpack.
        // Costs match the shop-discount curve since both are similar early-run impact.
        new UpgradeDefinition("starter_gold_1", UpgradeCategory.Loadout, 75),
        new UpgradeDefinition("starter_gold_2", UpgradeCategory.Loadout, 175, "starter_gold_1"),
        new UpgradeDefinition("starter_gold_3", UpgradeCategory.Loadout, 350, "starter_gold_2"),
        new UpgradeDefinition("starter_gold_4", UpgradeCategory.Loadout, 600, "starter_gold_3"),
        new UpgradeDefinition("starter_gold_5", UpgradeCategory.Loadout, 900, "starter_gold_4"),

        // (Carryover: hand-authored entries removed in Plan 06A — replaced by the 50
        // programmatically-generated keep_<skill>_level_N entries below.)

        // Keep Lost Books (Jeff, 2026-09-29): found Lost Books stay found, so digging stops
        // turning up ones already read. See LostBookKeep.
        new UpgradeDefinition(LostBookKeep.UpgradeId, UpgradeCategory.Carryover, 100),

        // Carryover — Cookbook + Craftbook (recipe banking across runs).
        // Tier determines the slot pool size. Highest owned tier wins (owning III = 20 slots).
        // Cookbook: gated by kitchen (HouseUpgradeLevel >= 1) at interaction time, not at purchase.
        // Craftbook: no in-run prereq — available from day 1 of the run after purchase.
        new UpgradeDefinition("cookbook_1", UpgradeCategory.Carryover, 150),
        new UpgradeDefinition("cookbook_2", UpgradeCategory.Carryover, 350, "cookbook_1"),
        new UpgradeDefinition("cookbook_3", UpgradeCategory.Carryover, 700, "cookbook_2"),
        new UpgradeDefinition("cookbook_4", UpgradeCategory.Carryover, 1200, "cookbook_3"),
        new UpgradeDefinition("craftbook_1", UpgradeCategory.Carryover, 150),
        new UpgradeDefinition("craftbook_2", UpgradeCategory.Carryover, 350, "craftbook_1"),
        new UpgradeDefinition("craftbook_3", UpgradeCategory.Carryover, 700, "craftbook_2"),
        new UpgradeDefinition("craftbook_4", UpgradeCategory.Carryover, 1200, "craftbook_3"),

        // (Keep Horse moved to the Animals tab, UpgradeCatalogAnimals, 2026-10-09.)

        // Shop Discount — 5-tier chain (2026-05-29 rebalance: was single-tier 5%, now
        // 5/10/15/20/25%. Renamed from shop_discount_5 → shop_discount_1..5; the prior
        // ID's "5" meant the percent and was confusing alongside the chain numbering).
        // Effect applies EVERY run (permanent), not just this run — earlier wording
        // implied single-use. Same cost curve as starter_gold; both are early-run cushion.
        new UpgradeDefinition("shop_discount_1", UpgradeCategory.Efficiency, 75),
        new UpgradeDefinition("shop_discount_2", UpgradeCategory.Efficiency, 175, "shop_discount_1"),
        new UpgradeDefinition("shop_discount_3", UpgradeCategory.Efficiency, 350, "shop_discount_2"),
        new UpgradeDefinition("shop_discount_4", UpgradeCategory.Efficiency, 600, "shop_discount_3"),
        new UpgradeDefinition("shop_discount_5", UpgradeCategory.Efficiency, 900, "shop_discount_4"),

        // JP Boost — 5-tier chain. Multiplies ALL JP-awarding sources (item donations,
        // bundle completions, room completions, weekly theme quests, interim run-end
        // awards). Premium pricing relative to accelerators because the effect compounds:
        // every JP earned after purchase is bigger, including the JP that will fund the
        // next upgrade. Tier 1 (100) is the most expensive starter T1; full chain (3000)
        // is the most expensive Obtainability chain.
        new UpgradeDefinition("jp_boost_1", UpgradeCategory.Efficiency, 100),
        new UpgradeDefinition("jp_boost_2", UpgradeCategory.Efficiency, 250, "jp_boost_1"),
        new UpgradeDefinition("jp_boost_3", UpgradeCategory.Efficiency, 500, "jp_boost_2"),
        new UpgradeDefinition("jp_boost_4", UpgradeCategory.Efficiency, 850, "jp_boost_3"),
        new UpgradeDefinition("jp_boost_5", UpgradeCategory.Efficiency, 1300, "jp_boost_4"),

        // Obtainability — year-2 crops. Re-costed 2026-09-10 (Jeff) after checking the game data:
        // only the SHOP listing is year-gated, and the three crops do not share a year-1 route
        // (the reasoning lives in YearTwoCrops, which is the authority).
        //   cult_garlic 2,000 and cult_red_cabbage 2,000 (were 3,000; cut 2026-10-26 with Pierre) — the random route. One price for both,
        //   because both buy the same thing: a 10% Mixed Seeds substitution for a crop with no
        //   free random route of its own. Buying both costs 4,000, deliberately under Pierre, so
        //   luck stays the cheap option even for a player who wants every crop.
        //   cult_red_cabbage was 5,000; the 2026-08-21 ruling priced it as the only RNG route
        //   worth selling, before the Traveling Cart's guaranteed year-1 Red Cabbage (which this
        //   mod's own cart cap throttles) and Garlic's total absence of one were spotted.
        //   pierre_year2_seeds 5,000 (was 10,000; Jeff 2026-10-26, tanky24u: not worth it once bundles
        //   stopped always needing these crops) — the sure thing: Pierre sells his year-2 seeds
        //   (Garlic / Red Cabbage / Artichoke) in year 1 (PierreYear2SeedsService).
        //   NO cult_artichoke — vanilla's Fall Mixed Seeds roll already yields Artichoke Seeds at
        //   25% in any year, so there is no RNG to buy off, the same reason cult_starfruit was
        //   REMOVED (anyone can reach the desert).
        new UpgradeDefinition("cult_garlic", UpgradeCategory.Obtainability, 2000),
        new UpgradeDefinition("cult_red_cabbage", UpgradeCategory.Obtainability, 2000),
        new UpgradeDefinition("pierre_year2_seeds", UpgradeCategory.Obtainability, 5000),
        new UpgradeDefinition("keep_garden_pot", UpgradeCategory.Obtainability, 750),
        new UpgradeDefinition("fortune_rare_fish", UpgradeCategory.Obtainability, 525),

        // Obtainability — Passive Accelerators (added 2026-05-29, cost-tuned 2026-05-29)
        //
        // Three 5-tier chains at +5% per tier (max 25%) — cheap early-run upgrades for
        // players still ramping up JP banking. Curve is 50 / 125 / 250 / 425 / 650 per
        // tier (sum 1500 per chain). Tier 1 (50 JP) is now the cheapest entry in the
        // catalog — first-run target is to bank ~100-150 JP and buy 2-3 of these, OR
        // one Keep Copper Pickaxe (150), OR one Seed Money I (75). All three chains are
        // permanent passives that stack with the matching theme-week bonus.
        //
        // 2026-05-29 user balance feedback: "13 JP after a week, hoping for ~100 by end
        // of month" — prior 75-JP tier was on the edge of "feasible after one run"; 50 JP
        // makes the first purchase a sure thing even on a casual first-run pace.

        // Green Thumb — % chance per watered crop per night to gain an extra growth day.
        new UpgradeDefinition("green_thumb_1", UpgradeCategory.Obtainability, 50),
        new UpgradeDefinition("green_thumb_2", UpgradeCategory.Obtainability, 125, "green_thumb_1"),
        new UpgradeDefinition("green_thumb_3", UpgradeCategory.Obtainability, 250, "green_thumb_2"),
        new UpgradeDefinition("green_thumb_4", UpgradeCategory.Obtainability, 425, "green_thumb_3"),
        new UpgradeDefinition("green_thumb_5", UpgradeCategory.Obtainability, 650, "green_thumb_4"),

        // Coal Vein — % chance per destroyed stone to drop +1 coal.
        new UpgradeDefinition("coal_vein_1", UpgradeCategory.Obtainability, 50),
        new UpgradeDefinition("coal_vein_2", UpgradeCategory.Obtainability, 125, "coal_vein_1"),
        new UpgradeDefinition("coal_vein_3", UpgradeCategory.Obtainability, 250, "coal_vein_2"),
        new UpgradeDefinition("coal_vein_4", UpgradeCategory.Obtainability, 425, "coal_vein_3"),
        new UpgradeDefinition("coal_vein_5", UpgradeCategory.Obtainability, 650, "coal_vein_4"),

        // Forager's Eye — % chance per overnight forage spawn to be doubled.
        new UpgradeDefinition("foragers_eye_1", UpgradeCategory.Obtainability, 50),
        new UpgradeDefinition("foragers_eye_2", UpgradeCategory.Obtainability, 125, "foragers_eye_1"),
        new UpgradeDefinition("foragers_eye_3", UpgradeCategory.Obtainability, 250, "foragers_eye_2"),
        new UpgradeDefinition("foragers_eye_4", UpgradeCategory.Obtainability, 425, "foragers_eye_3"),
        new UpgradeDefinition("foragers_eye_5", UpgradeCategory.Obtainability, 650, "foragers_eye_4"),

        // Quick Bite — % faster fish bite per tier. Stacks multiplicatively with the Fishing
        // theme bonus (0.70x): Quick Bite V on Fishing week = 0.70 × 0.75 = ~47.5% sooner total.
        new UpgradeDefinition("quick_bite_1", UpgradeCategory.Obtainability, 50),
        new UpgradeDefinition("quick_bite_2", UpgradeCategory.Obtainability, 125, "quick_bite_1"),
        new UpgradeDefinition("quick_bite_3", UpgradeCategory.Obtainability, 250, "quick_bite_2"),
        new UpgradeDefinition("quick_bite_4", UpgradeCategory.Obtainability, 425, "quick_bite_3"),
        new UpgradeDefinition("quick_bite_5", UpgradeCategory.Obtainability, 650, "quick_bite_4"),

        // Foresight — Weather Sage chain (6 tiers; tier N reveals the next N days, max 6 —
        // today is excluded since its weather is already locked in).
        new UpgradeDefinition("weather_sage_1", UpgradeCategory.Foresight, 150),
        new UpgradeDefinition("weather_sage_2", UpgradeCategory.Foresight, 275, "weather_sage_1"),
        new UpgradeDefinition("weather_sage_3", UpgradeCategory.Foresight, 375, "weather_sage_2"),
        new UpgradeDefinition("weather_sage_4", UpgradeCategory.Foresight, 525, "weather_sage_3"),
        new UpgradeDefinition("weather_sage_5", UpgradeCategory.Foresight, 725, "weather_sage_4"),
        new UpgradeDefinition("weather_sage_6", UpgradeCategory.Foresight, 950, "weather_sage_5"),

        // Foresight — Cart Whisperer (5 tiers). On a cart day the shrine flags which of the
        // Traveling Cart's real stock can feed any CC bundle. Tier N previews 2*N cart slots
        // (CartStockPreview.SlotsToReveal), but the cart's visible stock is capped by the player's
        // cart_slot tier (CartSlotLimitPatch). So each tier is gated on the cart_slot upgrade that
        // makes its full reveal buyable — no paying for a preview wider than the cart can show:
        // cw_N (reveals 2N) requires cart_slot_(2N). Five tiers span the full 10-item cart (cw5 = all
        // 10). The slot gate is a MetaRequirement so the whisper chain (cw1->...->cw5 via
        // PrerequisiteId) stays linear for the shop-leaf UI.
        new UpgradeDefinition("cart_whisper_1", UpgradeCategory.Foresight, 350,
            metaRequirement: "upgrade:cart_slot_2"),
        new UpgradeDefinition("cart_whisper_2", UpgradeCategory.Foresight, 600, "cart_whisper_1",
            metaRequirement: "upgrade:cart_slot_4"),
        new UpgradeDefinition("cart_whisper_3", UpgradeCategory.Foresight, 900, "cart_whisper_2",
            metaRequirement: "upgrade:cart_slot_6"),
        new UpgradeDefinition("cart_whisper_4", UpgradeCategory.Foresight, 1200, "cart_whisper_3",
            metaRequirement: "upgrade:cart_slot_8"),
        new UpgradeDefinition("cart_whisper_5", UpgradeCategory.Foresight, 1500, "cart_whisper_4",
            metaRequirement: "upgrade:cart_slot_10"),

        // Foresight — Cart Stall upgrades. Each tier unlocks one additional visible item slot on
        // the Traveling Cart (base = 1; buying slot_2 gives 2 items per visit, etc.).
        new UpgradeDefinition("cart_slot_2", UpgradeCategory.Foresight, 40),
        new UpgradeDefinition("cart_slot_3", UpgradeCategory.Foresight, 80, "cart_slot_2"),
        new UpgradeDefinition("cart_slot_4", UpgradeCategory.Foresight, 140, "cart_slot_3"),
        new UpgradeDefinition("cart_slot_5", UpgradeCategory.Foresight, 220, "cart_slot_4"),
        new UpgradeDefinition("cart_slot_6", UpgradeCategory.Foresight, 320, "cart_slot_5"),
        new UpgradeDefinition("cart_slot_7", UpgradeCategory.Foresight, 450, "cart_slot_6"),
        new UpgradeDefinition("cart_slot_8", UpgradeCategory.Foresight, 620, "cart_slot_7"),
        new UpgradeDefinition("cart_slot_9", UpgradeCategory.Foresight, 850, "cart_slot_8"),
        new UpgradeDefinition("cart_slot_10", UpgradeCategory.Foresight, 1200, "cart_slot_9"),

        // Stash
        new UpgradeDefinition("stash_1", UpgradeCategory.Stash, 300),
        new UpgradeDefinition("stash_2", UpgradeCategory.Stash, 675, "stash_1"),
        new UpgradeDefinition("stash_3", UpgradeCategory.Stash, 1200, "stash_2"),
        new UpgradeDefinition("stash_4", UpgradeCategory.Stash, 2100, "stash_3"),
        new UpgradeDefinition("stash_5", UpgradeCategory.Stash, 2975, "stash_4"),

        // (The Coop / Barn chains and Keep Silo moved to the Animals tab, UpgradeCatalogAnimals, 2026-10-09.)
        // Fish Pond (elaineofshalott, Nexus 2026-09-27; Jeff: one pond, back EMPTY). Priced off the
        // coop ladder (4,000g coop = 600 JP, 10,000g big coop = 1,200 JP; the pond is 5,000g).
        new UpgradeDefinition(FishPondKeep.UpgradeId, UpgradeCategory.Buildings, 750,
            metaRequirement: null, runReachRequirement: "building:" + FishPondKeep.BuildingType),
        new UpgradeDefinition("keep_kitchen", UpgradeCategory.Buildings, 800,
            metaRequirement: null, runReachRequirement: "house:1"),
        new UpgradeDefinition("keep_basement", UpgradeCategory.Buildings, 1800, "keep_kitchen",
            metaRequirement: null, runReachRequirement: "house:3"),
        new UpgradeDefinition("keep_shortcuts", UpgradeCategory.Buildings, 900,
            metaRequirement: null, runReachRequirement: "shortcuts:1"),
        // Keep Special Orders Board (Jeff, 2026-10-05; elaineofshalott, Nexus): the town board is
        // open from Spring 1. Buildings, next to Keep Map Shortcuts: both keep a piece of the town
        // map open across the rewind. Not Gifts (that category is the CC-room ladder). Flat 1,500 JP.
        // Reach: the run got to Fall 2, the day vanilla opens the board.
        new UpgradeDefinition(SpecialOrdersBoardKeep.UpgradeId, UpgradeCategory.Buildings, SpecialOrdersBoardKeep.Cost,
            metaRequirement: null, runReachRequirement: SpecialOrdersBoardKeep.ReachMetric),

        // Keep Grandpa's Shed (Jeff, 2026-11-05): Stardew Valley Expanded's repaired shed stays
        // repaired across the rewind, empty. Offered only with SVE installed (WalletKeepTable.RequiredModFor).
        // Reach: Robin's "all done" scene has played this loop.
        new UpgradeDefinition(SveUnlocks.KeepShedId, UpgradeCategory.Buildings, SveUnlocks.KeepShedCost,
            metaRequirement: null, runReachRequirement: WalletKeepTable.EventMetric + ":" + SveUnlocks.ShedCompleteEvent),

        // Seven Deadly Sins' paid areas (2026-11-05): its Unlockable Bundles are paid again each loop
        // unless kept. Offered only with the mod installed (WalletKeepTable.RequiredModFor).
        // Reach: the bundle is paid this loop (the cliff row needs the second of its two).
        new UpgradeDefinition(SdsUnlocks.KeepCliffRoadId, UpgradeCategory.Buildings, SdsUnlocks.KeepCliffRoadCost,
            metaRequirement: null, runReachRequirement: SdsUnlocks.BundleReachMetric + ":" + SdsUnlocks.CliffBundle),
        new UpgradeDefinition(SdsUnlocks.KeepOldMineId, UpgradeCategory.Buildings, SdsUnlocks.KeepOldMineCost,
            metaRequirement: null, runReachRequirement: SdsUnlocks.BundleReachMetric + ":" + SdsUnlocks.OldMineBundle),

        // Keep Coastal Guild (Jeff, 2026-11-18): Sword and Sorcery's guild in East Scarp stands from
        // day 1. Offered only with the mod installed (WalletKeepTable.RequiredModFor).
        // Reach: the guild was built this loop (the building order's reward mail).
        new UpgradeDefinition(SnsUnlocks.KeepCoastalGuildId, UpgradeCategory.Buildings, SnsUnlocks.KeepCoastalGuildCost,
            metaRequirement: null, runReachRequirement: WalletKeepTable.MailMetric + ":" + SnsUnlocks.GuildMail),

        // (Keep Pet moved to the Animals tab, UpgradeCatalogAnimals, 2026-10-09.)

        // Keep Farm Decor (spec 2026-10-01, Jeff): paths, fences, lights, signs, decorations (no furniture)
        // back on the same tiles. Above Keep Pet: paths give a speed boost and the layout saves clearing.
        new UpgradeDefinition(FarmDecorKeep.UpgradeId, UpgradeCategory.Buildings, FarmDecorKeep.Cost),

        // Keep Farmhouse Furniture (spec 2026-10-01, Addendum 2, Jeff): every furniture piece in the
        // farmhouse and cellar back at the same tile and rotation; non-cosmetic contents are wiped.
        new UpgradeDefinition(FarmhouseFurnitureKeep.UpgradeId, UpgradeCategory.Buildings, FarmhouseFurnitureKeep.Cost),

        // Gifts of the Junimos (Jeff, 2026-08-29): keep a Community Center room's world reward
        // across loops, one row per room, never the Bulletin Board. Priced on a shared ladder
        // (GiftLadder): every Gift owned raises the price of the rest, 1,000 JP up to 5,000. The
        // reset restores only the room's completion mail (WorldResetService.RestoreKeptGifts), so
        // the bundles stay on the board, still pay, and vanilla never re-sends the letter that
        // plays the repair scene. The bus row keeps its id and waives no Vault payment; its reach
        // is every Vault bundle on the board paid or the Vault room repaired (VaultRules.IsBusRepaired).
        // Reach is the ROOM's bundles all complete on the live board (room:), not the completion
        // mail: a room finished on the Fail day has its letter still in mailForTomorrow, which the
        // fail-night purge strips before the perk screen opens (review 2026-08-29).
        new UpgradeDefinition(GiftLadder.KeepGreenhouseId, UpgradeCategory.Gifts, GiftLadder.BaseCost,
            metaRequirement: null, runReachRequirement: "room:Pantry"),
        new UpgradeDefinition(GiftLadder.KeepQuarryBridgeId, UpgradeCategory.Gifts, GiftLadder.BaseCost,
            metaRequirement: null, runReachRequirement: "room:CraftsRoom"),
        new UpgradeDefinition(GiftLadder.KeepBoulderClearedId, UpgradeCategory.Gifts, GiftLadder.BaseCost,
            metaRequirement: null, runReachRequirement: "room:FishTank"),
        new UpgradeDefinition(GiftLadder.KeepMinecartsId, UpgradeCategory.Gifts, GiftLadder.BaseCost,
            metaRequirement: null, runReachRequirement: "room:BoilerRoom"),
        new UpgradeDefinition(VaultRules.KeepBusUnlockedId, UpgradeCategory.Gifts, GiftLadder.BaseCost,
            metaRequirement: null, runReachRequirement: VaultRules.BusReachMetric),

        // Wards (spec 2026-09-09 darkness pushback, Jeff's ruling the same day): the Junimos can
        // protect your crops, one Ward of the Fields per blighted season. They cannot protect the
        // Community Center: reversion and tampering answer only to their config switches. A ward
        // covers crops in the ground, not chests. No prerequisites, no reach gate.
        new UpgradeDefinition(Sabotage.WardIds.CropsSummer, UpgradeCategory.Wards, Sabotage.WardIds.CropsSummerCost),
        new UpgradeDefinition(Sabotage.WardIds.CropsFall, UpgradeCategory.Wards, Sabotage.WardIds.CropsFallCost),
        new UpgradeDefinition(Sabotage.WardIds.CropsWinter, UpgradeCategory.Wards, Sabotage.WardIds.CropsWinterCost),
        // Circle of Warding: three on a ladder, each tier needs the one before.
        new UpgradeDefinition(Sabotage.WardIds.Circle1, UpgradeCategory.Wards, Sabotage.WardIds.Circle1Cost),
        new UpgradeDefinition(Sabotage.WardIds.Circle2, UpgradeCategory.Wards, Sabotage.WardIds.Circle2Cost, Sabotage.WardIds.Circle1),
        new UpgradeDefinition(Sabotage.WardIds.Circle3, UpgradeCategory.Wards, Sabotage.WardIds.Circle3Cost, Sabotage.WardIds.Circle2),
        };
        // Animals tab (spec 2026-10-09): the animal powers, then the moved animal keeps (Keep Pet,
        // Keep Horse, Coop / Barn / Silo, Start with, Herd Book), ids and prices unchanged.
        entries.AddRange(AnimalUpgradeRows.Build(HerdBookCosts));
        entries.AddRange(UpgradeCatalogGenerators.LoadoutToolKeeps());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverSkillLevelKeeps());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverMineElevatorKeeps());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverMasteryKeeps());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverBookKeeps());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverWalletKeeps());
        entries.AddRange(YearTwo.WayKeeps.Rows());
        entries.AddRange(YearTwo.YearTwoPowers.Rows());
        entries.AddRange(YearTwo.Descent.Rows());
        entries.AddRange(UpgradeCatalogGenerators.CarryoverStardropKeeps());
        entries.AddRange(UpgradeCatalogGenerators.EfficiencyExpBoosts());
        entries.AddRange(GearPowers.Rows());
        entries.AddRange(AfterWinPowers.Rows());
        return entries;
    }
}
