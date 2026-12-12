namespace TheLongestYear.Core;

/// <summary>
/// Categories of permanent upgrades sold at the Junimo Shrine (spec §11 + 2026-05-26 expansion).
/// Order matches the spec and is the natural tab order for the shop UI.
/// </summary>
public enum UpgradeCategory
{
    Loadout,        // backpack, starting tools, starting gold, starter seeds/sprinklers
    Carryover,      // % skill XP retained, hearts retained, pre-unlocked recipes
    Efficiency,     // bigger stamina, shop/seed discounts, early horse
    Obtainability,  // Cultivation (crops in Mixed Seeds), Fortune (rare drop boosts)
    Foresight,      // Weather Sage tiers, Cart Whisperer tiers
    Stash,          // Junimo Stash capacity tiers
    Buildings,      // Keep Coop / Kitchen / Barn, Start with [animal] (added 2026-05-26)
    Gifts,          // Gifts of the Junimos: keep a CC room's world reward (greenhouse, quarry bridge,
                    // boulder, minecarts, bus) across loops; shared price ladder (added 2026-08-29)
    Animals,        // Animal powers and the animal keeps: horse, pet, coop/barn/silo chains, Start with,
                    // Herd Book (spec 2026-10-09). Appended so the older tabs keep their index.
    Wards,          // Darkness pushback counters: Ward of the Fields per season, Circle of Warding
                    // tiers (spec 2026-09-09)
    Gear,           // Tool and weapon powers: Forge-enchantment effects from owning the upgrade (spec 2026-10-26)
    AfterWin        // Balance-breaking powers for looping on after a win (AfterWinPowers). Keep it last: the
                    // JP shop leaves this tab out until the player has won and looped.
}
