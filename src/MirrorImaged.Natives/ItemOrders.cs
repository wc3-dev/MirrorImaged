namespace MirrorImaged.Natives;

public partial class unit
{
    internal (item Item, int Given)? ToDrop; // what UnitDropItemPoint or UnitDropItemTarget sent it to drop, and how many orders it had been given by then
}

// The walks of a unit that picks an item up (probe items-places), drops one at a place, gives one to a unit or sells one to a
// shop. How near it must be is the gameplay constant's, and what it does there comes at one of its steps, never inside the call (probe
// items, and the facts check's sale: nothing had changed when the call returned). Close: the game turns the unit first, and the instant
// it does it in, the current order of a drop (dropitem here) and whether a target's size counts are not measured.
public sealed partial class GameNatives
{
    const int OrderGetItem = 851981, OrderDropItem = 852001;

    // One step of an order about an item, true while the unit could still do something next step; null for any other order
    bool? ItemStep(unit u)
    {
        if (u.Order == OrderDropItem && u.ToDrop is { } drop && drop.Given == u.Given) return DropThere(u, drop.Item);
        if (u.Order is Smart or OrderGetItem && u.OrderTarget is item wanted && Size(u) > 0) return PickUp(u, wanted);
        return null;
    }

    bool PickUp(unit u, item i)
    {
        if (Live(i) is null || i.Holder is not null || !i.Visible) return Finish(u);
        var range = Data.Constant("PickupItemRange", 150);
        if (Distance2(i.X - u.X, i.Y - u.Y) > range * range) return Walk(u, i.X, i.Y, follow: true);
        var given = u.Given;
        Add(u, i);
        return u.Given != given || Finish(u);
    }

    // Sends the unit to drop the item it carries. It ends what it was doing as an order does, but fires no order event (game-facts, 11-03)
    bool GoDrop(unit? whichUnit, item? whichItem, float x, float y, widget? target)
    {
        if (whichUnit is not { Dead: false, Removed: false } u || !UnitHasItem(u, whichItem)) return false;
        var given = ++u.Given;
        BreakCast(u);
        (u.UsedItem, u.ToDrop) = (null, (whichItem!, given));
        EndChannel(u, false);
        // An end-cast event's action may have given it an order
        if (u.Given != given) return true;
        if (u.Building is { } site) (site.Builder, u.Building) = (null, null);
        (u.Order, u.OrderX, u.OrderY, u.OrderTarget, u.AttackTarget, u.OrderKind) = (OrderDropItem, x, y, target, null, target is null ? 1 : 2);
        Wake();
        return true;
    }

    bool DropThere(unit u, item i)
    {
        var to = u.OrderTarget as unit;
        if (!UnitHasItem(u, i) || to is { Dead: true } or { Removed: true } || to == u) return Finish(u);
        var sells = to is not null && Pawns(to, i);
        var (x, y) = to is null ? (u.OrderX, u.OrderY) : (to.X, to.Y);
        var range = to is null ? Data.Constant("DropItemRange", 100)
            : (sells ? Data.Constant("PawnItemRange", 300) : Data.Constant("GiveItemRange", 150)) + to.Type.Real(Collision);
        if (Distance2(x - u.X, y - u.Y) > range * range) return Walk(u, x, y, follow: true);
        var given = u.Given;
        if (to is null) Take(u, i, announce: true, at: (x, y));
        else if (sells) Pawn(u, i, to);
        else Add(to, i);
        return u.Given != given || Finish(u);
    }

    /// <summary>
    /// Sends the unit to drop an item it has in a slot: true, with no order event. It walks to within 100 of the place (the
    /// constant DropItemRange) and drops the item there, with the drop event; another order ends it. False, changing nothing,
    /// for an item it doesn't have in a slot and for a dead unit.
    /// </summary>
    /// <remarks>Close: the answer, that nothing has changed when the call returns and that no order event fires are measured (probe items; game-facts, 11-03); the walk, its range, the order it reads meanwhile and the place the item lands are the model's, not measured.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemPoint(unit? whichUnit, item? whichItem, float x, float y) => GoDrop(whichUnit, whichItem, x, y, null);

    /// <summary>
    /// As UnitDropItemPoint, to a widget: within 300 of a shop that buys the item (the constant PawnItemRange, and the shop's
    /// collision size) it is sold, and within 150 of any other unit (GiveItemRange, and its collision size) that unit has it, as
    /// UnitAddItem gives it, or the item stays when it can't. An item or a destructable is a place. Nothing for the unit itself.
    /// </summary>
    /// <remarks>Close: the answer, that nothing has changed when the call returns and a sale's events are measured (probe items; facts check 11-28, Orders-52); the walk, its ranges and what comes of a target other than a shop are the model's, not measured.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemTarget(unit? whichUnit, item? whichItem, widget? target) =>
        target is not null && GoDrop(whichUnit, whichItem, GetWidgetX(target), GetWidgetY(target), target);
}
