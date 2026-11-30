using MirrorImaged.Data;

namespace MirrorImaged.Natives;

// Shops: a building that lists items (`usei`) or units (`useu`) it sells gives one to a player who orders it, for the price, to the player's unit nearest it
// within reach; the sell events fire with the item or the unit sold, the shop and the buyer. An item's fire for the shop's owner, with the gold taken and the
// item not owned yet, before the buyer picks it up, and one the buyer has no room for isn't sold (probe items-shop-sales; game-facts, 11-08 and 11-11).
// At a shop with the interaction type of the Marketplace's Neutral Building ability (1) only a hero buys an item (a footman didn't, with Backpack or
// without: items-shop-sales). A neutral shop's own goods are sold as often as their data's stock says, come back their replenish time after each sale, and
// come on sale at their start in game seconds (game-facts, 11-08). Close: where the measurements leave more than one rule open, this takes the one that
// lets a buy through: the reach, when a shop opens, who buys at other shops, and how stock comes back. A unit's reach, stock and whom its sell events are
// for aren't measured (its buy was refused in the probe, for no known cause), and a hero is only bought as the units of a tavern are, for the price
// (decisions D382).
public sealed partial class GameNatives
{
    const int UnitSell = 286, UnitSellItem = 288, PlayerUnitSell = 269, PlayerUnitSellItem = 271, UnitPawnItem = 294, PlayerUnitPawnItem = 277;
    const float ShopReach = 900;

    // No buy is taken up to 0.5 s after the shop was made (items-buying; game-facts, 11-08). With a hero made with its shop, none was at 2.00 s and one was at 2.05 s,
    // for own and added goods and shops made at 0, 8 and 8.7 s (items-shop-times). Whether that counts from the shop or from the hero isn't separated, and an
    // older measurement had a buy taken at 0.8 s (game-facts, 11-08, where the age of its hero isn't written), so only a shop and a hero that are both younger are refused
    const double Closed = 0.51, Settles = 2.03;

    bool Opens(unit shop, unit buyer) => Seconds - shop.Made >= Closed && (Seconds - shop.Made >= Settles || Seconds - buyer.Made >= Settles);

    static readonly int NeutralBuilding = Code("Aneu"), ActivationRadius = Code("Neu1"), Interaction = Code("Neu2"), StockMax = Code("isto"), StockReplenish = Code("istr"), StockStart = Code("isst");

    // Its Neutral Building ability, which says how near a buyer must be and what kind of unit it is
    ability? Trades(unit shop) => shop.Abilities.Find(a => Coded(a.Type) == NeutralBuilding);

    // How near an item's buyer must be: nearer than the ability's activation radius, 450 at the neutral shops. A hero set nearer every 0.5 s was refused at 450, 400
    // and 350 and sold to at 300 (items-shop-sales; the places asked for, its own weren't read). The ability's range, 350, fits that too, and the radius does if the
    // game takes over a second to notice a hero. Not separated, so the farther one is taken
    float ReachOf(unit shop) => Trades(shop) is { } a && a.Type.Real(ActivationRadius, a.Level) is var radius and > 0 ? radius : ShopReach;

    bool HeroesOnly(unit shop) => Trades(shop) is { } a && a.Type.Integer(Interaction, a.Level) == 1;

    // Who buys an item: the nearest unit that can and has room. One younger than it takes to settle counts only when no older one can buy: with a full hero nearer,
    // an empty hero made 0.5 s before didn't buy (items-shop-sales), and whether an older one would have isn't measured
    unit? ItemBuyer(player p, unit shop, GameObject item)
    {
        var reach = ReachOf(shop);
        var near = Mine(p).Where(u => u != shop && !u.Dead && !u.Constructing && (!HeroesOnly(shop) || IsHeroUnit(u)))
            .Select(u => (Unit: u, Far: Distance2(u.X - shop.X, u.Y - shop.Y))).Where(u => u.Far < reach * reach).OrderBy(u => u.Far).Select(u => u.Unit).ToList();
        if (near.Any(u => Seconds - u.Made >= Settles)) near.RemoveAll(u => Seconds - u.Made < Settles);
        return near.Find(u => Opens(shop, u) && HasRoom(u, item));
    }

    // Whether a neutral shop has one of its own goods: it has started, and its stock isn't all sold. Data without a stock sets no limit
    bool InStock(unit shop, GameObject item)
    {
        if (shop.Owner.Number < NeutralAggressive || item.Text(StockMax) is not { Length: > 0 }) return true;
        if (Seconds < item.Real(StockStart)) return false;
        return !shop.Sold.TryGetValue(item.Id, out var sold) || sold.Count(back => back > Seconds) < item.Integer(StockMax);
    }

    // One sold: it is back its replenish time later, whatever else was sold (one after another, as the game may do it, would be later)
    void SellOwn(unit shop, GameObject item)
    {
        if (!shop.Sold.TryGetValue(item.Id, out var sold)) shop.Sold[item.Id] = sold = [];
        sold.RemoveAll(back => back <= Seconds);
        sold.Add(Seconds + item.Real(StockReplenish));
    }
    static readonly int ItemsSold = Code("usei"), UnitsSold = Code("useu"), ItemGold = Code("igol"), ItemLumber = Code("ilum");

    /// <summary>The item or unit that was bought, in a sell event.</summary>
    /// <remarks>Close: the sell event fires from the model's purchase (D382), where the stock's wait is not kept and a hero is bought as a tavern's units are; null outside a sell event is not measured.</remarks>
    [Native(Level.Close)] public item? GetSoldItem() => Response(UnitSellItem, PlayerUnitSellItem, UnitPawnItem, PlayerUnitPawnItem)?.Item;
    /// <summary>The unit bought, in a unit sell event; null outside one.</summary>
    /// <remarks>Close: the sell event fires from the model's purchase (D382), where the stock's wait is not kept and a hero is bought as a tavern's units are; null outside a sell event is not measured.</remarks>
    [Native(Level.Close)] public unit? GetSoldUnit() => Response(UnitSell, PlayerUnitSell)?.Other;

    /// <summary>The shop in a sell event; the unit that sells in a pawn event.</summary>
    /// <remarks>Close: the sell event fires from the model's purchase (D382), where the stock's wait is not kept and a hero is bought as a tavern's units are; null outside a sell event is not measured.</remarks>
    [Native(Level.Close)] public unit? GetSellingUnit() => Response(UnitSell, UnitSellItem, PlayerUnitSell, PlayerUnitSellItem, UnitPawnItem, PlayerUnitPawnItem)?.Unit;

    /// <summary>The unit that bought, in a sell event; the shop in a pawn event.</summary>
    /// <remarks>Close: the sell event fires from the model's purchase (D382), where the stock's wait is not kept and a hero is bought as a tavern's units are; null outside a sell event is not measured.</remarks>
    [Native(Level.Close)] public unit? GetBuyingUnit() => Response(UnitSell, UnitSellItem, PlayerUnitSell, PlayerUnitSellItem, UnitPawnItem, PlayerUnitPawnItem)?.Target as unit;

    bool Sells(unit shop, int id) => Listed(shop, ItemsSold, id) || Listed(shop, UnitsSold, id) || OnSale(shop, id);

    // The player buys: its unit that can (ItemBuyer) pays and takes the item, or the shop makes the unit for its unit nearest it
    bool Buy(player p, unit shop, int id)
    {
        if ((Listed(shop, ItemsSold, id) || OnSale(shop, id)) && Data.Object(ObjectKind.Item, id) is { } item)
        {
            if (ItemBuyer(p, shop, item) is not { } taker) return false;
            var (gold, lumber) = (item.Integer(ItemGold), item.Integer(ItemLumber));
            var isAdded = OnSale(shop, id);
            if (!isAdded && !InStock(shop, item) || !CanPay(p, gold, lumber)) return false;
            Pay(p, gold, lumber);
            if (CreateItem(id, taker.X, taker.Y) is not { } made) return false;
            // Before the events, as blizzard.j's action takes a good a passive shop sold out of its stock
            if (isAdded) shop.Stocked[id] = shop.Stocked[id] with { Stock = shop.Stocked[id].Stock - 1 };
            else SellOwn(shop, item);
            FireUnit(new(shop, Item: made, Target: taker), UnitSellItem, PlayerUnitSellItem);
            if (made.Holder is null) UnitAddItem(taker, made);
            return true;
        }
        if (Data.Object(ObjectKind.Unit, id) is { } type
            && Mine(p).Where(u => u != shop && !u.Constructing && Distance2(u.X - shop.X, u.Y - shop.Y) <= ShopReach * ShopReach).MinBy(u => Distance2(u.X - shop.X, u.Y - shop.Y)) is { } buyer)
        {
            var (gold, lumber, food) = (type.Integer(Cost), type.Integer(LumberCost), type.Integer(FoodUsed));
            if (!CanPay(p, gold, lumber) || p.States[FoodUsedState] + food > Math.Min(p.States[FoodCap], p.States[FoodCapCeiling])) return false;
            Pay(p, gold, lumber);
            if (Create(p, id, shop.X, shop.Y - shop.Type.Real(Collision) - 40, 270, id) is not { } made) return false;
            FireUnit(new(shop, Other: made, Target: buyer), UnitSell, PlayerUnitSell, p);
            return true;
        }
        return false;
    }

    // Whether the unit could pick the item up; one with no inventory, where the shop sells to it, buys it all the same, and it lies where the unit stands (not measured)
    bool HasRoom(unit u, GameObject item) => Size(u) == 0 || item.Integer(ItemPowerup) != 0 || FreeSlot(u) >= 0 || HasBag(u) && Array.IndexOf(u.Bag, null) >= 0;

    static readonly int PawnAbility = Code("Apit");

    // A shop with the pawn ability that takes the item: one that is not "pawnable" is not taken
    bool Pawns(unit shop, item i) => IsBuildingNow(shop) && Find(shop, PawnAbility) is not null && i.Type.Integer(ItemPawnable) != 0;

    // The unit sells the item to the shop for a share of its price (the constants' PawnItemRate, half): the pawn events for the unit that sells, then
    // the drop event with the item still in its slot, and the gold after both (game-facts, 11-08; facts check 11-28, Orders-52). Nothing is paid
    // when an action inside them takes the item away
    void Pawn(unit seller, item i, unit shop)
    {
        FireUnit(new(seller, Item: i, Target: shop), UnitPawnItem, PlayerUnitPawnItem);
        if (i.Removed || i.Holder != seller) return;
        Take(seller, i, announce: true);
        if (i.Removed || i.Holder is not null) return;
        var rate = Data.Constant("PawnItemRate", 0.5f);
        var (gold, lumber) = ((int)(i.Type.Integer(ItemGold) * rate), (int)(i.Type.Integer(ItemLumber) * rate));
        SetPlayerState(seller.Owner, Convert<playerstate>(Gold), seller.Owner.States[Gold] + gold);
        SetPlayerState(seller.Owner, Convert<playerstate>(Lumber), seller.Owner.States[Lumber] + lumber);
        RemoveItem(i);
    }
}
