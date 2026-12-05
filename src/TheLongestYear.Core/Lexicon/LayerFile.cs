using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheLongestYear.Core.Obtainability;

namespace TheLongestYear.Core.Lexicon;

/// <summary>What a supported mod's layer says that its game data cannot: routes the data does not
/// describe (<see cref="ExtraSources"/>, by qualified item id, injected as direct sources before the
/// build), year rulings for the Traveling Cart's year 2 slot, and availability week rulings. Written by
/// hand in <c>assets/lexicon/layers/&lt;UniqueId&gt;.inputs.json</c>; <see cref="CheckedVersion"/> is the
/// mod version the layer was mapped against.</summary>
public sealed record LayerInputs(
    string UniqueId, string CheckedVersion,
    IReadOnlyDictionary<string, IReadOnlyList<ObtainSource>> ExtraSources,
    IReadOnlyDictionary<string, YearRuling> YearRulings,
    IReadOnlyDictionary<string, int> WeekRulings, string Notes)
{
    /// <summary>The first 8 hex digits of the SHA-256 of the file text this was read from (empty when
    /// made in code); part of the cache key, so editing a layer file does not reuse a stale entry.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string TextHash { get; init; } = "";

    /// <summary>The mods this file is for: one, or for a combination file
    /// (<c>A+B.inputs.json</c>, <see cref="UniqueId"/> <c>"A+B"</c>) every mod it names. A combination's
    /// routes and rulings are for content that exists only when all of them are installed (one mod's
    /// spawn groups on another's maps, a doorway between two mods' maps), and apply only then.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> Mods
        => (UniqueId ?? "").Split(LayerFile.Joiner, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsCombination => Mods.Count > 1;

    /// <summary>Fishing rows the game data does not hold (a fish a mod hands out in code), written as
    /// Data/Locations fish rows are read (<see cref="LocationSpawn"/>). They join the build's fish rows,
    /// so they give routes and catch rates (<see cref="FishCatchRates"/>) as a data row would.</summary>
    public IReadOnlyList<LocationSpawn> FishSpawns { get; init; } = Array.Empty<LocationSpawn>();

    /// <summary>Monster drops a framework adds in code (Monster Variety's variety drops), written as
    /// Data/Monsters drop pairs are read (<see cref="LayerMonsterDrop"/>). They join the game's drop rows in
    /// both readers, after the row hashes are taken: a route with the mine floor and the per-kill test
    /// (<see cref="MineSources.RepeatableDropChance"/>) of a data drop, and a board week by the monster's
    /// mine area (<see cref="Availability.MonsterDropAvailability"/>).</summary>
    public IReadOnlyList<LayerMonsterDrop> MonsterDrops { get; init; } = Array.Empty<LayerMonsterDrop>();

    /// <summary>Shop lines whose item the mod re-picks every day (a Content Patcher <c>{{Random: a, b, c}}</c>
    /// in the line's ItemId), so the data holds a different one of them each day. The live line is read as
    /// all of them, a random pick, before the data is hashed or built: the answers match on any day.</summary>
    public IReadOnlyList<RandomShopItem> RandomShopItems { get; init; } = Array.Empty<RandomShopItem>();

    /// <summary>Per qualified item id, the week (<see cref="YearTwoWeeks.First"/> to <see cref="YearTwoWeeks.Last"/>)
    /// and effort (0 to <see cref="YearTwoWeeks.MaxEffort"/>) a year-2 route gives it, with the reason.</summary>
    public IReadOnlyDictionary<string, YearTwoRuling> YearTwoRulings { get; init; }
        = new Dictionary<string, YearTwoRuling>(StringComparer.Ordinal);

    /// <summary>Maps (by location name) whose data routes are flagged as year 2 or Ginger Island.</summary>
    public IReadOnlyDictionary<string, YearTwoFlag> YearTwoMaps { get; init; }
        = new Dictionary<string, YearTwoFlag>(StringComparer.Ordinal);

    /// <summary>Shops (by shop id) whose data routes are flagged as year 2 or Ginger Island.</summary>
    public IReadOnlyDictionary<string, YearTwoFlag> YearTwoShops { get; init; }
        = new Dictionary<string, YearTwoFlag>(StringComparer.Ordinal);

    /// <summary>Maps (by location name) a player cannot stand in before a week of year 1
    /// (<see cref="MapWeekRange.First"/> to <see cref="MapWeekRange.Last"/>), when the map's own doors
    /// do not say so: a door behind a paid bundle, a wall a scene takes down, a friendship lock. The
    /// map walk holds the map, and every map reached only through it, to that week, and a route naming
    /// <c>location:&lt;map&gt;</c> lands no earlier.</summary>
    public IReadOnlyDictionary<string, int> MapWeeks { get; init; }
        = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Ways between maps the walk cannot read from the maps' warps and doors (a touch-action
    /// warp tile, a warp made in code), each one way, From the map it stands in To the map it leads to.</summary>
    public IReadOnlyList<RawLocationLink> MapLinks { get; init; } = Array.Empty<RawLocationLink>();

    /// <summary>Where a shop opens when the map as loaded does not always say so: a counter whose
    /// "OpenShop" tile the mod swaps by weekday (East Scarp's village stall is Aideen's on some days
    /// and Jessie's on others), or one opened in code. The tile scan reads only today's map, so
    /// without this the shop's place, and the weeks of what it sells, would change with the day the
    /// answers were built or read.</summary>
    public IReadOnlyList<RawShopPlacement> ShopPlacements { get; init; } = Array.Empty<RawShopPlacement>();

    /// <summary>Items a player cannot have in year 1 although the rules date them there: the only
    /// source waits on progress the rules do not judge (a shop line behind a late friendship scene, a
    /// crop that needs a Garden Pot). Each is kept off the year-1 board with everything made only from
    /// it, the Traveling Cart's year 2 slot may sell it, and a <see cref="YearTwoRulings"/> entry may
    /// date it.</summary>
    public IReadOnlyList<string> NotYearOne { get; init; } = Array.Empty<string>();

    /// <summary>Game state queries the mod registers that cannot hold in a year-1 loop, by query key
    /// ("APEX_HAS_FISH_M2": Apex Mastery's mastery perk needs two prestiges, each with all five skills at
    /// 10). A Data/Locations forage, fish or artifact-spot row with an un-negated top-level clause naming one
    /// is not read at all, not even as a competing fish, and the availability readers' shop-line
    /// check skips it too (<see cref="Availability.YearOneCondition"/>). Shop lines, geode and monster
    /// drops on the obtain side are not filtered yet.</summary>
    public IReadOnlyList<string> ClosedQueries { get; init; } = Array.Empty<string>();

    /// <summary>Shops that open only at a festival, by the festival's id: a Data/Festivals key
    /// ("winter8") or a Data/PassiveFestivals id. The rules know vanilla's stalls by name; a mod's stall
    /// named here is read the same way (its lines are festival routes on the festival's days, and the
    /// shop gives no week of its own).</summary>
    public IReadOnlyDictionary<string, string> FestivalShops { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Fields of data entries to read as written here whatever the game holds, by asset, entry
    /// key and field name (<see cref="PinnedDataFields"/>): for an entry the mod changes once the player
    /// has seen an event, the value a new farm has.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>> DataFields { get; init; }
        = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>>(StringComparer.Ordinal);

    /// <summary>The Data/Fish row to read for a fish the mod rewrites during the year, by Data/Fish key
    /// (<see cref="PinnedFishData"/>).</summary>
    public IReadOnlyDictionary<string, string> FishData { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Unlocks for recipes the mod teaches by a letter or a scene, by asset
    /// (<see cref="PinnedRecipeUnlocks.CraftingAsset"/> or <see cref="PinnedRecipeUnlocks.CookingAsset"/>)
    /// then recipe key, written in the game's own unlock words ("s Fishing 2", "f Wizard 4"): read in
    /// place of the data's "null" or "mail" (<see cref="PinnedRecipeUnlocks"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RecipeUnlocks { get; init; }
        = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

    /// <summary>Cooking stations that alone make some of the mod's dishes (a Better Crafting station
    /// with exclusive recipes), by the station's qualified id, each with the cooking recipe keys it
    /// makes: those dishes are dated from the station, not from the kitchen.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ExclusiveCookingStations { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Ways the mod adds into a map this mod holds to a week by name (the Secret Woods behind
    /// its log, the Sewer behind its key): with the mod installed the map opens at the back door's week
    /// when that is earlier, in the map walk, the landing tables and the availability weeks alike.</summary>
    public IReadOnlyList<MapBackDoor> MapBackDoors { get; init; } = Array.Empty<MapBackDoor>();

    /// <summary>True when the mod puts seeds into another mod's Mixed Seeds pool (Cornucopia fills Item
    /// Extensions' when that mod is installed). Its answers are then not the same with and without the
    /// pool, so every answers file naming it must hold the <see cref="AnswerSet.MixedSeedPoolTag"/>
    /// variants itself, written in a game where the pool is filled; a layer without this is read at the
    /// variant's stem. Left out of a written file when false.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FillsMixedSeedPool { get; init; }
}

/// <summary>A way a mod adds into a gated map. <see cref="Map"/> is the gated map, <see cref="Week"/>
/// (<see cref="MapWeekRange.First"/> to <see cref="MapWeekRange.Last"/>) the first week of year 1 a
/// player can walk it, <see cref="From"/> the map it leads in from (for the reader; the week is the
/// ruling). <see cref="UnlessMods"/> are mod ids that close it: the mod leaves the way out when one of
/// them is installed, so the back door is ignored then. <see cref="WhenUpgrade"/> is an upgrade id the
/// save must own for the way to be open (Deep Woods' minecart stop runs from day 1 only with Keep
/// Minecarts): such a back door gives the save its own variant of the answers
/// (<see cref="AnswerSet.VariantName"/>), written on a farm that owns the upgrade.</summary>
public sealed record MapBackDoor(string Map, int Week, string From, IReadOnlyList<string>? UnlessMods = null)
{
    public string? WhenUpgrade { get; init; }
}

/// <summary>The bounds of a <see cref="LayerInputs.MapWeeks"/> week: the weeks of year 1.</summary>
public static class MapWeekRange
{
    public const int First = 1;
    public const int Last = 16;
}

/// <summary>What a year-2 map or shop route is flagged as.</summary>
public enum YearTwoFlag { YearTwo, GingerIsland }

/// <summary>A hand-ruled year-2 availability: <see cref="Week"/>, <see cref="Effort"/> and why (<see cref="Basis"/>).</summary>
public sealed record YearTwoRuling(int Week, int Effort, string Basis);

/// <summary>The bounds of a <see cref="YearTwoRuling"/>.</summary>
public static class YearTwoWeeks
{
    public const int First = 17;
    public const int Last = 32;
    public const int MaxEffort = 12;
}

/// <summary>A shop line that offers one of <see cref="ItemIds"/>, picked by the mod each day: the
/// Data/Shops line of <see cref="ShopId"/> whose item is one of them and, when given, whose Condition
/// reads <see cref="Condition"/> exactly as the game holds it.</summary>
/// <summary>One monster drop a framework adds in code: the Data/Monsters name of the monster, the
/// qualified item id, the chance per kill (a variety's own rate times the chance every variety that
/// outranks it failed, divided among a random pick), the one season it drops in when the framework picks
/// the variety by season (null = all year), and the evidence for the route's Detail.</summary>
public sealed record LayerMonsterDrop(string Monster, string ItemId, double Chance, Season? Season = null, string? Detail = null)
{
    public MonsterDropRow ToRow() => new(Monster, ItemId, Chance, Season, Detail);

    public Availability.RawMonsterDrop ToRaw() => new(Monster, ItemId, Chance, Season, FromLayer: true);
}

public sealed record RandomShopItem(string ShopId, string? Condition, IReadOnlyList<string> ItemIds);

/// <summary>A layer's answers: what changes over the answers composed without it. <see cref="Mods"/>
/// is one id for a single mod's layer (<c>&lt;A&gt;.answers.json</c>) or several for the interaction
/// of those mods (<c>&lt;A&gt;+&lt;B&gt;.answers.json</c>, ids sorted ordinally).
/// <see cref="CheckedVersions"/> reads <c>"A@1.2.0"</c> or <c>"A@1.2.0+B@3.0.0"</c>.
/// <see cref="VariantRowHashes"/> are, per variant name, the input rows the layer adds or changes in
/// that save state (laid over vanilla's rows for the same variant, like <see cref="AnswerSet.RowHashesFor"/>),
/// rewritten whole each time that variant is written. <see cref="Deltas"/> holds, per variant name, the delta over the composed answers below
/// it (<see cref="LayerSet"/> says how it is laid on); an empty map means the layer was mapped and
/// changes no answer in any variant. Written by <c>tly_lexicon write &lt;UniqueID&gt;</c>.</summary>
public sealed record LayerAnswers(
    IReadOnlyList<string> Mods, string CheckedVersions,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, ulong>> VariantRowHashes,
    IReadOnlyDictionary<string, AnswerVariant> Deltas)
{
    /// <summary>See <see cref="LayerInputs.TextHash"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string TextHash { get; init; } = "";

    /// <summary>Per variant name, what the layer takes away from the answers below it (a mod that
    /// deletes a vanilla row, as Cornucopia deletes the trellis Grape crop): applied after that
    /// variant's delta. A file with none leaves it out or empty.</summary>
    public IReadOnlyDictionary<string, LayerRemovals> Removals { get; init; }
        = new Dictionary<string, LayerRemovals>(StringComparer.Ordinal);
}

/// <summary>The keys a layer removes from the variant below it: input <see cref="Rows"/> (row hash
/// keys), and the <see cref="AnswerVariant"/> entries of the same names. Availability answers are not
/// listed: a variant fills them only as they are computed, so a missing one says nothing.</summary>
public sealed record LayerRemovals(
    IReadOnlyList<string> Rows, IReadOnlyList<string> Obtain, IReadOnlyList<string> YearSort,
    IReadOnlyList<string> Unresolved, IReadOnlyList<string> MapWeeks, IReadOnlyList<string> UnreachedMaps,
    IReadOnlyList<string> ShopWeeks, IReadOnlyList<string> CatchRates)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Rows.Count == 0 && Obtain.Count == 0 && YearSort.Count == 0 && Unresolved.Count == 0
                           && MapWeeks.Count == 0 && UnreachedMaps.Count == 0 && ShopWeeks.Count == 0 && CatchRates.Count == 0;
}

/// <summary>The layer files' names and formats. Both are <see cref="LexiconJson"/> text (sorted keys,
/// enums as strings, day tables as run-length strings); an answers file pools its deltas' day tables
/// per variant like an answer set, an inputs file is small and carries them inline.</summary>
public static class LayerFile
{
    /// <summary>The prefix of a qualified big craftable id: a cooking station is placed, so it is one.</summary>
    private const string BigCraftableQualifier = "(BC)";

    public const string FolderRelativePath = "assets/lexicon/layers";
    public const string InputsSuffix = ".inputs.json";
    public const string AnswersSuffix = ".answers.json";
    /// <summary>A layer's known ids (<see cref="KnownIds"/>): a JSON array of the ids its mods add over vanilla's.</summary>
    public const string IdsSuffix = ".ids.json";
    /// <summary>Joins the mod ids of an interaction layer, in its name and in the composed set's layers.</summary>
    public const string Joiner = "+";
    private const string DeltasKey = "Deltas";

    public static string Folder(string modFolder) => Path.Combine(modFolder, "assets", "lexicon", "layers");

    /// <summary>The layer's name: its mod ids sorted ordinally and joined with <see cref="Joiner"/>.</summary>
    public static string Name(IEnumerable<string> mods)
        => string.Join(Joiner, mods.OrderBy(m => m, StringComparer.Ordinal));

    public static string InputsFileName(string uniqueId) => uniqueId + InputsSuffix;

    public static string IdsFileName(IEnumerable<string> mods) => Name(mods) + IdsSuffix;

    /// <summary>An ids file's text: the ids in ordinal order, one per line of a JSON array.</summary>
    public static string WriteIds(IEnumerable<string> ids)
        => System.Text.Json.JsonSerializer.Serialize(
            ids.Distinct(StringComparer.Ordinal).OrderBy(i => i, StringComparer.Ordinal).ToList(),
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

    public static IReadOnlyList<string> ReadIds(string json)
        => System.Text.Json.JsonSerializer.Deserialize<List<string>>(json)
           ?? throw new System.Text.Json.JsonException("The ids file holds no list.");

    /// <summary>The known ids for this game: vanilla's with every ids file in <paramref name="folder"/>
    /// whose mods are all installed. Null (no filtering, as before ids existed) when
    /// <paramref name="vanillaIds"/> is null; a layer ids file that cannot be read is reported and left
    /// out, so that mod's content is ignored rather than everything read unfiltered.</summary>
    public static KnownIds? ReadKnownIds(
        IReadOnlyList<string>? vanillaIds, string folder, Func<string, bool> isLoaded, Action<string> warn)
    {
        if (vanillaIds == null) return null;
        var all = new List<string>(vanillaIds);
        if (Directory.Exists(folder))
            foreach (string path in Directory.GetFiles(folder, "*" + IdsSuffix).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(path);
                if (!ModsInFileName(name).All(isLoaded)) continue;
                try
                {
                    all.AddRange(ReadIds(File.ReadAllText(path)));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                {
                    warn($"Lexicon ids file {name} could not be read ({e.GetType().Name}: {e.Message}); that content is ignored.");
                }
            }
        return new KnownIds(all);
    }

    /// <summary>The mod ids a layer file's name holds (the reverse of <see cref="InputsFileName"/>
    /// and <see cref="AnswersFileName"/>).</summary>
    public static IReadOnlyList<string> ModsInFileName(string fileName)
    {
        string suffix = fileName.EndsWith(InputsSuffix, StringComparison.Ordinal) ? InputsSuffix
            : fileName.EndsWith(IdsSuffix, StringComparison.Ordinal) ? IdsSuffix : AnswersSuffix;
        string stem = fileName.EndsWith(suffix, StringComparison.Ordinal) ? fileName[..^suffix.Length] : fileName;
        return stem.Split(Joiner, StringSplitOptions.RemoveEmptyEntries);
    }

    public static string AnswersFileName(IEnumerable<string> mods) => Name(mods) + AnswersSuffix;

    public static string WriteInputs(LayerInputs inputs) => LexiconJson.WriteDocument(inputs, null);

    /// <summary>A hand-written inputs file may leave out a map it has nothing for; it reads as empty.
    /// A null inside one (<c>"ExtraSources": {"(O)x": null}</c>, a null source) is refused with a
    /// <see cref="System.Text.Json.JsonException"/> naming it.</summary>
    public static LayerInputs ReadInputs(string json)
    {
        LayerInputs read = LexiconJson.ReadDocument<LayerInputs>(json, null);
        if (string.IsNullOrWhiteSpace(read.UniqueId)) throw new System.Text.Json.JsonException("A layer inputs file has no UniqueId.");
        if (read.ExtraSources != null)
            foreach (var (id, sources) in read.ExtraSources)
                if (sources == null || sources.Any(src => src == null))
                    throw new System.Text.Json.JsonException($"ExtraSources {id} is null or holds a null source.");
        RequireSourceMembers(json);
        if (read.FishSpawns != null && read.FishSpawns.Any(row => row == null || string.IsNullOrWhiteSpace(row.Location) || string.IsNullOrWhiteSpace(row.ItemId)))
            throw new System.Text.Json.JsonException("FishSpawns holds a null row or a row with no Location or ItemId.");
        if (read.MonsterDrops != null && read.MonsterDrops.Any(d => d == null || string.IsNullOrWhiteSpace(d.Monster)
                || string.IsNullOrWhiteSpace(d.ItemId) || !(d.Chance > 0 && d.Chance <= 1)
                || (d.Season is Season season && !Enum.IsDefined(season))))
            throw new System.Text.Json.JsonException("MonsterDrops holds a null row, a row with no Monster or ItemId, a Chance outside (0, 1], or an unknown Season.");
        if (read.RandomShopItems != null && read.RandomShopItems.Any(r => r == null || string.IsNullOrWhiteSpace(r.ShopId) || r.ItemIds == null || r.ItemIds.Count == 0))
            throw new System.Text.Json.JsonException("RandomShopItems holds a null entry or one with no ShopId or ItemIds.");
        if (read.YearTwoRulings != null)
            foreach (var (id, ruling) in read.YearTwoRulings)
            {
                if (ruling == null) throw new System.Text.Json.JsonException($"YearTwoRulings {id} is null.");
                if (ruling.Week < YearTwoWeeks.First || ruling.Week > YearTwoWeeks.Last)
                    throw new System.Text.Json.JsonException($"YearTwoRulings {id}: Week {ruling.Week} is outside {YearTwoWeeks.First} to {YearTwoWeeks.Last}.");
                if (ruling.Effort < 0 || ruling.Effort > YearTwoWeeks.MaxEffort)
                    throw new System.Text.Json.JsonException($"YearTwoRulings {id}: Effort {ruling.Effort} is outside 0 to {YearTwoWeeks.MaxEffort}.");
                if (string.IsNullOrWhiteSpace(ruling.Basis))
                    throw new System.Text.Json.JsonException($"YearTwoRulings {id}: Basis is null or blank.");
            }
        RequireFlags(json, "YearTwoMaps");
        RequireFlags(json, "YearTwoShops");
        if (read.MapWeeks != null)
            foreach (var (map, week) in read.MapWeeks)
                if (string.IsNullOrWhiteSpace(map) || week < MapWeekRange.First || week > MapWeekRange.Last)
                    throw new System.Text.Json.JsonException($"MapWeeks {map}: week {week} is outside {MapWeekRange.First} to {MapWeekRange.Last}.");
        if (read.MapLinks != null && read.MapLinks.Any(l => l == null || string.IsNullOrWhiteSpace(l.From) || string.IsNullOrWhiteSpace(l.To)))
            throw new System.Text.Json.JsonException("MapLinks holds a null link or one with no From or To.");
        if (read.ShopPlacements != null && read.ShopPlacements.Any(s => s == null || string.IsNullOrWhiteSpace(s.ShopId) || string.IsNullOrWhiteSpace(s.LocationName)))
            throw new System.Text.Json.JsonException("ShopPlacements holds a null entry or one with no ShopId or LocationName.");
        if (read.DataFields != null && read.DataFields.Any(a => string.IsNullOrWhiteSpace(a.Key) || a.Value == null
                || a.Value.Any(e => string.IsNullOrWhiteSpace(e.Key) || e.Value == null || e.Value.Count == 0 || e.Value.Keys.Any(string.IsNullOrWhiteSpace))))
            throw new System.Text.Json.JsonException("DataFields holds a blank asset, entry or field name, or an entry with no field.");
        if (read.NotYearOne != null && read.NotYearOne.Any(string.IsNullOrWhiteSpace))
            throw new System.Text.Json.JsonException("NotYearOne holds a null or blank item id.");
        if (read.ClosedQueries != null && read.ClosedQueries.Any(q => string.IsNullOrWhiteSpace(q) || q.Trim().Contains(' ') || q.StartsWith("!", StringComparison.Ordinal)))
            throw new System.Text.Json.JsonException("ClosedQueries holds a blank or negated query key, or one with arguments.");
        if (read.FestivalShops != null && read.FestivalShops.Any(f => string.IsNullOrWhiteSpace(f.Key) || string.IsNullOrWhiteSpace(f.Value)))
            throw new System.Text.Json.JsonException("FestivalShops holds a blank shop id or a blank festival id.");
        if (read.FishData != null && read.FishData.Any(f => string.IsNullOrWhiteSpace(f.Key) || string.IsNullOrWhiteSpace(f.Value)))
            throw new System.Text.Json.JsonException("FishData holds a blank fish key or a blank row.");
        if (read.RecipeUnlocks != null && read.RecipeUnlocks.Any(a => !PinnedRecipeUnlocks.UnlockFields.ContainsKey(a.Key ?? "") || a.Value == null
                || a.Value.Any(r => string.IsNullOrWhiteSpace(r.Key) || string.IsNullOrWhiteSpace(r.Value) || r.Value.Contains('/'))))
            throw new System.Text.Json.JsonException(
                $"RecipeUnlocks holds an asset other than {string.Join(" or ", PinnedRecipeUnlocks.UnlockFields.Keys)}, a blank recipe key, or a blank unlock or one holding '/'.");
        if (read.ExclusiveCookingStations != null)
        {
            if (read.ExclusiveCookingStations.Any(s => s.Key == null || !s.Key.StartsWith(BigCraftableQualifier, StringComparison.Ordinal)
                    || s.Key.Length == BigCraftableQualifier.Length || s.Value == null || s.Value.Count == 0 || s.Value.Any(string.IsNullOrWhiteSpace)))
                throw new System.Text.Json.JsonException("ExclusiveCookingStations holds a station id that is not a qualified big craftable id ((BC)...), or a station with no recipe or a blank one.");
            string? twice = read.ExclusiveCookingStations.SelectMany(s => s.Value.Distinct(StringComparer.Ordinal))
                .GroupBy(r => r, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1)?.Key;
            if (twice != null)
                throw new System.Text.Json.JsonException($"ExclusiveCookingStations names the recipe {twice} under two stations.");
        }
        if (read.MapBackDoors != null)
            foreach (MapBackDoor door in read.MapBackDoors)
            {
                if (door == null || string.IsNullOrWhiteSpace(door.Map) || string.IsNullOrWhiteSpace(door.From))
                    throw new System.Text.Json.JsonException("MapBackDoors holds a null entry or one with no Map or From.");
                if (door.Week < MapWeekRange.First || door.Week > MapWeekRange.Last)
                    throw new System.Text.Json.JsonException($"MapBackDoors {door.Map}: week {door.Week} is outside {MapWeekRange.First} to {MapWeekRange.Last}.");
                if (door.UnlessMods != null && door.UnlessMods.Any(string.IsNullOrWhiteSpace))
                    throw new System.Text.Json.JsonException($"MapBackDoors {door.Map}: UnlessMods holds a null or empty mod id.");
                if (door.WhenUpgrade != null && (string.IsNullOrWhiteSpace(door.WhenUpgrade) || door.WhenUpgrade.Contains(AnswerSet.DoorJoiner)))
                    throw new System.Text.Json.JsonException($"MapBackDoors {door.Map}: WhenUpgrade is blank or holds '{AnswerSet.DoorJoiner}'.");
            }
        return read with
        {
            CheckedVersion = read.CheckedVersion ?? "",
            YearTwoRulings = ToOrdinal(read.YearTwoRulings),
            YearTwoMaps = ToOrdinal(read.YearTwoMaps),
            YearTwoShops = ToOrdinal(read.YearTwoShops),
            MapWeeks = ToOrdinal(read.MapWeeks),
            MapLinks = read.MapLinks ?? Array.Empty<RawLocationLink>(),
            ShopPlacements = read.ShopPlacements ?? Array.Empty<RawShopPlacement>(),
            NotYearOne = read.NotYearOne ?? Array.Empty<string>(),
            ClosedQueries = read.ClosedQueries ?? Array.Empty<string>(),
            DataFields = read.DataFields ?? new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>>(StringComparer.Ordinal),
            FestivalShops = read.FestivalShops == null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(read.FestivalShops, StringComparer.Ordinal),
            FishData = read.FishData == null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(read.FishData, StringComparer.Ordinal),
            RecipeUnlocks = read.RecipeUnlocks == null
                ? new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
                : read.RecipeUnlocks.ToDictionary(a => a.Key,
                    a => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(a.Value, StringComparer.Ordinal), StringComparer.Ordinal),
            ExclusiveCookingStations = read.ExclusiveCookingStations == null
                ? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                : new Dictionary<string, IReadOnlyList<string>>(read.ExclusiveCookingStations, StringComparer.Ordinal),
            MapBackDoors = read.MapBackDoors ?? Array.Empty<MapBackDoor>(),
            ExtraSources = read.ExtraSources == null
                ? new Dictionary<string, IReadOnlyList<ObtainSource>>(StringComparer.Ordinal)
                : read.ExtraSources.ToDictionary(
                    p => p.Key,
                    p => (IReadOnlyList<ObtainSource>)p.Value.Select(WithDefaults).ToList(),
                    StringComparer.Ordinal),
            YearRulings = read.YearRulings ?? new Dictionary<string, YearRuling>(StringComparer.Ordinal),
            WeekRulings = read.WeekRulings ?? new Dictionary<string, int>(StringComparer.Ordinal),
            Notes = read.Notes ?? "",
            FishSpawns = read.FishSpawns ?? Array.Empty<LocationSpawn>(),
            MonsterDrops = read.MonsterDrops ?? Array.Empty<LayerMonsterDrop>(),
            RandomShopItems = read.RandomShopItems ?? Array.Empty<RandomShopItem>(),
            TextHash = HashText(json),
        };
    }

    private static IReadOnlyDictionary<string, T> ToOrdinal<T>(IReadOnlyDictionary<string, T>? map)
        => map == null
            ? new Dictionary<string, T>(StringComparer.Ordinal)
            : map.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);

    /// <summary>A null flag would read as the first enum value, so it is refused naming the entry.</summary>
    private static void RequireFlags(string json, string section)
    {
        if (System.Text.Json.Nodes.JsonNode.Parse(json)?[section] is not System.Text.Json.Nodes.JsonObject flags) return;
        foreach (var (id, flag) in flags)
            if (flag == null)
                throw new System.Text.Json.JsonException($"{section} {id} is null.");
    }

    private static readonly string[] RequiredSourceMembers = { "Kind", "Lands", "Detail" };

    /// <summary>A source that names no Kind, Lands or Detail cannot be read as intended (a missing Kind
    /// would silently be the first one), so the file is refused naming the item and member.</summary>
    private static void RequireSourceMembers(string json)
    {
        if (System.Text.Json.Nodes.JsonNode.Parse(json)?["ExtraSources"] is not System.Text.Json.Nodes.JsonObject extra) return;
        foreach (var (id, list) in extra)
            if (list is System.Text.Json.Nodes.JsonArray sources)
                foreach (var source in sources)
                    if (source is System.Text.Json.Nodes.JsonObject o)
                        foreach (string member in RequiredSourceMembers)
                            if (o[member] == null)
                                throw new System.Text.Json.JsonException($"ExtraSources {id} holds a source with no {member}.");
    }

    /// <summary>A hand-written source may leave out Conditions, Setup and Inputs; they read as none.</summary>
    private static ObtainSource WithDefaults(ObtainSource src)
        => src with
        {
            Conditions = src.Conditions ?? ObtainConditions.None,
            Setup = src.Setup ?? Array.Empty<SetupStep>(),
            Inputs = src.Inputs ?? Array.Empty<IReadOnlyList<string>>(),
        };

    private const int TextHashChars = 8;

    /// <summary>The first <see cref="TextHashChars"/> lower-case hex digits of the SHA-256 of the UTF-8 text.</summary>
    public static string HashText(string text)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..TextHashChars].ToLowerInvariant();

    public static string WriteAnswers(LayerAnswers answers) => LexiconJson.WriteDocument(answers, DeltasKey);

    public static LayerAnswers ReadAnswers(string json)
    {
        LayerAnswers read = LexiconJson.ReadDocument<LayerAnswers>(json, DeltasKey);
        if (read.Mods == null || read.Mods.Count == 0) throw new System.Text.Json.JsonException("A layer answers file names no Mods.");
        if (read.Mods.Any(string.IsNullOrWhiteSpace)) throw new System.Text.Json.JsonException("A layer answers file names a null or empty mod.");
        if (read.VariantRowHashes != null)
            foreach (var (name, rows) in read.VariantRowHashes)
                if (rows == null) throw new System.Text.Json.JsonException($"VariantRowHashes {name} is null.");
        if (read.Deltas != null)
            foreach (var (name, delta) in read.Deltas)
                if (NullMember(delta) is string member) throw new System.Text.Json.JsonException($"Deltas {name}: {member} is null.");
        if (read.Removals != null)
            foreach (var (name, removal) in read.Removals)
                if (removal == null || removal.Rows == null || removal.Obtain == null || removal.YearSort == null
                    || removal.Unresolved == null || removal.MapWeeks == null || removal.UnreachedMaps == null || removal.ShopWeeks == null || removal.CatchRates == null)
                    throw new System.Text.Json.JsonException($"Removals {name} is null or holds a null list.");
        return read with
        {
            CheckedVersions = read.CheckedVersions ?? "",
            VariantRowHashes = read.VariantRowHashes ?? new Dictionary<string, IReadOnlyDictionary<string, ulong>>(StringComparer.Ordinal),
            Deltas = read.Deltas ?? new Dictionary<string, AnswerVariant>(StringComparer.Ordinal),
            Removals = read.Removals ?? new Dictionary<string, LayerRemovals>(StringComparer.Ordinal),
            TextHash = HashText(json),
        };
    }

    /// <summary>The first member of a read delta that is null (or holds a null), or null when none is.</summary>
    private static string? NullMember(AnswerVariant? delta)
    {
        if (delta == null) return "the variant";
        if (delta.Obtain == null || delta.Obtain.Values.Any(v => v == null || v.Any(src => src == null))) return "Obtain";
        if (delta.YearSort == null || delta.YearSort.Values.Any(v => v == null || v.Any(src => src == null))) return "YearSort";
        if (delta.Unresolved == null) return "Unresolved";
        if (delta.MapWeeks == null || delta.MapWeeks.Values.Any(v => v == null)) return "MapWeeks";
        if (delta.UnreachedMaps == null) return "UnreachedMaps";
        if (delta.ShopWeeks == null || delta.ShopWeeks.Values.Any(v => v == null)) return "ShopWeeks";
        if (delta.Availability == null || delta.Availability.Values.Any(v => v == null)) return "Availability";
        if (delta.CatchRates == null || delta.CatchRates.Values.Any(v => v?.Weekly == null)) return "CatchRates";
        if (delta.YearTwo == null || delta.YearTwo.Values.Any(v => v == null)) return "YearTwo";
        return null;
    }

    /// <summary>Every layer file in <paramref name="folder"/>, in ordinal file-name order (the compose
    /// order of single-mod deltas). A missing folder has none. A file that cannot be read or parsed is
    /// reported to <paramref name="warn"/> and skipped, so one bad layer does not cost the others; a
    /// folder that cannot be listed is reported and has none.</summary>
    /// <param name="isLoaded">When given, a file is read only if every mod its name holds is installed
    /// (<c>A.inputs.json</c>, <c>A+B.answers.json</c>): the others could never apply, and the answers
    /// files are megabytes each.</param>
    public static (IReadOnlyList<LayerInputs> Inputs, IReadOnlyList<LayerAnswers> Answers) ReadFolder(
        string folder, Action<string> warn, Func<string, bool>? isLoaded = null)
    {
        var inputs = new List<LayerInputs>();
        var answers = new List<LayerAnswers>();
        if (!Directory.Exists(folder)) return (inputs, answers);
        string[] files;
        try
        {
            files = Directory.GetFiles(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warn($"Lexicon layer folder {folder} could not be listed ({e.GetType().Name}: {e.Message}); no layers applied.");
            return (inputs, answers);
        }
        foreach (string path in files.OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            bool isInputs = name.EndsWith(InputsSuffix, StringComparison.Ordinal);
            bool isAnswers = name.EndsWith(AnswersSuffix, StringComparison.Ordinal);
            if (!isInputs && !isAnswers) continue;
            if (isLoaded != null && !ModsInFileName(name).All(isLoaded)) continue;
            try
            {
                string json = File.ReadAllText(path);
                if (isInputs) inputs.Add(ReadInputs(json));
                else answers.Add(ReadAnswers(json));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                warn($"Lexicon layer file {name} could not be read ({e.GetType().Name}: {e.Message}); skipping it.");
            }
        }
        return (inputs, answers);
    }
}
