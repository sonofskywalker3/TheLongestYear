using System;
using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core.Obtainability;

namespace TheLongestYear.Core.Lexicon;

/// <summary>The shipped vanilla answers with every active supported-mod layer laid over them.
/// <para><b>Versions.</b> <see cref="Active"/> decides which files reach <see cref="Compose"/>: a
/// mod's hand-written inputs apply at any installed version, its generated answers only at the version
/// they were checked against.</para>
/// <para><b>Compose order.</b> Vanilla, then each single-mod delta in the order given (file order),
/// then each interaction delta by mod count ascending (file order within a count). A layer's answers
/// apply only when every mod it names is active (has an inputs entry here). For every variant, a later
/// delta wins per item id; see <see cref="LayDelta"/> for the other
/// members. Row hashes, per variant: vanilla's <see cref="AnswerSet.RowHashesFor"/>, then each applied
/// delta's <see cref="LayerAnswers.VariantRowHashes"/> for that variant laid over, later winning. Rulings (<see cref="LayerInputs.YearRulings"/>,
/// <see cref="LayerInputs.WeekRulings"/>) go in inputs order, later winning; two layers that rule one
/// id differently are both named in a WARN.</para>
/// <para><b>Mapped.</b> A layer whose <see cref="LayerAnswers.Deltas"/> names variants maps only
/// those; a vanilla variant it does not name is dropped from the composed set (its answers with that
/// layer are unknown, so that save state is computed). An empty <see cref="LayerAnswers.Deltas"/>
/// maps every variant as unchanged. Every pair of active layers must have its interaction file
/// (<c>A+B.answers.json</c>, empty when the pair changes nothing): until it does, the pair is listed in
/// <see cref="UnmappedPairs"/> and <see cref="Composed"/> holds no variants, so the resolver never
/// serves answers that might miss the two mods' interaction.</para></summary>
public sealed class LayerSet
{
    private readonly IReadOnlyDictionary<string, YearRuling> _yearRulings;

    private LayerSet(
        AnswerSet? composed, AnswerSet? overlay, IReadOnlyList<string> layers, IReadOnlyList<string> keyLayers,
        IReadOnlyList<string> ids, IReadOnlyList<string> unmappedPairs, IReadOnlyList<string> unmappedMods,
        IReadOnlyDictionary<string, YearRuling> yearRulings, IReadOnlyDictionary<string, int> weekRulings,
        IReadOnlyDictionary<string, IReadOnlyList<ObtainSource>> extraDirect, YearTwoMarks marks)
    {
        Composed = composed;
        Overlay = overlay;
        Layers = layers;
        KeyLayers = keyLayers;
        Ids = ids;
        UnmappedPairs = unmappedPairs;
        UnmappedMods = unmappedMods;
        _yearRulings = yearRulings;
        WeekRulings = weekRulings;
        ExtraDirectSources = extraDirect;
        Marks = marks;
    }

    /// <summary>The set the resolver is given as its shipped answers: <see cref="Overlay"/>, with no
    /// variants while any pair of active layers is unmapped. Its <see cref="AnswerSet.Layers"/> read
    /// <c>["vanilla", ids…, "A+B"…]</c> in compose order. Null with no vanilla set.</summary>
    public AnswerSet? Composed { get; }

    /// <summary>Every applied delta laid over vanilla, whether or not every pair is mapped: the
    /// baseline <c>tly_lexicon write</c> measures a new delta against. Null with no vanilla set.</summary>
    public AnswerSet? Overlay { get; }

    /// <summary><c>["vanilla", ids…, "A+B"…]</c> in compose order: the layers the cache key names
    /// (<see cref="Composed"/>'s <see cref="AnswerSet.Layers"/>, and set without a vanilla set too).</summary>
    public IReadOnlyList<string> Layers { get; }

    /// <summary>What the cache key names for the layers (<see cref="RowHashes.Key"/> only): <c>"vanilla"</c>,
    /// each active inputs file as <c>id#&lt;hash&gt;</c>, then each applied answers file as
    /// <c>name.answers#&lt;hash&gt;</c> in compose order, the hash being <see cref="LayerFile.HashText"/> of
    /// the file text (of its written form for a layer made in code). Editing a layer file changes the
    /// key, so a cache entry made with the old file is not reused; <see cref="Layers"/> stays plain ids.</summary>
    public IReadOnlyList<string> KeyLayers { get; }

    /// <summary>The active layers' mod ids, in inputs order.</summary>
    public IReadOnlyList<string> Ids { get; }

    /// <summary>Each pair of active layers with no interaction file, as its <see cref="LayerFile.Name"/>.</summary>
    public IReadOnlyList<string> UnmappedPairs { get; }

    /// <summary>Each active layer with no applied single-mod answers file (absent, or dropped by the version
    /// check). Its hand-written routes are not in the shipped answers, so nothing is served as shipped.</summary>
    public IReadOnlyList<string> UnmappedMods { get; }

    /// <summary>Availability week rulings from every layer, by qualified id (the config's
    /// <c>AvailabilityWeekOverrides</c> win over these per id).</summary>
    public IReadOnlyDictionary<string, int> WeekRulings { get; }

    /// <summary>Every layer's <see cref="LayerInputs.ExtraSources"/>, concatenated per id in inputs
    /// order: the direct sources the builder adds (<see cref="ObtainabilityBuilder.Build"/>'s
    /// <c>extraDirect</c>). They are passed beside the inputs, never written into them, so the inputs
    /// (and their row hashes) stay the game's.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ObtainSource>> ExtraDirectSources { get; }

    /// <summary>Every layer's year-2 maps and shops, later layer winning: the builder's <c>marks</c>.</summary>
    public YearTwoMarks Marks { get; }

    /// <summary>Every layer's year-2 week and effort rulings by qualified id, later layer winning.</summary>
    public IReadOnlyDictionary<string, YearTwoRuling> YearTwoRulings { get; private init; } = new Dictionary<string, YearTwoRuling>(StringComparer.Ordinal);

    /// <summary>Every layer's <see cref="LayerInputs.FishSpawns"/>, in inputs order.</summary>
    public IReadOnlyList<LocationSpawn> ExtraFishSpawns { get; private init; } = Array.Empty<LocationSpawn>();

    /// <summary>Every layer's <see cref="LayerInputs.MonsterDrops"/>, in inputs order.</summary>
    public IReadOnlyList<LayerMonsterDrop> ExtraMonsterDrops { get; private init; } = Array.Empty<LayerMonsterDrop>();

    /// <summary>The inputs a build reads: the game's, with the layers' fishing rows and monster drops
    /// added. Only builds read this; the row hashes stay the game's own (a layer edit changes the cache
    /// key instead).</summary>
    public ObtainabilityInputs WithLayerRows(ObtainabilityInputs inputs)
    {
        if (ExtraFishSpawns.Count > 0)
            inputs = inputs with { LocationFish = inputs.LocationFish.Concat(ExtraFishSpawns).ToList() };
        if (ExtraMonsterDrops.Count > 0)
            inputs = inputs with { MonsterDrops = inputs.MonsterDrops.Concat(ExtraMonsterDrops.Select(d => d.ToRow())).ToList() };
        return inputs;
    }

    /// <summary>The effort data the availability build reads, with the layers' monster drops added, so a
    /// framework's drop places its item by the monster's mine area as a Data/Monsters drop does. Joined
    /// once at load, before the availability inputs are hashed, so the hash covers the layer's rows.</summary>
    public Availability.EffortData WithMonsterDrops(Availability.EffortData data)
        => ExtraMonsterDrops.Count == 0
            ? data
            : data.WithMonsterDrops(ExtraMonsterDrops.Select(d => d.ToRaw()));

    /// <summary>Every layer's <see cref="LayerInputs.FishData"/>: the Data/Fish rows the readers take in
    /// place of the game's (<see cref="PinnedFishData"/>). A later layer's row for the same fish wins.</summary>
    public IReadOnlyDictionary<string, string> FishData { get; private init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Every layer's <see cref="LayerInputs.DataFields"/>, by asset then entry key
    /// (<see cref="PinnedDataFields"/>). A later layer's value for the same field wins.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>> DataFields { get; private init; }
        = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>>(StringComparer.Ordinal);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>> MergeDataFields(
        IEnumerable<LayerInputs> inputs)
    {
        var merged = new Dictionary<string, Dictionary<string, Dictionary<string, System.Text.Json.JsonElement>>>(StringComparer.Ordinal);
        foreach (LayerInputs layer in inputs)
            foreach (var (asset, entries) in layer.DataFields)
            {
                if (!merged.TryGetValue(asset, out var byEntry)) merged[asset] = byEntry = new(StringComparer.Ordinal);
                foreach (var (entry, fields) in entries)
                {
                    if (!byEntry.TryGetValue(entry, out var byField)) byEntry[entry] = byField = new(StringComparer.Ordinal);
                    foreach (var (field, value) in fields) byField[field] = value;
                }
            }
        return merged.ToDictionary(
            a => a.Key,
            a => (IReadOnlyDictionary<string, IReadOnlyDictionary<string, System.Text.Json.JsonElement>>)a.Value.ToDictionary(
                e => e.Key, e => (IReadOnlyDictionary<string, System.Text.Json.JsonElement>)e.Value, StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    /// <summary>Every layer's <see cref="LayerInputs.RecipeUnlocks"/>, by asset then recipe key
    /// (<see cref="PinnedRecipeUnlocks"/>). A later layer's unlock for the same recipe wins.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RecipeUnlocks { get; private init; }
        = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

    /// <summary>Every layer's <see cref="LayerInputs.ExclusiveCookingStations"/>, turned round: the
    /// station's qualified id by cooking recipe key. A later layer's station for the same recipe wins.</summary>
    public IReadOnlyDictionary<string, string> CookingStations { get; private init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Every layer's <see cref="LayerInputs.ClosedQueries"/>: query keys no year-1 loop can
    /// satisfy, so a row gated on one is not read.</summary>
    public IReadOnlySet<string> ClosedQueries { get; private init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Every layer's <see cref="LayerInputs.RandomShopItems"/>, in inputs order.</summary>
    public IReadOnlyList<RandomShopItem> RandomShopItems { get; private init; } = Array.Empty<RandomShopItem>();

    /// <summary>The live inputs as the answers are kept for them: each shop line a layer names as a
    /// daily pick (<see cref="RandomShopItems"/>) replaced by one random row per item it can pick, so the
    /// data reads the same whichever item the mod chose today. Both the row hashes and the builds read
    /// this; the inputs are unchanged when no line matches.</summary>
    public ObtainabilityInputs Normalize(ObtainabilityInputs inputs)
    {
        if (RandomShopItems.Count == 0) return inputs;
        var rows = new List<ShopRow>(inputs.Shops.Count);
        var done = new HashSet<RandomShopItem>();
        foreach (ShopRow row in inputs.Shops)
        {
            RandomShopItem? pick = RandomShopItems.FirstOrDefault(r => r.ShopId == row.ShopId
                && (r.Condition == null || r.Condition == row.Condition)
                && r.ItemIds.Any(id => BundleParsing.NormalizeItemId(id) == BundleParsing.NormalizeItemId(row.ItemId)));
            if (pick == null) { rows.Add(row); continue; }
            if (!done.Add(pick)) continue;   // the day's other match, already read as the whole pick
            foreach (string id in pick.ItemIds)
                rows.Add(row with { ItemId = BundleParsing.NormalizeItemId(id), IsRandom = true });
        }
        return inputs with { Shops = rows };
    }

    /// <summary>The layers' year ruling for a qualified id, or null when no layer rules it.</summary>
    /// <remarks>An item a layer rules out of year 1 (<see cref="YearTwoMarks.NotYearOne"/>) is a year-2
    /// item for the cart unless a year ruling says otherwise.</remarks>
    public YearRuling? YearRuling(string id)
        => _yearRulings.TryGetValue(id, out YearRuling r) ? r
            : Marks.NotYearOne.Contains(id) ? Core.YearRuling.YearTwo : null;

    /// <summary>The message a layer checked against another mod version gets.</summary>
    public static string VersionMessage(string id, string checkedVersion, string? installed)
        => $"Lexicon layer {id}: checked against {checkedVersion}, installed {installed ?? "unknown"}; its generated answers are not used, "
           + "so that mod's content is computed; its hand-written routes and rulings are still in use. Re-check the layer";

    /// <summary>The message a layer gets when only its hand-written inputs name another version (its
    /// generated answers match the installed one and still apply).</summary>
    public static string InputsVersionMessage(string id, string checkedVersion, string? installed)
        => $"Lexicon layer {id}: hand-written inputs checked against {checkedVersion}, installed {installed ?? "unknown"}; "
           + "they are still in use. Re-check the layer";

    /// <summary>Whether the installed version is the one the layer's inputs were checked against.</summary>
    public static bool VersionMatches(LayerInputs layer, string? installedVersion)
        => installedVersion != null && string.Equals(layer.CheckedVersion, installedVersion, StringComparison.Ordinal);

    /// <summary>The version <paramref name="answers"/> was checked against for <paramref name="mod"/>,
    /// read from its <see cref="LayerAnswers.CheckedVersions"/> (<c>"A@1.2.0+B@3.0.0"</c>; a version
    /// may itself hold <c>+</c>, so an entry runs to the next <c>+&lt;other mod&gt;@</c>); null when it
    /// names no entry for that mod.</summary>
    public static string? CheckedVersionOf(LayerAnswers answers, string mod)
    {
        string text = answers.CheckedVersions ?? "";
        string prefix = mod + "@";
        int start;
        if (text.StartsWith(prefix, StringComparison.Ordinal)) start = 0;
        else
        {
            int at = text.IndexOf(LayerFile.Joiner + prefix, StringComparison.Ordinal);
            if (at < 0) return null;
            start = at + LayerFile.Joiner.Length;
        }
        int from = start + prefix.Length;
        int end = text.Length;
        foreach (string other in answers.Mods)
        {
            if (other == mod) continue;
            int next = text.IndexOf(LayerFile.Joiner + other + "@", from, StringComparison.Ordinal);
            if (next >= 0 && next < end) end = next;
        }
        return text[from..end];
    }

    /// <summary>The layers for the installed mods. Inputs apply whenever their mod is loaded, whatever
    /// its version: the hand-written routes and rulings are still the best facts there are. Answers
    /// apply only when every mod they name is loaded AND its installed version is the one the file
    /// was checked against (<see cref="CheckedVersionOf"/>): generated answers are version-locked, so on
    /// a mismatch every answers file naming that mod is dropped and its content is computed. Each such
    /// mod gets ONE <see cref="VersionMessage"/> WARN (a mod whose answers match but whose inputs name
    /// another version gets <see cref="InputsVersionMessage"/>). Each list keeps the order given.</summary>
    public static (IReadOnlyList<LayerInputs> Inputs, IReadOnlyList<LayerAnswers> Answers) Active(
        IReadOnlyList<LayerInputs> inputs, IReadOnlyList<LayerAnswers> answers,
        Func<string, bool> isLoaded, Func<string, string?> installedVersionOf, Action<string> warn)
    {
        // A back door another installed mod closes is dropped here, the one place that knows what is loaded.
        // A combination's inputs need every mod they name, and go last so their rulings win over a single mod's.
        var kept = inputs.Where(i => i.Mods.Count > 0 && i.Mods.All(isLoaded))
            .Select(i => i.MapBackDoors.Any(d => d.UnlessMods != null && d.UnlessMods.Any(isLoaded))
                ? i with { MapBackDoors = i.MapBackDoors.Where(d => d.UnlessMods == null || !d.UnlessMods.Any(isLoaded)).ToList() }
                : i)
            .OrderBy(i => i.IsCombination ? 1 : 0)
            .ToList();
        var installed = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (LayerInputs layer in kept.Where(i => !i.IsCombination)) installed[layer.UniqueId] = installedVersionOf(layer.UniqueId);

        // Per mod, the first answers entry checked against a version that is not the installed one.
        var answersMismatched = new Dictionary<string, string>(StringComparer.Ordinal);
        var candidates = answers.Where(a => a.Mods.Count > 0 && a.Mods.All(installed.ContainsKey)).ToList();
        foreach (LayerAnswers file in candidates)
            foreach (string mod in file.Mods.Distinct(StringComparer.Ordinal))
            {
                string? checkedVersion = CheckedVersionOf(file, mod);
                if (installed[mod] == null || !string.Equals(checkedVersion, installed[mod], StringComparison.Ordinal))
                    answersMismatched.TryAdd(mod, checkedVersion ?? "unknown");
            }
        // A mismatched mod's answers are dropped from every file naming it (an interaction delta is laid
        // over the single ones, so it cannot stand without them).
        var applied = candidates.Where(a => !a.Mods.Any(answersMismatched.ContainsKey)).ToList();

        foreach (LayerInputs layer in kept.Where(i => !i.IsCombination))
        {
            string? version = installed[layer.UniqueId];
            if (answersMismatched.TryGetValue(layer.UniqueId, out string? answersVersion))
                warn(VersionMessage(layer.UniqueId, VersionMatches(layer, version) ? answersVersion : layer.CheckedVersion, version));
            else if (!VersionMatches(layer, version))
                warn(InputsVersionMessage(layer.UniqueId, layer.CheckedVersion, version));
        }
        return (kept, applied);
    }

    public static LayerSet Compose(
        AnswerSet? vanilla, IReadOnlyList<LayerInputs> inputs, IReadOnlyList<LayerAnswers> answers, Action<string> warn)
    {
        if (inputs == null) throw new ArgumentNullException(nameof(inputs));
        if (answers == null) throw new ArgumentNullException(nameof(answers));
        if (warn == null) throw new ArgumentNullException(nameof(warn));

        // A combination's inputs add routes and rulings, never a mod of their own.
        List<string> ids = inputs.Where(i => !i.IsCombination).Select(i => i.UniqueId).Distinct(StringComparer.Ordinal).ToList();
        var active = new HashSet<string>(ids, StringComparer.Ordinal);
        List<LayerAnswers> applied = answers.Where(a => a.Mods.Count > 0 && a.Mods.All(active.Contains))
            .Select((a, i) => (a, i)).OrderBy(p => p.a.Mods.Distinct(StringComparer.Ordinal).Count()).ThenBy(p => p.i)
            .Select(p => p.a).ToList();

        var mappedPairs = new HashSet<string>(
            applied.Where(a => a.Mods.Distinct(StringComparer.Ordinal).Count() == 2).Select(a => LayerFile.Name(a.Mods)),
            StringComparer.Ordinal);
        var unmappedMods = ids.Where(id => !applied.Any(a => a.Mods.Count == 1 && a.Mods[0] == id)).ToList();
        var unmapped = new List<string>();
        for (int i = 0; i < ids.Count; i++)
            for (int j = i + 1; j < ids.Count; j++)
            {
                string pair = LayerFile.Name(new[] { ids[i], ids[j] });
                if (!mappedPairs.Contains(pair)) unmapped.Add(pair);
            }

        var years = Rulings(inputs, i => i.YearRulings, warn, "year");
        var weeks = Rulings(inputs, i => i.WeekRulings, warn, "week");
        var marks = new YearTwoMarks(
            Rulings(inputs, i => i.YearTwoMaps, warn, "year-2 map"), Rulings(inputs, i => i.YearTwoShops, warn, "year-2 shop"))
        {
            MapWeeks = Rulings(inputs, i => i.MapWeeks, warn, "map week"),
            MapLinks = inputs.SelectMany(i => i.MapLinks).Distinct().ToList(),
            ShopPlacements = inputs.SelectMany(i => i.ShopPlacements).Distinct().ToList(),
            NotYearOne = new HashSet<string>(inputs.SelectMany(i => i.NotYearOne), StringComparer.Ordinal),
            FestivalShops = inputs.SelectMany(i => i.FestivalShops).GroupBy(f => f.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last().Value, StringComparer.Ordinal),
            OpenedEarly = inputs.SelectMany(i => i.MapBackDoors).Where(d => d.WhenUpgrade == null)
                .GroupBy(d => d.Map, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Min(d => d.Week), StringComparer.Ordinal),
            UpgradeDoors = inputs.SelectMany(i => i.MapBackDoors).Where(d => d.WhenUpgrade != null).ToList(),
            // A combination's door touches every mod it names: any answers file naming one of them must hold the variant.
            UpgradeDoorMods = inputs.SelectMany(i => i.MapBackDoors.Where(d => d.WhenUpgrade != null).SelectMany(d => i.Mods.Select(mod => (d.WhenUpgrade!, UniqueId: mod))))
                .GroupBy(p => p.Item1, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => (IReadOnlySet<string>)new HashSet<string>(g.Select(p => p.UniqueId), StringComparer.Ordinal), StringComparer.Ordinal),
        };
        var extra = new Dictionary<string, IReadOnlyList<ObtainSource>>(StringComparer.Ordinal);
        foreach (LayerInputs layer in inputs)
            foreach (var (id, sources) in layer.ExtraSources)
                extra[id] = extra.TryGetValue(id, out var had) ? had.Concat(sources).ToList() : sources.ToList();

        var layers = new List<string> { RowHashes.Vanilla };
        layers.AddRange(ids);
        layers.AddRange(applied.Where(a => a.Mods.Distinct(StringComparer.Ordinal).Count() > 1).Select(a => LayerFile.Name(a.Mods)));
        var keyLayers = new List<string> { RowHashes.Vanilla };
        // The file hash is the same whether or not another installed mod closed a back door
        // (Active drops it from the inputs, not from the file), so the doors in force are named too.
        keyLayers.AddRange(inputs.Select(i => $"{i.UniqueId}#{HashOf(i.TextHash, () => LayerFile.WriteInputs(i))}"
            + (i.MapBackDoors.Count == 0 ? "" : "+doors:" + string.Join(",", i.MapBackDoors
                .Select(d => $"{d.Map}={d.Week}{(d.WhenUpgrade == null ? "" : "@" + d.WhenUpgrade)}").OrderBy(s => s, StringComparer.Ordinal)))));
        keyLayers.AddRange(applied.Select(a => $"{LayerFile.Name(a.Mods)}.answers#{HashOf(a.TextHash, () => LayerFile.WriteAnswers(a))}"));
        AnswerSet? overlay = null, composed = null;
        if (vanilla != null)
        {
            // A variant suffix is a door upgrade or the Mixed Seeds pool tag; either way the mods it
            // touches must hold the variant in their own files.
            var suffixMods = new Dictionary<string, IReadOnlySet<string>>(marks.UpgradeDoorMods, StringComparer.Ordinal);
            var poolMods = new HashSet<string>(inputs.Where(i => i.FillsMixedSeedPool).SelectMany(i => i.Mods), StringComparer.Ordinal);
            if (poolMods.Count > 0) suffixMods[AnswerSet.MixedSeedPoolTag] = poolMods;
            overlay = applied.Count == 0 ? vanilla with { Layers = layers } : Lay(vanilla, applied, layers, suffixMods);
            // Pair files laid over each other do not add up to a fresh build of three mods, so a
            // set of three or more is exact only with an answers file that names all of them.
            bool wholeSetMapped = ids.Count <= 2
                || applied.Any(a => a.Mods.Distinct(StringComparer.Ordinal).Count() == ids.Count);
            composed = unmapped.Count == 0 && unmappedMods.Count == 0 && wholeSetMapped
                ? overlay
                : overlay with { Variants = new Dictionary<string, AnswerVariant>(StringComparer.Ordinal) };
        }
        return new LayerSet(composed, overlay, layers, keyLayers, ids, unmapped, unmappedMods, years, weeks, extra, marks)
        {
            YearTwoRulings = Rulings(inputs, i => i.YearTwoRulings, warn, "year-2"),
            ExtraFishSpawns = inputs.SelectMany(i => i.FishSpawns).ToList(),
            ExtraMonsterDrops = inputs.SelectMany(i => i.MonsterDrops).ToList(),
            RandomShopItems = inputs.SelectMany(i => i.RandomShopItems).ToList(),
            DataFields = MergeDataFields(inputs),
            RecipeUnlocks = inputs.SelectMany(i => i.RecipeUnlocks)
                .GroupBy(a => a.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key,
                    g => (IReadOnlyDictionary<string, string>)g.SelectMany(a => a.Value).GroupBy(r => r.Key, StringComparer.Ordinal)
                        .ToDictionary(r => r.Key, r => r.Last().Value, StringComparer.Ordinal),
                    StringComparer.Ordinal),
            CookingStations = inputs.SelectMany(i => i.ExclusiveCookingStations)
                .SelectMany(s => s.Value.Select(recipe => (Recipe: recipe, Station: s.Key)))
                .GroupBy(p => p.Recipe, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last().Station, StringComparer.Ordinal),
            FishData = inputs.SelectMany(i => i.FishData).GroupBy(f => f.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last().Value, StringComparer.Ordinal),
            ClosedQueries = new HashSet<string>(inputs.SelectMany(i => i.ClosedQueries).Select(q => q.Trim()), StringComparer.Ordinal),
        };
    }

    private static string HashOf(string textHash, Func<string> written)
        => textHash.Length > 0 ? textHash : LayerFile.HashText(written());

    /// <param name="upgradeDoorMods">Per door upgrade, the mods whose inputs name a back door it opens
    /// (<see cref="YearTwoMarks.UpgradeDoorMods"/>). An answers file naming one of them must hold the
    /// upgrade's variant itself: its answers are not the same with and without the upgrade.</param>
    private static AnswerSet Lay(AnswerSet vanilla, IReadOnlyList<LayerAnswers> applied, IReadOnlyList<string> layers,
        IReadOnlyDictionary<string, IReadOnlySet<string>> upgradeDoorMods)
    {
        AnswerSet? result = null;
        // Base first, so AnswerSetMerge stores the others as deltas over it.
        // A variant for a save that owns a door upgrade ("base+keep_minecarts") exists where a layer
        // wrote one. The vanilla file and the layers that have no such back door say the same with or
        // without the upgrade, so they are read at the variant's stem.
        IEnumerable<string> names = vanilla.Variants.Keys.Concat(applied.SelectMany(a => a.Deltas.Keys)
            .Where(k => AnswerSet.StemOf(k) != k && vanilla.Variants.ContainsKey(AnswerSet.StemOf(k)))).Distinct(StringComparer.Ordinal);
        foreach (string name in names.OrderBy(k => k == AnswerSet.BaseVariant ? 0 : 1).ThenBy(k => k, StringComparer.Ordinal))
        {
            string vanillaName = vanilla.StoredNameFor(name);
            AnswerVariant? whole = vanilla.Resolve(vanillaName);
            if (whole == null) continue;
            var rows = new Dictionary<string, ulong>(vanilla.RowHashesFor(vanillaName), StringComparer.Ordinal);
            bool mapped = true;
            foreach (LayerAnswers layer in applied)
            {
                string stored = layer.Deltas.ContainsKey(name) ? name : AnswerSet.StemOf(name);
                // The stem stands in only for a file none of whose mods the upgrade touches. A file
                // that names such a mod (the mod's own layer, or its interaction with another) and
                // lacks the variant would lay answers written without the upgrade over ones written
                // with it, so those saves get no shipped answers until it is written.
                if (stored != name && name.Split(AnswerSet.DoorJoiner).Skip(1).Any(upgrade =>
                        upgradeDoorMods.TryGetValue(upgrade, out IReadOnlySet<string>? touched) && layer.Mods.Any(touched.Contains)))
                {
                    mapped = false;
                    break;
                }
                if (layer.Deltas.Count > 0)
                {
                    if (!layer.Deltas.TryGetValue(stored, out AnswerVariant? delta)) { mapped = false; break; }
                    whole = LayDelta(whole, delta);
                }
                if (layer.VariantRowHashes.TryGetValue(stored, out var own))
                    foreach (var (key, hash) in own) rows[key] = hash;
                if (layer.Removals.TryGetValue(stored, out LayerRemovals? removal))
                {
                    whole = Remove(whole, removal);
                    foreach (string key in removal.Rows) rows.Remove(key);
                }
            }
            if (!mapped) continue;
            result = AnswerSetMerge.With(result, name, whole, rows, vanilla.GameVersion, vanilla.ModVersion, layers);
        }
        return result ?? new AnswerSet(vanilla.GameVersion, vanilla.ModVersion, layers, vanilla.RowHashes,
            new Dictionary<string, AnswerVariant>(StringComparer.Ordinal));
    }

    /// <summary>A delta laid over the variant below it: per id for <c>Obtain</c> and <c>YearSort</c>,
    /// per key for <c>MapWeeks</c>, <c>ShopWeeks</c> and <c>Availability</c> (a layer's availability
    /// entry replaces the one below it whole: the entry carries its own inputs hash), later winning;
    /// <c>Unresolved</c> and <c>UnreachedMaps</c> are the union (less any map now reached), <c>Passes</c>
    /// the larger.</summary>
    public static AnswerVariant LayDelta(AnswerVariant below, AnswerVariant delta)
    {
        var maps = Merge(below.MapWeeks, delta.MapWeeks);
        return new AnswerVariant(
            Merge(below.Obtain, delta.Obtain), Merge(below.YearSort, delta.YearSort),
            below.Unresolved.Union(delta.Unresolved, StringComparer.Ordinal).OrderBy(u => u, StringComparer.Ordinal).ToList(),
            Math.Max(below.Passes, delta.Passes),
            maps,
            below.UnreachedMaps.Union(delta.UnreachedMaps, StringComparer.Ordinal).Where(m => !maps.ContainsKey(m))
                .OrderBy(m => m, StringComparer.Ordinal).ToList(),
            Merge(below.ShopWeeks, delta.ShopWeeks))
        {
            Availability = Merge(below.Availability, delta.Availability),
            CatchRates = Merge(below.CatchRates, delta.CatchRates),
            YearTwo = Merge(below.YearTwo, delta.YearTwo),
        };
    }

    /// <summary>A variant with a layer's <see cref="LayerRemovals"/> taken out (its availability kept).</summary>
    public static AnswerVariant Remove(AnswerVariant below, LayerRemovals removal)
        => new AnswerVariant(
            Without(below.Obtain, removal.Obtain), Without(below.YearSort, removal.YearSort),
            below.Unresolved.Except(removal.Unresolved, StringComparer.Ordinal).ToList(),
            below.Passes,
            Without(below.MapWeeks, removal.MapWeeks),
            below.UnreachedMaps.Except(removal.UnreachedMaps, StringComparer.Ordinal).ToList(),
            Without(below.ShopWeeks, removal.ShopWeeks))
        {
            Availability = below.Availability,
            CatchRates = Without(below.CatchRates, removal.CatchRates),
            YearTwo = below.YearTwo,
        };

    private static Dictionary<string, T> Without<T>(IReadOnlyDictionary<string, T> below, IReadOnlyList<string> keys)
    {
        var gone = new HashSet<string>(keys, StringComparer.Ordinal);
        return below.Where(p => !gone.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
    }

    private static Dictionary<string, T> Merge<T>(IReadOnlyDictionary<string, T> below, IReadOnlyDictionary<string, T> over)
    {
        var all = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var (k, v) in below) all[k] = v;
        foreach (var (k, v) in over) all[k] = v;
        return all;
    }

    private static IReadOnlyDictionary<string, T> Rulings<T>(
        IReadOnlyList<LayerInputs> inputs, Func<LayerInputs, IReadOnlyDictionary<string, T>> of, Action<string> warn, string what)
        where T : notnull
    {
        var rulings = new Dictionary<string, (T Value, string By)>(StringComparer.Ordinal);
        foreach (LayerInputs layer in inputs)
            foreach (var (id, value) in of(layer))
            {
                if (rulings.TryGetValue(id, out var had) && !EqualityComparer<T>.Default.Equals(had.Value, value))
                    warn($"Lexicon layers {had.By} and {layer.UniqueId} give {id} different {what} rulings ({had.Value} and {value}); using {layer.UniqueId}'s.");
                rulings[id] = (value, layer.UniqueId);
            }
        return rulings.ToDictionary(p => p.Key, p => p.Value.Value, StringComparer.Ordinal);
    }
}
