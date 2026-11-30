namespace MirrorImaged.Natives;

// The walks of a unit that picks an item up (probe items-places). How near it must be is the gameplay constant's. Close: the game
// turns the unit to the item first, and the instant it picks it up in is not measured.
public sealed partial class GameNatives
{
    const int OrderGetItem = 851981;

    // One step of an order about an item, true while the unit could still do something next step; null for any other order
    bool? ItemStep(unit u)
    {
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
}
