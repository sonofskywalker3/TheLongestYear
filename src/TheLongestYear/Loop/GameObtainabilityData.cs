using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Buildings;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.FishPonds;
using StardewValley.GameData.FruitTrees;
using StardewValley.GameData.GarbageCans;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Machines;
using StardewValley.GameData.Objects;
using StardewValley.GameData.Shops;
using StardewValley.GameData.WildTrees;
using TheLongestYear.Core;
using TheLongestYear.Core.Obtainability;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.Loop
{
    /// <summary>Reads the live game data (including other mods' edits) into the obtainability model's
    /// input records (spec 2026-09-14-item-obtainability). Blind: this class reads Data assets only and
    /// never consults the mod's own item tables. <see cref="Build"/> is the list of sections, one per
    /// Data asset; the line-format parsers each section uses live in
    /// <see cref="GameObtainabilityParsing"/>.</summary>
    internal sealed class GameObtainabilityData
    {
        private const int FishDifficultyField = 1;
        private const int FishTimeField = 5;
        private const int FishWeatherField = 7;
        private const int FishMinLevelField = 12;
        private const int FishMaxDepthField = 9;
        private const int FishBaseChanceField = 10;
        private const int FishDepthMultiplierField = 11;
        private const string TrapMarker = "trap";
        private const int MonsterDropField = 6;
        private const string PreviousOutputTapId = "PREVIOUS_OUTPUT_ID";
        private const string AnyCan = "*";
        private const double MinutesPerDay = 1440.0;
        /// <summary>The incubator's default when an animal row leaves IncubationTime unset (Object.cs 2235):
        /// overrideMinutesUntilReady = animalData.IncubationTime > 0 ? animalData.IncubationTime : 9000.</summary>
        private const int DefaultIncubationMinutes = 9000;

        /// <summary>Locations that only exist while a minigame runs (the fishing minigame's own scene):
        /// they are never a real map to spawn or fish in, so they are dropped from the model entirely.</summary>
        private static readonly HashSet<string> MinigameLocations = new(StringComparer.Ordinal) { "fishingGame" };

        private readonly IMonitor _monitor;
        private readonly List<string> _failed = new();

        public GameObtainabilityData(IMonitor monitor) => _monitor = monitor;

        /// <summary>What a spawn entry gives (<see cref="GameObtainabilityParsing.Entries"/>), with a
        /// RANDOM_ITEMS or ALL_ITEMS object set narrowed by its PerItemCondition through the game's own
        /// resolver (<see cref="FilteredItemQuery"/>).</summary>
        private IEnumerable<(string Id, bool IsRandom)> Spawned(string itemId, List<string> randomItemIds, string perItemCondition)
        {
            foreach ((string id, bool random) in GameObtainabilityParsing.Entries(itemId, randomItemIds))
                foreach (var entry in FilteredItemQuery.Expand(id, random, perItemCondition,
                             (q, c) => GameItemQueries.Resolve(q, c, _monitor, nameof(GameObtainabilityData))))
                    yield return entry;
        }

        /// <summary>The SeedDropItems the game can ever drop, in order (PlantedTrees.ReachableSeedDrops:
        /// Tree.shake stops at the first that drops unless it has ContinueOnDrop).</summary>
        private static List<WildTreeSeedDropItemData> ReachableSeedDrops(List<WildTreeSeedDropItemData> drops)
        {
            if (drops == null) return null;
            var facts = drops.Select(d => new PlantedTrees.SeedDrop(
                d?.Chance ?? 0, d?.Season is StardewValley.Season s ? (CoreSeason)(int)s : (CoreSeason?)null, d?.Condition,
                d != null && IsPlainItem(d.ItemId) && (d.RandomItemId == null || d.RandomItemId.Count == 0) && string.IsNullOrWhiteSpace(d.PerItemCondition),
                d?.ContinueOnDrop ?? false)).ToList();
            IReadOnlyList<bool> reachable = PlantedTrees.ReachableSeedDrops(facts);
            return drops.Where((_, i) => reachable[i]).ToList();
        }

        /// <summary>One qualified item id, not an item query (a query can come up empty).</summary>
        private static bool IsPlainItem(string itemId)
            => !string.IsNullOrWhiteSpace(itemId) && itemId.StartsWith("(", StringComparison.Ordinal) && !itemId.Trim().Contains(' ');

        private void AddTreeDrops<T>(List<TreeDropRow> rows, string treeId, List<T> drops, TreeDropKind kind) where T : WildTreeItemData
        {
            foreach (T drop in drops ?? new List<T>())
                foreach ((string item, bool random) in Spawned(drop?.ItemId, drop?.RandomItemId, drop?.PerItemCondition))
                    rows.Add(new TreeDropRow(treeId, item, kind, GameObtainabilityParsing.MapSeason(drop.Season), drop.Chance, drop.Condition, random));
        }

        private static int IntField(string[] fields, int index)
            => int.TryParse(GameObtainabilityParsing.Field(fields, index), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        private static double DoubleField(string[] fields, int index)
            => double.TryParse(GameObtainabilityParsing.Field(fields, index), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;

        private const string LocationsAsset = "Data/Locations";
        private const string FishAsset = "Data/Fish";

        private static LocationSpawn FishSpawn(string location, SpawnFishData f, string item, bool random)
            => new(location, item, GameObtainabilityParsing.MapSeason(f.Season), f.Condition, f.Chance,
                Math.Max(0, f.CatchLimit), f.RequireMagicBait, f.MinFishingLevel, random,   // CatchLimit defaults to -1
                f.CanBeInherited,
                f.Precedence, string.IsNullOrWhiteSpace(f.FishAreaId) ? null : f.FishAreaId,
                f.MinDistanceFromShore, f.MaxDistanceFromShore, f.BobberPosition != null || f.PlayerPosition != null);

        private static FishRow ReadFishRow(string key, string value)
        {
            string[] fields = (value ?? "").Split('/');
            string id = BundleParsing.NormalizeItemId(key);
            bool trap = GameObtainabilityParsing.Field(fields, FishDifficultyField) == TrapMarker;
            int level = trap ? 0 : (int.TryParse(GameObtainabilityParsing.Field(fields, FishMinLevelField), out int l) ? l : 0);
            return new FishRow(id, trap, trap ? "" : GameObtainabilityParsing.Field(fields, FishWeatherField), level,
                trap ? "" : GameObtainabilityParsing.Field(fields, FishTimeField),
                trap ? 0 : IntField(fields, FishMaxDepthField), trap ? 0 : DoubleField(fields, FishBaseChanceField),
                trap ? 0 : DoubleField(fields, FishDepthMultiplierField));
        }

        public ObtainabilityInputs Build()
        {
            _failed.Clear();   // Build may be called again on a later save load; last run's failures are not this run's
            var objects = new Dictionary<string, ObjInfo>(StringComparer.Ordinal);
            var geodeDrops = new List<GeodeDropRow>();
            var defaultGeodes = new List<string>();
            var festivals = new Dictionary<string, FestivalDates>(StringComparer.Ordinal);
            var forage = new List<LocationSpawn>();
            var fish = new List<LocationSpawn>();
            var artifactSpots = new List<ArtifactSpotRow>();
            var fishRows = new Dictionary<string, FishRow>(StringComparer.Ordinal);
            var monsterDrops = new List<MonsterDropRow>();
            var crops = new List<CropRow>();
            var fruitTrees = new List<FruitTreeRow>();
            var shops = new List<ShopRow>();
            var machines = new List<MachineRow>();
            var recipes = new List<RecipeRow>();
            var cookingChannel = new Dictionary<string, int>(StringComparer.Ordinal);
            var animals = new List<AnimalRow>();
            var ponds = new List<PondRow>();
            var taps = new List<TapRow>();
            var treeDrops = new List<TreeDropRow>();
            var wildTrees = new List<WildTreeRow>();
            var garbage = new List<GarbageRow>();
            var buildings = new Dictionary<string, int>(StringComparer.Ordinal);
            var slayerQuests = new List<SlayerQuestRow>();

            Section("Objects", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, ObjectData>>("Data/Objects"))
                {
                    ObjectData o = kv.Value;
                    if (o == null) continue;
                    string id = BundleParsing.NormalizeItemId(kv.Key);
                    var tags = TheLongestYear.Core.Lexicon.PinnedFishData.Tags(kv.Key, ItemContextTagManager.GetBaseContextTags(id), KnownData.FishData);
                    objects[id] = new ObjInfo(id, o.Name ?? "", o.Category, o.Price, tags, o.ExcludeFromRandomSale);
                    if (o.GeodeDropsDefaultItems) defaultGeodes.Add(id);
                    foreach (ObjectGeodeDropData drop in o.GeodeDrops ?? new List<ObjectGeodeDropData>())
                        foreach ((string item, _) in Spawned(drop?.ItemId, drop?.RandomItemId, drop?.PerItemCondition))
                            geodeDrops.Add(new GeodeDropRow(id, item, drop.Chance, drop.Condition));   // geode contents are chance already
                }
            });

            Section("PassiveFestivals", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, PassiveFestivalData>>("Data/PassiveFestivals"))
                    if (kv.Value != null)
                        festivals[kv.Key] = new FestivalDates(kv.Key, (CoreSeason)(int)kv.Value.Season, kv.Value.StartDay, kv.Value.EndDay);
            });

            Section("Festivals/FestivalDates", () =>
            {
                // Keys are "<season><day>" ("spring13"); the value is a display name and is not used.
                foreach (string key in KnownData.Load<Dictionary<string, string>>("Data/Festivals/FestivalDates").Keys)
                {
                    string seasonName = new string(key.TakeWhile(char.IsLetter).ToArray());
                    if (Enum.TryParse(seasonName, ignoreCase: true, out CoreSeason season)
                        && int.TryParse(key.Substring(seasonName.Length), out int day))
                        festivals[key] = new FestivalDates(key, season, day, day);
                }
            });

            var competitorItems = new HashSet<string>(StringComparer.Ordinal);
            var competitorFishRows = new Dictionary<string, FishRow>(StringComparer.Ordinal);
            Section("Locations", () =>
            {
                Dictionary<string, LocationData> rawLocations = KnownData.Raw<Dictionary<string, LocationData>>(LocationsAsset);
                foreach (var kv in KnownData.Load<Dictionary<string, LocationData>>(LocationsAsset))
                {
                    if (MinigameLocations.Contains(kv.Key)) continue;
                    LocationData loc = kv.Value;
                    if (loc == null) continue;
                    // A row gated on a query no loop can satisfy is not read at all (KnownData.ClosedQueries).
                    foreach (SpawnForageData f in (loc.Forage ?? new List<SpawnForageData>()).Where(r => !TheLongestYear.Core.Availability.YearOneCondition.Closed(r?.Condition, KnownData.ClosedQueries)))
                        foreach ((string item, bool random) in Spawned(f?.ItemId, f?.RandomItemId, f?.PerItemCondition))
                            forage.Add(new LocationSpawn(kv.Key, item, GameObtainabilityParsing.MapSeason(f.Season), f.Condition, f.Chance, 0, false, 0, random));
                    foreach (SpawnFishData f in (loc.Fish ?? new List<SpawnFishData>()).Where(r => !TheLongestYear.Core.Availability.YearOneCondition.Closed(r?.Condition, KnownData.ClosedQueries)))
                        foreach ((string item, bool random) in Spawned(f?.ItemId, f?.RandomItemId, f?.PerItemCondition))
                            fish.Add(FishSpawn(kv.Key, f, item, random));
                    // Fish a mod with no layer adds to this water: they take casts, and give nothing.
                    if (rawLocations != null && rawLocations.TryGetValue(kv.Key, out LocationData rawLoc))
                        foreach (SpawnFishData f in KnownData.UnknownRows(LocationsAsset, kv.Key, nameof(LocationData.Fish), rawLoc?.Fish)
                                     .Where(r => !TheLongestYear.Core.Availability.YearOneCondition.Closed(r?.Condition, KnownData.ClosedQueries)))
                            foreach ((string item, bool random) in Spawned(f?.ItemId, f?.RandomItemId, f?.PerItemCondition))
                            {
                                fish.Add(FishSpawn(kv.Key, f, item, random) with { CompetitorOnly = true });
                                competitorItems.Add(BundleParsing.NormalizeItemId(item));
                            }
                    foreach (ArtifactSpotDropData a in (loc.ArtifactSpots ?? new List<ArtifactSpotDropData>()).Where(r => !TheLongestYear.Core.Availability.YearOneCondition.Closed(r?.Condition, KnownData.ClosedQueries)))
                        foreach ((string item, _) in Spawned(a?.ItemId, a?.RandomItemId, a?.PerItemCondition))   // artifact spot drops are chance already
                            artifactSpots.Add(new ArtifactSpotRow(kv.Key, item, a.Condition, a.Chance));
                }
            });

            Section("Fish", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, string>>(FishAsset))
                    fishRows[BundleParsing.NormalizeItemId(kv.Key)] = ReadFishRow(kv.Key, kv.Value);
                // The bite chance of each fish only a competitor row offers.
                if (competitorItems.Count > 0)
                    foreach (var kv in KnownData.Raw<Dictionary<string, string>>(FishAsset))
                    {
                        string id = BundleParsing.NormalizeItemId(kv.Key);
                        if (competitorItems.Contains(id) && !fishRows.ContainsKey(id))
                            competitorFishRows[id] = ReadFishRow(kv.Key, kv.Value);
                    }
            });

            Section("Monsters", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/Monsters"))
                {
                    string[] pairs = GameObtainabilityParsing.Field((kv.Value ?? "").Split('/'), MonsterDropField).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < pairs.Length; i += 2)
                        if (double.TryParse(pairs[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double chance))
                            monsterDrops.Add(new MonsterDropRow(kv.Key, pairs[i], chance));
                }
            });

            Section("Crops", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, CropData>>("Data/Crops"))
                {
                    CropData c = kv.Value;
                    if (c?.HarvestItemId == null) continue;
                    crops.Add(new CropRow(BundleParsing.NormalizeItemId(kv.Key), BundleParsing.NormalizeItemId(c.HarvestItemId),
                        GameObtainabilityParsing.MapSeasons(c.Seasons), (c.DaysInPhase ?? new List<int>()).Sum(), c.RegrowDays));
                }
            });

            Section("FruitTrees", () =>
            {
                IReadOnlySet<string> wildSeeds = WildTreeRows.WildSeedLocalIds();
                foreach (var kv in KnownData.Load<Dictionary<string, FruitTreeData>>("Data/FruitTrees"))
                {
                    if (kv.Value == null) continue;
                    if (PlantedTrees.PlantsAWildTree(kv.Key, wildSeeds)) continue;   // Object.cs 6023: the seed plants a wild tree
                    var fruit = new List<FruitRow>();
                    foreach (FruitTreeFruitData f in kv.Value.Fruit ?? new List<FruitTreeFruitData>())
                        foreach ((string item, bool random) in Spawned(f?.ItemId, f?.RandomItemId, f?.PerItemCondition))
                            fruit.Add(new FruitRow(item, GameObtainabilityParsing.MapSeason(f.Season), f.Chance, f.Condition, random));   // may be a query; Core emits it
                    fruitTrees.Add(new FruitTreeRow(BundleParsing.NormalizeItemId(kv.Key), GameObtainabilityParsing.MapSeasons(kv.Value.Seasons), fruit));
                }
            });

            Section("Shops", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, ShopData>>("Data/Shops"))
                    foreach (ShopItemData item in kv.Value?.Items ?? new List<ShopItemData>())
                        foreach ((string entry, bool random) in GameObtainabilityParsing.Entries(item?.ItemId, item?.RandomItemId))
                        {
                            string trade = string.IsNullOrWhiteSpace(item.TradeItemId) ? null : item.TradeItemId;
                            // A line that sells by context tag (Cornucopia's seed lines, the cart's own
                            // draw) offers only the items passing its PerItemCondition: the game lists
                            // them, one row each, a random pick staying luck.
                            // A set the game could not list is skipped: the bare query is every object.
                            if (GameItemQueries.IsFilteredSet(entry, item.PerItemCondition))
                            {
                                bool pick = random || GameItemQueries.IsRandomPick(entry, item.MaxItems);
                                foreach (string id in GameItemQueries.Resolve(entry, item.PerItemCondition, _monitor, nameof(GameObtainabilityData)) ?? new List<string>())
                                    shops.Add(new ShopRow(kv.Key, id, item.Condition, item.IsRecipe, pick, trade, entry));
                                continue;
                            }
                            shops.Add(new ShopRow(kv.Key, entry, item.Condition, item.IsRecipe, random, trade));
                        }
            });

            Section("Machines", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, MachineData>>("Data/Machines"))
                    foreach (MachineOutputRule rule in kv.Value?.OutputRules ?? new List<MachineOutputRule>())
                    {
                        var outputs = new List<MachineOutput>();
                        foreach (MachineItemOutput o in rule.OutputItem ?? new List<MachineItemOutput>())
                        {
                            if (o == null) continue;
                            if (!string.IsNullOrWhiteSpace(o.OutputMethod)) { outputs.Add(new MachineOutput(null, o.Condition, o.OutputMethod, Method: GameObtainabilityParsing.MethodKind(o.OutputMethod))); continue; }
                            foreach ((string entry, bool random) in Spawned(o.ItemId, o.RandomItemId, o.PerItemCondition))
                                outputs.Add(new MachineOutput(entry, o.Condition, null, random));
                        }
                        if (outputs.Count == 0) continue;
                        // A rule with no triggers never fires; nothing is synthesized for it.
                        foreach (MachineOutputTriggerRule t in rule.Triggers ?? new List<MachineOutputTriggerRule>())
                        {
                            if (t == null || t.Trigger == MachineOutputTrigger.None) continue;
                            bool noInput = string.IsNullOrEmpty(t.RequiredItemId) && (t.RequiredTags == null || t.RequiredTags.Count == 0);
                            // "Any item placed in" has no id or tags to read; skipping it keeps it from
                            // reading as a machine that needs no input (a known limitation).
                            if (noInput && t.Trigger.HasFlag(MachineOutputTrigger.ItemPlacedInMachine)) continue;
                            machines.Add(new MachineRow(kv.Key,
                                string.IsNullOrEmpty(t.RequiredItemId) ? null : t.RequiredItemId,
                                (IReadOnlyList<string>)(t.RequiredTags ?? new List<string>()),
                                t.Condition, outputs, rule.MinutesUntilReady, rule.DaysUntilReady, rule.UseFirstValidOutput));
                        }
                    }
            });

            Section("CookingRecipes", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/CookingRecipes"))
                    if (GameObtainabilityParsing.Recipe(kv.Key, kv.Value, cooking: true) is RecipeRow r)
                        recipes.Add(KnownData.CookingStations.TryGetValue(kv.Key, out string station) ? r with { Station = station } : r);
            });

            Section("TV/CookingChannel", () =>
            {
                // Keyed by episode number as a string; the value's first field is the recipe name, the
                // same key as Data/CookingRecipes (TV.getWeeklyRecipe 545, DataLoader.Tv_CookingChannel).
                // A recipe listed twice keeps its earliest episode.
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/TV/CookingChannel"))
                {
                    if (!int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int episode)) continue;
                    string recipe = (kv.Value ?? "").Split('/')[0].Trim();
                    if (recipe.Length == 0) continue;
                    if (!cookingChannel.TryGetValue(recipe, out int already) || episode < already)
                        cookingChannel[recipe] = episode;
                }
            });

            Section("CraftingRecipes", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/CraftingRecipes"))
                    if (GameObtainabilityParsing.Recipe(kv.Key, kv.Value, cooking: false) is RecipeRow r) recipes.Add(r);
            });

            Section("FarmAnimals", () =>
            {
                var animalData = KnownData.Load<Dictionary<string, FarmAnimalData>>("Data/FarmAnimals");
                // An id sold through another animal's AlternatePurchaseTypes (Brown Chicken through
                // White Chicken, Brown Cow through White Cow: PurchaseAnimalsMenu.cs 477-484). Only a
                // sold base animal's alternates count: the menu only ever reads this field off an
                // animal that is itself in the purchase menu. AlternatePurchaseAnimals.Condition is not
                // read, so an alternate behind a condition counts as sold anyway (the Blue Chicken, which
                // needs Shane's event): harmless, since it lays the same eggs as the White Chicken.
                var soldAsAlternate = new HashSet<string>(StringComparer.Ordinal);
                foreach (FarmAnimalData other in animalData.Values)
                {
                    if (other == null || TheLongestYear.Core.Obtainability.AnimalSale.Price(other.PurchasePrice, other.UnlockCondition) <= 0) continue;
                    foreach (AlternatePurchaseAnimals alt in other.AlternatePurchaseTypes ?? new List<AlternatePurchaseAnimals>())
                        foreach (string id in alt.AnimalIds ?? new List<string>())
                            soldAsAlternate.Add(id);
                }

                foreach (var kv in animalData)
                {
                    FarmAnimalData a = kv.Value;
                    if (a == null) continue;
                    int price = TheLongestYear.Core.Obtainability.AnimalSale.Price(a.PurchasePrice, a.UnlockCondition);
                    bool sold = price > 0 || soldAsAlternate.Contains(kv.Key);
                    int incubationDays = a.EggItemIds is { Count: > 0 } && !sold
                        ? (int)Math.Ceiling((a.IncubationTime > 0 ? a.IncubationTime : DefaultIncubationMinutes) / MinutesPerDay)
                        : 0;
                    animals.Add(new AnimalRow(kv.Key, string.IsNullOrEmpty(a.RequiredBuilding) ? (a.House ?? "") : a.RequiredBuilding,
                        price, GameObtainabilityParsing.Produce(a.ProduceItemIds), GameObtainabilityParsing.Produce(a.DeluxeProduceItemIds), a.DeluxeProduceMinimumFriendship,
                        a.DaysToProduce, a.DaysToMature, incubationDays, soldAsAlternate.Contains(kv.Key)));
                }
            });

            Section("FishPondData", () =>
            {
                foreach (FishPondData pond in KnownData.Load<List<FishPondData>>("Data/FishPondData") ?? new List<FishPondData>())
                {
                    if (pond == null) continue;
                    var products = new List<PondProduct>();
                    // FishPondReward has only ItemId, RequiredPopulation, Chance and quantities: no condition, no random list.
                    foreach (FishPondReward reward in pond.ProducedItems ?? new List<FishPondReward>())
                        if (!string.IsNullOrWhiteSpace(reward?.ItemId))
                            products.Add(new PondProduct(reward.ItemId.Trim(), reward.RequiredPopulation, reward.Chance, null));
                    ponds.Add(new PondRow(pond.Id ?? "", (IReadOnlyList<string>)(pond.RequiredTags ?? new List<string>()), pond.Precedence, products, pond.SpawnTime));
                }
            });

            Section("WildTrees", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, WildTreeData>>("Data/WildTrees"))
                {
                    foreach (WildTreeTapItemData tap in kv.Value?.TapItems ?? new List<WildTreeTapItemData>())
                        foreach ((string item, bool random) in Spawned(tap?.ItemId, tap?.RandomItemId, tap?.PerItemCondition))
                            if (item != PreviousOutputTapId)
                                taps.Add(new TapRow(kv.Key, item, tap.DaysUntilReady, GameObtainabilityParsing.MapSeason(tap.Season), tap.Chance, tap.Condition, random));
                    AddTreeDrops(treeDrops, kv.Key, kv.Value?.ShakeItems, TreeDropKind.Shake);
                    AddTreeDrops(treeDrops, kv.Key, ReachableSeedDrops(kv.Value?.SeedDropItems), TreeDropKind.Seed);
                    AddTreeDrops(treeDrops, kv.Key, kv.Value?.ChopItems, TreeDropKind.Chop);
                }
                wildTrees.AddRange(WildTreeRows.Read(WildTreeRows.StandingTypes()));
            });

            Section("GarbageCans", () =>
            {
                GarbageCanData data = KnownData.Load<GarbageCanData>("Data/GarbageCans");
                void AddAll(string can, List<GarbageCanItemData> items)
                {
                    foreach (GarbageCanItemData g in items ?? new List<GarbageCanItemData>())
                        foreach ((string item, _) in Spawned(g?.ItemId, g?.RandomItemId, g?.PerItemCondition))   // garbage is chance already
                            garbage.Add(new GarbageRow(can, item, g.Condition));
                }
                AddAll(AnyCan, data?.BeforeAll);
                AddAll(AnyCan, data?.AfterAll);
                foreach (var kv in data?.GarbageCans ?? new Dictionary<string, GarbageCanEntryData>())
                    AddAll(kv.Key, kv.Value?.Items);
            });

            Section("Buildings", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, BuildingData>>("Data/Buildings"))
                {
                    BuildingData b = kv.Value;
                    if (b == null) continue;
                    // Keyed by building id only: BuildingData.Name is a tokenized display string
                    // ("[LocalizedText ...]"), never an id anything else in the model looks up.
                    buildings[kv.Key] = b.BuildDays;
                }
            });

            Section("MonsterSlayerQuests", () =>
            {
                foreach (var kv in KnownData.Load<Dictionary<string, MonsterSlayerQuestData>>("Data/MonsterSlayerQuests"))
                {
                    MonsterSlayerQuestData q = kv.Value;
                    if (q == null) continue;
                    slayerQuests.Add(new SlayerQuestRow(kv.Key, (IReadOnlyList<string>)(q.Targets ?? new List<string>()), q.Count, q.RewardItemId));
                }
            });

            // Nothing is derived from a half-read set of sections: check first, expand after.
            if (_failed.Count > 0) throw new ObtainabilityReadException(_failed.ToList());
            var expandedFish = SpawnSources.ExpandLocationFish(fish);

            return new ObtainabilityInputs
            {
                Objects = objects, Festivals = festivals, Forage = forage, LocationFish = expandedFish, FishRows = fishRows,
                CompetitorFishRows = competitorFishRows.Count > 0 ? competitorFishRows : null,
                ArtifactSpots = artifactSpots, Garbage = garbage, Shops = shops, MonsterDrops = monsterDrops,
                Crops = crops, FruitTrees = fruitTrees, Machines = machines, Recipes = recipes, Animals = animals,
                Ponds = ponds, TapItems = taps, TreeDrops = treeDrops, WildTrees = wildTrees, GeodeDrops = geodeDrops, GeodesUsingDefaultTable = defaultGeodes,
                Buildings = buildings, SlayerQuests = slayerQuests, CookingChannel = cookingChannel,
                MixedSeedPool = TheLongestYear.Integration.ItemExtensionsMixedSeeds.Read(_monitor),
            };
        }

        private void Section(string asset, Action read)
        {
            try { read(); }
            catch (Exception ex)
            {
                _failed.Add($"Data/{asset}");
                _monitor?.Log($"Obtainability: reading Data/{asset} failed ({ex.GetType().Name}: {ex.Message}); that part of the model is missing.", LogLevel.Warn);
            }
        }
    }
}
