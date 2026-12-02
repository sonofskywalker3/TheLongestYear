using System;
using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>One candidate item of a generation pool. Seasons empty = obtainable in every
/// season; Locations populated only for fish (spawn locations, used to keep a fish
/// bundle's habitat identity when re-rolling). Category is the Data/Objects category
/// (-4 = a real fish; 0 when unknown or hand-built). Ids are QUALIFIED ("(O)24").</summary>
public sealed record PoolItem(
    string ItemId,
    int Price,
    int Weight,
    IReadOnlyList<Season> Seasons,
    IReadOnlyList<string> Locations,
    int Category = 0);

/// <summary>The per-domain candidate pools for one generation, derived from the game's
/// own data tables at generation time (SVE-proof by construction — spec). Lists are
/// ordinal-ordered by ItemId so seeded sampling is deterministic across runs.
///
/// A record, so a pass that rewrites some of the pools (<see cref="RarityBias"/>) can say
/// <c>pools with { Crops = ... }</c> and carry every property it does not name by
/// construction. Building a fresh instance property by property is how the rarity pass used to
/// silently drop whatever was added later (final review, 2026-08-29).</summary>
public sealed record ItemPools
{
    /// <summary>The stored catch model (<see cref="CatchRate"/>) from the lexicon
    /// variant this load was served or built: what the fish ask sizes read. Empty until it is set.</summary>
    public IReadOnlyDictionary<string, CatchRate> CatchRates { get; init; }
        = new Dictionary<string, CatchRate>(StringComparer.Ordinal);

    public IReadOnlyList<PoolItem> Crops { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Fish { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> CrabPot { get; init; } = new List<PoolItem>();

    /// <summary>Rod fish kept out of <see cref="Fish"/> only by their ExcludeFromRandomSale flag
    /// (every Stardew Valley Expanded fish), with the seasons and locations of their datable spawn
    /// rows. Never sampled: the availability model reads them so a board that asks for one (a
    /// cross-mod bundle, a custom board with mod items) gets its real week.</summary>
    public IReadOnlyList<PoolItem> UnpooledFish { get; init; } = new List<PoolItem>();

    /// <summary>When each map can first be reached, walked from the farm through the maps' own
    /// doors (<see cref="Availability.LocationWeeks"/>). Null = not read (hand-built pools, or the
    /// read failed): rules fall back to <see cref="Availability.LocationGating"/>'s names alone.</summary>
    public Availability.LocationWeeks? LocationWeeks { get; init; }

    /// <summary>The earliest week a walkable shop sells each item (<see cref="Availability.ShopWeeks"/>).
    /// Null = not read: the rules that need it (fruit trees, crop seeds) place nothing from it.</summary>
    public Availability.ShopWeeks? ShopWeeks { get; init; }

    /// <summary>Another mod's Mixed Seeds pool and the crops its seeds grow (<see cref="MixedSeedInputs"/>);
    /// null when no mod keeps one.</summary>
    public MixedSeedInputs? MixedSeeds { get; init; }
    public IReadOnlyList<PoolItem> Forage { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> MonsterDrops { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Metals { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> ArtisanGoods { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Artifacts { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Books { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Saplings { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> GeodeMinerals { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> Cooking { get; init; } = new List<PoolItem>();
    public IReadOnlyList<PoolItem> TapperGoods { get; init; } = new List<PoolItem>();

    /// <summary>Item -> earliest obtainable season, for every pool item whose earliest
    /// season is later than Spring. Feeds the season-gate ramp clamp so re-rolled
    /// bundles can never be demanded before their items exist (spec safety rule).</summary>
    public IReadOnlyDictionary<string, Season> DerivedSeasonPins { get; init; }
        = new Dictionary<string, Season>();

    /// <summary>Qualified ids that can carry a silver/gold quality ask: crop harvests,
    /// rod-caught non-jelly fish, and spawned forage in a forage category (the game's own
    /// isForage() test). Null = no eligibility data (hand-built pools in tests): the filler
    /// then allows quality as before. Nexus 1122358 follow-ups (gold Fiber, gold River
    /// Jelly, silver Tea Leaves), 2026-08-25.</summary>
    public IReadOnlySet<string>? QualityEligibleIds { get; init; }

    /// <summary>Rod-caught fish that would carry a star but only bite in water too shallow for
    /// one (<see cref="FishStarDepth"/>: the Forest waterfall pool's Goby). Left out of
    /// <see cref="QualityEligibleIds"/>; the load-time repair lowers any starred ask for one.</summary>
    public IReadOnlySet<string> ShallowWaterFishIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Qualified ids of every Data/Fish "trap" row (crab-pot catches). The weekly-goal
    /// sampler allows at most one of these per theme list (Jeff, 2026-08-28).</summary>
    public IReadOnlySet<string> TrapFishIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Qualified ids of every jelly the fish pool carries (Jeff, 2026-10-05: "jellies are
    /// an ingredient, not a fish"). Marked in Data/Objects by carrying BOTH the "fish_nonfish" and
    /// "counts_as_fish_catch" context tags: Seaweed and the algae carry only the first, real fish
    /// neither. No fish bundle asks for these (FishBundleCandidates.WithoutJellies);
    /// they stay in <see cref="Fish"/> for everything else. Empty in hand-built pools, where the
    /// id-suffix check (<see cref="ItemPoolBuilder.IsJelly"/>) still catches the vanilla three.</summary>
    public IReadOnlySet<string> JellyIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Qualified ids of every fruit a Data/FruitTrees tree grows. The weekly-goal
    /// sampler allows at most one of these per theme list (Jeff, 2026-08-29).</summary>
    public IReadOnlySet<string> FruitTreeFruitIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Raw Data/Fish rows keyed by UNQUALIFIED item id, for the availability model.
    /// The pools themselves carry qualified ids; this table mirrors the game's own keying.</summary>
    public IReadOnlyDictionary<string, RawFishEntry> FishRows { get; init; }
        = new Dictionary<string, RawFishEntry>();

    /// <summary>Every vetted Data/Objects item, bucketed by <see cref="ItemKind"/> (Other
    /// included). Trophy is built from <see cref="AuthoredBundleCatalog.GilTrophies"/> directly
    /// (hats and weapons have no Data/Objects row).</summary>
    public IReadOnlyDictionary<ItemKind, IReadOnlyList<PoolItem>> ByKind { get; init; }
        = new Dictionary<ItemKind, IReadOnlyList<PoolItem>>();

    /// <summary>Vetted items indexed by each Data/Objects context tag starting with
    /// "color_" (e.g. "color_red").</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PoolItem>> ColourTags { get; init; }
        = new Dictionary<string, IReadOnlyList<PoolItem>>();

    /// <summary>Vetted items whose known catalog seasons are exactly Winter.</summary>
    public IReadOnlyList<PoolItem> WinterOnly { get; init; } = new List<PoolItem>();

    /// <summary>Qualified ids this generation must never ask for: the built-in exclude list, the
    /// config exclude list and the save-specific exclusions (Easy's year-2 crops) together. The
    /// pools already leave them out; this set is what lets a consumer that reads ids from OUTSIDE
    /// the pools (a bundle's own vanilla ids, in <see cref="BundlePoolRecipes"/>) tell "excluded on
    /// purpose" from "merely unknown to the pools" and refuse to re-admit the first
    /// (final review, 2026-08-29). Empty = no exclusion data (hand-built pools in tests).</summary>
    public IReadOnlySet<string> ExcludedIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <summary>Which item pool a picked bundle's slots re-roll from. None = keep the
/// bundle's vanilla slots (money bundles only, now that Recipe catches the rest).
/// Recipe = roll from the bundle's own <see cref="PoolRecipe"/> (its named recipe, else the
/// pool of its majority <see cref="ItemKind"/>).</summary>
public enum PoolDomain
{
    None, SeasonalCrops, QualityCrops, Fish, CrabPot, SeasonalForage,
    MonsterDrops, Metals, ArtisanGoods, Recipe,
}

/// <summary>A classified bundle: its domain plus the season filter for seasonal domains
/// (null = no season restriction).</summary>
public sealed record DomainMatch(PoolDomain Domain, Season? Season);

// ---- Raw boundary records: glue (GameDataPools) fills these from live game assets so
// ---- Core never references Game1/SMAPI types and the builder is fully unit-testable
// ---- (review-carried pool-provider-tests requirement).

/// <summary>Data/Objects entry essentials (key of the containing dictionary is the
/// UNQUALIFIED object id).</summary>
public sealed record RawObjectEntry(
    string Type, int Category, int Price, bool ExcludeFromRandomSale,
    IReadOnlyList<string> ContextTags, string Name = "");

/// <summary>Data/Crops entry: what harvesting yields + which seasons it grows in
/// (empty = any season, mirroring CropData.Seasons' empty default). HarvestMaxQuality
/// mirrors CropData.HarvestMaxQuality: null = uncapped (vanilla default), 0 = the game
/// clamps the harvest to base quality (e.g. Fiber) so it can never carry a quality ask.</summary>
/// <remarks><paramref name="SeedItemId"/> is the row's KEY (Data/Crops is keyed by seed id),
/// which is how a crop's reachability is traced: you cannot grow what you cannot plant.
/// Optional because hand-built test pools and the curated CropPoolAdditions have no seed.</remarks>
public sealed record RawCropEntry(
    string HarvestItemId, IReadOnlyList<Season> Seasons, int? HarvestMaxQuality = null,
    string? SeedItemId = null);

/// <summary>One Data/Locations spawn entry (LocationData.Forage or LocationData.Fish):
/// Season null = any season unless the Condition string names seasons.
///
/// <paramref name="Chance"/> is SpawnForageData.Chance, the per-spawn probability the game rolls
/// AFTER picking this entry out of the location's candidate list (decompile
/// GameLocation.spawnObjects: <c>r.ChooseFrom(possibleForage)</c> then <c>r.NextBool(forage.Chance)</c>).
/// The pool/effort rules only ask "can this item appear at all", so they ignore it; the yield
/// simulator needs it, because an entry at Chance 0.15 is worth a sixth of one at 1.0. Defaults to
/// 1.0, which is both the game's default and the right no-op for every caller that does not set it.
///
/// <paramref name="MaxClearWater"/> is, for a fish row, the deepest clear-water distance a cast
/// can reach where the row bites, read from the live map (<see cref="FishCastReach"/>); null when
/// the map could not be read. It decides whether the fish may carry a star (<see cref="FishStarDepth"/>).</summary>
public sealed record RawSpawnEntry(
    string ItemId, Season? Season, string? Condition, string Location, double Chance = 1.0,
    int? MaxClearWater = null);

/// <summary>The three Data/Locations knobs that decide how much forage a location produces in a
/// day (decompile GameLocation.spawnObjects + LocationData): the game rolls
/// <c>Random(MinDaily, MaxDaily + 1)</c> spawn attempts, capped so the map never holds more than
/// <paramref name="MaxAtOnce"/> spawned forage at a time. Game defaults are 1 / 4 / 6.
///
/// The cap only binds when forage is left lying about; a player who clears a map every day keeps
/// <c>numberOfSpawnedObjectsOnMap</c> near zero, which is exactly the "checked everywhere every
/// day" assumption the yield simulator is built on.</summary>
public sealed record RawLocationForageRate(
    string Location, int MinDaily, int MaxDaily, int MaxAtOnce);

/// <summary>One monster drop-table item (Data/Monsters field 6; chance not needed —
/// pools care about obtainability, not drop rate).</summary>
public sealed record RawMonsterDropEntry(string ItemId);

/// <summary>One Data/FruitTrees entry's sapling item id (unqualified) — feeds the
/// Saplings pool — plus the fruit item ids the tree grows (weekly-goal fruit cap). Fruit tree saplings are shop items, not seasonal spawns, so no
/// season data travels with this record (empty/any season).</summary>
public sealed record RawFruitTreeEntry(string SaplingItemId, IReadOnlyList<string>? FruitItemIds = null);

/// <summary>One geode drop-table item id (unqualified) — feeds the GeodeMinerals pool,
/// merged with a curated default-mineral list (the vanilla default geode table is code,
/// not data) and then filtered to exclude gem-category items.</summary>
public sealed record RawGeodeDropEntry(string ItemId);

/// <summary>One warp edge between two locations, as the world actually connects them.
/// Direction is recorded but the reachability walk treats edges as two-way: vanilla interiors
/// frequently declare the door on one side only. <paramref name="NpcOnly"/>: a warp only villagers
/// take (the map's NPCWarp property; GameLocation.updateWarps reads it into the same list as Warp,
/// and isCollidingWithWarp skips it for the farmer). The dated walk (LocationWeeks) leaves those
/// out; the connectivity walk (ReachabilityGraph) keeps them, since it only condemns a map that
/// nothing at all connects to the world.</summary>
public sealed record RawLocationLink(string From, string To, bool NpcOnly = false);

/// <summary>One Data/Shops stock line. <paramref name="IsRecipe"/> is the shop entry's own
/// IsRecipe flag: such a line teaches a recipe rather than selling the item, so it is a source of
/// the KNOWLEDGE, never of the item itself. <paramref name="LockedAfterYearOne"/> marks a line whose
/// Condition needs year 2 or later (<see cref="Availability.YearOneCondition"/>): a known route, but
/// a closed one in a loop that never leaves year 1. <paramref name="RandomPick"/> marks one item a
/// filtered <c>RANDOM_ITEMS (O)</c> line can draw (Cornucopia's cart seed lines): the shop may offer
/// it, so it is a year-1 source for <see cref="Availability.ShopWeeks.UnplacedItems"/>, but a lottery
/// proves no week and no reachability (<see cref="Availability.ItemQueryRules"/>). <paramref name="Condition"/>
/// is the line's own Condition text, read only to match a layer's daily pick
/// (<see cref="Availability.RandomShopPicks"/>).</summary>
public sealed record RawShopListing(string ItemId, string ShopId, bool IsRecipe = false, bool LockedAfterYearOne = false,
    bool RandomPick = false, string? Condition = null, string? TradeItemId = null);

/// <summary>Where a shop can actually be opened. A shop with no known placement leaves everything
/// it sells allowed, per the conservative rule.</summary>
public sealed record RawShopPlacement(string ShopId, string LocationName);

/// <summary>One cooking or crafting recipe. <paramref name="Unlock"/> is the raw unlock-conditions
/// field from Data/CookingRecipes ("default", "s Farming 3", "f Robin 7", "l", or "none").</summary>
public sealed record RawRecipeEntry(
    string OutputItemId, IReadOnlyList<string> IngredientItemIds, string Unlock);

/// <summary>One Data/FarmAnimals entry as a reachability route. <paramref name="Buyable"/>: Marnie
/// sells it (PurchasePrice 0 or more), or a buyable animal's AlternatePurchaseTypes can hand it
/// out (Blue Chicken from White Chicken). <paramref name="EggItemIds"/>: what it hatches from in an
/// incubator. <paramref name="ProduceItemIds"/>: regular and deluxe produce.</summary>
public sealed record RawAnimalSource(
    string Name, bool Buyable, IReadOnlyList<string> EggItemIds, IReadOnlyList<string> ProduceItemIds);

/// <summary>One Data/Fish row, reduced to the fields the availability model gates on.
///
/// Field indices verified against the decompiled Android source, GameLocation.
/// CheckGenericFishRequirements: 1 = difficulty or the literal "trap", 5 = time spans,
/// 7 = weather, 9 = max depth, 12 = minimum fishing level. Do not reorder from memory.
///
/// Parse never throws. A row the game itself would reject degrades to zeros, and the fish then
/// scores as an easy year-round catch, which is the lenient direction.</summary>
public sealed record RawFishEntry(
    string ItemId, bool IsTrap, int Difficulty, string RawTimeSpans,
    string Weather, int MaxDepth, int MinFishingLevel)
{
    private const int DifficultyIndex = 1;
    private const int TimeSpansIndex = 5;
    private const int WeatherIndex = 7;
    private const int MaxDepthIndex = 9;
    private const int MinFishingLevelIndex = 12;
    private const string TrapMarker = "trap";
    /// <summary>Game clock for 6pm: the earliest a "night" biting window may open.</summary>
    public const int NightStart = 1800;

    /// <summary>True when every biting window opens at or after <paramref name="nightStart"/>,
    /// i.e. the fish cannot be caught earlier in the day. A row with no parseable window is
    /// open all day, so false; a trap fish has no window, so false.</summary>
    public bool IsNightOnly(int nightStart = NightStart)
    {
        string[] parts = (RawTimeSpans ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool anyWindow = false;
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            if (!int.TryParse(parts[i], out int start))
                return false;
            anyWindow = true;
            if (start < nightStart)
                return false;
        }
        return anyWindow;
    }

    private const int ClockHundred = 100;
    private const double MinutesPerHour = 60.0;
    /// <summary>What <see cref="DailyWindowHours"/> reports for a row with no biting window: open all day.</summary>
    public const double AllDayHours = 24.0;

    /// <summary>Total hours a day this fish bites: the sum of every Data/Fish time range (game
    /// clock, so 1800 2600 is 6pm to 2am, 8 hours). A row with no parseable window is open all
    /// day (<see cref="AllDayHours"/>), the lenient direction.</summary>
    public double DailyWindowHours()
    {
        string[] parts = (RawTimeSpans ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int minutes = 0;
        bool anyWindow = false;
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            if (!int.TryParse(parts[i], out int start) || !int.TryParse(parts[i + 1], out int end))
                return AllDayHours;
            anyWindow = true;
            minutes += ClockMinutes(end) - ClockMinutes(start);
        }
        return anyWindow ? minutes / MinutesPerHour : AllDayHours;
    }

    private static int ClockMinutes(int clock)
        => clock / ClockHundred * (int)MinutesPerHour + clock % ClockHundred;

    public static RawFishEntry Parse(string itemId, string? row)
    {
        string[] fields = (row ?? "").Split('/');
        bool isTrap = Field(fields, DifficultyIndex) == TrapMarker;
        return new RawFishEntry(
            ItemId: itemId,
            IsTrap: isTrap,
            Difficulty: isTrap ? 0 : Int(fields, DifficultyIndex),
            RawTimeSpans: isTrap ? "" : Field(fields, TimeSpansIndex),
            Weather: isTrap ? "" : Field(fields, WeatherIndex),
            MaxDepth: isTrap ? 0 : Int(fields, MaxDepthIndex),
            MinFishingLevel: isTrap ? 0 : Int(fields, MinFishingLevelIndex));
    }

    private static string Field(string[] fields, int index)
        => index < fields.Length ? fields[index] : "";

    private static int Int(string[] fields, int index)
        => int.TryParse(Field(fields, index), out int value) ? value : 0;
}
