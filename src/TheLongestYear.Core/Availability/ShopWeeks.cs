using System;
using System.Collections.Generic;

namespace TheLongestYear.Core.Availability;

/// <summary>The earliest week some shop the player can walk to sells an item (mod-support work,
/// 2026-10-08), read from Data/Shops the way the reachability rule reads it (item queries,
/// RandomItemId, year-2 lines closed) and dated by where each shop opens.
///
/// A shop is placed by its owners' home and current maps, by an "OpenShop" tile, or, for the few
/// vanilla shops the game opens from code at a fixed spot, by <see cref="CodeOpenedShops"/>. Each
/// placement is dated by <see cref="LocationWeeks"/>; a placement the walk cannot date, and a shop
/// with no placement at all (the Traveling Cart, festival stalls, a mod's dialogue shop), proves
/// nothing, so it gives no week. Recipe lines teach, they do not sell, and are skipped. Seasonal
/// conditions on a line are not read: this is a floor on when the item can first be bought, and
/// the rules that use it (fruit trees, crop seeds) apply the item's own seasons on top.</summary>
public sealed class ShopWeeks
{
    /// <summary>Vanilla shops opened by game code at a fixed map rather than by data
    /// (decompile: Desert.OnDesertTrader, IslandNorth.checkAction, the Volcano dwarf, the resort
    /// bar). Data/Shops gives them no owner and no map tile, so without this a mod item sold only at
    /// the Desert Trader had no place at all.</summary>
    public static readonly IReadOnlyDictionary<string, string> CodeOpenedShops =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DesertTrade"] = "Desert",
            ["IslandTrade"] = "IslandNorth",
            ["VolcanoShop"] = "Caldera",
            ["ResortBar"] = "IslandSouth",
        };

    private readonly IReadOnlyDictionary<string, PlaceWeek> _weeks;
    private readonly IReadOnlySet<string> _unplaced;
    private readonly IReadOnlyDictionary<string, PlaceWeek> _shops;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _barterOnly;

    private ShopWeeks(IReadOnlyDictionary<string, PlaceWeek> weeks, IReadOnlySet<string> unplaced,
        IReadOnlyDictionary<string, PlaceWeek> shops, IReadOnlyDictionary<string, IReadOnlyList<string>>? barterOnly = null)
    {
        _weeks = weeks;
        _unplaced = unplaced;
        _shops = shops;
        _barterOnly = barterOnly ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
    }

    /// <summary>The shop weeks and unplaced items as recorded (<see cref="Weeks"/>,
    /// <see cref="UnplacedItems"/>, <see cref="Shops"/>), for an offline rebuild of the availability
    /// inputs (<see cref="Lexicon.AvailabilityInputs"/>). Null unplaced = none; null shops = none.</summary>
    internal static ShopWeeks FromWeeks(IReadOnlyDictionary<string, PlaceWeek> weeks, IEnumerable<string>? unplaced = null,
        IReadOnlyDictionary<string, PlaceWeek>? shops = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? barterOnly = null)
        => new(new Dictionary<string, PlaceWeek>(weeks ?? throw new ArgumentNullException(nameof(weeks)), StringComparer.Ordinal),
            new HashSet<string>(unplaced ?? Array.Empty<string>(), StringComparer.Ordinal),
            new Dictionary<string, PlaceWeek>(shops ?? new Dictionary<string, PlaceWeek>(), StringComparer.Ordinal),
            barterOnly == null ? null : new Dictionary<string, IReadOnlyList<string>>(barterOnly, StringComparer.Ordinal));

    /// <summary>Items (normalized ids) a walkable shop hands over only in trade for another item
    /// (ShopItemData.TradeItemId), with the items asked for, sorted: no placed shop, festival stall or
    /// the cart sells them for money. They keep their <see cref="Weeks"/> entry, the week the shop
    /// opens; whether the trade can be made is for the rule that reads this to decide, since only it
    /// can date the item asked for. Sunberry Village's Lunar Bean seed costs one Moonberry, which
    /// every year-1 route leaves to luck (mod-support work, 2026-12-01).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BarterOnly => _barterOnly;

    /// <summary>The same weeks with no trades read (<see cref="BarterOnly"/> empty).</summary>
    public ShopWeeks WithoutTrades() => _barterOnly.Count == 0 ? this : new ShopWeeks(_weeks, _unplaced, _shops);

    /// <summary>Every item some walkable shop sells, with its earliest weeks. For the log and tests.</summary>
    public IReadOnlyDictionary<string, PlaceWeek> Weeks => _weeks;

    /// <summary>Items (normalized ids) whose every non-recipe, year-1 listing is at a shop that is
    /// unplaced or flagged, so they have no <see cref="Weeks"/> entry: vanilla's Pineapple Seeds
    /// (Island Trader), SVE's Joja Berry and Joja Veggie seeds (Joja-route vendors). A listing at a
    /// festival stall or the cart (<see cref="OpensInYearOneUndated"/>) keeps an item out, and so does
    /// a random pick (<see cref="RawShopListing.RandomPick"/>) at such a shop or at a placed one; a
    /// random pick at an unplaced or flagged shop does not. Cornucopia's Kiwi Seeds are at the Island
    /// Trader but also at the Luau and the cart. An item no shop lists at all is not here: nothing says where it comes
    /// from, so the rules keep their own arithmetic for it.</summary>
    public IReadOnlySet<string> UnplacedItems => _unplaced;

    /// <summary>Every shop the walk placed and no layer flagged, with the earliest week it opens. A
    /// recipe row is dated by its shop through this (<see cref="CookedDishAvailability"/>): the recipe
    /// lines this class skips teach, and a shop missing here teaches nothing in year 1.</summary>
    public IReadOnlyDictionary<string, PlaceWeek> Shops => _shops;

    /// <param name="flaggedShops">Shop ids a supported mod's layer marks as year-2 or Ginger Island
    /// content (<see cref="Obtainability.YearTwoMarks.Shops"/>): their listings are skipped, so a
    /// shop standing on a reached map still sells nothing in year 1. Null = none.</param>
    public static ShopWeeks Build(
        IReadOnlyList<RawShopListing> listings,
        IReadOnlyList<RawShopPlacement> placements,
        LocationWeeks locationWeeks,
        IReadOnlySet<string>? flaggedShops = null,
        IReadOnlySet<string>? festivalShops = null)
    {
        if (listings == null) throw new ArgumentNullException(nameof(listings));
        if (placements == null) throw new ArgumentNullException(nameof(placements));
        if (locationWeeks == null) throw new ArgumentNullException(nameof(locationWeeks));

        var shopWeek = new Dictionary<string, PlaceWeek>(StringComparer.Ordinal);
        void Place(string shopId, string location)
        {
            if (string.IsNullOrEmpty(shopId) || !IsPlacedByMap(shopId) || !locationWeeks.TryGet(location ?? "", out PlaceWeek week)) return;
            shopWeek[shopId] = shopWeek.TryGetValue(shopId, out PlaceWeek? known) ? known.EarlierOf(week) : week;
        }
        foreach (RawShopPlacement placement in placements)
            if (placement != null) Place(placement.ShopId, placement.LocationName);
        foreach (KeyValuePair<string, string> fixedShop in CodeOpenedShops)
            Place(fixedShop.Key, fixedShop.Value);

        var weeks = new Dictionary<string, PlaceWeek>(StringComparer.Ordinal);
        var unplaced = new HashSet<string>(StringComparer.Ordinal);
        var soldUndated = new HashSet<string>(StringComparer.Ordinal);
        var soldForMoney = new HashSet<string>(StringComparer.Ordinal);
        var trades = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (RawShopListing listing in listings)
        {
            if (listing == null || listing.IsRecipe || listing.LockedAfterYearOne || string.IsNullOrEmpty(listing.ItemId)) continue;
            string id = BundleParsing.NormalizeItemId(listing.ItemId);
            string shopId = listing.ShopId ?? "";
            if (flaggedShops != null && flaggedShops.Contains(shopId))
            {
                unplaced.Add(id);
                continue;
            }
            // A stall a layer names as festival-only gives no week, wherever its owner stands.
            bool festivalOnly = festivalShops != null && festivalShops.Contains(shopId);
            bool placed = shopWeek.TryGetValue(shopId, out PlaceWeek? week) && !festivalOnly;
            if (!placed && !festivalOnly && !OpensInYearOneUndated(shopId))
            {
                unplaced.Add(id);
                continue;
            }
            // A year-1 source with no week of its own: a festival stall, the cart, or a random pick
            // (luck, even at a dated shop). It proves the item is not sold only outside year 1.
            bool barter = !string.IsNullOrEmpty(listing.TradeItemId);
            if (!placed || listing.RandomPick)
            {
                soldUndated.Add(id);
                // A stall or the cart selling it for money is a way round the trade; a random pick is luck.
                if (!barter && !listing.RandomPick) soldForMoney.Add(id);
                continue;
            }
            weeks[id] = weeks.TryGetValue(id, out PlaceWeek? known) ? known.EarlierOf(week!) : week!;
            if (!barter) soldForMoney.Add(id);
            else
            {
                if (!trades.TryGetValue(id, out SortedSet<string>? asked))
                    trades[id] = asked = new SortedSet<string>(StringComparer.Ordinal);
                asked.Add(BundleParsing.NormalizeItemId(listing.TradeItemId!));
            }
        }
        unplaced.ExceptWith(weeks.Keys);
        unplaced.ExceptWith(soldUndated);
        var barterOnly = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, SortedSet<string>> trade in trades)
            if (!soldForMoney.Contains(trade.Key))
                barterOnly[trade.Key] = new List<string>(trade.Value);
        var shops = new Dictionary<string, PlaceWeek>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, PlaceWeek> shop in shopWeek)
            if ((flaggedShops == null || !flaggedShops.Contains(shop.Key)) && (festivalShops == null || !festivalShops.Contains(shop.Key)))
                shops[shop.Key] = shop.Value;
        return new ShopWeeks(weeks, unplaced, shops, barterOnly);
    }

    /// <summary>The Traveling Cart's shop id. The cart stands in the Forest from year 1, but on two
    /// days a week the walk cannot date.</summary>
    public const string CartShopId = "Traveler";

    /// <summary>False for the Traveling Cart: it is never a shop standing on a map. The game opens the
    /// Forest cart in code, and a mod that opens the same shop from a map tile on some days (Ridgeside
    /// Village's Wednesday cart) is the same visiting cart, there one day in seven with whatever TLY's
    /// stall shows. A tile for it gives its goods no week, and the tile coming and going with the weekday
    /// does not change what is read.</summary>
    public static bool IsPlacedByMap(string shopId) => shopId != CartShopId;

    /// <summary>Prefix of every vanilla festival stall (Event.cs: "Festival_&lt;festival&gt;_&lt;owner&gt;",
    /// the Night Market boats too). Every one opens on a year-1 festival day.</summary>
    public const string FestivalShopPrefix = "Festival_";

    /// <summary>True for a shop that opens in year 1 at no map the walk places: the cart and the
    /// festival stalls. Its listings keep an item out of <see cref="UnplacedItems"/> but give no week.
    /// The Desert Festival's stalls ("DesertFestival_…") are not here: they need the bus.</summary>
    public static bool OpensInYearOneUndated(string shopId)
        => shopId == CartShopId || shopId.StartsWith(FestivalShopPrefix, StringComparison.Ordinal);

    /// <summary>The week a placed, unflagged shop first opens (<see cref="Shops"/>).</summary>
    public bool TryGetShop(string shopId, out PlaceWeek week)
    {
        week = null!;
        if (string.IsNullOrEmpty(shopId) || !_shops.TryGetValue(shopId, out PlaceWeek? found)) return false;
        week = found;
        return true;
    }

    public bool TryGet(string qualifiedItemId, out PlaceWeek week)
    {
        week = null!;
        if (string.IsNullOrEmpty(qualifiedItemId)) return false;
        if (!_weeks.TryGetValue(BundleParsing.NormalizeItemId(qualifiedItemId), out PlaceWeek? found)) return false;
        week = found;
        return true;
    }
}
