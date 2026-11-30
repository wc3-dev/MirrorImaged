namespace MirrorImaged.Natives;

public partial class unit
{
    internal readonly item?[] Slots = new item?[6];
}

// A unit's inventory: its slots, the item events inside the calls and powerups, as the probes items, items-inventory,
// items-drops and items-places measure them (facts, "Items (W2-3)"; game-facts, "Orders and events").
public sealed partial class GameNatives
{
    const int UnitDropItem = 85, UnitPickupItem = 86, UnitUseItem_ = 87, PlayerDropItem = 48, PlayerPickupItem = 49, PlayerUseItem = 50;

    static readonly int InventoryAbility = Code("AInv"), Capacity = Code("inv1"), DropsOnDeath = Code("inv2"), CanUseItems = Code("inv3");

    // The ability that gives the unit its inventory: AInv, or one with its code, as a footman's Aihn, which counts once its owner has Backpack
    ability? Inventory(unit u) => u.Abilities.Find(a => Coded(a.Type) == InventoryAbility && Unlocked(u, a.Type));

    static int Of(ability inventory, int field, int otherwise) =>
        inventory.Type.Text(field, inventory.Level) is { Length: > 0 } ? inventory.Type.Integer(field, inventory.Level) : otherwise;

    // A hero whose data gives it no inventory has six slots all the same
    int Size(unit u) => Inventory(u) is { } a ? Math.Clamp(Of(a, Capacity, 6), 0, u.Slots.Length) : IsHero(u.Type.Id) ? 6 : 0;

    // Whether what the unit carries works for it: not in a Backpack inventory, whose data says it can't use items (not measured)
    bool UsesItems(unit u) => Inventory(u) is not { } a || Of(a, CanUseItems, 1) != 0;

    // How far south of its carrier an item lands when another lies there (probe items: -1400 read -1424 beside the item a failed
    // add had made; with none there it lay on the hero, probe items-inventory)
    const float Beside = 24;

    // shortcut: every item in the way is stepped over southwards; the game's places past the first are not measured (a killed footman's
    // second item lay about 16 east and 20 south). Revisit when a probe drops several at one place
    (float X, float Y) Landing(item i, float x, float y)
    {
        while (_items.Any(o => o != i && o.Holder is null && Distance2(o.X - x, o.Y - y) < (Beside - 1) * (Beside - 1)) && Held(y - Beside, false) < y) y -= Beside;
        return (Held(x, true), Held(y, false));
    }

    /// <summary>
    /// The slots the unit's inventory ability gives (AInv's six, two for a footman's Aihn once its owner has Backpack); 0
    /// for a unit without one (probe items-inventory).
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (facts check 11-28, Units-123 and Orders-32); read from the ability's data, six for a hero without one, and a set of the ability's field changes nothing.</remarks>
    [Native(Level.Close)]
    public int UnitInventorySize(unit? whichUnit) => whichUnit is null ? 0 : Size(whichUnit);

    /// <summary>The item in the slot 0 to 5, nil for an empty one and for a slot out of range (probe items).</summary>
    /// <remarks>Close: Read from the slots the unit's inventory ability gives.</remarks>
    [Native(Level.Close)]
    public item? UnitItemInSlot(unit? whichUnit, int itemSlot) =>
        whichUnit is not null && itemSlot >= 0 && itemSlot < Size(whichUnit) ? whichUnit.Slots[itemSlot] : null;

    /// <summary>Whether the unit holds the item in a slot, not in its bag or equipped; false for nil and for a removed item.</summary>
    /// <remarks>Close: An item in a bag or equipped is not counted; the game's answer for those is not measured.</remarks>
    [Native(Level.Close)]
    public bool UnitHasItem(unit? whichUnit, item? whichItem) => whichUnit is not null && Live(whichItem) is { Where: 0 } i && i.Holder == whichUnit;

    // The item into the slot, owned by the unit and hidden; the pickup events fire with it in place. False when the actions of
    // the drop event of the unit that had it did something else with it, or filled the slot
    bool Put(unit u, item i, int slot)
    {
        if (!Free(u, i) || u.Slots[slot] is not null) return false;
        Hold(u, i, slot);
        FireUnit(new(u, Item: i), UnitPickupItem, PlayerPickupItem);
        return true;
    }

    // The item from the unit that has it, if one does, for that unit or another to have, with the drop event first. It reads where
    // the old holder is (probe items-inventory), or where it did when it stays with the unit. False when the event's actions
    // removed it or gave it to a unit
    bool Free(unit to, item i)
    {
        if (i.Holder is not { } from) return true;
        var (x, y) = (i.X, i.Y);
        Take(from, i, announce: true);
        if (i.Removed || i.Holder is not null) return false;
        (i.X, i.Y) = from == to ? (x, y) : (from.X, from.Y);
        return true;
    }

    // The item out of its slot and on the ground, at the place or its carrier's, the drop events firing first with it still in
    // its slot (probe items). Inside those events another taking out fires none, and they may have taken it out already
    void Take(unit u, item i, bool announce = false, (float X, float Y)? at = null)
    {
        if (announce && !i.Dropping)
        {
            Drop(u, i);
            if (i.Removed || i.Holder != u) return;
        }
        var slot = Array.IndexOf(u.Slots, i);
        if (slot >= 0) Release(u, i, slot);
        else Unplace(u, i);
        i.Holder = null;
        (i.X, i.Y) = Landing(i, at?.X ?? u.X, at?.Y ?? u.Y);
    }

    // The drop events
    void Drop(unit u, item i)
    {
        i.Dropping = true;
        try { FireUnit(new(u, Item: i), UnitDropItem, PlayerDropItem); }
        finally { i.Dropping = false; }
    }

    // A unit that dies with an inventory that drops what it holds (Backpack's) lets its items go before its death event, and a removed one as it
    // goes, the last slot first: in each drop event the unit is dead and the item out of its slot, but owned and where it lay before. Then it
    // lies where the unit died, or is gone with the unit (game-facts, 11-02; probe items-drops; the order of a removed unit's is taken to be
    // the same). What a removed unit has in its bag and equipment slots goes with it, without an event (not measured)
    void LetItemsGo(unit u, bool gone)
    {
        for (var slot = u.Slots.Length - 1; slot >= 0; slot--)
        {
            if (u.Slots[slot] is not { } i) continue;
            Release(u, i, slot);
            i.Where = 3;
            Drop(u, i);
            if (i.Removed || i.Holder != u) continue;
            Take(u, i);
            if (gone) RemoveItem(i);
        }
        if (!gone) return;
        foreach (var i in u.Bag.Concat(u.Loadout).OfType<item>().ToArray())
        {
            Take(u, i);
            RemoveItem(i);
        }
    }

    bool DropsItems(unit u) => Inventory(u) is { } a && Of(a, DropsOnDeath, 0) != 0;

    // One charge of the item gone and the use event fired; an item out of charges that perishes is dropped, its life 0 in the drop
    // event (probe items-use), and gone, after the step (now: inside the call)
    void Spend(unit u, item i, bool now)
    {
        if (i.Charges > 0) i.Charges--;
        FireUnit(new(u, Item: i), UnitUseItem_, PlayerUseItem);
        if (i.Removed || i.Holder != u || i.Charges != 0 || !Flag(i, ItemPerishable) || i.Type.Integer(ItemUses) <= 0) return;
        i.Life = 0;
        Take(u, i, announce: true);
        if (now) RemoveItem(i);
        else _game.At(_game.Step + 2, () => RemoveItem(i));
    }

    // A powerup gives its permanent gifts, is picked up and dropped at once and is gone two steps on
    void Consume(unit u, item i)
    {
        Absorb(u, i);
        FireUnit(new(u, Item: i), UnitPickupItem, PlayerPickupItem);
        FireUnit(new(u, Item: i), UnitDropItem, PlayerDropItem);
        _game.At(_game.Step + 2, () => RemoveItem(i));
    }

    bool Add(unit u, item i)
    {
        if (i.Type.Integer(ItemPowerup) != 0 && Size(u) > 0)
        {
            Consume(u, i);
            return true;
        }
        // Given again what it has in a slot, the unit keeps it there (probe items-inventory)
        if (Array.IndexOf(u.Slots, i) is >= 0 and var own) return Put(u, i, own);
        // An item of an equipment type goes to the bag of a unit that has one, and any item does when the slots are full
        var slot = FreeSlot(u);
        if (HasBag(u) && (EquipmentOf(i) != 0 || slot < 0)) return Bagged(u, i);
        return slot >= 0 && Put(u, i, slot);
    }

    int FreeSlot(unit u) => Array.IndexOf(u.Slots, null, 0, Size(u));

    /// <summary>
    /// Puts the item in the first free slot, taking it from the unit that has it with that unit's drop event, and fires
    /// the pickup events with it in place (the player's first); a powerup is picked up and dropped at once and gone two
    /// steps on. An item it has already keeps its slot. False for no room, and for a unit with no inventory, with no
    /// event (probes items and items-inventory).
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (probe items; facts check 11-28, Orders-31 and Orders-37); what an action inside the drop event changes is the model's, not measured.</remarks>
    [Native(Level.Close)]
    public bool UnitAddItem(unit? whichUnit, item? whichItem) =>
        whichUnit is not null && Live(whichItem) is { } i && !whichUnit.Dead && Add(whichUnit, i);

    /// <summary>
    /// Makes the item at the unit's place and adds it: the item, or nil when there is no room, the item then lying where
    /// the unit is; a powerup is returned (probe items).
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (probe items; facts check 11-28, Orders-35).</remarks>
    [Native(Level.Close)]
    public item? UnitAddItemById(unit? whichUnit, int itemId)
    {
        if (whichUnit is null || CreateItem(itemId, whichUnit.X, whichUnit.Y) is not { } i) return null;
        return Add(whichUnit, i) ? i : null;
    }

    /// <summary>
    /// Makes the item at the unit's place and puts it in the slot if the unit has that slot and it is free; true if it did.
    /// The item is made all the same when it can't go there, and lies on the ground (probes items and items-inventory).
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (probe items; facts check 11-28, Orders-35: a taken slot, 6 and -1); where the item lies then is taken to be the unit's place.</remarks>
    [Native(Level.Close)]
    public bool UnitAddItemToSlotById(unit? whichUnit, int itemId, int itemSlot) =>
        whichUnit is not null && CreateItem(itemId, whichUnit.X, whichUnit.Y) is { } i
        && itemSlot >= 0 && itemSlot < Size(whichUnit) && whichUnit.Slots[itemSlot] is null && Put(whichUnit, i, itemSlot);

    /// <summary>
    /// Lets the item go, the drop events firing with it still in its slot. It lies where the unit is, or 24 south of there
    /// when another item does; nothing for an item the unit doesn't carry (probes items and items-inventory).
    /// </summary>
    /// <remarks>Close: as the game's wherever measured (probe items; facts check 11-28, Orders-31); where it lies with more than one item in the way is not measured.</remarks>
    [Native(Level.Close)]
    public void UnitRemoveItem(unit? whichUnit, item? whichItem)
    {
        if (whichUnit is not null && Live(whichItem) is { } i && i.Holder == whichUnit) Take(whichUnit, i, announce: true);
    }

    /// <summary>Takes the item in the slot out, as UnitRemoveItem, and gives it; nil for an empty slot or one out of range.</summary>
    /// <remarks>Close: Modelled on the items probe; where it lies is as UnitRemoveItem's.</remarks>
    [Native(Level.Close)]
    public item? UnitRemoveItemFromSlot(unit? whichUnit, int itemSlot)
    {
        if (UnitItemInSlot(whichUnit, itemSlot) is not { } i) return null;
        Take(whichUnit!, i, announce: true);
        return i;
    }

    /// <summary>Moves the unit's item to the slot, swapping with what is there, with no event; false for an item it doesn't carry or a slot out of range (probe items).</summary>
    /// <remarks>Close: Modelled on the items probe.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemSlot(unit? whichUnit, item? whichItem, int slot)
    {
        if (whichUnit is null || Live(whichItem) is not { } i || i.Holder != whichUnit || slot < 0 || slot >= Size(whichUnit)) return false;
        var from = Array.IndexOf(whichUnit.Slots, i);
        if (from < 0) return false;
        (whichUnit.Slots[from], whichUnit.Slots[slot]) = (whichUnit.Slots[slot], i);
        return true;
    }

    /// <summary>
    /// Answers true for an item the unit carries and does nothing: the game walks the unit to the place and drops it
    /// there some time after (probe items), which is not modelled. Close.
    /// </summary>
    /// <remarks>Close: Answers without moving the unit or dropping the item: the game's walk and later drop are not modelled.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemPoint(unit? whichUnit, item? whichItem, float x, float y) => UnitHasItem(whichUnit, whichItem);

    /// <summary>As UnitDropItemPoint, to a widget.</summary>
    /// <remarks>Close: Only a pawn to a shop that buys the item does anything; the walk to a unit and the drop to it are not modelled.</remarks>
    [Native(Level.Close)]
    public bool UnitDropItemTarget(unit? whichUnit, item? whichItem, widget? target) =>
        UnitHasItem(whichUnit, whichItem) && target is not null && (target is unit shop && Pawns(shop, whichItem!) ? Pawn(whichUnit!, whichItem!, shop) : true);

    /// <summary>
    /// Uses a carried item: one charge less, the use event with it still in its slot, and an item out of charges that
    /// perishes dropped and gone after the step; a heal first (ItemBonuses), refused at full life or mana and for a dead unit.
    /// </summary>
    /// <remarks>Close: What an item does when used beyond a heal is not modelled here.</remarks>
    [Native(Level.Close)]
    public bool UnitUseItem(unit? whichUnit, item? whichItem)
    {
        if (whichUnit is null || Live(whichItem) is not { } i || i.Holder != whichUnit || whichUnit.Dead || !Heals(whichUnit, i)) return false;
        Heal(whichUnit, i);
        Spend(whichUnit, i, now: false);
        return true;
    }

    /// <summary>The item of a pickup, drop or use event; nil outside one.</summary>
    /// <remarks>Close: Modelled on the items probe's pickup, drop and use events; other events that name an item are not covered.</remarks>
    [Native(Level.Close)]
    public item? GetManipulatedItem() => ItemResponse()?.Item;

    /// <summary>The unit of a pickup, drop or use event; nil outside one.</summary>
    /// <remarks>Close: Modelled on the items probe's pickup, drop and use events; other events that name a unit are not covered.</remarks>
    [Native(Level.Close)]
    public unit? GetManipulatingUnit() => ItemResponse()?.Unit;

    Happening? ItemResponse() => Response(UnitDropItem, UnitPickupItem, UnitUseItem_, PlayerDropItem, PlayerPickupItem, PlayerUseItem);

    const string NoStacking = "Items don't stack here, as they didn't in the game (probe items: two potions stayed two; facts, Items: stacking was never seen), so no stack event fires and every read is outside one: nil and 0 (probe natives-test-run)";

    /// <summary>Nil: no stack event fires here.</summary>
    /// <remarks>Close: Items don't stack here, as they didn't in the game (probe items: two potions stayed two; facts, Items: stacking was never seen), so no stack event fires and every read is outside one: nil and 0 (probe natives-test-run).</remarks>
    [Native(Level.Close, Fact = TestRunProbe, Reason = NoStacking)]
    public item? BlzGetStackingItemSource() => null;

    /// <summary>Nil: no stack event fires here.</summary>
    /// <remarks>Close: Items don't stack here, as they didn't in the game (probe items: two potions stayed two; facts, Items: stacking was never seen), so no stack event fires and every read is outside one: nil and 0 (probe natives-test-run).</remarks>
    [Native(Level.Close, Fact = TestRunProbe, Reason = NoStacking)]
    public item? BlzGetStackingItemTarget() => null;

    /// <summary>0: no stack event fires here.</summary>
    /// <remarks>Close: Items don't stack here, as they didn't in the game (probe items: two potions stayed two; facts, Items: stacking was never seen), so no stack event fires and every read is outside one: nil and 0 (probe natives-test-run).</remarks>
    [Native(Level.Close, Fact = TestRunProbe, Reason = NoStacking)]
    public int BlzGetStackingItemTargetPreviousCharges() => 0;
}
