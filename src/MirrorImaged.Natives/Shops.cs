using MirrorImaged.Data;

namespace MirrorImaged.Natives;

// Shops: a building that lists items (`usei`) or units (`useu`) it sells gives one to a player who orders it, for the price, to the player's unit nearest it
// within reach; the sell events fire with the item or the unit sold, the shop and the buyer. An item's fire for the shop's owner, with the gold taken and the
// item not owned yet, before the buyer picks it up, and one the buyer has no room for isn't sold (game-facts, 11-08 and 11-11). Close: the stock of a
// shop's own goods is not kept (it always has the thing), nor is its wait, and a hero is only bought as the units of a tavern are, for the price (decisions D382).
// A buyer with no inventory pays and the item lies where it stands, and a unit's sell events fire for the buyer's player; neither is measured.
public sealed partial class GameNatives
{
    const int UnitSell = 286, UnitSellItem = 288, PlayerUnitSell = 269, PlayerUnitSellItem = 271, UnitPawnItem = 294, PlayerUnitPawnItem = 277;
    const float ShopReach = 900;

    // A shop sells no item in its first moments: a buy 0.5 s after it was made was refused, and one at 0.8 s taken (game-facts, 11-08; where between is not measured)
    const double ShopOpens = 0.8;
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

    // The player buys: its unit nearest the shop pays and takes the item, or the shop makes the unit for it
    bool Buy(player p, unit shop, int id)
    {
        var buyer = Mine(p).Where(u => u != shop && !u.Constructing && Distance2(u.X - shop.X, u.Y - shop.Y) <= ShopReach * ShopReach).OrderBy(u => Distance2(u.X - shop.X, u.Y - shop.Y)).FirstOrDefault();
        if (buyer is null) return false;
        if ((Listed(shop, ItemsSold, id) || OnSale(shop, id)) && Data.Object(ObjectKind.Item, id) is { } item)
        {
            var (gold, lumber) = (item.Integer(ItemGold), item.Integer(ItemLumber));
            if (Seconds < shop.Made + ShopOpens - HalfStep || !HasRoom(buyer, item) || !CanPay(p, gold, lumber)) return false;
            Pay(p, gold, lumber);
            if (CreateItem(id, buyer.X, buyer.Y) is not { } made) return false;
            // Before the events, as blizzard.j's action takes a good a passive shop sold out of its stock
            if (shop.Stocked.TryGetValue(id, out var added)) shop.Stocked[id] = added with { Stock = added.Stock - 1 };
            FireUnit(new(shop, Item: made, Target: buyer), UnitSellItem, PlayerUnitSellItem);
            if (made.Holder is null) UnitAddItem(buyer, made);
            return true;
        }
        if (Data.Object(ObjectKind.Unit, id) is { } type)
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

    // Whether the unit could pick the item up; a unit with no inventory buys it all the same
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
