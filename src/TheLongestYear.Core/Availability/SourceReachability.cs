using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.Availability;

/// <summary>Whether an item is PROVABLY out of reach this run.
///
/// Sources are alternatives, so an item is only condemned when every known route to it is
/// unreachable, and an item nothing can trace stays allowed (Jeff, 2026-09-10). Over-exclusion
/// silently strips real mod content, which no player could diagnose; under-exclusion merely leaves
/// the status quo.
///
/// Answers are memoised per instance, so build one per generation and throw it away after.</summary>
public sealed class SourceReachability
{
    private readonly IReadOnlySet<string> _unreachableLocations;
    private readonly Dictionary<string, List<RawShopListing>> _listingsByItem;
    private readonly Dictionary<string, List<string>> _shopLocations;
    private readonly Dictionary<string, List<string>> _seedByHarvest;
    private readonly IReadOnlySet<string> _reachableSpawnIds;
    private readonly IReadOnlySet<string> _excludedCatchIds;
    private readonly IReadOnlySet<string> _mixedSeedIds;
    private readonly Dictionary<string, bool> _memo = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _reasons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<RawRecipeEntry>> _recipesByOutput;
    private readonly HashSet<string> _inProgress = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<RawMachineRule>> _machineRulesByOutput = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<RawAnimalSource>> _animalsByProduce = new(StringComparer.Ordinal);

    /// <param name="machineRules">Data/Machines rules. A machine good is out of reach when every
    /// rule that makes it needs one specific input that is itself out of reach.</param>
    /// <param name="animals">Data/FarmAnimals. Produce is out of reach when every animal that
    /// makes it can neither be bought nor hatched from an egg reachable some OTHER way.</param>
    /// <param name="excludedCatchIds">Ids with a Data/Locations FISH row in an excluded place
    /// (ItemPoolBuilder.IsExcludedLocation markers: Ginger Island, Fable Reef...). A known route
    /// that is closed: such a fish is out of reach unless something else vouches for it (a catch
    /// row anywhere reachable, which is in <paramref name="reachableSpawnIds"/>, or a reachable
    /// shop). Fish rows only: forage rows on the island (Purple Mushroom in the island cave) name
    /// items the game also hands out from code with no data row, so they prove nothing.</param>
    /// <param name="mixedSeedIds">Seeds a bag of Mixed Seeds can become on a year-1 farm through
    /// another mod's pool (<see cref="MixedSeedPool.FarmSeeds"/>). Such a seed is in reach whatever its
    /// shop lines say, so its crop is too.</param>
    public SourceReachability(
        IReadOnlySet<string> unreachableLocations,
        IReadOnlyList<RawShopListing> shopListings,
        IReadOnlyList<RawShopPlacement> shopPlacements,
        IReadOnlyList<RawCropEntry> crops,
        IReadOnlyList<RawRecipeEntry> recipes,
        IReadOnlySet<string> reachableSpawnIds,
        IReadOnlyList<RawMachineRule>? machineRules = null,
        IReadOnlyList<RawAnimalSource>? animals = null,
        IReadOnlySet<string>? excludedCatchIds = null,
        IReadOnlySet<string>? mixedSeedIds = null,
        IReadOnlySet<string>? ruledOutIds = null)
    {
        _ruledOutIds = ruledOutIds ?? new HashSet<string>(StringComparer.Ordinal);
        _excludedCatchIds = excludedCatchIds ?? new HashSet<string>(StringComparer.Ordinal);
        _mixedSeedIds = mixedSeedIds ?? new HashSet<string>(StringComparer.Ordinal);

        foreach (RawMachineRule rule in machineRules ?? Array.Empty<RawMachineRule>())
        {
            if (rule?.OutputItemIds == null) continue;
            foreach (string output in rule.OutputItemIds)
            {
                if (string.IsNullOrEmpty(output)) continue;
                string id = Qualify(output);
                if (!_machineRulesByOutput.TryGetValue(id, out List<RawMachineRule>? list))
                    _machineRulesByOutput[id] = list = new List<RawMachineRule>();
                list.Add(rule);
            }
        }

        foreach (RawAnimalSource animal in animals ?? Array.Empty<RawAnimalSource>())
        {
            if (animal?.ProduceItemIds == null) continue;
            foreach (string produce in animal.ProduceItemIds)
            {
                if (string.IsNullOrEmpty(produce)) continue;
                string id = Qualify(produce);
                if (!_animalsByProduce.TryGetValue(id, out List<RawAnimalSource>? list))
                    _animalsByProduce[id] = list = new List<RawAnimalSource>();
                if (!list.Contains(animal)) list.Add(animal);
            }
        }

        _unreachableLocations = unreachableLocations ?? new HashSet<string>(StringComparer.Ordinal);
        // The mines give their fish in code, so no data row proves them. Lava Eel's only row is the
        // Caldera on Ginger Island, which condemned it on every board that asked for it.
        var spawns = new HashSet<string>(reachableSpawnIds ?? new HashSet<string>(), StringComparer.Ordinal);
        spawns.UnionWith(Obtainability.CodeSources.MineFish().Select(fish => fish.ItemId));
        _reachableSpawnIds = spawns;

        _listingsByItem = new Dictionary<string, List<RawShopListing>>(StringComparer.Ordinal);
        foreach (RawShopListing listing in shopListings ?? Array.Empty<RawShopListing>())
        {
            // A random pick is a lottery, not a route (ItemQueryRules): it neither condemns nor clears.
            if (listing == null || string.IsNullOrEmpty(listing.ItemId) || listing.RandomPick) continue;
            string id = Qualify(listing.ItemId);
            if (!_listingsByItem.TryGetValue(id, out List<RawShopListing>? list))
                _listingsByItem[id] = list = new List<RawShopListing>();
            list.Add(listing);
        }

        _shopLocations = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (RawShopPlacement placement in shopPlacements ?? Array.Empty<RawShopPlacement>())
        {
            if (placement == null || string.IsNullOrEmpty(placement.ShopId)) continue;
            if (!_shopLocations.TryGetValue(placement.ShopId, out List<string>? list))
                _shopLocations[placement.ShopId] = list = new List<string>();
            if (!string.IsNullOrEmpty(placement.LocationName)) list.Add(placement.LocationName);
        }
        // The shops the game opens from code at a fixed map (the Island Trader, the resort bar, the
        // Volcano dwarf, the Desert Trader) have no owner and no tile, so they used to be unplaced,
        // an unknown route that kept everything they sell allowed. ShopWeeks already knows where
        // they stand; read the same table here so an item sold only on the island is a closed route.
        foreach (KeyValuePair<string, string> fixedShop in ShopWeeks.CodeOpenedShops)
        {
            if (!_shopLocations.TryGetValue(fixedShop.Key, out List<string>? list))
                _shopLocations[fixedShop.Key] = list = new List<string>();
            if (!list.Contains(fixedShop.Value)) list.Add(fixedShop.Value);
        }

        // A LIST, not a single value: mods define several seeds yielding one harvest, and a
        // scalar would let whichever row enumerated last erase a reachable alternative.
        _seedByHarvest = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (RawCropEntry crop in crops ?? Array.Empty<RawCropEntry>())
        {
            if (crop?.HarvestItemId == null || string.IsNullOrEmpty(crop.SeedItemId)) continue;
            string harvest = Qualify(crop.HarvestItemId);
            if (!_seedByHarvest.TryGetValue(harvest, out List<string>? seeds))
                _seedByHarvest[harvest] = seeds = new List<string>();
            string seed = Qualify(crop.SeedItemId);
            if (!seeds.Contains(seed)) seeds.Add(seed);
        }

        // A LIST for the same reason as the seeds: a reachable vanilla recipe and an
        // unreachable mod recipe can produce the same object, and the last one written must not
        // become the only one considered.
        _recipesByOutput = new Dictionary<string, List<RawRecipeEntry>>(StringComparer.Ordinal);
        foreach (RawRecipeEntry recipe in recipes ?? Array.Empty<RawRecipeEntry>())
        {
            if (recipe?.OutputItemId == null) continue;
            string output = Qualify(recipe.OutputItemId);
            if (!_recipesByOutput.TryGetValue(output, out List<RawRecipeEntry>? list))
                _recipesByOutput[output] = list = new List<RawRecipeEntry>();
            list.Add(recipe);
        }
    }

    /// <summary>Why each condemned id was condemned, for the log. Populated as
    /// <see cref="IsUnreachable"/> runs.</summary>
    public IReadOnlyDictionary<string, string> Reasons => _reasons;

    /// <summary>True when no route to the item is known at all: nothing sells it, grows it, makes it,
    /// lays it or spawns it. Such an item is allowed (<see cref="IsUnreachable"/> is false), which is
    /// not the same as having a route.</summary>
    public bool KnowsNoSource(string qualifiedItemId)
    {
        if (string.IsNullOrEmpty(qualifiedItemId)) return true;
        string id = Qualify(qualifiedItemId);
        return !_reachableSpawnIds.Contains(id) && !_mixedSeedIds.Contains(id) && !_excludedCatchIds.Contains(id)
            && !(_listingsByItem.TryGetValue(id, out List<RawShopListing>? listings) && listings.Any(l => !l.IsRecipe))
            && !(_seedByHarvest.TryGetValue(id, out List<string>? seeds) && seeds.Count > 0)
            && !(_recipesByOutput.TryGetValue(id, out List<RawRecipeEntry>? recipes) && recipes.Count > 0)
            && !(_machineRulesByOutput.TryGetValue(id, out List<RawMachineRule>? rules) && rules.Count > 0)
            && !(_animalsByProduce.TryGetValue(id, out List<RawAnimalSource>? animals) && animals.Count > 0);
    }

    public bool IsUnreachable(string qualifiedItemId)
    {
        if (string.IsNullOrEmpty(qualifiedItemId)) return false;
        string id = Qualify(qualifiedItemId);
        if (_memo.TryGetValue(id, out bool cached)) return cached;

        // A cycle means we are already asking this question further up the stack. Answer
        // "reachable" so a loop can never condemn an item on its own account. Never make this
        // guard exact (tracking the cycle's own reachability and resolving it precisely once
        // the loop closes): an exact answer here could still land on "unreachable" and condemn
        // an item purely because of how a recipe graph happens to be shaped, which this class
        // must never do. The provisional "reachable" answer this guard gives can only ever be
        // too generous, and generous is the accepted direction; a memo built on top of it can
        // therefore only ever be too generous as well, never wrongly condemning.
        if (!_inProgress.Add(id)) return false;
        try
        {
            bool verdict = Decide(id, out string reason);
            _memo[id] = verdict;
            if (verdict) _reasons[id] = reason;
            return verdict;
        }
        finally
        {
            _inProgress.Remove(id);
        }
    }

    /// <summary>Why an item a layer rules out of year 1 is out of reach (the log and tly_itemmodel).</summary>
    public const string RuledOutReason = "a supported mod's layer rules it is not had in year 1";

    private readonly IReadOnlySet<string> _ruledOutIds;

    private bool Decide(string id, out string reason)
    {
        reason = "";

        // A layer's ruling beats what the data seems to show: the routes are there, behind progress
        // the rules do not judge.
        if (_ruledOutIds.Contains(id))
        {
            reason = RuledOutReason;
            return true;
        }

        // Positive proof beats every condemning rule. An item that spawns somewhere reachable
        // is reachable, whatever else also happens to list it.
        if (_reachableSpawnIds.Contains(id)) return false;
        if (_mixedSeedIds.Contains(id)) return false;

        bool anySourceKnown = false;

        // Caught only in excluded places (the positive-proof check above already let through any
        // fish that also bites somewhere reachable). Player report 2026-10, paigefromabook: a
        // Stingray (Pirate Cove only, sold nowhere) read as "untraceable, allowed".
        if (_excludedCatchIds.Contains(id))
        {
            anySourceKnown = true;
            reason = "it is caught only in places this run cannot reach";
        }

        if (BoughtSomewhere(id, out bool shopUnreachable))
        {
            anySourceKnown = true;
            if (!shopUnreachable) return false;   // a reachable shop is enough
            reason = "no reachable shop sells it";
        }

        if (_seedByHarvest.TryGetValue(id, out List<string>? seeds) && seeds.Count > 0)
        {
            anySourceKnown = true;
            string? blockedSeed = null;
            foreach (string seed in seeds)
            {
                if (!IsUnreachable(seed)) { blockedSeed = null; break; }   // one good seed is enough
                blockedSeed ??= seed;
            }
            if (blockedSeed == null) return false;
            reason = $"its seed {blockedSeed} is out of reach";
        }

        if (_recipesByOutput.TryGetValue(id, out List<RawRecipeEntry>? recipeList) && recipeList.Count > 0)
        {
            anySourceKnown = true;
            string? recipeReason = null;
            foreach (RawRecipeEntry recipe in recipeList)
            {
                string? blocked = FirstUnreachableIngredient(recipe);
                if (blocked != null)
                    recipeReason ??= $"ingredient {blocked} is out of reach";
                else if (!RecipeLearnable(id, recipe))
                    recipeReason ??= "its recipe cannot be learned anywhere reachable";
                else
                    return false;   // one cookable route is enough
            }
            reason = recipeReason ?? "";
        }

        if (_machineRulesByOutput.TryGetValue(id, out List<RawMachineRule>? machineRules) && machineRules.Count > 0)
        {
            anySourceKnown = true;
            string? blockedInput = null;
            foreach (RawMachineRule rule in machineRules)
            {
                // A rule that takes tags ("any egg") or no input at all has many ways in: treat
                // it as open, the same way a recipe's category ingredient is.
                if (string.IsNullOrEmpty(rule.RequiredItemId)) return false;
                string input = Qualify(rule.RequiredItemId);
                if (!IsUnreachable(input)) return false;   // one working machine route is enough
                blockedInput ??= input;
            }
            reason = $"its machine input {blockedInput} is out of reach";
        }

        if (_animalsByProduce.TryGetValue(id, out List<RawAnimalSource>? animals) && animals.Count > 0)
        {
            anySourceKnown = true;
            foreach (RawAnimalSource animal in animals)
                if (AnimalObtainable(animal, id)) return false;
            reason = $"{animals[0].Name} cannot be bought and hatches only from an egg out of reach";
        }

        return anySourceKnown;
    }

    /// <summary>Marnie sells it, or it hatches from an egg reachable some way OTHER than laying
    /// it. The Ostrich hatches only from the Ostrich Egg it lays, so that egg must be skipped
    /// here, not answered by the cycle guard, which would call the closed loop reachable.</summary>
    private bool AnimalObtainable(RawAnimalSource animal, string produceId)
    {
        if (animal.Buyable) return true;
        foreach (string egg in animal.EggItemIds ?? Array.Empty<string>())
        {
            if (string.IsNullOrEmpty(egg)) continue;
            string qualified = Qualify(egg);
            if (qualified == produceId) continue;
            if (!IsUnreachable(qualified)) return true;
        }
        return false;
    }

    private string? FirstUnreachableIngredient(RawRecipeEntry recipe)
    {
        foreach (string ingredient in recipe.IngredientItemIds ?? Array.Empty<string>())
        {
            if (string.IsNullOrEmpty(ingredient)) continue;
            // A category ref ("any fish") is satisfied by many items; treat it as reachable.
            if (BundleParsing.IsCategoryRef(ingredient)) continue;
            string qualified = Qualify(ingredient);
            if (IsUnreachable(qualified)) return qualified;
        }
        return null;
    }

    /// <summary>Whether the player could ever learn this recipe. The unlock field names a normal
    /// route (a skill level, the TV, friendship, or simply known from the start), OR some shop in a
    /// reachable place teaches it. "none" means no normal route exists, which leaves only the
    /// shops. Nexus posts 2026-09-10: every Fishmonger recipe is "none" and taught only on Ginger
    /// Island, which is what rules out its five all-vanilla dishes.</summary>
    private bool RecipeLearnable(string id, RawRecipeEntry recipe)
    {
        string unlock = (recipe.Unlock ?? "").Trim();
        // Only the LITERAL string "none" is treated as "no normal route". Anything else,
        // including an empty or missing field, counts as learnable. Verified against the live
        // Data/CookingRecipes on 2026-09-10: all 81 vanilla recipes use l, f, s, default or the
        // literal string "null", and NOT ONE uses "none" or an empty field. So this rule cannot
        // touch vanilla cooking, and condemning an unparsed field would be inventing proof.
        if (!unlock.Equals("none", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!_listingsByItem.TryGetValue(id, out List<RawShopListing>? listings)) return true;
        bool anyPlaced = false, allUnreachable = true;
        foreach (RawShopListing listing in listings)
        {
            if (!listing.IsRecipe) continue;
            if (listing.LockedAfterYearOne) { anyPlaced = true; continue; }   // teaches only from year 2
            if (!_shopLocations.TryGetValue(listing.ShopId, out List<string>? places))
            {
                // An unplaced teaching shop is an UNKNOWN route, not a closed one, exactly like
                // BoughtSomewhere's own unplaced-shop case: the Traveling Cart, Night Market and
                // festival vendors teach recipes too, and have no discoverable placement.
                allUnreachable = false;
                continue;
            }
            foreach (string place in places)
            {
                anyPlaced = true;
                if (!_unreachableLocations.Contains(place)) allUnreachable = false;
            }
        }
        // Nothing teaches it anywhere we can place: not learnable. A recipe taught by an
        // unplaced shop keeps the benefit of the doubt.
        return !anyPlaced || !allUnreachable;
    }

    /// <summary>True when some shop SELLS this item (recipe listings excluded).
    /// <paramref name="unreachable"/> is set when every such shop with a known placement sits
    /// somewhere unreachable.</summary>
    private bool BoughtSomewhere(string id, out bool unreachable)
    {
        unreachable = false;
        if (!_listingsByItem.TryGetValue(id, out List<RawShopListing>? listings)) return false;

        bool anySale = false, anyPlaced = false, allUnreachable = true;
        foreach (RawShopListing listing in listings)
        {
            if (listing.IsRecipe) continue;       // teaches the recipe, does not sell the item
            anySale = true;
            if (listing.LockedAfterYearOne)
            {
                // A known seller, but only from year 2, which a loop never reaches: a closed
                // route, the same as a shop on an unreachable map (Nexus post Thrippa, 2026-09-25).
                anyPlaced = true;
                continue;
            }
            if (!_shopLocations.TryGetValue(listing.ShopId, out List<string>? places) || places.Count == 0)
            {
                // A shop nobody could place is an UNKNOWN route, not a closed one. The
                // Traveling Cart, Night Market and festival vendors are opened from game code
                // and have no discoverable placement, and mods open shops from dialogue and
                // events. Skipping these would let one island shop condemn an item the cart
                // sells every spring, so a single unplaced seller keeps the item allowed.
                allUnreachable = false;
                continue;
            }
            foreach (string place in places)
            {
                anyPlaced = true;
                if (!_unreachableLocations.Contains(place)) allUnreachable = false;
            }
        }
        if (!anySale) return false;
        unreachable = anyPlaced && allUnreachable;
        return true;
    }

    private static string Qualify(string id) => BundleParsing.NormalizeItemId(id);
}
