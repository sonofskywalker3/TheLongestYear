using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Bundles;
using StardewValley.ItemTypeDefinitions;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Builds per-room, per-position bundle CANDIDATE pools from the game's own
    /// <c>Data/Bundles</c> (the standard set — every entry is candidate #0 of its position) and
    /// <c>Data/RandomBundles</c> (every matching per-position variant appended as a further
    /// candidate). <see cref="RemixSelector"/> then picks one candidate per position.
    ///
    /// This is pure read-side glue over live game data — no writes, no RunActivation gate needed
    /// here (callers, e.g. <see cref="BundleEngine"/> and whatever schedules a (re)generation,
    /// own the dormant-per-save gate; see MEMORY tly-dormant-per-save-gate-runactivation).
    ///
    /// Data model verified against the decompile
    /// (StardewValley.GameData.Bundles.RandomBundleData/BundleSetData/BundleData) and against
    /// vanilla's own consumer, <c>BundleGenerator.Generate</c> (StardewValley/BundleGenerator.cs):
    ///   - <c>Data/Bundles</c> is Dictionary&lt;string,string&gt; keyed "Room/index" — same
    ///     slash-delimited value format <see cref="BundleParsing"/> already parses.
    ///   - <c>Data/RandomBundles</c> is List&lt;RandomBundleData&gt;; one entry per room
    ///     (<c>AreaName</c> matches the room's <c>Data/Bundles</c> key prefix EXACTLY — that's how
    ///     vanilla's own generator overwrites the right key). Each entry carries <c>BundleSets</c>
    ///     (whole alternate sets, matched by position) and a flat <c>Bundles</c> pool (also
    ///     matched by position, or Index == -1 for "any position").
    ///   - Within a <c>BundleData</c> entry, <c>Index</c> is a POSITION marker (0-based, within
    ///     the room) — NOT the final absolute bundle index. <c>Items</c> is a comma-separated list
    ///     of "stack [QQ] itemIdOrName" entries (space-separated); <c>Pick</c>/<c>RequiredItems</c>
    ///     of -1 mean "all" (mirrored from <c>ParseItemList</c>'s own -1 fallback chain).
    ///
    /// Simplifications vs. vanilla's own <c>BundleGenerator</c> (documented, not required for
    /// glue fidelity — see task-5-report.md):
    ///   - Every <c>BundleSets</c> entry's per-position bundle is folded in as ONE MORE candidate
    ///     for that position (vanilla instead randomly commits to a single whole SET). Our own
    ///     picker is <see cref="RemixSelector"/>, which already makes the per-position choice, so
    ///     there is no need to also pre-select a whole set here — this only widens the pool.
    ///   - <c>Items</c>' <c>Pick</c> field is NOT used to trim the ingredient list HERE (this pool
    ///     builder has no seed available at pool-build time); every parsed ingredient becomes a
    ///     slot and <c>RequiredItems</c> (falling back to <c>Pick</c>, then to the full count)
    ///     becomes <see cref="BundleSpec.NumberOfSlots"/>. <c>Pick</c> itself is still threaded
    ///     through as <see cref="BundleSpec.PickCount"/> so the seeded trim can happen later, at
    ///     generation time, via <see cref="SlotTrimmer"/> (see <c>BundleEngine.Generate</c>) — the
    ///     pool here keeps every candidate untrimmed; PickCount just records the intended
    ///     shown-count for that later step.
    ///   - "[a|b|c]" random-tag brackets in <c>Items</c> deterministically resolve to their FIRST
    ///     option (no RNG available here either) instead of vanilla's random pick.
    /// </summary>
    internal sealed class VanillaBundlePool
    {
        private const string DataBundlesAssetName = "Data/Bundles";
        private const string DataRandomBundlesAssetName = "Data/RandomBundles";
        private const string StoneQualifiedId = "(O)390";

        private const int QualityNormal = 0;
        private const int QualitySilver = 1;
        private const int QualityGold = 2;
        private const int QualityIridium = 4; // project convention (BundleSlotSpec doc) — vanilla's
                                               // own ParseItemString mismaps "IQ" to 3; we keep 4 for
                                               // consistency with QualityTags/BundleRequirement.

        private readonly IMonitor _monitor;

        /// <summary>The item-name table for the build in progress; see <see cref="BuildItemNameIndex"/>.</summary>
        private FuzzyNameIndex _names;

        public VanillaBundlePool(IMonitor monitor)
        {
            _monitor = monitor;
        }

        /// <summary>Per room: position-indexed candidate pools (position 0..n-1, count fixed by
        /// how many standard bundles <c>Data/Bundles</c> defines for that room).</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<BundleSpec>>> BuildRoomPools()
        {
            Dictionary<string, string> standard = Game1.content.Load<Dictionary<string, string>>(DataBundlesAssetName);
            List<RandomBundleData> random = Game1.content.Load<List<RandomBundleData>>(DataRandomBundlesAssetName);
            _names = BuildItemNameIndex();

            // room -> (original absolute index -> that position's growing candidate list), ordered
            // ascending by absolute index so position order matches vanilla's own room ordering.
            var perRoom = new Dictionary<string, SortedDictionary<int, List<BundleSpec>>>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> entry in standard)
            {
                BundleSpec spec = SpecFromStandardEntry(entry.Key, entry.Value);
                if (!perRoom.TryGetValue(spec.Room, out SortedDictionary<int, List<BundleSpec>> byIndex))
                    perRoom[spec.Room] = byIndex = new SortedDictionary<int, List<BundleSpec>>();
                if (!byIndex.TryGetValue(spec.Index, out List<BundleSpec> candidates))
                    byIndex[spec.Index] = candidates = new List<BundleSpec>();
                candidates.Add(spec); // candidate #0 of this position
            }

            foreach (RandomBundleData areaData in random)
            {
                if (areaData?.AreaName == null) continue;
                if (!perRoom.TryGetValue(areaData.AreaName, out SortedDictionary<int, List<BundleSpec>> byIndex))
                    continue; // no matching standard-set positions for this area — nothing to widen

                List<int> positionAbsoluteIndex = ResolvePositionAbsoluteIndex(areaData, byIndex); // position j -> absolute index

                foreach (BundleSetData set in areaData.BundleSets ?? Enumerable.Empty<BundleSetData>())
                    foreach (BundleData bundle in set?.Bundles ?? Enumerable.Empty<BundleData>())
                        AddCandidateAtPosition(bundle, areaData.AreaName, byIndex, positionAbsoluteIndex);

                foreach (BundleData bundle in areaData.Bundles ?? Enumerable.Empty<BundleData>())
                {
                    if (bundle.Index == -1)
                    {
                        // Wildcard: usable at ANY position. Vanilla consumes it for exactly one
                        // empty slot; we widen every position's pool instead (documented above).
                        for (int position = 0; position < positionAbsoluteIndex.Count; position++)
                            AddCandidateAtAbsoluteIndex(bundle, areaData.AreaName, positionAbsoluteIndex[position], byIndex);
                    }
                    else
                    {
                        AddCandidateAtPosition(bundle, areaData.AreaName, byIndex, positionAbsoluteIndex);
                    }
                }
            }

            _names = null; // rebuilt per call: item data can change between builds
            var result = new Dictionary<string, IReadOnlyList<IReadOnlyList<BundleSpec>>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, SortedDictionary<int, List<BundleSpec>>> roomEntry in perRoom)
            {
                var positions = new List<IReadOnlyList<BundleSpec>>();
                int position = 0;
                foreach (KeyValuePair<int, List<BundleSpec>> posEntry in roomEntry.Value)
                {
                    if (posEntry.Value.Count == 0)
                    {
                        _monitor?.Log(
                            $"VanillaBundlePool: room '{roomEntry.Key}' position {position} (index {posEntry.Key}) " +
                            "has no candidates -- skipped.",
                            LogLevel.Warn);
                        position++;
                        continue;
                    }
                    positions.Add(posEntry.Value);
                    position++;
                }
                if (positions.Count > 0)
                    result[roomEntry.Key] = positions;
            }
            return result;
        }

        /// <summary>Vanilla's own remix seeding formula (<c>Game1.GenerateBundles</c>:
        /// <c>Utility.CreateRandom((double)uniqueIDForThisGame * 9.0)</c>).</summary>
        private const double RemixSeedMultiplier = 9.0;

        /// <summary>The game's STANDARD board: <c>Data/Bundles</c> exactly as the game would
        /// hand it to <c>SetBundleData</c> for <see cref="Game1.BundleType.Default"/>
        /// (<c>Game1.GenerateBundles</c>'s else branch). Read-only: the caller must not mutate
        /// the returned asset dictionary.</summary>
        internal static IReadOnlyDictionary<string, string> LoadStandardBundleData()
            => Game1.content.Load<Dictionary<string, string>>(DataBundlesAssetName);

        /// <summary>Bundle name to the picture the game's own data gives it, for filling in boards
        /// saved without one (<see cref="BundlePictures.Fill"/>).</summary>
        internal static IReadOnlyDictionary<string, string> PicturesByName()
        {
            var pictures = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in LoadStandardBundleData())
            {
                BundleSpec spec = SpecFromStandardEntry(entry.Key, entry.Value);
                pictures[spec.Name] = BundlePictures.PictureOf(spec);
            }
            foreach (RandomBundleData area in Game1.content.Load<List<RandomBundleData>>(DataRandomBundlesAssetName))
                foreach (BundleData bundle in (area?.BundleSets ?? Enumerable.Empty<BundleSetData>())
                             .SelectMany(set => set?.Bundles ?? Enumerable.Empty<BundleData>())
                             .Concat(area?.Bundles ?? Enumerable.Empty<BundleData>()))
                    if (!string.IsNullOrEmpty(bundle?.Name) && !string.IsNullOrWhiteSpace(bundle.Sprite))
                        pictures[bundle.Name] = bundle.Sprite;
            foreach (AuthoredBundleDef def in AuthoredBundleCatalog.All)
                pictures[def.Name] = def.Picture;
            return pictures;
        }

        /// <summary>The game's REMIXED board for a given seed, produced by the game's OWN
        /// generator (<c>BundleGenerator.Generate</c>) over <c>Data/RandomBundles</c>, seeded the
        /// way <c>Game1.GenerateBundles</c> seeds it (<c>CreateRandom(seed * 9.0)</c>).
        /// <c>Generate</c> copies <c>Data/Bundles</c> and returns the merged dictionary; it never
        /// touches <c>Game1.netWorldState</c>, so this is safe as a diagnostic.</summary>
        internal static IReadOnlyDictionary<string, string> GenerateRemixedBundleData(int seed)
        {
            List<RandomBundleData> random = Game1.content.Load<List<RandomBundleData>>(DataRandomBundlesAssetName);
            return new BundleGenerator().Generate(random, Utility.CreateRandom(seed * RemixSeedMultiplier));
        }

        /// <summary>Turns a raw <c>Data/Bundles</c>-shaped dictionary (standard or remixed) into a
        /// <see cref="GeneratedBundleSet"/> so a vanilla board runs through exactly the same
        /// classification, gate audit and listing the engine's own boards do.</summary>
        internal static GeneratedBundleSet SetFromBundleData(IReadOnlyDictionary<string, string> data)
        {
            List<BundleSpec> specs = data
                .Select(entry => SpecFromStandardEntry(entry.Key, entry.Value))
                .OrderBy(spec => spec.Room, StringComparer.Ordinal)
                .ThenBy(spec => spec.Index)
                .ToList();
            return new GeneratedBundleSet(specs);
        }

        /// <summary>Resolves position j -&gt; absolute <c>Data/Bundles</c> index, per vanilla's own
        /// mechanism (decompile: <c>BundleGenerator.Generate</c>, StardewValley/BundleGenerator.cs) --
        /// <c>RandomBundleData.Keys</c> is a space-delimited list of absolute indices parsed via
        /// <c>ArgUtility.SplitBySpace</c> into <c>list</c>, where <c>list[j]</c> is the absolute
        /// index vanilla writes position j's pick under (<c>bundleData[AreaName + "/" + list[key]]</c>).
        /// Falls back to <see cref="byIndex"/>'s own ascending key order (the pre-fix behavior) only
        /// when <c>Keys</c> is missing or fails to parse -- logging one WARN naming the room, since
        /// that fallback can silently disagree with vanilla's absolute indices.</summary>
        private List<int> ResolvePositionAbsoluteIndex(RandomBundleData areaData, SortedDictionary<int, List<BundleSpec>> byIndex)
        {
            if (!string.IsNullOrWhiteSpace(areaData.Keys))
            {
                string[] tokens = areaData.Keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length > 0)
                {
                    var parsed = new List<int>(tokens.Length);
                    bool allParsed = true;
                    foreach (string token in tokens)
                    {
                        if (!int.TryParse(token, out int absoluteIndex))
                        {
                            allParsed = false;
                            break;
                        }
                        parsed.Add(absoluteIndex);
                    }
                    if (allParsed)
                        return parsed;
                }
            }

            _monitor?.Log(
                $"VanillaBundlePool: room '{areaData.AreaName}' RandomBundleData.Keys is missing or " +
                "malformed -- falling back to Data/Bundles' own ascending index order for this area's " +
                "position mapping (may not match vanilla's absolute indices).",
                LogLevel.Warn);
            return byIndex.Keys.ToList();
        }

        private void AddCandidateAtPosition(
            BundleData bundle, string room,
            SortedDictionary<int, List<BundleSpec>> byIndex, List<int> positionAbsoluteIndex)
        {
            if (bundle == null || bundle.Index < 0 || bundle.Index >= positionAbsoluteIndex.Count)
                return;
            AddCandidateAtAbsoluteIndex(bundle, room, positionAbsoluteIndex[bundle.Index], byIndex);
        }

        private void AddCandidateAtAbsoluteIndex(
            BundleData bundle, string room, int absoluteIndex, SortedDictionary<int, List<BundleSpec>> byIndex)
        {
            BundleSpec spec = SpecFromRandomEntry(room, absoluteIndex, bundle);
            if (spec == null)
                return; // unresolvable ingredients -- logged in SpecFromRandomEntry, skip this candidate only
            if (!byIndex.TryGetValue(absoluteIndex, out List<BundleSpec> candidates))
                byIndex[absoluteIndex] = candidates = new List<BundleSpec>();
            candidates.Add(spec);
        }

        private static BundleSpec SpecFromStandardEntry(string key, string value)
            => BundleParsing.ToSpec(key, value);

        private BundleSpec SpecFromRandomEntry(string room, int index, BundleData bundle)
        {
            IReadOnlyList<BundleSlotSpec> slots = ParseRandomItems(bundle.Items, room, bundle.Name);
            if (slots.Count == 0)
            {
                _monitor?.Log(
                    $"VanillaBundlePool: room '{room}' candidate '{bundle.Name}' resolved zero usable " +
                    "ingredients -- skipped.",
                    LogLevel.Trace);
                return null;
            }

            int color = ColorNameToIndex(bundle.Color);
            int numberOfSlots = bundle.RequiredItems >= 0 ? bundle.RequiredItems
                : bundle.Pick >= 0 ? bundle.Pick
                : slots.Count;
            string reward = ResolveReward(bundle.Reward);

            return new BundleSpec(room, index, bundle.Name, bundle.Name, reward, color, numberOfSlots, slots,
                PickCount: bundle.Pick, Picture: bundle.Sprite ?? "");
        }

        private IReadOnlyList<BundleSlotSpec> ParseRandomItems(string itemsField, string room, string bundleName)
        {
            var result = new List<BundleSlotSpec>();
            if (string.IsNullOrWhiteSpace(itemsField))
                return result;

            string resolved = ResolveRandomTags(itemsField);
            foreach (string rawEntry in resolved.Split(','))
            {
                string entryText = rawEntry.Trim();
                if (entryText.Length == 0)
                    continue;

                string[] parts = entryText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !int.TryParse(parts[0], out int stack))
                {
                    _monitor?.Log(
                        $"VanillaBundlePool: room '{room}' candidate '{bundleName}' -- malformed item " +
                        $"entry '{entryText}', skipping that ingredient.",
                        LogLevel.Trace);
                    continue;
                }

                int fieldIndex = 1;
                int quality = QualityNormal;
                switch (parts[fieldIndex])
                {
                    case "NQ": quality = QualityNormal; fieldIndex++; break;
                    case "SQ": quality = QualitySilver; fieldIndex++; break;
                    case "GQ": quality = QualityGold; fieldIndex++; break;
                    case "IQ": quality = QualityIridium; fieldIndex++; break;
                }

                string itemText = string.Join(" ", parts.Skip(fieldIndex));
                string itemId = ResolveItemId(itemText, stack);
                if (itemId == null)
                {
                    _monitor?.Log(
                        $"VanillaBundlePool: room '{room}' candidate '{bundleName}' -- couldn't resolve " +
                        $"item text '{itemText}', skipping that ingredient.",
                        LogLevel.Trace);
                    continue;
                }

                result.Add(new BundleSlotSpec(itemId, stack, quality));
            }
            return result;
        }

        /// <summary>Deterministically resolves "[a|b|c]" random-tag groups to their FIRST option
        /// (no RNG is available at pool-build time — see class doc).</summary>
        private static string ResolveRandomTags(string data)
        {
            int openIndex;
            while ((openIndex = data.LastIndexOf('[')) >= 0)
            {
                int closeIndex = data.IndexOf(']', openIndex);
                if (closeIndex == -1)
                    break;
                string inner = data.Substring(openIndex + 1, closeIndex - openIndex - 1);
                string chosen = inner.Split('|')[0];
                data = data.Remove(openIndex, closeIndex - openIndex + 1).Insert(openIndex, chosen);
            }
            return data;
        }

        /// <summary>The name table <c>Utility.fuzzyItemSearch</c> builds on every call, built once
        /// per pool build instead (internal names, first id per name, Stone forced to (O)390). The
        /// per-call rebuild cost about 4 ms a lookup, 487 lookups a build: the two-second freeze on
        /// closing the post-loop shrine (log, 2026-09-16).</summary>
        private static FuzzyNameIndex BuildItemNameIndex()
        {
            var items = new Dictionary<string, string>();
            foreach (IItemDataDefinition itemType in ItemRegistry.ItemTypes)
            {
                foreach (string itemId in itemType.GetAllIds())
                {
                    string itemName = itemType.GetData(itemId).InternalName;
                    if (!items.ContainsKey(itemName))
                        items[itemName] = itemType.Identifier + itemId;
                }
            }
            ParsedItemData stoneData = ItemRegistry.GetData(StoneQualifiedId);
            if (stoneData != null)
                items[stoneData.InternalName] = StoneQualifiedId;
            return new FuzzyNameIndex(items);
        }

        /// <summary><c>Utility.fuzzyItemSearch</c> against the prebuilt table.</summary>
        private Item FuzzyItemSearch(string query, int stack)
        {
            string qualifiedId = (_names ??= BuildItemNameIndex()).Find(query);
            return qualifiedId != null ? ItemRegistry.Create(qualifiedId, stack) : null;
        }

        private string ResolveItemId(string itemText, int stack)
        {
            if (string.IsNullOrEmpty(itemText))
                return null;

            if (char.IsDigit(itemText[0]))
            {
                Item item = ItemRegistry.Create("(O)" + itemText, stack, allowNull: true);
                return item?.ItemId;
            }

            if (itemText.EndsWith("category", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    System.Reflection.FieldInfo field = typeof(StardewValley.Object).GetField(itemText);
                    if (field != null)
                        return ((int)field.GetValue(null)).ToString();
                }
                catch (Exception ex)
                {
                    // Fall through to fuzzy search below.
                    PatchLog.Trace($"Vanilla board: category field '{itemText}' did not resolve ({ex.GetType().Name}); trying a fuzzy item search.");
                }
            }

            try
            {
                Item item = FuzzyItemSearch(itemText, stack);
                return item?.ItemId;
            }
            catch (Exception ex)
            {
                PatchLog.Trace($"Vanilla board: fuzzy item search for '{itemText}' failed ({ex.GetType().Name}: {ex.Message}); the slot is skipped.");
                return null;
            }
        }

        private string ResolveReward(string rawReward)
        {
            if (string.IsNullOrEmpty(rawReward) || !char.IsDigit(rawReward[0]))
                return rawReward ?? "";

            try
            {
                string[] parts = rawReward.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !int.TryParse(parts[0], out int stackCount))
                    return rawReward;

                string query = string.Join(" ", parts.Skip(1));
                Item item = FuzzyItemSearch(query, stackCount);
                if (item == null)
                    return rawReward;

                // Mirrors vanilla's own BundleGenerator.Generate() reward resolution exactly
                // (StardewValley/BundleGenerator.cs) -- it's the only function that turns a
                // resolved Item back into the Data/Bundles reward-string format, and it's the
                // same obsolete-but-still-load-bearing call vanilla itself makes here.
#pragma warning disable CS0618 // Utility.getStandardDescriptionFromItem is Obsolete
                return Utility.getStandardDescriptionFromItem(item, item.Stack);
#pragma warning restore CS0618
            }
            catch (Exception ex)
            {
                PatchLog.Trace($"Vanilla board: reward '{rawReward}' did not resolve ({ex.GetType().Name}: {ex.Message}); kept as written.");
                return rawReward;
            }
        }

        /// <summary>Mirrors BundleGenerator's own Color-name switch (StardewValley/BundleGenerator.cs).</summary>
        private static int ColorNameToIndex(string colorName)
        {
            switch (colorName)
            {
                case "Red": return 4;
                case "Blue": return 5;
                case "Green": return 0;
                case "Orange": return 2;
                case "Purple": return 1;
                case "Teal": return 6;
                case "Yellow": return 3;
                default: return 0;
            }
        }
    }
}
