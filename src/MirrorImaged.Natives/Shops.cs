using MirrorImaged.Data;

namespace MirrorImaged.Natives;

// Shops: a building that lists items (`usei`) or units (`useu`) it sells gives one to a player who orders it, for the price, to the player's unit nearest it
// within reach; the sell events fire with the item or the unit sold, the shop and the buyer. An item's fire for the shop's owner, with the gold taken and the
// item not owned yet, before the buyer picks it up, and one the buyer has no room for isn't sold (probe items-shop-sales; game-facts, 11-08 and 11-11).
// Only a hero buys an item, not a footman, with Backpack or without, and the one nearest the shop, within its ability's range (items-shop-sales). A neutral
// shop's own goods are sold as often as their data's stock says, come back one at a time, and come on sale at their start in game seconds (game-facts, 11-08;
// the second buy refused in items-shop-times). Close: a unit's reach, stock and whom its sell events are for aren't measured (its buy was refused in the
// probe, for no known cause), and a hero is only bought as the units of a tavern are, for the price (decisions D382).
public sealed partial class GameNatives
{
    const int UnitSell = 286, UnitSellItem = 288, PlayerUnitSell = 269, PlayerUnitSellItem = 271, UnitPawnItem = 294, PlayerUnitPawnItem = 277;
    const float ShopReach = 900;

    // A hero that came nearer every 0.5 s was refused down to 350 away and sold to at 300 (items-shop-sales): nearer than the range of the shop's
    // Neutral Building ability, which is 350. Its activation radius, 450, fits too if the game takes over a second to notice the hero (not separated)
    const float ItemReach = 350;
    static readonly int NeutralBuilding = Code("Aneu"), StockMax = Code("isto"), StockReplenish = Code("istr"), StockStart = Code("isst");

    float ReachOf(unit shop) => shop.Abilities.Find(a => Coded(a.Type) == NeutralBuilding) is { } a && Field(a, CastRange) is var range and > 0 ? range : ItemReach;

    // Whether a neutral shop has one of its own goods: it has started, and its stock isn't all sold. Data without a stock sets no limit
    bool InStock(unit shop, GameObject item)
    {
        if (shop.Owner.Number < NeutralAggressive || item.Text(StockMax) is not { Length: > 0 }) return true;
        if (Seconds < item.Real(StockStart)) return false;
        return !shop.Sold.TryGetValue(item.Id, out var sold) || sold.Count(back => back > Seconds) < item.Integer(StockMax);
    }

    // One sold: it is back its replenish time after the one before it is, or after now
    void SellOwn(unit shop, GameObject item)
    {
        if (!shop.Sold.TryGetValue(item.Id, out var sold)) shop.Sold[item.Id] = sold = [];
        sold.RemoveAll(back => back <= Seconds);
        sold.Add((sold.Count > 0 ? sold[^1] : Seconds) + item.Real(StockReplenish));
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

    // The player's unit nearest the shop of those that can buy there
    unit? Buyer(player p, unit shop, Func<unit, float, bool> can) => Mine(p).Where(u => u != shop && !u.Constructing)
        .Select(u => (Unit: u, Far: Distance2(u.X - shop.X, u.Y - shop.Y))).Where(u => can(u.Unit, u.Far)).OrderBy(u => u.Far).FirstOrDefault().Unit;

    // The player buys: its hero nearest the shop pays and takes the item, or the shop makes the unit for its unit nearest it
    bool Buy(player p, unit shop, int id)
    {
        if ((Listed(shop, ItemsSold, id) || OnSale(shop, id)) && Data.Object(ObjectKind.Item, id) is { } item)
        {
            var reach = ReachOf(shop);
            if (Buyer(p, shop, (u, far) => !u.Dead && IsHeroUnit(u) && far < reach * reach) is not { } hero) return false;
            var (gold, lumber) = (item.Integer(ItemGold), item.Integer(ItemLumber));
            var isAdded = OnSale(shop, id);
            if (Seconds < shop.Made + StockOpens || !isAdded && !InStock(shop, item) || !HasRoom(hero, item) || !CanPay(p, gold, lumber)) return false;
            Pay(p, gold, lumber);
            if (CreateItem(id, hero.X, hero.Y) is not { } made) return false;
            // Before the events, as blizzard.j's action takes a good a passive shop sold out of its stock
            if (isAdded) shop.Stocked[id] = shop.Stocked[id] with { Stock = shop.Stocked[id].Stock - 1 };
            else SellOwn(shop, item);
            FireUnit(new(shop, Item: made, Target: hero), UnitSellItem, PlayerUnitSellItem);
            if (made.Holder is null) UnitAddItem(hero, made);
            return true;
        }
        if (Data.Object(ObjectKind.Unit, id) is { } type && Buyer(p, shop, (_, far) => far <= ShopReach * ShopReach) is { } buyer)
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

    // Whether the hero could pick the item up
    bool HasRoom(unit u, GameObject item) => item.Integer(ItemPowerup) != 0 && Size(u) > 0 || FreeSlot(u) >= 0 || HasBag(u) && Array.IndexOf(u.Bag, null) >= 0;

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
