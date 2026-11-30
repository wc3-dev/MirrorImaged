namespace MirrorImaged.Natives;

public partial class unit
{
    internal (item Item, int Given)? ToDrop; // what UnitDropItemPoint or UnitDropItemTarget sent it to drop, and how many orders it had been given by then
}

// The walks of a unit that picks an item up (probes items-places and items-walks), drops one at a place, gives one to a unit (items-walks) or
// sells one to a shop. How near it must be is the gameplay constant's, with its own collision size for a pick-up, and what it does there
// comes at one of its steps, never inside the call. Close: the game turns the unit first, its walk stops within a few units of where this one does (the
// walk's steps), and it gave to a hero 138 away, where the constant is 150 (one measurement each).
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
        // Picked up from 179 away by a hero of 32 (probe items-walks)
        var range = Data.Constant("PickupItemRange", 150) + u.Type.Real(Collision);
        if (Distance2(i.X - u.X, i.Y - u.Y) > range * range) return Walk(u, i.X, i.Y, follow: true);
        var given = u.Given;
        Add(u, i);
        return u.Given != given || Finish(u);
    }

    // Gives the unit the order without its event: it ends what it was doing, as a given order does, and a builder on its way gets its cost back. False
    // when an action inside the end-cast event, or inside the event of the gold that comes back, gave it another order, killed it or removed it
    bool TakeUp(unit u, int order, float x, float y, widget? target, int kind)
    {
        var given = ++u.Given;
        bool Goes() => u.Given == given && !u.Dead && !u.Removed;
        BreakCast(u);
        u.UsedItem = null;
        EndChannel(u, false);
        if (!Goes()) return false;
        if (u.Building is { } site) (site.Builder, u.Building) = (null, null);
        Refund(u);
        if (!Goes()) return false;
        u.Replaced++;
        (u.Order, u.OrderX, u.OrderY, u.OrderTarget, u.AttackTarget, u.OrderKind) = (order, x, y, target, null, kind);
        return true;
    }

    // Sends the unit to drop the item it carries; no order event fires (probe items-walks)
    bool GoDrop(unit? whichUnit, item? whichItem, float x, float y, widget? target)
    {
        if (whichUnit is not { Dead: false, Removed: false } u || !UnitHasItem(u, whichItem)) return false;
        if (!TakeUp(u, OrderDropItem, x, y, target, target is null ? 1 : 2)) return true;
        u.ToDrop = (whichItem!, u.Given);
        Wake();
        return true;
    }

    bool DropThere(unit u, item i)
    {
        var to = u.OrderTarget as unit;
        if (!UnitHasItem(u, i) || to is { Dead: true } or { Removed: true } || to == u) return Finish(u);
        var sells = to is not null && Pawns(to, i);
        var (x, y) = to is null ? (u.OrderX, u.OrderY) : (to.X, to.Y);
        // Beside a unit with no inventory it is dropped where the unit stands, from as near as at a place (probe items-walks: a Forest Troll)
        var drops = to is null || !sells && Size(to) == 0;
        var range = drops ? Data.Constant("DropItemRange", 100)
            : sells ? Data.Constant("PawnItemRange", 300) + to!.Type.Real(Collision) : Data.Constant("GiveItemRange", 150);
        if (Distance2(x - u.X, y - u.Y) > range * range) return Walk(u, x, y, follow: true);
        var given = u.Given;
        if (drops) Take(u, i, announce: true, at: (x, y));
        else if (sells) Pawn(u, i, to!);
        else Add(to!, i);
        return u.Given != given || Finish(u);
    }

    /// <summary>
    /// Sends the unit to drop an item it has in a slot: true, with no order event. It walks to within 100 of the place (the
    /// constant DropItemRange) and drops the item there, with the drop event; another order ends it. False, changing nothing,
    /// for an item it doesn't have in a slot and for a dead unit.
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (probe items-walks: the answer, the order dropitem and no order event, nothing changed when the call returns, the range of 100 and the item at the place), but for the walk's steps, which stop it up to 4 nearer here; what another order inside its events does is the model's.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemPoint(unit? whichUnit, item? whichItem, float x, float y) => GoDrop(whichUnit, whichItem, x, y, null);

    /// <summary>
    /// As UnitDropItemPoint, to a widget: within 300 of a shop that buys the item (the constant PawnItemRange, and the shop's
    /// collision size) it is sold, and within 150 of a unit with an inventory (GiveItemRange) that unit has it, as UnitAddItem
    /// gives it, or the item stays when it can't. With no inventory, the item is dropped where that unit stands. An item or
    /// a destructable is a place. Nothing for the unit itself.
    /// </summary>
    /// <remarks>Close: the answer, the order, the events and what comes of a hero and of a unit with no inventory are measured (probe items-walks), as a sale's events are (facts check 11-28, Orders-52). The game gave to a hero 138 away, here it is within 150; the range of a sale, a full inventory and other targets are the model's, not measured.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemTarget(unit? whichUnit, item? whichItem, widget? target) =>
        target is not null && GoDrop(whichUnit, whichItem, GetWidgetX(target), GetWidgetY(target), target);
}
