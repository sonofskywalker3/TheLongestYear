using System;

namespace TheLongestYear.Core;

/// <summary>What the weekly screen knows about an item on an open bundle line, for deciding
/// whether a bonus or drawback changes how easily it is had.</summary>
/// <param name="Category">Data/Objects category (-75 vegetable, -4 fish, ...).</param>
/// <param name="Crop">A Data/Crops harvest.</param>
/// <param name="MineOnly">Every known source is inside the mines (<see cref="ItemSourceProfile"/>).</param>
/// <param name="ForageOnly">It only ever appears as spawned forage.</param>
public sealed record ItemFacts(ItemKind Kind, int Category, bool Crop, bool MineOnly, bool ForageOnly);

/// <summary>Which items a weekly bonus or drawback bears on, for the weekly screen's "Easier" and
/// "Harder" rows (Jeff, 2026-12-01): the item's own route has to be the one the modifier changes,
/// not just a theme it shares. Faster crop growth helps a crop wherever its bundle sits; doubled
/// animal products help eggs and milk, not a dish cooked from fish. Halved sell prices touch no
/// item, only the money the Vault asks. Weak cooked food changes what a dish does when eaten, not
/// how it is made, so it bears on nothing.</summary>
public sealed class ModifierReach
{
    private const int ForageCategory = -81;
    private const int FishCategory = -4;
    private const int MineralCategory = -12;
    private const int GemCategory = -2;
    private const int OreCategory = -15;

    private readonly Func<ItemFacts, bool> _bears;

    private ModifierReach(Func<ItemFacts, bool> bears, bool vault)
    {
        _bears = bears;
        Vault = vault;
    }

    /// <summary>True when the modifier bears on the Vault's money bundles.</summary>
    public bool Vault { get; }

    /// <summary>True when the modifier bears on items at all.</summary>
    public bool BearsOnItems => _bears != Nothing;

    public bool Bears(ItemFacts item) => item != null && _bears(item);

    private static readonly Func<ItemFacts, bool> Nothing = _ => false;

    public static readonly ModifierReach None = new(Nothing, false);

    public static ModifierReach For(string? modifierId) => modifierId switch
    {
        "forage_yield_up" => Items(i => i.Category == ForageCategory || i.ForageOnly),
        "forage_off" => Items(i => i.Category == ForageCategory || i.ForageOnly),
        "crop_growth_up" or "crop_growth_down" => Items(i => i.Crop),
        "fish_bite_up" or "fish_bite_down" => Items(i => i.Category == FishCategory),
        "mine_drops_up" => Items(MinedOrMineOnly),
        // Closing the mines also shuts in their monsters (Jeff, 2026-12-01: "it makes it harder to
        // get ... enemy drops"), and an ore or gem with a rare second source is still mainly mined.
        "mines_closed" => Items(i => MinedOrMineOnly(i) || i.Kind == ItemKind.MonsterLoot),
        "monster_drops_double" or "monster_damage_up" => Items(i => i.Kind == ItemKind.MonsterLoot),
        "machines_fast" or "machines_slow" => Items(i => i.Kind == ItemKind.ArtisanGood),
        "animal_double_product" => Items(i => i.Kind is ItemKind.Egg or ItemKind.Milk or ItemKind.AnimalProduct),
        "all_drops_up" => Items(_ => true),
        "all_sell_prices_down" => new ModifierReach(Nothing, true),
        _ => None,
    };

    private static ModifierReach Items(Func<ItemFacts, bool> bears) => new(bears, false);

    private static bool MinedOrMineOnly(ItemFacts i)
        => i.MineOnly || i.Category is MineralCategory or GemCategory or OreCategory;
}
