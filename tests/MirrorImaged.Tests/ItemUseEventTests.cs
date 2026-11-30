using MirrorImaged.Data;

namespace MirrorImaged.Tests;

/// <summary>
/// UnitUseItem's order, cast and item events, what each reads, items with two abilities, the refusals, and what tells an item's
/// ability from others, against the probes items-use, items-two-abilities, abilities-item and items-abilities, on maps with the
/// data the test gives.
/// </summary>
public sealed class ItemUseEventTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    static Dictionary<string, string> Values(string pairs) =>
        pairs.Split(';', StringSplitOptions.TrimEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    static Field Column(string column, string type, params string[] specific) => new(column, PerLevel.Column, -1, type, false, [.. specific.Select(Ids.Of)]);

    static Dictionary<string, string> Item(string own)
    {
        var values = Values("ihtp=75;ilev=1;isel=1;ipaw=1;iper=1;ipow=0;iprn=0;iusa=1;idro=1;idrp=0;ipri=100;iarm=Wood;isca=1;ifil=Models/chest.mdl;icid=AIxx;icla=Purchasable;iuse=1");
        foreach (var (key, value) in Values(own)) values[key] = value;
        return values;
    }

    static StandardData Standard()
    {
        var data = new StandardData();
        foreach (var (id, field) in new (string, Field)[]
        {
            ("alev", new("levels", PerLevel.None, -1, "int")), ("code", new("code", PerLevel.None, -1)), ("aord", new("Order", PerLevel.None, -1, "string")),
            ("aite", new("item", PerLevel.None, -1, "bool")), ("aher", new("hero", PerLevel.None, -1, "bool")),
            ("acas", Column("Cast", "unreal")), ("aran", Column("Rng", "unreal")), ("acdn", Column("Cool", "unreal")), ("amcs", Column("Cost", "int")), ("atar", Column("targs", "string")),
            ("Ihpg", Column("DataA", "int", "AIhe")), ("Ihps", Column("DataA", "int", "AIre")), ("Imps", Column("DataB", "int", "AIre")), ("Ilif", Column("DataA", "int", "AImi", "AIml")),
            ("inv1", Column("DataA", "int", "AInv")), ("inv3", Column("DataC", "bool", "AInv")),
        })
            data.Add(ObjectKind.Ability, id, field);
        data
            .Add(ObjectKind.Ability, "AInv", Values("code=AInv;alev=1;inv1:1=6;inv3:1=1"))
            .Add(ObjectKind.Ability, "Apck", Values("code=AInv;alev=1;inv1:1=2;inv3:1=0"))
            .Add(ObjectKind.Ability, "AIat", Values("code=AIat;alev=1;aite=1"))
            .Add(ObjectKind.Ability, "AItc", Values("code=AIat;alev=1;aite=1"))
            .Add(ObjectKind.Ability, "AIh1", Values("code=AIhe;alev=1;aite=1;acas:1=0;acdn:1=20;amcs:1=0;Ihpg:1=250"))
            .Add(ObjectKind.Ability, "AIre", Values("code=AIre;alev=1;aite=1;acas:1=0;acdn:1=0;amcs:1=0;Ihps:1=500;Imps:1=200"))
            .Add(ObjectKind.Ability, "AImh", Values("code=AImi;alev=1;aite=1;acas:1=0;acdn:1=0;amcs:1=0;Ilif:1=100"))
            .Add(ObjectKind.Item, "phea", Item("unam=Potion of Healing;iabi=AIh1"))
            .Add(ObjectKind.Item, "pch3", Item("unam=Three Potions;iuse=3;iabi=AIh1"))
            .Add(ObjectKind.Item, "both", Item("unam=Heal and Gain;iabi=AIre,AImh"))
            .Add(ObjectKind.Item, "htob", Item("unam=Gain and Heal;iabi=AImh,AIre"))
            .Add(ObjectKind.Item, "heal", Item("unam=Heal;iabi=AIre"))
            .Add(ObjectKind.Item, "ratc", Item("unam=Claws of Attack;icla=Permanent;iuse=0;iusa=0;iper=0;iabi=AItc"))
            .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=31;uabi=Apck"))
            .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;uhpm=100;umpm=0;umpi=0;ustr=22;uagi=13;uint=17;umvs=270;umvt=foot;uaen=0;ucol=32;uabi=AInv"));
        foreach (var (key, value) in Values("StrHitPointBonus=25;IntManaBonus=15"))
            data.Constants[key] = value;
        return data;
    }

    // h is a Paladin of 650 life and 255 mana at 300 and 100; watch() prints each order, cast and item event of a unit with what inside() reads, and runs act()
    List<string> Run(string main, double seconds = 0)
    {
        using var simulation = Simulation.Load(_maps.Build($$"""
            local inside, act = function(u, i) return "" end, function(u, name) end
            local function state(u)
                return string.format("%.0f/%d %.0f/%d", GetWidgetLife(u), BlzGetUnitMaxHP(u), GetUnitState(u, UNIT_STATE_MANA), BlzGetUnitMaxMana(u))
            end
            local function watch(u)
                for _, e in ipairs({
                    { "order", EVENT_UNIT_ISSUED_ORDER }, { "point", EVENT_UNIT_ISSUED_POINT_ORDER }, { "channel", EVENT_UNIT_SPELL_CHANNEL }, { "cast", EVENT_UNIT_SPELL_CAST },
                    { "effect", EVENT_UNIT_SPELL_EFFECT }, { "finish", EVENT_UNIT_SPELL_FINISH }, { "end", EVENT_UNIT_SPELL_ENDCAST },
                    { "use", EVENT_UNIT_USE_ITEM }, { "drop", EVENT_UNIT_DROP_ITEM } }) do
                    local t = CreateTrigger()
                    TriggerRegisterUnitEvent(t, u, e[2])
                    TriggerAddAction(t, function()
                        print(e[1], inside(u, GetManipulatedItem()))
                        act(u, e[1])
                    end)
                end
            end
            function config() end
            function main()
                local h = CreateUnit(Player(0), FourCC("Hpal"), 0, 0, 0)
                SetWidgetLife(h, 300)
                SetUnitState(h, UNIT_STATE_MANA, 100)
                local function add(i) return UnitAddItemById(h, FourCC(i)) end
            {{main}}
            end
            """), "", data: Standard());
        if (seconds > 0) simulation.Advance(TimeSpan.FromSeconds(seconds));
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..].Replace('\t', ' ').TrimEnd())];
    }

    // The order of the slot reads as the current one in every event and not after. The heal comes at the effect, and the drop event reads the item with no life
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void A_potions_use_fires_its_order_its_cast_its_use_and_its_drop_inside_the_call(int slot)
    {
        var lines = Run($$"""
            for _ = 1, {{slot}} do add("ratc") end
            local p = add("phea")
            watch(h)
            inside = function(u, i)
                return GetUnitCurrentOrder(u) - 852008, GetWidgetLife(u), GetSpellAbilityId() == FourCC("AIh1"), i and GetItemCharges(i), i and GetWidgetLife(i), UnitHasItem(u, p)
            end
            print(UnitUseItem(h, p), GetUnitCurrentOrder(h), GetWidgetLife(h), UnitHasItem(h, p))
            TimerStart(CreateTimer(), 0.5, false, function() print(GetItemTypeId(p)) end)
            """, 1);

        Assert.Equal([
            $"order {slot} 300.0 false nil nil true", $"channel {slot} 300.0 true nil nil true", $"cast {slot} 300.0 true nil nil true", $"effect {slot} 300.0 true nil nil true",
            $"finish {slot} 550.0 true nil nil true", $"end {slot} 550.0 true nil nil true", $"use {slot} 550.0 false 0 75.0 true", $"drop {slot} 550.0 false 0 0.0 true",
            "true 0 550.0 false", "0",
        ], lines);
    }

    // Of a heal and a permanent life gain only the gain is cast, whatever their order and the life; its life isn't there while the item is carried
    [Theory]
    [InlineData("both", 300, "400/750")]
    [InlineData("htob", 300, "400/750")]
    [InlineData("both", 650, "750/750")]
    public void An_item_with_a_heal_and_a_life_gain_casts_only_the_gain(string item, int life, string after)
    {
        var lines = Run($$"""
            SetWidgetLife(h, {{life}})
            local i = add("{{item}}")
            print(state(h))
            watch(h)
            inside = function(u) return GetSpellAbilityId() == FourCC("AImh") end
            act = function(u, name) if name == "finish" then print(state(h)) end end
            print(UnitUseItem(h, i), state(h), GetItemCharges(i))
            """);

        Assert.Equal([
            $"{life}/650 100/255", "order false", "channel true", "cast true", "effect true", "finish true", $"{after} 100/255", "end true", "use false", "drop false",
            $"true {after} 100/255 0",
        ], lines);
    }

    // A heal of life and mana is refused at full both, with no event and its charge kept, and used when either is missing; a heal of life alone needs life missing
    [Theory]
    [InlineData("heal", 650, 255, "false 650/650 255/255 1")]
    [InlineData("heal", 650, 100, "true 650/650 255/255 0")]
    [InlineData("heal", 100, 255, "true 600/650 255/255 0")]
    [InlineData("phea", 650, 100, "false 650/650 100/255 1")]
    public void A_heal_is_refused_when_there_is_nothing_to_heal(string item, int life, int mana, string after)
    {
        var lines = Run($$"""
            SetWidgetLife(h, {{life}})
            SetUnitState(h, UNIT_STATE_MANA, {{mana}})
            local i = add("{{item}}")
            watch(h)
            print(UnitUseItem(h, i), state(h), GetItemCharges(i))
            """);

        Assert.Equal(after, lines[^1]);
        Assert.Equal(after.StartsWith("true", StringComparison.Ordinal) ? 9 : 1, lines.Count);
    }

    // An item another unit has, one on the ground, a dead unit's and a Backpack inventory's, which can't use items
    [Fact]
    public void An_item_the_unit_cant_use_is_refused_with_no_event()
    {
        var lines = Run("""
            local f = CreateUnit(Player(0), FourCC("hfoo"), 500, 0, 0)
            SetWidgetLife(f, 100)
            local packed = UnitAddItemById(f, FourCC("phea"))
            local mine = add("phea")
            watch(h) watch(f)
            print(UnitHasItem(f, packed), UnitUseItem(f, packed), UnitUseItem(h, packed), UnitUseItem(h, CreateItem(FourCC("phea"), 0, 0)), UnitUseItem(nil, mine), UnitUseItem(h, nil))
            KillUnit(h)
            print(UnitUseItem(h, mine), GetItemCharges(mine), GetItemCharges(packed), GetWidgetLife(f))
            """);

        Assert.Equal(["true false false false false false", "false 1 1 100.0"], lines);
    }

    // The ability's cooldown starts at the effect, but whether the game refuses a use during it isn't measured, so it doesn't here
    [Fact]
    public void A_use_starts_the_abilitys_cooldown_and_isnt_refused_during_it()
    {
        var lines = Run("""
            SetWidgetLife(h, 1)
            local i = add("pch3")
            print(UnitUseItem(h, i), BlzGetUnitAbilityCooldownRemaining(h, FourCC("AIh1")) > 19)
            print(UnitUseItem(h, i), GetItemCharges(i), GetWidgetLife(h))
            """);

        Assert.Equal(["true true", "true 1 501.0"], lines);
    }

    // probe items-use-moving: a use ends the order the unit had, so a hero on its way stops where it is, its order 0; a queued order comes next
    [Theory]
    [InlineData("", "true 0", "true 0")]
    [InlineData("BlzQueuePointOrderById(h, OrderId('move'), 0, 500)", "true 851986", "false 0")]
    public void A_use_ends_the_order_the_unit_had(string queue, string after, string later)
    {
        var lines = Run($$"""
            local i = add("phea")
            IssuePointOrder(h, "move", 1000, 0)
            {{queue}}
            TimerStart(CreateTimer(), 1, false, function()
                local x = GetUnitX(h)
                print(x > 200)
                print(UnitUseItem(h, i), GetUnitCurrentOrder(h))
                TimerStart(CreateTimer(), 4, false, function() print(GetUnitX(h) == x, GetUnitCurrentOrder(h)) end)
            end)
            """, 6);

        Assert.Equal(["true", after, later], lines);
    }

    // An order given before the effect ends the use there, its charge kept, and is the unit's order; one given later leaves the charge spent
    [Theory]
    [InlineData("order", "order point", 1)]
    [InlineData("channel", "order channel point end", 1)]
    [InlineData("cast", "order channel cast point end", 1)]
    [InlineData("effect", "order channel cast effect point end use drop", 0)]
    [InlineData("use", "order channel cast effect finish end use point drop", 0)]
    public void An_order_given_inside_a_uses_events_is_the_units(string when, string events, int charges)
    {
        var lines = Run($$"""
            local i = add("phea")
            watch(h)
            act = function(u, name) if name == "{{when}}" then IssuePointOrder(u, "move", 500, 0) end end
            print(UnitUseItem(h, i), GetItemCharges(i), GetUnitCurrentOrder(h) == OrderId("move"), GetWidgetLife(h))
            """);

        Assert.Equal(events, string.Join(' ', lines.SkipLast(1)));
        Assert.Equal($"true {charges} true {(charges == 1 ? "300.0" : "550.0")}", lines[^1]);
    }

    // An action that takes the item away before the effect ends the use; one that removes it at the use event leaves nothing to drop
    [Theory]
    [InlineData("cast", "order channel cast drop end", "300.0")]
    [InlineData("use", "order channel cast effect finish end use drop", "550.0")]
    public void An_item_removed_inside_a_uses_events_is_dropped_once(string when, string events, string life)
    {
        var lines = Run($$"""
            local i = add("phea")
            watch(h)
            act = function(u, name) if name == "{{when}}" then RemoveItem(i) end end
            print(UnitUseItem(h, i), GetItemTypeId(i), GetUnitCurrentOrder(h), GetWidgetLife(h))
            """);

        Assert.Equal(events, string.Join(' ', lines.SkipLast(1)));
        Assert.Equal($"true 0 0 {life}", lines[^1]);
    }

    // An ability is an item's while an item its unit carries gives it, and then isn't found by its code
    [Fact]
    public void An_ability_a_carried_item_gives_reads_as_an_items_and_not_by_its_code()
    {
        var lines = Run("""
            local f = CreateUnit(Player(0), FourCC("hfoo"), 500, 0, 0)
            local function read(u)
                local a = BlzGetUnitAbility(u, FourCC("AItc"))
                return a and BlzGetAbilityBooleanField(a, ABILITY_BF_ITEM_ABILITY), GetUnitAbilityLevel(u, FourCC("AItc")), GetUnitAbilityLevel(u, FourCC("AIat"))
            end
            local i = add("ratc")
            print(read(h))
            UnitAddAbility(f, FourCC("AItc"))
            print((read(f)), GetUnitAbilityLevel(f, FourCC("AInv")))
            print(UnitRemoveAbility(h, FourCC("AItc")), UnitHasItem(h, i), read(h))
            UnitRemoveItem(h, i)
            print(read(h))
            UnitAddItem(h, i)
            print(read(h))
            """);

        Assert.Equal(["true 1 0", "false 1", "true true nil 0 0", "nil 0 0", "true 1 0"], lines);
    }

    // BlzItemAddAbility answers true for an ability the item's list lacks, each time, and adds nothing; BlzItemRemoveAbility answers true for one on it
    [Fact]
    public void Adding_and_removing_an_items_abilities_answer_by_its_own_list()
    {
        var lines = Run("""
            local i = CreateItem(FourCC("phea"), 0, 0)
            local own, other = FourCC("AIh1"), FourCC("AIat")
            print(BlzItemAddAbility(i, other), BlzItemAddAbility(i, other), BlzGetItemAbility(i, other), BlzItemRemoveAbility(i, other))
            print(BlzItemAddAbility(i, own), BlzItemAddAbility(i, FourCC("zzzz")), BlzItemAddAbility(nil, other))
            print(BlzItemRemoveAbility(i, own), BlzItemRemoveAbility(nil, own))
            """);

        Assert.Equal(["true true nil false", "false false false", "true false"], lines);
    }
}
