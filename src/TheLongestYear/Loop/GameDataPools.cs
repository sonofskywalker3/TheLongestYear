using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FruitTrees;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Objects;
using StardewValley.GameData.Shops;
using TheLongestYear.Core;
using TheLongestYear.Core.Availability;
using TheLongestYear.Core.Obtainability;

namespace TheLongestYear.Loop
{
    /// <summary>Reads the live game data tables into the Core Raw* boundary records and
    /// delegates pool derivation to the pure ItemPoolBuilder. Because everything is read
    /// from the game's OWN data at generation time, mod-added content (SVE crops/fish/
    /// forage/monsters) joins the pools automatically, unless the caller passes the vanilla id
    /// set (the TLY Custom board does: spec 2026-10-08-custom-board-vanilla-only). Locations whose key matches a tuning.ExcludedLocationMarkers entry
    /// are skipped (Ginger Island and other post-CC / late-game areas are not year-1
    /// content). All failures degrade to smaller pools, never throw: a bundle whose pool
    /// can't fill it keeps its vanilla slots (filler fallback).</summary>
    internal sealed class GameDataPools
    {
        private const int MonsterDropListFieldIndex = 6;

        private readonly IMonitor _monitor;

        public GameDataPools(IMonitor monitor) => _monitor = monitor;

        /// <summary>The reachability verdicts from the most recent <see cref="Build"/> on this
        /// instance. Null before the first call, and null whenever the shop/recipe/warp reads
        /// threw (fail open: no item is excluded for reachability that generation). Held so the
        /// board repair and tly_dumpbundles report exactly what the pools were built from, rather
        /// than re-deriving it.</summary>
        public SourceReachability LastReachability { get; private set; }

        /// <param name="extraExcludedIds">Save-specific exclusions merged into the tuning's
        /// excluded ids (YearTwoCrops.ExcludedFor on the current MetaState); null = none.</param>
        /// <param name="vanillaOnlyIds">TLY Custom boards pass <see cref="VanillaItemIds.All"/>: every
        /// other item is left out of every pool (spec 2026-10-08-custom-board-vanilla-only). Null
        /// keeps modded items, as the shared load-time pools and the Normal/Remixed paths need.</param>
        /// <param name="marks">The supported-mod layers' year-2 maps and shops
        /// (<see cref="TheLongestYear.Core.Lexicon.LayerSet.Marks"/>): a flagged map is left out of the
        /// year-1 location walk (and so is every map reached only through it), and a flagged shop sells
        /// nothing in year 1. Null = <see cref="YearTwoMarks.None"/>.</param>
        /// <param name="randomShopPicks">The layers' daily shop picks
        /// (<see cref="TheLongestYear.Core.Lexicon.LayerSet.RandomShopItems"/>): the shop weeks list each
        /// in full (<see cref="RandomShopPicks"/>), so they do not depend on which id rolled today. Null = none.</param>
        public ItemPools Build(BundleGenerationTuning tuning, IReadOnlySet<string> extraExcludedIds = null, IReadOnlySet<string> vanillaOnlyIds = null,
            YearTwoMarks marks = null, IReadOnlyList<Core.Lexicon.RandomShopItem> randomShopPicks = null)
        {
            marks ??= YearTwoMarks.None;
            IReadOnlySet<string> closedRules = ClosedSpecialOrderRules.Load(_monitor);
            var crops = new List<RawCropEntry>();
            var objects = new Dictionary<string, RawObjectEntry>(StringComparer.Ordinal);
            var forage = new List<RawSpawnEntry>();
            var fish = new List<RawSpawnEntry>();
            var locationSeasons = new Dictionary<string, SeasonSource>(StringComparer.OrdinalIgnoreCase);
            var trapIds = new HashSet<string>(StringComparer.Ordinal);
            var fishRows = new List<RawFishEntry>();
            var drops = new List<RawMonsterDropEntry>();
            var fruitTrees = new List<RawFruitTreeEntry>();
            var geodeDrops = new List<RawGeodeDropEntry>();
            var festivalSeasons = new Dictionary<string, Core.Season>(StringComparer.OrdinalIgnoreCase);
            // Fish caught in an excluded place (Ginger Island, Fable Reef...): never pooled, but
            // handed to the reachability rule so a board that already asks for one is repaired.
            var excludedCatch = new HashSet<string>(StringComparer.Ordinal);

            try
            {
                foreach (var kv in KnownData.Load<Dictionary<string, ObjectData>>("Data/Objects"))
                {
                    ObjectData o = kv.Value;
                    if (o == null) continue;
                    objects[kv.Key] = new RawObjectEntry(
                        o.Type ?? "", o.Category, o.Price, o.ExcludeFromRandomSale,
                        (IReadOnlyList<string>)(o.ContextTags ?? new List<string>()));

                    foreach (ObjectGeodeDropData geodeDrop in o.GeodeDrops ?? new List<ObjectGeodeDropData>())
                    {
                        if (geodeDrop == null) continue;
                        if (!string.IsNullOrEmpty(geodeDrop.ItemId))
                            geodeDrops.Add(new RawGeodeDropEntry(geodeDrop.ItemId));
                        foreach (string randomId in geodeDrop.RandomItemId ?? new List<string>())
                            if (!string.IsNullOrEmpty(randomId))
                                geodeDrops.Add(new RawGeodeDropEntry(randomId));
                    }
                }

                IReadOnlySet<string> wildSeeds = WildTreeRows.WildSeedLocalIds();
                foreach (var kv in KnownData.Load<Dictionary<string, FruitTreeData>>("Data/FruitTrees"))
                {
                    if (TheLongestYear.Core.Obtainability.PlantedTrees.PlantsAWildTree(kv.Key, wildSeeds)) continue;   // the seed plants a wild tree
                    var fruitIds = (kv.Value?.Fruit ?? new List<FruitTreeFruitData>())
                        .Where(f => f != null && !string.IsNullOrEmpty(f.ItemId))
                        .Select(f => f.ItemId)
                        .ToList();
                    fruitTrees.Add(new RawFruitTreeEntry(kv.Key, fruitIds));
                }

                foreach (var kv in KnownData.Load<Dictionary<string, CropData>>("Data/Crops"))
                {
                    CropData c = kv.Value;
                    if (c?.HarvestItemId == null) continue;
                    crops.Add(new RawCropEntry(c.HarvestItemId, MapSeasons(c.Seasons), c.HarvestMaxQuality, kv.Key));
                }

                foreach (var kv in KnownData.Load<Dictionary<string, LocationData>>("Data/Locations"))
                {
                    if (ItemPoolBuilder.IsExcludedLocation(kv.Key, tuning.ExcludedLocationMarkers))
                    {
                        // Non-habitat keys (Default, Temp, fishingGame) are not places at all, so
                        // they say nothing about where a fish can or cannot be caught.
                        if (!ItemPoolBuilder.BuiltInNonHabitatLocationKeys.Contains(kv.Key))
                            foreach (SpawnFishData f in (kv.Value?.Fish ?? new List<SpawnFishData>()).Where(r => r != null))
                                foreach (string id in OfferedObjectIds(f.ItemId, f.RandomItemId, f.PerItemCondition))
                                    excludedCatch.Add(BundleParsing.NormalizeItemId(id));
                        continue;
                    }
                    LocationData loc = kv.Value;
                    if (loc == null) continue;
                    locationSeasons[kv.Key] = SeasonSourceFor(kv.Key);
                    // A row gated to year 2 or later never spawns in a loop (YearOneCondition).
                    foreach (SpawnForageData f in (loc.Forage ?? new List<SpawnForageData>()).Where(r => !PastSeasonSpawn.IsCopy(r?.Id) && YearOneCondition.Allows(r?.Condition, closedRules, KnownData.ClosedQueries)))
                        foreach (string id in OfferedObjectIds(f.ItemId, f.RandomItemId, f.PerItemCondition))
                            forage.Add(new RawSpawnEntry(id, MapSeason(f.Season), f.Condition, kv.Key));
                    foreach (SpawnFishData f in (loc.Fish ?? new List<SpawnFishData>()).Where(r => !PastSeasonSpawn.IsCopy(r?.Id) && YearOneCondition.Allows(r?.Condition, closedRules, KnownData.ClosedQueries)))
                    {
                        // How deep the water gets where this row bites decides whether its fish can carry a star.
                        int? depth = FishCatchSpots.MaxClearWater(kv.Key, f, _monitor);
                        foreach (string id in OfferedObjectIds(f.ItemId, f.RandomItemId, f.PerItemCondition))
                            fish.Add(new RawSpawnEntry(id, MapSeason(f.Season), f.Condition, kv.Key, MaxClearWater: depth));
                    }
                }

                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/Fish"))
                {
                    RawFishEntry entry = RawFishEntry.Parse(kv.Key, kv.Value);
                    fishRows.Add(entry);
                    if (entry.IsTrap)
                        trapIds.Add(kv.Key);
                }

                // Passive festivals (Night Market, SquidFest, Trout Derby...): a spawn row on a
                // festival-only map or behind IS_PASSIVE_FESTIVAL_OPEN is only reachable in that
                // festival's season. See ItemPoolBuilder.SeasonsFromSpawn.
                foreach (var kv in KnownData.Load<Dictionary<string, StardewValley.GameData.PassiveFestivalData>>("Data/PassiveFestivals"))
                {
                    if (kv.Value == null) continue;
                    festivalSeasons[kv.Key] = MapSeasonValue(kv.Value.Season);
                }

                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/Monsters"))
                {
                    string[] fields = (kv.Value ?? "").Split('/');
                    if (fields.Length <= MonsterDropListFieldIndex) continue;
                    // Decompile-verified (Monster.parseMonsterInfo): space-separated pairs,
                    // item id FIRST, drop chance SECOND.
                    string[] pairs = fields[MonsterDropListFieldIndex]
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < pairs.Length; i += 2)
                        drops.Add(new RawMonsterDropEntry(pairs[i]));
                }
            }
            catch (Exception ex)
            {
                _monitor?.Log(
                    $"GameDataPools: data read failed ({ex.GetType().Name}: {ex.Message}), " +
                    "pools may be partial; affected bundles keep their vanilla slots.",
                    LogLevel.Warn);
            }

            // Reachability (spec 2026-09-10-source-reachability): reads the shop, recipe and warp
            // tables and asks which items are provably out of reach this run. Kept in its OWN
            // try/catch, separate from the pool reads above: fail open on ANY exception here,
            // because a partial source graph is worse than none (it looks authoritative while
            // missing exactly the alternative route that would have kept an item allowed).
            // Read first: the spawn-row rule below needs the one-way door walk as well as the warp graph.
            LocationWeeks locationWeeks = ReadLocationWeeks(tuning, marks);
            SourceReachability reachability = null;
            MixedSeedInputs mixedSeeds = null;
            List<RawShopListing> listingsForWeeks = null;
            List<RawShopPlacement> placementsForWeeks = null;
            try
            {
                var shopListings = new List<RawShopListing>();
                // shopId -> owner NPC names, for placing shops that are opened by talking to
                // someone rather than by an "OpenShop" map tile (the Fishmonger case that
                // prompted this whole feature: its shop has an Owners list and no tile action
                // anywhere).
                var shopOwners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var kv in KnownData.Load<Dictionary<string, ShopData>>("Data/Shops"))
                {
                    if (kv.Value == null) continue;
                    foreach (var entry in kv.Value.Items ?? new List<ShopItemData>())
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.ItemId)) continue;
                        // Read the line the way the game does (item queries, RandomItemId,
                        // PerItemCondition), and keep a year-2 line as a known but closed route.
                        bool locked = !YearOneCondition.Allows(entry.Condition, closedRules, KnownData.ClosedQueries);
                        foreach ((string id, bool randomPick) in OfferedShopIds(entry.ItemId, entry.RandomItemId, entry.PerItemCondition))
                        {
                            bool lockedHere = locked
                                && !YearTwoCrops.TlyUnlockedSeedIds.Contains(BundleParsing.NormalizeItemId(id));
                            shopListings.Add(new RawShopListing(id, kv.Key, entry.IsRecipe, lockedHere, randomPick, entry.Condition,
                                string.IsNullOrWhiteSpace(entry.TradeItemId) ? null : entry.TradeItemId));
                        }
                    }
                    foreach (var owner in kv.Value.Owners ?? new List<ShopOwnerData>())
                    {
                        if (string.IsNullOrEmpty(owner?.Name)) continue;
                        if (!shopOwners.TryGetValue(kv.Key, out List<string> names))
                            shopOwners[kv.Key] = names = new List<string>();
                        if (!names.Contains(owner.Name)) names.Add(owner.Name);
                    }
                }

                var recipes = new List<RawRecipeEntry>();
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/CookingRecipes"))
                {
                    // ingredients / unused / yield / unlockConditions / displayName
                    string[] fields = (kv.Value ?? "").Split('/');
                    if (fields.Length < 4) continue;
                    string[] tokens = fields[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var ingredients = new List<string>();
                    for (int i = 0; i + 1 < tokens.Length; i += 2) ingredients.Add(tokens[i]);
                    string output = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? kv.Key;
                    recipes.Add(new RawRecipeEntry(output, ingredients, fields[3]));
                }

                // Crafting outputs, POSITIVE PROOF ONLY (2026-09-10 fix round 1): a craftable item
                // is reachable, full stop, so its output id joins reachableSpawnIds below. This is
                // deliberately NOT a recipe source rule (no _recipesByOutput entry, no ingredient or
                // learnability check): 0.18 draws no conclusion about whether a craftable item is
                // UNREACHABLE, only ever the opposite. Format verified against the decompiled
                // CraftingRecipe(string, bool) constructor: ingredients / unused / output / bigCraftable
                // / unlockConditions / displayName, the same ingredient/output field indices as cooking
                // (index 3 differs: bigCraftable bool here, not unlockConditions), so field[2] is the
                // output pair "id qty..." exactly like cooking's field[2]. Big-craftable outputs are
                // skipped here: they need the (BC) qualifier, not (O), and this class only ever tracks
                // (O) ids, so leaving field 3 unread would wrongly mark an OBJECT with the same
                // numeric id as reachable.
                const int CraftingBigCraftableFieldIndex = 3;
                var craftingOutputs = new List<string>();
                foreach (var kv in KnownData.Load<Dictionary<string, string>>("Data/CraftingRecipes"))
                {
                    string[] fields = (kv.Value ?? "").Split('/');
                    if (fields.Length <= CraftingBigCraftableFieldIndex) continue;
                    if (bool.TryParse(fields[CraftingBigCraftableFieldIndex], out bool isBigCraftable) && isBigCraftable)
                        continue;
                    string output = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                    if (!string.IsNullOrEmpty(output)) craftingOutputs.Add(output);
                }

                var links = new List<RawLocationLink>();
                var allLocations = new List<string>();
                var shopPlacements = new List<RawShopPlacement>();
                foreach (GameLocation location in KnownData.Locations())
                {
                    if (location?.Name == null) continue;
                    allLocations.Add(location.Name);
                    foreach (StardewValley.Warp warp in location.warps)
                        if (!string.IsNullOrEmpty(warp?.TargetName))
                            links.Add(new RawLocationLink(location.Name, warp.TargetName));

                    // A shop is "in" the location whose tiles open it. This finds nothing for
                    // shops opened by talking to an NPC (see the owner-placement loop below,
                    // which is the path that matters).
                    foreach (string shopId in ShopIdsOpenedIn(location))
                        if (ShopWeeks.IsPlacedByMap(shopId))
                            shopPlacements.Add(new RawShopPlacement(shopId, location.Name));
                }

                // Place each shop at both its owner's home and its owner's current location.
                // Both count, and a shop is only condemned when every placement is unreachable,
                // so listing more places is the conservative direction.
                foreach (KeyValuePair<string, List<string>> shop in shopOwners)
                {
                    foreach (string ownerName in shop.Value)
                    {
                        if (ownerName == "AnyOrNone" || ownerName == "Any" || ownerName == "None") continue;
                        NPC npc = Game1.getCharacterFromName(ownerName);
                        if (npc == null) continue;
                        if (!string.IsNullOrEmpty(npc.DefaultMap))
                            shopPlacements.Add(new RawShopPlacement(shop.Key, npc.DefaultMap));
                        if (!string.IsNullOrEmpty(npc.currentLocation?.Name))
                            shopPlacements.Add(new RawShopPlacement(shop.Key, npc.currentLocation.Name));
                    }
                }

                // Places a supported mod's layer names for a shop whose counter tile is not on the
                // map every day (a stall the mod swaps by weekday).
                shopPlacements.AddRange(marks.ShopPlacements.Where(p => ShopWeeks.IsPlacedByMap(p.ShopId)));

                listingsForWeeks = shopListings;
                placementsForWeeks = shopPlacements;

                // Spawn rows on a map no walk from the farm reaches (a mod map entered only from
                // Ginger Island: Forager's Nooks and Crannies' Rainforest Retreat rows Lionfish) are
                // island content: they neither feed the pools nor prove an item reachable, and a fish
                // row there is a closed catch route like a row on the island itself (SpawnPlaceRule).
                links.AddRange(marks.MapLinks);
                IReadOnlySet<string> unreachablePlaces = ReachabilityGraph.UnreachableLocations(
                    links, allLocations,
                    name => ItemPoolBuilder.IsExcludedLocation(name, tuning.ExcludedLocationMarkers));
                var spawnRule = new SpawnPlaceRule(unreachablePlaces, locationWeeks,
                    new HashSet<string>(marks.Maps.Keys, StringComparer.Ordinal));
                SpawnRowSplit forageSplit = spawnRule.Split(forage);
                SpawnRowSplit fishSplit = spawnRule.Split(fish);
                var closedCatch = new HashSet<string>(excludedCatch, StringComparer.Ordinal);
                closedCatch.UnionWith(fishSplit.DroppedItemIds());

                // Positive-reachability evidence: every id the game already told us spawns
                // somewhere, from tables this method has ALREADY read above. Without this, an
                // item that is forageable AND also listed in an unreachable island shop would be
                // condemned by the shop rule while its perfectly good spawn never got a vote.
                var reachableSpawnIds = new HashSet<string>(StringComparer.Ordinal);
                void MarkSpawn(string rawId)
                {
                    if (string.IsNullOrEmpty(rawId)) return;
                    reachableSpawnIds.Add(BundleParsing.NormalizeItemId(rawId));
                }
                foreach (RawSpawnEntry spawn in forageSplit.Kept) MarkSpawn(spawn.ItemId);
                foreach (RawSpawnEntry spawn in fishSplit.Kept) MarkSpawn(spawn.ItemId);
                // Crab-pot ids (Lobster, Crab, Cockle, Mussel, Oyster, Shrimp, Snail, Periwinkle,
                // Crayfish, any mod trap fish): trap-only catches have no Data/Locations row, so
                // nothing else speaks for them on the reachable side. Same failure mode as the
                // Driftwood bug above: a mod listing one in an unreachable shop would condemn it.
                foreach (string trapId in trapIds) MarkSpawn(trapId);
                foreach (RawMonsterDropEntry drop in drops) MarkSpawn(drop?.ItemId);
                foreach (RawGeodeDropEntry drop in geodeDrops) MarkSpawn(drop?.ItemId);
                foreach (RawFruitTreeEntry tree in fruitTrees)
                    foreach (string fruit in tree?.FruitItemIds ?? Array.Empty<string>())
                        MarkSpawn(fruit);
                // Fishing trash (167-172) comes off the line from day 1 in any reachable water and
                // has no Data/Locations row to speak for it (FishingTrashAvailability); without this
                // it was invisible to the positive-proof set, so a mod that also lists a trash id in
                // an unreachable shop (e.g. Driftwood, 169) got it wrongly condemned.
                foreach (string trashId in FishingTrashAvailability.QualifiedIds())
                    MarkSpawn(trashId);
                // Crafting outputs: positive proof only (see the read loop above for why this is not
                // a source rule).
                foreach (string output in craftingOutputs)
                    MarkSpawn(output);
                // Artifact spots, both the Data/Locations rows and each object's own
                // ArtifactSpotChances. The Dinosaur Egg's only traceable proof: the animal route
                // below would otherwise condemn it (Dinosaurs are not sold and hatch only from it).
                // A spot on an excluded or unwalkable map proves nothing: the island rows dig up
                // Golden Coconuts and the island fossils, none of them year-1 finds.
                foreach (var kv in KnownData.Load<Dictionary<string, LocationData>>("Data/Locations"))
                {
                    if (spawnRule.IsClosedPlace(kv.Key, tuning.ExcludedLocationMarkers)) continue;
                    foreach (ArtifactSpotDropData spot in (kv.Value?.ArtifactSpots ?? new List<ArtifactSpotDropData>())
                                 .Where(s => YearOneCondition.Allows(s?.Condition, closedRules, KnownData.ClosedQueries)))
                    {
                        foreach (string id in QueryIds(spot?.ItemId, spot?.PerItemCondition)) MarkSpawn(id);
                        foreach (string raw in spot?.RandomItemId ?? new List<string>())
                            foreach (string id in QueryIds(raw, spot?.PerItemCondition)) MarkSpawn(id);
                    }
                }
                foreach (var kv in KnownData.Load<Dictionary<string, ObjectData>>("Data/Objects"))
                    if (kv.Value?.ArtifactSpotChances != null && kv.Value.ArtifactSpotChances.Count > 0
                        && spawnRule.AnyOpenPlace(kv.Value.ArtifactSpotChances.Keys, tuning.ExcludedLocationMarkers))
                        MarkSpawn(kv.Key);

                // Machine goods and animal produce as routes (Ninjamaid, Nexus 2026-09-28: Blue Eggs
                // and Golden Mayo's Ostrich Mayo is made only from an Ostrich Egg, which a loop never
                // reaches, and with no route read at all it stayed allowed).
                var machineRules = new List<RawMachineRule>();
                foreach (var kv in KnownData.Load<Dictionary<string, StardewValley.GameData.Machines.MachineData>>("Data/Machines"))
                {
                    foreach (var rule in kv.Value?.OutputRules ?? new List<StardewValley.GameData.Machines.MachineOutputRule>())
                    {
                        var outputs = new List<string>();
                        foreach (var output in rule?.OutputItem ?? new List<StardewValley.GameData.Machines.MachineItemOutput>())
                        {
                            if (ArtisanAvailability.IsChanceOutput(output?.Condition)) continue;   // a roll is luck, not a route
                            outputs.AddRange(QueryIds(output?.ItemId, output?.PerItemCondition));
                            foreach (string raw in output?.RandomItemId ?? new List<string>())
                                outputs.AddRange(QueryIds(raw, output?.PerItemCondition));
                        }
                        if (outputs.Count == 0) continue;
                        var triggers = rule.Triggers ?? new List<StardewValley.GameData.Machines.MachineOutputTriggerRule>();
                        if (triggers.Count == 0) triggers = new List<StardewValley.GameData.Machines.MachineOutputTriggerRule> { new() };
                        foreach (var trigger in triggers)
                            machineRules.Add(new RawMachineRule(
                                kv.Key, trigger?.RequiredItemId,
                                (IReadOnlyList<string>)(trigger?.RequiredTags ?? new List<string>()),
                                outputs, rule.MinutesUntilReady, rule.DaysUntilReady));
                    }
                }

                var animalData = KnownData.Load<Dictionary<string, StardewValley.GameData.FarmAnimals.FarmAnimalData>>("Data/FarmAnimals");
                var boughtAsAlternate = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in animalData)
                {
                    if (kv.Value == null || TheLongestYear.Core.Obtainability.AnimalSale.Price(kv.Value.PurchasePrice, kv.Value.UnlockCondition) < 0) continue;
                    foreach (var alternate in kv.Value.AlternatePurchaseTypes ?? new List<StardewValley.GameData.FarmAnimals.AlternatePurchaseAnimals>())
                        foreach (string name in alternate?.AnimalIds ?? new List<string>())
                            if (!string.IsNullOrEmpty(name)) boughtAsAlternate.Add(name);
                }
                var animals = new List<RawAnimalSource>();
                foreach (var kv in animalData)
                {
                    var a = kv.Value;
                    if (a == null) continue;
                    var produce = (a.ProduceItemIds ?? new List<StardewValley.GameData.FarmAnimals.FarmAnimalProduce>())
                        .Concat(a.DeluxeProduceItemIds ?? new List<StardewValley.GameData.FarmAnimals.FarmAnimalProduce>())
                        .Where(p => !string.IsNullOrEmpty(p?.ItemId))
                        .Select(p => p.ItemId)
                        .ToList();
                    animals.Add(new RawAnimalSource(
                        kv.Key, TheLongestYear.Core.Obtainability.AnimalSale.Price(a.PurchasePrice, a.UnlockCondition) >= 0 || boughtAsAlternate.Contains(kv.Key),
                        a.EggItemIds ?? new List<string>(), produce));
                }

                // Seeds another mod's Mixed Seeds pool hands out are a seed route of their own.
                var seedSeasons = new Dictionary<string, IReadOnlyList<TheLongestYear.Core.Season>>(StringComparer.Ordinal);
                foreach (RawCropEntry crop in crops)
                    if (!string.IsNullOrEmpty(crop.SeedItemId))
                        seedSeasons[BundleParsing.NormalizeItemId(crop.SeedItemId)] = crop.Seasons;
                IReadOnlyList<TheLongestYear.Core.Obtainability.MixedSeedRow> mixedSeedPool =
                    TheLongestYear.Integration.ItemExtensionsMixedSeeds.Read(_monitor);
                IReadOnlySet<string> mixedSeedIds = MixedSeedPool.FarmSeeds(
                    mixedSeedPool,
                    seed => seedSeasons.TryGetValue(seed, out IReadOnlyList<TheLongestYear.Core.Season> grows) ? grows : null);
                reachability = new SourceReachability(
                    unreachablePlaces, shopListings, shopPlacements, crops, recipes, reachableSpawnIds,
                    machineRules, animals, closedCatch, mixedSeedIds, marks.NotYearOne);
                if (mixedSeedPool.Count > 0)
                {
                    // Which of the pool's seeds nothing else gives a year-1 farm: the same question
                    // asked without the pool.
                    var withoutPool = new SourceReachability(
                        unreachablePlaces, shopListings, shopPlacements, crops, recipes, reachableSpawnIds,
                        machineRules, animals, closedCatch, ruledOutIds: marks.NotYearOne);
                    mixedSeeds = new MixedSeedInputs(mixedSeedPool, ReadMixedSeedCrops(mixedSeedPool, mixedSeedIds, withoutPool));
                }
                // Only now, with the whole read done: a failure above leaves every row in, as before.
                forage = forageSplit.Kept.ToList();
                fish = fishSplit.Kept.ToList();
                _monitor?.Log(
                    $"Reachability: {unreachablePlaces.Count} of {allLocations.Count} locations out of reach; " +
                    $"{forageSplit.Dropped.Count} forage and {fishSplit.Dropped.Count} fish rows on maps no walk reaches.",
                    LogLevel.Trace);
                foreach (string place in forageSplit.Dropped.Concat(fishSplit.Dropped).Select(r => r.Location).Distinct(StringComparer.Ordinal))
                    _monitor?.Log($"  spawn rows dropped from {place}", LogLevel.Trace);
            }
            catch (Exception ex)
            {
                _monitor?.Log(
                    $"Reachability derivation failed ({ex.GetType().Name}: {ex.Message}). " +
                    "No item will be excluded for reachability this generation.",
                    LogLevel.Warn);
                reachability = null;
            }
            this.LastReachability = reachability;

            ItemPools pools = ItemPoolBuilder.Build(
                crops, objects, forage, fish, trapIds, drops,
                fruitTrees, geodeDrops, tuning, extraExcludedIds,
                fishRows.ToDictionary(r => r.ItemId, StringComparer.Ordinal),
                festivalSeasons, reachability, vanillaOnlyIds, locationWeeks, locationSeasons)
                with
                {
                    ShopWeeks = ReadShopWeeks(listingsForWeeks, placementsForWeeks, locationWeeks, marks, randomShopPicks),
                    MixedSeeds = mixedSeeds,
                };
            _monitor?.Log(
                $"GameDataPools: crops {pools.Crops.Count}, fish {pools.Fish.Count}, " +
                $"crab-pot {pools.CrabPot.Count}, forage {pools.Forage.Count}, " +
                $"monster {pools.MonsterDrops.Count}, metals {pools.Metals.Count}, " +
                $"artisan {pools.ArtisanGoods.Count}, saplings {pools.Saplings.Count}, " +
                $"geode-minerals {pools.GeodeMinerals.Count}, artifacts {pools.Artifacts.Count}, " +
                $"books {pools.Books.Count}, cooking {pools.Cooking.Count}, " +
                $"tapper {pools.TapperGoods.Count}; derived season pins {pools.DerivedSeasonPins.Count}.",
                LogLevel.Trace);
            if (reachability != null && reachability.Reasons.Count > 0)
            {
                _monitor?.Log($"Reachability: {reachability.Reasons.Count} items kept off the board.", LogLevel.Info);
                foreach (var reason in reachability.Reasons)
                    _monitor?.Log($"  {reason.Key}: {reason.Value}", LogLevel.Trace);
            }
            // A row whose season clauses rule out every season never fires, so the pools drop it;
            // list them so a modded map's odd row can be found from the log.
            foreach (RawSpawnEntry row in fish.Concat(forage))
                if (ItemPoolBuilder.IsSeasonImpossible(row.Season, row.Condition, row.Location, locationSeasons))
                    _monitor?.Log($"Spawn row {row.ItemId} at {row.Location}: season clauses rule out every season, row dropped (\"{row.Condition}\").", LogLevel.Trace);
            foreach (SeasonSource source in new[] { SeasonSource.Own, SeasonSource.Unknown })
            {
                string[] names = locationSeasons.Where(kv => kv.Value == source).Select(kv => kv.Key)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
                if (names.Length > 0)
                    _monitor?.Log($"Locations whose season is {source} (their Season fields and LOCATION_SEASON rows give no calendar season): {string.Join(", ", names)}.", LogLevel.Trace);
            }
            return pools;
        }

        /// <summary>The Data/Crops facts of each seed in another mod's Mixed Seeds pool, for the supply
        /// estimate (<see cref="MixedSeedSupply"/>). A seed with no crop row is left out, as the other
        /// mod leaves it out of its pick.</summary>
        private static List<MixedSeedCrop> ReadMixedSeedCrops(
            IReadOnlyList<TheLongestYear.Core.Obtainability.MixedSeedRow> pool, IReadOnlySet<string> farmSeeds, SourceReachability withoutPool)
        {
            var cropData = KnownData.Load<Dictionary<string, CropData>>("Data/Crops");
            var result = new List<MixedSeedCrop>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (TheLongestYear.Core.Obtainability.MixedSeedRow row in MixedSeedPool.Entries(pool))
            {
                if (!seen.Add(row.SeedId)) continue;
                string key = BundleParsing.StripQualifier(row.SeedId);
                if (!cropData.TryGetValue(key, out CropData c) || c?.HarvestItemId == null) continue;
                result.Add(new MixedSeedCrop(
                    row.SeedId, BundleParsing.NormalizeItemId(c.HarvestItemId), MapSeasons(c.Seasons),
                    (c.DaysInPhase ?? new List<int>()).Sum(), c.RegrowDays, c.HarvestMinStack,
                    OnlyRoute: farmSeeds.Contains(row.SeedId)
                        && (withoutPool.IsUnreachable(row.SeedId) || withoutPool.KnowsNoSource(row.SeedId))));
            }
            return result;
        }

        private const string SeasonOverrideProperty = "SeasonOverride";
        private const string FarmDataKeyPrefix = "Farm_";

        /// <summary>The <see cref="SeasonSource"/> of a Data/Locations key, faithful to
        /// GameLocation.GetSeason: the map's SeasonOverride property, then the location context's
        /// SeasonOverride, then the parent location's season, then the calendar. A key with no loaded
        /// location (or an invalid override value, which the game logs and skips) is Unknown, never
        /// assumed to follow the calendar. Farm_&lt;type&gt; keys are the farm's own data entry.
        /// Locations are looked up in Game1.locations directly: getLocationFromName can generate
        /// mine levels as a side effect.</summary>
        private SeasonSource SeasonSourceFor(string key)
        {
            try
            {
                GameLocation location = Game1.locations.FirstOrDefault(l => string.Equals(l?.Name, key, StringComparison.OrdinalIgnoreCase));
                if (location == null && key.StartsWith(FarmDataKeyPrefix, StringComparison.OrdinalIgnoreCase))
                    location = Game1.getFarm();
                if (location == null) return SeasonSource.Unknown;

                var visited = new HashSet<GameLocation>(ReferenceEqualityComparer.Instance);
                for (; location != null && visited.Add(location); location = location.GetParentLocation())
                {
                    string mapOverride = location.TryGetMapProperty(SeasonOverrideProperty, out string value) ? value : null;
                    SeasonSource? step = SeasonClauses.OverrideStep(mapOverride, location.GetLocationContext()?.SeasonOverride != null);
                    if (step != null) return step.Value;
                }
                return location == null ? SeasonSource.Calendar : SeasonSource.Unknown;   // non-null: a parent cycle
            }
            catch (Exception ex)
            {
                _monitor?.Log($"Season source of '{key}' could not be read ({ex.GetType().Name}: {ex.Message}); treated as unknown.", LogLevel.Trace);
                return SeasonSource.Unknown;
            }
        }

        /// <summary>When each loaded map can first be reached: the maps' own warps and door warps
        /// (GameLocation.doors, the "Warp"/"LockedDoorWarp" tile actions), walked one way from the
        /// farm (<see cref="LocationWeeks"/>). Its own try/catch, failing to null: with no weeks the
        /// availability rules that need them place nothing from a modded map, as before. A map a
        /// layer flags as year-2 content is forbidden like an excluded one.</summary>
        private LocationWeeks ReadLocationWeeks(BundleGenerationTuning tuning, YearTwoMarks marks)
        {
            try
            {
                var links = new List<RawLocationLink>();
                foreach (GameLocation location in KnownData.Locations())
                {
                    if (location?.Name == null) continue;
                    foreach (StardewValley.Warp warp in location.warps)
                        if (!string.IsNullOrEmpty(warp?.TargetName))
                            links.Add(new RawLocationLink(location.Name, warp.TargetName, warp.npcOnly.Value));
                    foreach (var door in location.doors.Pairs)
                        if (!string.IsNullOrEmpty(door.Value))
                            links.Add(new RawLocationLink(location.Name, door.Value));
                }
                // Ways in that the maps do not show (a touch-action warp tile), named by a supported mod's layer.
                links.AddRange(marks.MapLinks);
                LocationWeeks weeks = LocationWeeks.Build(
                    links, name => ItemPoolBuilder.IsExcludedLocation(name, tuning.ExcludedLocationMarkers) || marks.Maps.ContainsKey(name),
                    openingWeeks: marks.MapWeeks, openedEarly: marks.OpenedEarly,
                    mapNames: KnownData.Locations().Select(l => l.Name));
                _monitor?.Log($"Location weeks: {weeks.Reached.Count} maps reached by doors from the farm ({links.Count} warps and doors; {marks.Maps.Count} year-2 map(s) flagged by layers left out).", LogLevel.Trace);
                return weeks;
            }
            catch (Exception ex)
            {
                _monitor?.Log($"Location weeks could not be read ({ex.GetType().Name}: {ex.Message}); no item is placed from a modded map this generation.", LogLevel.Warn);
                return null;
            }
        }

        /// <summary>The earliest week a walkable shop sells each item, from the listings and
        /// placements the reachability read already gathered. Null when either read failed. A shop a
        /// layer flags as year-2 content sells nothing.</summary>
        private ShopWeeks ReadShopWeeks(List<RawShopListing> listings, List<RawShopPlacement> placements, LocationWeeks locationWeeks, YearTwoMarks marks,
            IReadOnlyList<Core.Lexicon.RandomShopItem> randomShopPicks)
        {
            if (listings == null || placements == null || locationWeeks == null) return null;
            try
            {
                ShopWeeks weeks = ShopWeeks.Build(RandomShopPicks.Expand(listings, randomShopPicks), placements, locationWeeks,
                    new HashSet<string>(marks.Shops.Keys, StringComparer.Ordinal),
                    new HashSet<string>(marks.FestivalShops.Keys, StringComparer.Ordinal));
                _monitor?.Log($"Shop weeks: {weeks.Weeks.Count} items sold by a walkable shop.", LogLevel.Trace);
                return weeks;
            }
            catch (Exception ex)
            {
                _monitor?.Log($"Shop weeks could not be read ({ex.GetType().Name}: {ex.Message}); fruit trees and seeds get no shop week this generation.", LogLevel.Warn);
                return null;
            }
        }

        /// <summary>Shop ids opened by an "OpenShop" tile action anywhere in this location. This is
        /// how a shop gets a place when Data/Shops itself records no location. The owner-based
        /// placement above is the important path; this tile scan is a secondary, best-effort
        /// source that finds nothing for shops (like the Fishmonger's) opened by talking to an
        /// NPC rather than by a map tile.</summary>
        private static IEnumerable<string> ShopIdsOpenedIn(GameLocation location)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            xTile.Layers.Layer layer = location.Map?.GetLayer("Buildings");
            if (layer == null) yield break;
            for (int x = 0; x < layer.LayerWidth; x++)
            for (int y = 0; y < layer.LayerHeight; y++)
            {
                xTile.Tiles.Tile tile = layer.Tiles[x, y];
                if (tile == null) continue;
                if (!tile.Properties.TryGetValue("Action", out xTile.ObjectModel.PropertyValue value)) continue;
                string action = value?.ToString() ?? "";
                if (!action.StartsWith("OpenShop", StringComparison.OrdinalIgnoreCase)) continue;
                string[] parts = action.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && found.Add(parts[1])) yield return parts[1];
            }
        }

        /// <summary>Every object id a Data/Shops or Data/Locations line offers, read the way the game
        /// reads it: a plain id as-is, and a fixed-set item query (ALL_ITEMS, FLAVORED_ITEM)
        /// resolved through the game's own ItemQueryResolver with the line's PerItemCondition, so a
        /// mod that sells by context tag is read exactly as it wrote it (Cornucopia, Nexus post
        /// Thrippa 2026-09-25). A tag-filtered RANDOM_ITEMS (O) line (Cornucopia's cart seed lines,
        /// <see cref="ItemQueryRules.IsFilteredRandomPick"/>) is resolved the same way, as
        /// GameObtainabilityData reads it, and each result is marked a random pick: a year-1 source for
        /// the shop weeks' unplaced set, never a week or a reachability route. Other random picks and
        /// non-object queries offer nothing here. Each RandomItemId option is one possible line.</summary>
        private IEnumerable<string> OfferedObjectIds(string itemId, List<string> randomItemId, string perItemCondition)
            => Offered(itemId, randomItemId, perItemCondition, randomPicks: false).Select(o => o.Id);

        /// <summary><see cref="OfferedObjectIds"/> plus, for a shop line only, the random picks of a
        /// tag-filtered RANDOM_ITEMS (O) line, marked as such. Forage never reads them.</summary>
        private IEnumerable<(string Id, bool RandomPick)> OfferedShopIds(string itemId, List<string> randomItemId, string perItemCondition)
            => Offered(itemId, randomItemId, perItemCondition, randomPicks: true);

        private IEnumerable<(string Id, bool RandomPick)> Offered(string itemId, List<string> randomItemId, string perItemCondition, bool randomPicks)
        {
            var raws = new List<string>();
            if (!string.IsNullOrEmpty(itemId)) raws.Add(itemId);
            raws.AddRange((randomItemId ?? new List<string>()).Where(r => !string.IsNullOrEmpty(r)));

            foreach (string raw in raws)
            {
                switch (ItemQueryRules.Classify(raw, IsRegisteredQueryKey))
                {
                    case ShopItemQueryKind.PlainId:
                        yield return (raw, false);
                        break;
                    case ShopItemQueryKind.Resolve:
                        foreach (string id in ResolveQuery(raw, perItemCondition))
                            yield return (id, false);
                        break;
                    case ShopItemQueryKind.Skip when randomPicks && ItemQueryRules.IsFilteredRandomPick(raw, perItemCondition):
                        foreach (string id in ResolveQuery(raw, perItemCondition))
                            yield return (id, true);
                        break;
                }
            }
        }

        /// <summary>The object ids an artifact-spot or machine-output line names
        /// (<see cref="ItemQueryIds"/>). A <c>RANDOM_ITEMS</c> range narrowed by a PerItemCondition is
        /// resolved through the game with that condition, so only the items that pass it count.</summary>
        private IReadOnlyList<string> QueryIds(string raw, string perItemCondition)
            => ItemQueryIds.NeedsItemFilter(raw, perItemCondition)
                ? ResolveQuery(raw, perItemCondition)
                : ItemQueryIds.Expand(raw);

        private static bool IsRegisteredQueryKey(string key)
            => StardewValley.Internal.ItemQueryResolver.ItemResolvers.ContainsKey(key);

        private List<string> ResolveQuery(string query, string perItemCondition)
            => (GameItemQueries.Resolve(query, perItemCondition, _monitor, nameof(GameDataPools)) ?? new List<string>())
                .Where(id => id.StartsWith("(O)", StringComparison.Ordinal)).ToList();

        private static Core.Season? MapSeason(StardewValley.Season? season)
            => season == null ? null : MapSeasonValue(season.Value);

        private static IReadOnlyList<Core.Season> MapSeasons(List<StardewValley.Season> seasons)
            => (seasons ?? new List<StardewValley.Season>()).Select(MapSeasonValue).ToList();

        private static Core.Season MapSeasonValue(StardewValley.Season season)
            => Enum.Parse<Core.Season>(season.ToString(), ignoreCase: true); // map by NAME, never cast
    }
}
