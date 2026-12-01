using System;
using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>Which goal lines a weekly bonus or drawback bears on, for the weekly screen's
/// "Easier" and "Harder" rows (Jeff, 2026-12-01): the themes whose open lines it speeds up or
/// slows down, and whether it bears on the Vault's money bundles.
/// <para>A bonus helps its own theme's lines. A drawback lands on the theme whose activity it
/// throttles; the closed mine also shuts the monsters, gems and minerals of Spelunking in. Halved
/// sell prices touch no item line, only the money the Vault asks. Weak cooked food changes what a
/// dish does when eaten, not how it is made, so it bears on nothing.</para></summary>
public sealed record ModifierReach(IReadOnlyList<Theme> Themes, bool Vault)
{
    public static readonly ModifierReach None = new(Array.Empty<Theme>(), false);

    public static ModifierReach For(string? modifierId) => modifierId switch
    {
        "forage_yield_up" or "forage_off" => Of(Theme.Foraging),
        "crop_growth_up" or "crop_growth_down" => Of(Theme.Farming),
        "fish_bite_up" or "fish_bite_down" => Of(Theme.Fishing),
        "mine_drops_up" => Of(Theme.Mining),
        "mines_closed" => Of(Theme.Mining, Theme.Spelunking),
        "monster_drops_double" or "monster_damage_up" => Of(Theme.Spelunking),
        "machines_fast" or "machines_slow" => Of(Theme.Artisan),
        "animal_double_product" => Of(Theme.Kitchen),
        "all_drops_up" => Of(Theme.Mixed),
        "all_sell_prices_down" => new ModifierReach(Array.Empty<Theme>(), true),
        _ => None,
    };

    private static ModifierReach Of(params Theme[] themes) => new(themes, false);
}
