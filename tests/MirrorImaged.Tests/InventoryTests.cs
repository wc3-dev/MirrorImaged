using MirrorImaged.Data;

namespace MirrorImaged.Tests;

/// <summary>
/// The slots an item takes, where it lies, who has an inventory, and the drops of removed items and of dead and removed units, against
/// the probes items-inventory, items-to-slot, items-places, items-drops and items-removed, on maps with the data the test gives.
/// </summary>
public sealed class InventoryTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    static Dictionary<string, string> Values(string pairs) =>
        pairs.Split(';', StringSplitOptions.TrimEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    static Dictionary<string, string> Item(string own)
    {
        var values = Values("ihtp=75;ilev=1;isel=1;ipaw=1;iper=0;ipow=0;iprn=0;iusa=0;idro=1;idrp=0;ipri=100;iarm=Wood;isca=1;ifil=Models/chest.mdl;icid=AIxx;icla=Permanent;iuse=0");
        foreach (var (key, value) in Values(own)) values[key] = value;
        return values;
    }

    static StandardData Standard()
    {
        var data = new StandardData()
            .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=31;uabi=Adef,Aihn"))
            .Add(ObjectKind.Unit, "nfor", Values("unam=Forest Troll;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=31"))
            .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;uhpm=650;umvs=270;umvt=foot;uaen=0;ucol=31;uabi=AInv"))
            .Add(ObjectKind.Unit, "Hsml", Values("unam=Small Pack;uhpm=650;umvs=270;umvt=foot;uaen=0;ucol=31;uabi=Asml"))
            .Add(ObjectKind.Unit, "Hold", Values("unam=No Data;uhpm=650;umvs=270;umvt=foot;uaen=0;ucol=31"))
            .Add(ObjectKind.Upgrade, "Rhpm", Values("glvl=1"))
            .Add(ObjectKind.Ability, "Adef", Values("alev=1;code=Adef"))
            .Add(ObjectKind.Ability, "AInv", Values("alev=1;code=AInv;inv1:1=6;inv2:1=0;inv3:1=1"))
            .Add(ObjectKind.Ability, "Asml", Values("alev=1;code=AInv;inv1:1=2;inv2:1=0;inv3:1=1"))
            .Add(ObjectKind.Ability, "Aihn", Values("alev=1;code=AInv;areq=Rhpm;inv1:1=2;inv2:1=1;inv3:1=0"))
            .Add(ObjectKind.Ability, "AIat", Values("alev=1;code=AIat"))
            .Add(ObjectKind.Item, "ratc", Item("unam=Claws of Attack;iabi=AIat"))
            .Add(ObjectKind.Item, "rag1", Item("unam=Slippers of Agility"))
            .Add(ObjectKind.Item, "rin1", Item("unam=Mantle of Intelligence"))
            .Add(ObjectKind.Item, "phea", Item("unam=Potion of Healing;icla=Purchasable;iuse=1;iper=1;iusa=1"));
        foreach (var (id, field) in new (string, Field)[]
        {
            ("alev", new("levels", PerLevel.None, -1, "int")), ("code", new("code", PerLevel.None, -1)), ("areq", new("Requires", PerLevel.None, -1, "techList")),
            ("inv1", new("DataA", PerLevel.Column, -1, "int")), ("inv2", new("DataB", PerLevel.Column, -1, "bool")), ("inv3", new("DataC", PerLevel.Column, -1, "bool")),
        })
            data.Add(ObjectKind.Ability, id, field);
        return data;
    }

    List<string> Run(string main, double seconds = 0)
    {
        using var simulation = Simulation.Load(_maps.Build($$"""
            local function id(i)
                local n = GetItemTypeId(i)
                return n == 0 and "0" or string.char(n >> 24 & 255, n >> 16 & 255, n >> 8 & 255, n & 255)
            end
            local function slots(u)
                local s = {}
                for i = 0, UnitInventorySize(u) - 1 do s[#s + 1] = id(UnitItemInSlot(u, i)) end
                return table.concat(s, ",")
            end
            local function ground(x, y)
                local n = 0
                EnumItemsInRect(Rect(x - 100, y - 100, x + 100, y + 100), nil, function() n = n + 1 end)
                return n
            end
            local function make(uid, x, y, p) return CreateUnit(p or Player(0), FourCC(uid), x or 0, y or 0, 0) end
            local function add(u, i) return UnitAddItemById(u, FourCC(i)) end
            -- What the item events call, after a line with the event's name, the item and what the test reads inside
            local inside, act = function(u, i) return "" end, function(u, i, name) end
            local function watch()
                for name, e in pairs({ pick = EVENT_PLAYER_UNIT_PICKUP_ITEM, drop = EVENT_PLAYER_UNIT_DROP_ITEM, death = EVENT_PLAYER_UNIT_DEATH, order = EVENT_PLAYER_UNIT_ISSUED_ORDER }) do
                    local one = CreateTrigger()
                    TriggerRegisterPlayerUnitEvent(one, Player(0), e, nil)
                    TriggerAddAction(one, function()
                        local u, i = GetTriggerUnit(), GetManipulatedItem()
                        if i then print(name, id(i), inside(u, i)) act(u, i, name) else print(name) end
                    end)
                end
            end
            function config() end
            function main()
            {{main}}
            end
            """), "", data: Standard());
        if (seconds > 0) simulation.Advance(TimeSpan.FromSeconds(seconds));
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..].Replace('\t', ' ').TrimEnd())];
    }

    // Given again what it has, the hero keeps the slot, with the drop and pick-up events; the slot freed first is filled first
    [Fact]
    public void An_item_given_again_keeps_its_slot_and_a_freed_slot_fills_first()
    {
        var lines = Run("""
            local h = make("Hpal")
            local first, second = add(h, "ratc"), add(h, "rag1")
            add(h, "rin1")
            watch()
            inside = function(u, i) return slots(u) end
            print(UnitAddItem(h, second), slots(h))
            UnitRemoveItem(h, first)
            add(h, "phea")
            print(slots(h))
            """);

        Assert.Equal([
            "drop rag1 ratc,rag1,rin1,0,0,0", "pick rag1 ratc,rag1,rin1,0,0,0", "true ratc,rag1,rin1,0,0,0",
            "drop ratc ratc,rag1,rin1,0,0,0", "pick phea phea,rag1,rin1,0,0,0", "phea,rag1,rin1,0,0,0",
        ], lines);
    }

    // An item reads where it lay before it was picked up, wherever its carrier goes; taken out it lies on the carrier, or in the cell to the south when another
    // item lies in the carrier's
    [Fact]
    public void A_carried_item_reads_where_it_lay_and_lands_on_its_carrier_or_beside_the_item_there()
    {
        var lines = Run("""
            local h = make("Hpal", 100, 100)
            local a = CreateItem(FourCC("ratc"), 1000, -600)
            local b = add(h, "rag1")
            UnitAddItem(h, a)
            SetUnitX(h, 300) SetUnitY(h, 400)
            watch()
            inside = function(u, i) return GetItemX(i), GetItemY(i) end
            print(GetItemX(a), GetItemY(a), GetItemX(b), GetItemY(b), GetWidgetX(a))
            UnitRemoveItem(h, a)
            print(GetItemX(a), GetItemY(a))
            UnitRemoveItemFromSlot(h, 0)
            print(GetItemX(b), GetItemY(b))
            """);

        Assert.Equal(["1000.0 -600.0 100.0 100.0 1000.0", "drop ratc 1000.0 -600.0", "300.0 400.0", "drop rag1 100.0 100.0", "304.0 368.0"], lines);
    }

    // probe items-landing: six items let go at one place, the first there, the next ones in the middles of the cells of 32 round it, from the one to the
    // south round by the east. The seventh to the ninth go on round the ring and the tenth begins the next, as the model has it
    [Fact]
    public void Items_let_go_at_one_place_lie_in_the_cells_round_it()
    {
        var lines = Run("""
            local h = make("Hpal", 500, 1000)
            local s = {}
            for k = 1, 10 do
                local i = add(h, "ratc")
                UnitRemoveItem(h, i)
                s[k] = string.format("%d,%d", GetItemX(i) - 500, GetItemY(i) - 1000)
            end
            print(table.concat(s, " "))
            """);

        Assert.Equal(["0,0 -4,-24 28,-24 28,8 28,40 -4,40 -36,40 -36,8 -36,-24 -4,-56"], lines);
    }

    // Another unit's item: the old holder's drop event with the item still in its slot, then the pick-up; it reads where it did before, also when the old
    // holder has gone elsewhere (probe items-walks). Refused, it stays, with no event
    [Fact]
    public void An_item_of_another_unit_reads_where_it_did_and_stays_when_it_is_refused()
    {
        var lines = Run("""
            local a, b, full, foot = make("Hpal", -500, 0), make("Hpal", 0, 0), make("Hpal", 500, 0), make("hfoo", 1000, 0)
            for _ = 1, 6 do add(full, "rin1") end
            local i = add(a, "ratc")
            SetUnitX(a, -300)
            watch()
            inside = function(u, i) return u == a and "a" or "b", UnitHasItem(a, i), UnitHasItem(b, i) end
            print(UnitAddItem(b, i), GetItemX(i), GetItemY(i))
            print(UnitAddItem(full, i), UnitAddItem(foot, i), slots(b))
            """);

        Assert.Equal(["drop ratc a true false", "pick ratc b false true", "true -500.0 0.0", "false false ratc,0,0,0,0,0"], lines);
    }

    // The item is made and lies on the ground when it can't go in the slot
    [Fact]
    public void An_item_made_for_a_slot_it_cant_go_in_lies_on_the_ground()
    {
        var lines = Run("""
            local h = make("Hpal")
            add(h, "ratc")
            watch()
            for _, slot in ipairs({ 6, -1, 0 }) do print(UnitAddItemToSlotById(h, FourCC("phea"), slot), ground(0, 0)) end
            print(UnitAddItemToSlotById(h, FourCC("zzzz"), 1), ground(0, 0))
            print(UnitAddItemToSlotById(h, FourCC("rin1"), 4), slots(h), ground(0, 0))
            """);

        Assert.Equal(["false 1", "false 2", "false 3", "false 3", "pick rin1", "true ratc,0,0,0,rin1,0 3"], lines);
    }

    // A footman's inventory (Aihn) counts once its owner has Backpack, also for one made before; what it holds doesn't work for it. A hero's is its ability's
    // size, and six without one
    [Fact]
    public void The_inventory_is_its_abilitys_once_its_owner_has_what_it_requires()
    {
        var lines = Run("""
            local f, other = make("hfoo"), make("hfoo", 500, 0, Player(1))
            local i = CreateItem(FourCC("ratc"), 0, 0)
            print(UnitInventorySize(f), UnitAddItem(f, i), UnitItemInSlot(f, 0))
            SetPlayerTechResearched(Player(0), FourCC("Rhpm"), 1)
            print(UnitInventorySize(f), UnitAddItem(f, i), UnitInventorySize(other), GetUnitAbilityLevel(f, FourCC("AIat")))
            print(add(f, "rag1") ~= nil, add(f, "rin1"), slots(f), UnitItemInSlot(f, 2))
            local t = make("nfor", 1000)
            print(UnitInventorySize(t), UnitAddAbility(t, FourCC("AInv")), UnitInventorySize(t))
            print(UnitInventorySize(make("Hpal", 1500)), UnitInventorySize(make("Hsml", -500)), UnitInventorySize(make("Hold", -1000)))
            """);

        Assert.Equal(["0 false nil", "2 true 0 0", "true nil ratc,rag1 nil", "0 true 6", "6 2 6"], lines);
    }

    // A killed unit whose inventory drops on death lets its items go, the last slot first, before its undefend and death: in the event the unit is dead and
    // the item out of its slot, but owned and where it lay before. By the death event they are on the ground
    [Fact]
    public void A_killed_unit_with_backpack_drops_its_items_before_its_death_event()
    {
        var lines = Run("""
            SetPlayerTechResearched(Player(0), FourCC("Rhpm"), 1)
            local f = make("hfoo")
            local a, b = add(f, "ratc"), add(f, "phea")
            SetUnitX(f, 200)
            watch()
            inside = function(u, i)
                return UnitAlive(u), GetWidgetLife(u), UnitHasItem(u, i), IsItemOwned(i), IsItemVisible(i), GetItemX(i), slots(u)
            end
            KillUnit(f)
            print(UnitHasItem(f, a), IsItemOwned(a), IsItemVisible(a), GetItemX(a), GetItemX(b), ground(200, 0))
            """);

        Assert.Equal([
            "drop phea false 0.0 false true false 0.0 ratc,0", "drop ratc false 0.0 false true false 0.0 0,0", "order", "death",
            "false false true 208.0 200.0 2",
        ], lines);
    }

    // A hero and a unit given AInv keep theirs, with no event but the death's
    [Theory]
    [InlineData("Hpal")]
    [InlineData("nfor")]
    public void A_killed_unit_whose_inventory_doesnt_drop_keeps_its_items(string unit)
    {
        var lines = Run($"""
            local u = make("{unit}")
            UnitAddAbility(u, FourCC("AInv"))
            local i = add(u, "ratc")
            watch()
            KillUnit(u)
            print(UnitHasItem(u, i), IsItemOwned(i))
            """);

        Assert.Equal(["death", "true true"], lines);
    }

    // A removed unit's drops come after the call, in its step, with the unit dead and its type still read; the items are gone with it
    [Fact]
    public void A_removed_unit_drops_its_items_after_the_call_and_they_are_gone_with_it()
    {
        var lines = Run("""
            local h = make("Hpal")
            local a, b = add(h, "ratc"), add(h, "rag1")
            watch()
            inside = function(u, i) return GetUnitTypeId(u) == FourCC("Hpal"), UnitAlive(u), GetWidgetLife(u), UnitHasItem(u, i), IsItemOwned(i) end
            RemoveUnit(h)
            print("returned", UnitHasItem(h, a))
            TimerStart(CreateTimer(), 0.5, false, function() print(GetUnitTypeId(h), id(a), id(b), ground(0, 0)) end)
            """, 1);

        Assert.Equal(["returned true", "drop rag1 true false 0.0 false true", "drop ratc true false 0.0 false true", "0 0 0 0"], lines);
    }

    // RemoveItem of a carried item fires its drop inside the call, with the item still in its slot
    [Fact]
    public void A_removed_item_fires_its_drop_inside_the_call()
    {
        var lines = Run("""
            local h = make("Hpal")
            local i, ground = add(h, "ratc"), CreateItem(FourCC("phea"), 0, 0)
            watch()
            inside = function(u, i) return UnitHasItem(u, i), slots(u) end
            RemoveItem(ground)
            RemoveItem(i)
            print(id(i), slots(h), UnitHasItem(h, i))
            """);

        Assert.Equal(["drop ratc true ratc,0,0,0,0,0", "0 0,0,0,0,0,0 false"], lines);
    }

    // What an action inside the drop event does with the item holds: no second drop event comes, and the call it fires in leaves the item as it is then
    [Theory]
    [InlineData("RemoveItem(i)", "UnitRemoveItem(h, i)", "0 0")]
    [InlineData("RemoveItem(i)", "RemoveItem(i)", "0 0")]
    [InlineData("RemoveItem(i)", "print(UnitAddItem(other, i))", "0 0")]
    [InlineData("RemoveItem(i)", "print(UnitAddItem(h, i))", "0 0")]
    [InlineData("UnitRemoveItem(u, i)", "RemoveItem(i)", "0 0")]
    [InlineData("UnitAddItem(other, i)", "UnitRemoveItem(h, i)", "0 ratc")]
    [InlineData("UnitAddItem(other, i)", "RemoveItem(i)", "0 0")]
    public void An_action_inside_the_drop_event_decides_what_becomes_of_the_item(string action, string call, string after)
    {
        var lines = Run($$"""
            local h, other = make("Hpal"), make("Hpal", 500)
            local i = add(h, "ratc")
            watch()
            act = function(u, i, name) if name == "drop" then {{action}} end end
            {{call}}
            print(id(UnitItemInSlot(h, 0)) .. " " .. id(UnitItemInSlot(other, 0)))
            """);

        Assert.Equal(1, lines.Count(line => line == "drop ratc"));
        Assert.DoesNotContain("true", lines);
        Assert.Equal(after, lines[^1]);
    }

    // A smart order on an item picks it up from within 150 and the unit's collision size, without moving, and from farther after the walk (probe items-walks: from
    // 179 away); the owner stays and the order ends
    [Theory]
    [InlineData(100, "0.0")]
    [InlineData(600, null)]
    public void A_smart_order_on_an_item_walks_near_it_and_picks_it_up(int away, string? at)
    {
        var lines = Run($$"""
            local h = make("Hpal")
            local i = CreateItem(FourCC("ratc"), {{away}}, 0)
            watch()
            print(IssueTargetOrder(h, "smart", i), slots(h))
            TimerStart(CreateTimer(), 4, false, function()
                print(slots(h), GetItemX(i), GetPlayerId(GetItemPlayer(i)), GetUnitCurrentOrder(h))
                print(GetUnitX(h))
                SetItemPlayer(i, Player(2), true)
                print(GetPlayerId(GetItemPlayer(i)), slots(h))
            end)
            """, 5);

        Assert.Equal(["true 0,0,0,0,0,0", "pick ratc", $"ratc,0,0,0,0,0 {away}.0 27 0"], lines.Take(3));
        if (at is not null) Assert.Equal(at, lines[3]);
        else Assert.InRange(float.Parse(lines[3], System.Globalization.CultureInfo.InvariantCulture), away - 181, away - 172);
        Assert.Equal("2 ratc,0,0,0,0,0", lines[4]);
    }

    // Sent to drop an item at a place, the unit has it when the call returns, walks to within 100 and drops it there, with no order event. Another order ends it
    [Theory]
    [InlineData(50, "", "0.0 50.0 0.0 false")]
    [InlineData(600, "", "walked 600.0 0.0 false")]
    [InlineData(600, "IssueImmediateOrder(h, 'stop')", "0.0 0.0 0.0 true")]
    [InlineData(600, "IssuePointOrder(h, 'move', 0, 0)", "0.0 0.0 0.0 true")]
    public void An_item_dropped_at_a_place_is_dropped_there_after_the_walk(int away, string then, string after)
    {
        var lines = Run($$"""
            local h = make("Hpal")
            local i = add(h, "ratc")
            watch()
            inside = function(u, i) return UnitHasItem(u, i) end
            print(UnitDropItemPoint(h, i, {{away}}, 0), UnitHasItem(h, i), GetUnitCurrentOrder(h) == 852001)
            {{then}}
            TimerStart(CreateTimer(), 4, false, function()
                local x = GetUnitX(h)
                print(x > {{away}} - 100 and x < {{away}} and x > 100 and "walked" or x, GetItemX(i), GetItemY(i), UnitHasItem(h, i))
                print(GetUnitCurrentOrder(h))
            end)
            """, 5);

        Assert.Equal("true true true", lines[0]);
        Assert.Equal(then.Length == 0 ? ["drop ratc true"] : then.Contains("stop") ? ["order"] : Array.Empty<string>(), lines.Skip(1).SkipLast(2));
        Assert.Equal([after, "0"], lines.TakeLast(2));
    }

    // Another hero has it after the walk, with both events, and one with no room leaves it with the first. Beside a unit with no inventory it is dropped where that
    // unit stands (probe items-walks); an item's place is a place, and the unit itself is nothing
    [Theory]
    [InlineData("other", "drop ratc|pick ratc", "false true")]
    [InlineData("full", "", "true false")]
    [InlineData("foot", "drop ratc", "false false")]
    [InlineData("h", "", "true false")]
    [InlineData("lying", "drop ratc", "false false")]
    public void An_item_dropped_on_a_target_is_given_to_it_after_the_walk(string target, string events, string after)
    {
        var lines = Run($$"""
            local h, other, full, foot, lying = make("Hpal"), make("Hpal", 600), make("Hpal", 0, 600), make("hfoo", -600), CreateItem(FourCC("phea"), 0, -600)
            for _ = 1, 6 do add(full, "rin1") end
            local i = add(h, "ratc")
            watch()
            print(UnitDropItemTarget(h, i, {{target}}), UnitHasItem(h, i))
            TimerStart(CreateTimer(), 4, false, function()
                if {{target}} == foot and (GetItemX(i) ~= GetUnitX(foot) or GetItemY(i) ~= GetUnitY(foot)) then print("not at the footman's place") end
                print(UnitHasItem(h, i), UnitHasItem(other, i))
                print(GetUnitCurrentOrder(h))
            end)
            """, 5);

        Assert.Equal("true true", lines[0]);
        Assert.Equal(events, string.Join('|', lines.Skip(1).SkipLast(2)));
        Assert.Equal([after, "0"], lines.TakeLast(2));
    }

    // Refused, changing nothing: an item on the ground or another unit's, a nil one, a nil target and a dead unit
    [Fact]
    public void An_item_the_unit_cant_drop_is_refused_and_one_gone_on_the_way_ends_the_walk()
    {
        var lines = Run("""
            local h, other = make("Hpal"), make("Hpal", 500, 500)
            local i, theirs = add(h, "ratc"), add(other, "ratc")
            local lying = CreateItem(FourCC("phea"), 0, 0)
            print(UnitDropItemPoint(h, lying, 500, 0), UnitDropItemPoint(h, theirs, 500, 0), UnitDropItemPoint(h, nil, 500, 0), UnitDropItemPoint(nil, i, 500, 0), UnitDropItemTarget(h, i, nil))
            print(GetUnitCurrentOrder(h), UnitDropItemPoint(h, i, 500, 0))
            RemoveItem(i)
            KillUnit(other)
            print(UnitDropItemPoint(other, theirs, 500, 0), UnitHasItem(other, theirs))
            TimerStart(CreateTimer(), 1, false, function() print(GetUnitX(h), GetUnitCurrentOrder(h)) end)
            """, 2);

        Assert.Equal(["false false false false false", "0 true", "false true", "0.0 0"], lines);
    }

    // probe items: 5000, -5000 is held at the world's south edge and 32 short of its east one, also for an item made there
    [Fact]
    public void Items_are_held_in_the_world()
    {
        var lines = Run("""
            local w = GetWorldBounds()
            local east, north, west, south = GetRectMaxX(w) - 32, GetRectMaxY(w) - 32, GetRectMinX(w), GetRectMinY(w)
            local i = CreateItem(FourCC("ratc"), 99999, -99999)
            print(GetItemX(i) == east, GetItemY(i) == south)
            SetItemPosition(i, -99999, 99999)
            print(GetItemX(i) == west, GetItemY(i) == north)
            local s = BlzCreateItemWithSkin(FourCC("ratc"), 99999, 99999, FourCC("phea"))
            print(GetItemX(s) == east, GetItemY(s) == north)
            SetItemPosition(i, 10.5, -20.25)
            print(GetItemX(i), GetItemY(i))
            """);

        Assert.Equal(["true true", "true true", "true true", "10.5 -20.25"], lines);
    }

    // The order ends when the item is gone, and a full hero leaves the item where it is
    [Theory]
    [InlineData("RemoveItem(i)", "0")]
    [InlineData("UnitAddItem(other, i)", "ratc")]
    [InlineData("for _ = 1, 6 do add(h, 'rin1') end", "ratc")]
    public void A_smart_order_on_an_item_the_unit_cant_have_ends_without_it(string before, string type)
    {
        var lines = Run($$"""
            local h, other = make("Hpal"), make("Hpal", -500)
            local i = CreateItem(FourCC("ratc"), 400, 0)
            IssueTargetOrder(h, "smart", i)
            {{before}}
            TimerStart(CreateTimer(), 4, false, function() print(id(i), UnitHasItem(h, i), GetUnitCurrentOrder(h)) end)
            """, 5);

        Assert.Equal([$"{type} false 0"], lines);
    }
}
