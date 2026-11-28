using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.Availability;

// ---- Raw boundary records for the Phase 2 effort rules. Ids are QUALIFIED ("(O)24"); the
// ---- glue (Loop/GameEffortData) normalises them. Objects are keyed by BARE id like the pools.

/// <summary>One Data/Objects GeodeDrops row (or one row of the code-only default table).</summary>
public sealed record RawGeodeDrop(string GeodeItemId, string ItemId, double Chance, bool FromDefaultTable = false);

/// <summary>One Data/Monsters drop-table pair, with the monster it belongs to. A supported mod's layer
/// adds rows a framework drops in code (<see cref="Lexicon.LayerMonsterDrop"/>); only such a row has a
/// <see cref="Season"/> (null = all year) and <see cref="FromLayer"/> set; both are null on a data row, so they
/// stay out of the inputs hash. A layer's rows also size asks (<see cref="LayerDropBases"/>).</summary>
public sealed record RawMonsterDrop(string MonsterName, string ItemId, double Chance, Season? Season = null, bool? FromLayer = null);

/// <summary>One Data/Locations ArtifactSpots row, expanded to a single item id.</summary>
public sealed record RawArtifactSpot(string Location, string ItemId, double Chance);

/// <summary>One Data/Machines output rule trigger: what goes in, what comes out, how long.</summary>
public sealed record RawMachineRule(
    string MachineItemId, string? RequiredItemId, IReadOnlyList<string> RequiredTags,
    IReadOnlyList<string> OutputItemIds, int MinutesUntilReady, int DaysUntilReady);

/// <summary>One Data/Shops recipe row without a Condition: the recipe's output id (qualified), the
/// shop that sells it and its price. A recipe is dated by its shop as well as its price, so a row at a
/// festival stall or an unreached shop teaches nothing in year 1.</summary>
public sealed record RawRecipeShopRow(string ItemId, string ShopId, int Price);

/// <summary>One Data/FarmAnimals entry reduced to what the animal-product rule reads.</summary>
public sealed record RawFarmAnimal(
    string Name, string Building, int PurchasePrice, int DaysToProduce,
    IReadOnlyList<string> ProduceIds, IReadOnlyList<string> DeluxeProduceIds);

/// <summary>One Data/Buildings entry: its name and what it upgrades from.</summary>
public sealed record RawBuilding(string Name, string? BuildingToUpgrade);

/// <summary>One Data/CookingRecipes entry: ingredient ids (a negative id is a category ref),
/// the output id and the unlock condition field.</summary>
public sealed record RawCookingRecipe(
    string Name, IReadOnlyList<string> IngredientIds, string OutputItemId, string UnlockCondition,
    IReadOnlyList<int>? IngredientCounts = null)
{
    /// <summary>The qualified id of the only station that makes this dish (a layer's
    /// ExclusiveCookingStations), or null for the kitchen. Left out of the JSON when null.</summary>
    public string? Station { get; init; }

    /// <summary>How many of ingredient i the recipe takes; 1 when the data gave no count.</summary>
    public int CountOf(int i) => IngredientCounts != null && i < IngredientCounts.Count ? Math.Max(1, IngredientCounts[i]) : 1;
}

/// <summary>One (id, count) ingredient of a crafting recipe. A negative id is a category ref.</summary>
public sealed record RecipeIngredient(string Id, int Count);

/// <summary>One Data/CraftingRecipes entry whose output is an object (big-craftable recipes go to
/// <see cref="EffortData.MachineUnlocks"/> instead): the qualified output id, the ingredients and
/// the unlock condition field.</summary>
public sealed record CraftingRecipe(string Name, string OutputId, IReadOnlyList<RecipeIngredient> Ingredients, string Unlock);

/// <summary>One product a fish pond can yield, the population it needs and its row's daily
/// <c>Chance</c> (FishPondReward.Chance; 1 when the data gave none).</summary>
public sealed record RawFishPondProduct(string ItemId, int RequiredPopulation, double Chance = 1.0);

/// <summary>One Data/FishPondData entry: which fish (by tags) and what they produce.</summary>
public sealed record RawFishPondRule(IReadOnlyList<string> RequiredTags, IReadOnlyList<RawFishPondProduct> Products);

/// <summary>One Data/WildTrees entry reduced to what chopping and shaking yield: the seed when its
/// shake or chop chance is above zero, Wood when DropWoodOnChop, and the unconditional ChopItems
/// rows (a row's Season, when set, is the only condition kept; rows with a Condition are dropped
/// by the glue). <paramref name="SeedPlantable"/> is the entry's own flag: a tree whose seed cannot be
/// planted (or that has none) is never grown by the player.</summary>
public sealed record RawWildTree(string TreeId, string? SeedItemId, double SeedOnShakeChance, double SeedOnChopChance,
    bool DropsWood, IReadOnlyList<RawWildTreeDrop> ChopItems, bool SeedPlantable = true);

/// <summary>One Data/WildTrees ChopItems row.</summary>
public sealed record RawWildTreeDrop(string ItemId, double Chance, Season? Season);

/// <summary>A full-grown wild tree standing in the live world when the save loaded: its type and
/// its map.</summary>
public sealed record RawWildTreeSpot(string TreeId, string Location);

/// <summary>One Data/WildTrees TapItems row: which tree, what item, how many nights.</summary>
public sealed record RawTapItem(string TreeId, string ItemId, int Days);

/// <summary>One Data/Crops entry reduced to growth facts. <paramref name="SeedItemId"/> is the
/// entry's key (Data/Crops is keyed by seed), null in hand-built rows.</summary>
public sealed record RawCropGrowth(string HarvestItemId, int GrowthDays, bool Regrows, bool Trellis, IReadOnlyList<Season> Seasons,
    string? SeedItemId = null)
{
    /// <summary>Also the constructor JSON reads through (a record with two constructors needs one
    /// named); the seasons and seed id are then set from their own properties.</summary>
    [System.Text.Json.Serialization.JsonConstructor]
    public RawCropGrowth(string harvestItemId, int growthDays, bool regrows, bool trellis)
        : this(harvestItemId, growthDays, regrows, trellis, System.Array.Empty<Season>()) { }
}

/// <summary>Everything the effort rules read, snapshotted from the game's own data tables by the
/// mod at SaveLoaded (Loop/GameEffortData). Core never touches Game1; tests hand-build these.</summary>
public sealed class EffortData
{
    public IReadOnlyDictionary<string, RawObjectEntry> Objects { get; init; } = new Dictionary<string, RawObjectEntry>();
    public IReadOnlyList<RawGeodeDrop> GeodeDrops { get; init; } = new List<RawGeodeDrop>();
    private IReadOnlyList<RawMonsterDrop> _monsterDrops = new List<RawMonsterDrop>();
    public IReadOnlyList<RawMonsterDrop> MonsterDrops { get => _monsterDrops; init => _monsterDrops = value; }

    /// <summary>This data with <paramref name="extra"/> after its own monster drops (a supported mod's
    /// layer rows for drops a framework adds in code); every other member shared.</summary>
    public EffortData WithMonsterDrops(IEnumerable<RawMonsterDrop> extra)
    {
        var copy = (EffortData)MemberwiseClone();
        copy._monsterDrops = MonsterDrops.Concat(extra).ToList();
        return copy;
    }

    public IReadOnlyList<RawArtifactSpot> ArtifactSpots { get; init; } = new List<RawArtifactSpot>();
    /// <summary>Each object's own Data/Objects ArtifactSpotChances (map to chance), one row per map.
    /// Read only for an item nothing else places (EffortComposer.OwnDigSpots).</summary>
    public IReadOnlyList<RawArtifactSpot> ObjectArtifactSpots { get; init; } = new List<RawArtifactSpot>();
    public IReadOnlyList<RawMachineRule> MachineRules { get; init; } = new List<RawMachineRule>();
    public IReadOnlyDictionary<string, string> MachineUnlocks { get; init; } = new Dictionary<string, string>();
    /// <summary>The cheapest recipe price per output id across every shop. Machine recipes read it;
    /// dishes and crafted objects read <see cref="RecipeShopRows"/>, which keeps the shop.</summary>
    public IReadOnlyDictionary<string, int> RecipePrices { get; init; } = new Dictionary<string, int>();
    /// <summary>Every unconditioned Data/Shops recipe row with its shop, in Data/Shops order. Empty in
    /// data recorded before the shop was kept (and in hand-built data), where the dish and crafting
    /// rules fall back to <see cref="RecipePrices"/> alone.</summary>
    public IReadOnlyList<RawRecipeShopRow> RecipeShopRows { get; init; } = new List<RawRecipeShopRow>();
    public IReadOnlyList<RawFarmAnimal> Animals { get; init; } = new List<RawFarmAnimal>();
    public IReadOnlyList<RawBuilding> Buildings { get; init; } = new List<RawBuilding>();
    public IReadOnlyList<RawCookingRecipe> CookingRecipes { get; init; } = new List<RawCookingRecipe>();
    /// <summary>Data/CraftingRecipes entries that make objects (not big craftables).</summary>
    public IReadOnlyList<CraftingRecipe> CraftingRecipes { get; init; } = new List<CraftingRecipe>();
    public IReadOnlyList<RawFishPondRule> FishPonds { get; init; } = new List<RawFishPondRule>();
    public IReadOnlyList<RawCropGrowth> Crops { get; init; } = new List<RawCropGrowth>();
    public IReadOnlyList<RawSpawnEntry> ForageSpawns { get; init; } = new List<RawSpawnEntry>();

    /// <summary>Per-location daily forage spawn rates, for the yield simulator. Empty for callers
    /// that only need obtainability (the effort rules never read it).</summary>
    public IReadOnlyList<RawLocationForageRate> ForageRates { get; init; } = new List<RawLocationForageRate>();
    public IReadOnlyList<RawTapItem> TapItems { get; init; } = new List<RawTapItem>();
    /// <summary>Data/WildTrees: seed, wood and chop drops per tree type.</summary>
    public IReadOnlyList<RawWildTree> WildTrees { get; init; } = new List<RawWildTree>();
    /// <summary>Full-grown wild trees in the live world at load, by type and map.</summary>
    public IReadOnlyList<RawWildTreeSpot> WildTreeSpots { get; init; } = new List<RawWildTreeSpot>();
    /// <summary>Data/FruitTrees: sapling, fruit and fruiting seasons per tree.</summary>
    public IReadOnlyList<RawFruitTree> FruitTrees { get; init; } = new List<RawFruitTree>();
    /// <summary>Data/TV/CookingChannel: recipe name to episode index (1 to 32).</summary>
    public IReadOnlyDictionary<string, int> CookingChannel { get; init; } = new Dictionary<string, int>();

    /// <summary>The wild tree spots in ordinal order of map, then tree type. The game reads them map
    /// by map in Game1.locations order, which differs between a fresh farm and a loaded save, and the
    /// first spot of the earliest week names the map a tree's basis shows.</summary>
    public static IReadOnlyList<RawWildTreeSpot> SortedSpots(IEnumerable<RawWildTreeSpot> spots)
        => (spots ?? Array.Empty<RawWildTreeSpot>())
            .OrderBy(s => s?.Location ?? "", StringComparer.Ordinal)
            .ThenBy(s => s?.TreeId ?? "", StringComparer.Ordinal)
            .ToList();

    /// <summary>This data with every dictionary member in ordinal key order, the wild tree spots (the
    /// one list read by walking the live maps) by <see cref="SortedSpots"/>, and every other member
    /// shared, for <see cref="Lexicon.AvailabilityInputs"/>: the availability stamp must not depend on
    /// the order the game fills them in. The shared lists come from Data assets, read in the same
    /// order on every load. A member added here must be added to this copy too (a test checks every
    /// one).</summary>
    /// <param name="weeks">When set, wild tree spots on maps the walk gives no week are left out: no rule
    /// reads them (<see cref="WildTreeAvailability.EarliestPlace"/> skips and does not count such a map),
    /// so trees that come and go on a festival or scene map must not change the stamp.</param>
    internal EffortData Ordered(LocationWeeks? weeks = null) => new()
    {
        Objects = OrdinalOrder.Of(Objects)!,
        GeodeDrops = GeodeDrops,
        MonsterDrops = MonsterDrops,
        ArtifactSpots = ArtifactSpots,
        ObjectArtifactSpots = ObjectArtifactSpots,
        MachineRules = MachineRules,
        MachineUnlocks = OrdinalOrder.Of(MachineUnlocks)!,
        RecipePrices = OrdinalOrder.Of(RecipePrices)!,
        RecipeShopRows = RecipeShopRows,
        Animals = Animals,
        Buildings = Buildings,
        CookingRecipes = CookingRecipes,
        CraftingRecipes = CraftingRecipes,
        FishPonds = FishPonds,
        Crops = Crops,
        ForageSpawns = ForageSpawns,
        ForageRates = ForageRates,
        TapItems = TapItems,
        WildTrees = WildTrees,
        WildTreeSpots = SortedSpots(weeks == null
            ? WildTreeSpots
            : WildTreeSpots.Where(s => s != null && weeks.TryGet(s.Location ?? "", out _))),
        FruitTrees = FruitTrees,
        CookingChannel = OrdinalOrder.Of(CookingChannel)!,
    };
}

/// <summary>Copies of string-keyed dictionaries that enumerate (and so serialise) in ordinal key
/// order whatever order they were filled in.</summary>
internal static class OrdinalOrder
{
    /// <summary>A sorted copy of <paramref name="source"/>, or null for null. Keys are compared
    /// ordinally, as every id table in the availability inputs is.</summary>
    public static IReadOnlyDictionary<string, T>? Of<T>(IReadOnlyDictionary<string, T>? source)
    {
        if (source == null) return null;
        var sorted = new SortedDictionary<string, T>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, T> pair in source) sorted.Add(pair.Key, pair.Value);
        return sorted;
    }
}
