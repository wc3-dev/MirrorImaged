namespace MirrorImaged.Natives;

public partial class unit
{
    internal item? UsedItem; // the carried item whose ability its current cast is of, spent when the cast ends
}

// UnitUseItem (probes items-use, items-two-abilities and items-carried): the order of the item's slot (852008 and the slot) with no target, its
// ability's cast events, the use event and, for the last charge of an item that perishes, the drop event, all inside the call; the item does
// what it does at the effect. It ends the order the unit had (probe items-use-moving).
//
// UnitUseItemPoint and UnitUseItemTarget (probe items-use-at, facts, "Items, equipment and the camera"; D794): the order of the item's slot (852008 and the
// slot) is given as a point or target order and casts the ability the item put on its carrier, as a spell order casts it, at once for an ability without a
// casting time and a target in range; when the cast ends the use event fires and a charge is spent, as UnitUseItem's. The target native answers true when the
// order was given; the point one answers false, whether or not it gave one (all 20 of the game's calls did). Close: whether an ability takes a place, a unit or
// nothing isn't in the data and is read from its targets (a place when no friend or structure is named), and the game cast later on targets
// within range but off to the side (a place 18 degrees off, an enemy 45), where it is cast at once here. The hero most likely turns first: inferred, its facing wasn't read.
public sealed partial class GameNatives
{
    const string ItemUseFacts = "probe items-use-at (11-21, D794)";
    const int ItemOrder = 852008;
    static readonly int AbilityTargets = Code("atar");

    ability? _itemSpell;
    item? _itemToUse;

    // The tokens of the ability's targets
    HashSet<string> Targeted(ability a) => [.. (a.Type.Text(AbilityTargets, a.Level) ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    // What the ability of a carried item is aimed at: 0 nothing, 1 a place, 2 a unit
    int Aim(ability a)
    {
        var targets = Targeted(a);
        return targets.Count == 0 ? 0 : targets.Contains("friend") || targets.Contains("structure") ? 2 : 1;
    }

    // Whether the ability takes the unit as its target: its alignment when it names one, its kind (a structure or what moves)
    bool Takes(unit caster, ability a, unit target)
    {
        var targets = Targeted(a);
        string[] alignments = ["self", "friend", "enemy", "neutral"];
        var side = target == caster ? "self" : IsPlayerAlly(caster.Owner, target.Owner) ? "friend" : GetPlayerId(target.Owner) == GetPlayerNeutralPassive() ? "neutral" : "enemy";
        if (targets.Overlaps(alignments) && !targets.Contains(side)) return false;
        return targets.Contains(IsBuildingNow(target) ? "structure" : Flies(target) ? "air" : "ground");
    }

    // The ability using the item casts: Item Permanent Life Gain before a heal, whatever their order, as the heal of an item with both is never cast
    // (probe items-two-abilities), and for an item that is actively used without one, its first that takes no target
    ability? Used(unit u, item i)
    {
        var given = i.Given.Where(u.Abilities.Contains).ToList();
        return given.Find(a => GainsLife(a.Type)) ?? given.Find(a => Heals(a.Type) is not (0, 0)) ?? (Flag(i, ItemUsable) ? given.Find(a => Aim(a) == 0) : null);
    }

    // Uses the item without a target, which ends the order the unit had: it is idle after it, or takes its next queued order (probe items-use-moving: a hero
    // on its way stopped, its order 0; game-facts, 11-05: one on its way to cast dropped its Storm Bolt and stood idle). An action that gives the unit an order, kills it or takes the item away before the effect ends the use there,
    // with the end-cast event when the cast had begun; after the effect the charge is spent all the same
    void Use(unit u, item i, ability a, int order)
    {
        if (!TakeUp(u, order, 0, 0, null, 0)) return;
        var given = u.Given;
        bool Goes() => u.Given == given && !u.Dead && !i.Removed && i.Holder == u;
        void Over()
        {
            if (u.Given == given && !u.Dead && Finish(u)) Wake();
        }
        FireUnit(new(u, Order: order), UnitIssuedOrder, PlayerUnitIssuedOrder);
        if (!Goes())
        {
            Over();
            return;
        }
        var cast = new Happening(u, Skill: a.Type.Id, PointX: u.X, PointY: u.Y);
        FireUnit(cast, UnitSpellChannel, PlayerSpellChannel);
        if (Goes()) FireUnit(cast, UnitSpellCast, PlayerSpellCast);
        if (!Goes())
        {
            FireUnit(cast, UnitSpellEndCast, PlayerSpellEndCast);
            Over();
            return;
        }
        SetMana(u, u.Mana - BlzGetAbilityIntegerLevelField(a, Convert<abilityintegerlevelfield>(ManaCost), a.Level - 1));
        var cooldown = Field(a, Cooldown);
        (a.Cooldown, a.CooldownEnd) = (cooldown, Seconds + cooldown);
        FireUnit(cast, UnitSpellEffect, PlayerSpellEffect);
        var channel = u.Channel;
        if (!u.Dead) UseEffect(u, a);
        // A channelled spell keeps the order, and its own end fires the last events
        var channels = u.Channel is not null && u.Channel != channel;
        if (!channels)
        {
            if (u.Given == given) FireUnit(cast, UnitSpellFinish, PlayerSpellFinish);
            FireUnit(cast, UnitSpellEndCast, PlayerSpellEndCast);
        }
        if (!i.Removed && i.Holder == u) Spend(u, i, now: false);
        if (!channels) Over();
    }

    void UseEffect(unit u, ability a)
    {
        var (life, mana) = Heals(a.Type);
        if (GainsLife(a.Type)) Shift(u, Gives(a.Type, BonusLife), 0);
        else if (life == 0 && mana == 0) Effect(u, a, u.X, u.Y, null);
        if (life > 0) SetLife(u, Math.Min(u.Life + life, u.MaxLife));
        if (mana > 0) SetMana(u, u.Mana + mana);
    }

    /// <summary>
    /// Uses a carried item: inside the call the order of its slot (852008 and the slot), its ability's cast events, what it
    /// does at the effect, one charge less and the use event with it still in its slot, and for an item out of charges that
    /// perishes the drop event, with its life 0, the item gone after the step. Refused, with no event, for a dead unit, an
    /// item the unit doesn't carry, a unit whose inventory can't use items, and a heal at full life
    /// or mana (full both when it gives both). It ends the order the unit had, which is idle after it. Of an item's heal and permanent life gain only the gain is cast.
    /// </summary>
    /// <remarks>Close: measured in part (probes items-use, items-use-moving, items-two-abilities and items-carried). Of what items do, heals, the permanent life gain and the spells modelled are, an item without an ability to cast here only spends a charge and fires its use event, and its answer during a cooldown, under silence or without the mana (here it is used all the same) or for an inventory that can't use items (its data says so), whether it ends a cast or channel under way, and what an action inside its events changes are not measured.</remarks>
    [Native(Level.Close, Fact = "probes items-use, items-use-moving, items-two-abilities and items-carried", Reason = "Of what items do, heals, the permanent life gain and the spells modelled are, an item without an ability to cast here only spends a charge and fires its use event, and its answer during a cooldown, under silence or without the mana (here it is used all the same) or for an inventory that can't use items (its data says so), whether it ends a cast or channel under way, and what an action inside its events changes are not measured")]
    public bool UnitUseItem(unit? whichUnit, item? whichItem)
    {
        if (whichUnit is null || Live(whichItem) is not { } i || i.Holder != whichUnit || whichUnit.Dead || !UsesItems(whichUnit)) return false;
        var slot = Array.IndexOf(whichUnit.Slots, i);
        if (slot < 0 || Used(whichUnit, i) is not { } ability)
        {
            Spend(whichUnit, i, now: false);
            return true;
        }
        if (!Helps(whichUnit, ability.Type)) return false;
        if (Field(ability, CastTime) > 0) return UseItem(whichUnit, i, 0, 0, 0, null);
        Use(whichUnit, i, ability, ItemOrder + slot);
        return true;
    }

    bool UseItem(unit? whichUnit, item? whichItem, int aim, float x, float y, widget? target)
    {
        if (whichUnit is null || whichUnit.Dead || Live(whichItem) is not { } i || i.Holder != whichUnit) return false;
        var slot = Array.IndexOf(whichUnit.Slots, i);
        if (slot < 0 || i.Given.Find(a => Aim(a) == aim && (aim != 2 || target is unit t && Takes(whichUnit, a, t))) is not { } ability) return false;
        (_itemSpell, _itemToUse) = (ability, i);
        try { return Give(whichUnit, ItemOrder + slot, x, y, target, aim); }
        finally { (_itemSpell, _itemToUse) = (null, null); }
    }

    /// <summary>Gives the order of the item's slot at the point, casting its ability as a spell order does; always false.</summary>
    /// <remarks>Close: Always false, as in the game's 20 calls, but the order is given and the ability cast as the game did; whether an ability takes a place is read from its targets, not from the data, and a place within range but 18 degrees off to the side, where the game's cast came after the call, most likely after a turn (inferred), is cast at inside it here (probe differences).</remarks>
    [Native(Level.Close, Fact = ItemUseFacts, Reason = "Always false, as in the game's 20 calls, but the order is given and the ability cast as the game did; whether an ability takes a place is read from its targets, not from the data, and a place within range but 18 degrees off to the side, where the game's cast came after the call, most likely after a turn (inferred), is cast at inside it here (probe differences)")]
    public bool UnitUseItemPoint(unit? whichUnit, item? whichItem, float x, float y)
    {
        UseItem(whichUnit, whichItem, 1, x, y, null);
        return false;
    }

    /// <summary>Gives the order of the item's slot on the target, casting its ability as a spell order does; true when the order was given.</summary>
    /// <remarks>Close: True when the order of the slot is given, for a target the ability's alignment and kind take, false with no order for another (the hero itself, a footman for Town Portal); the game's cast on an enemy within range but 45 degrees off to the side came after the call, most likely after a turn (inferred), and Town Portal kept to its channel event for 1.5 s, for no known cause, where here they cast at once, and whether an ability takes a unit is read from its targets, not from the data.</remarks>
    [Native(Level.Close, Fact = ItemUseFacts, Reason = "True when the order of the slot is given, for a target the ability's alignment and kind take, false with no order for another (the hero itself, a footman for Town Portal); the game's cast on an enemy within range but 45 degrees off to the side came after the call, most likely after a turn (inferred), and Town Portal kept to its channel event for 1.5 s, for no known cause, where here they cast at once, and whether an ability takes a unit is read from its targets, not from the data")]
    public bool UnitUseItemTarget(unit? whichUnit, item? whichItem, widget? target) =>
        target is not null && UseItem(whichUnit, whichItem, 2, GetWidgetX(target), GetWidgetY(target), target);
}
