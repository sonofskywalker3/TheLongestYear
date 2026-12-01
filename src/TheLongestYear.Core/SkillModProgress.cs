using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Other mods' skill progress that lives on the farmer's own mod data (mjlol73, Nexus 2026-11-30:
/// Simple Skills Extended 2 levels stayed through every loop). The Farmer object survives the
/// rewind, so nothing cleared these and the levels, perks and points bought with them carried over.
/// A new game has none of it, so the rewind removes it. Each entry is read from the mod's own code:
///  - Simple Skills Extended 2 (2.45) and its two earlier editions share one set of keys under three
///    prefixes (its SaveIdentity reads all three): the progress record, perk effects, health bonus,
///    trophies.
///  - Apex Mastery (3.6.6): unlocked nodes, profession and mastery points, ascension count, and the
///    used-revive marker.
///  - Vanilla Plus Professions (1.1.1): the talent point count and disabled-talent list (bought
///    talents are mail flags, which the rewind already clears).
/// Keys are namespaced by their mod, so they are removed whether or not the mod is loaded right now.
/// </summary>
public static class SkillModProgress
{
    public const string SimpleSkillsExtended2ModId = "Xsyy.SimpleSkillsExtented2";
    public const string SimpleSkillsExtendedModId = "Xsyy.SimpleSkillsExtended";
    public const string SimpleMasteryExpansionModId = "Xsyy.SimpleMasteryExpansion";
    public const string VanillaPlusProfessionsModId = "KediDili.VanillaPlusProfessions";

    /// <summary>The key Vanilla Plus Professions adds its stored talent points from on SaveLoaded.</summary>
    public const string VppTalentPointsKey = "Kedi.VPP.TalentPointCount";

    private static readonly string[] Prefixes =
    {
        SimpleSkillsExtended2ModId + "/",
        SimpleSkillsExtendedModId + "/",
        SimpleMasteryExpansionModId + "/",
        "ApexMastery.",
        "Kedi.VPP.",
    };

    private static readonly HashSet<string> ExactKeys = new(StringComparer.Ordinal)
    {
        "Apex.UsedRevive",
    };

    /// <summary>True for a farmer mod data key the rewind removes.</summary>
    public static bool IsRewoundModDataKey(string? key)
        => key != null
           && (ExactKeys.Contains(key) || Prefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)));

    /// <summary>The talent points Vanilla Plus Professions holds after the rewind: one per skill level,
    /// its own rule for levels (CoreUtility.recalculate), so a kept level keeps the point it earned.</summary>
    public static int VppTalentPointsFor(IEnumerable<int> skillLevels)
        => (skillLevels ?? Array.Empty<int>()).Sum(l => Math.Max(0, l));
}
