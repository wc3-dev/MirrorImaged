using MirrorImaged.Data;

namespace MirrorImaged.Tests;

/// <summary>Where a build order is taken (game-facts, "Where a building can be placed (11-28)"; probe units-build-places), and what it pays.</summary>
public sealed class PlacementTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    static Dictionary<string, string> Values(string pairs) =>
        pairs.Split(';', StringSplitOptions.TrimEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    static StandardData Standard(float necropolisArea = 960)
    {
        const string All = "hhou,hbar,htow,otrb,uzig,usep,unpl";
        var data = new StandardData()
            .Add(ObjectKind.Unit, "hpea", Values($"unam=Peasant;uhpm=220;umvs=190;umvt=foot;ubui={All};uaen=0;ucol=16"))
            .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;uhpm=100;umvs=270;umvt=foot;ubui=hhou;uaen=0;ucol=32;ustr=20;uagi=10;uint=10;uabi=AInv"))
            .Add(ObjectKind.Item, "ankh", Values("unam=Ankh;icla=Charged;iuse=1;iper=1;iusa=1;iabi=AIrc"))
            .Add(ObjectKind.Item, "wand", Values("unam=Wand;icla=Charged;iuse=3;iper=1;iusa=1;iabi=AIwd"))
            .Add(ObjectKind.Unit, "hpak", Values($"unam=Carrier;uhpm=220;umvs=190;umvt=foot;ubui={All};uaen=0;ucol=16;uabi=Adrp"))
            .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=31"))
            .Add(ObjectKind.Unit, "hrif", Values("unam=Rifleman;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=32"))
            .Add(ObjectKind.Unit, "otau", Values("unam=Tauren;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=48"))
            .Add(ObjectKind.Unit, "hgry", Values("unam=Gryphon Rider;uhpm=420;umvs=270;umvt=fly;uaen=0;ucol=8"))
            .Add(ObjectKind.Destructable, "LTlt", Values(@"bnam=Tree;bhps=50;btar=tree;bptx=4x4Default.tga"));
        void Building(string id, string texture, int cells, string more) =>
            data.Add(ObjectKind.Unit, id, Values($"unam={id};uhpm=500;ubdg=1;umvs=0;uaen=0;ucol=72;ugol=80;ulum=20;ubld=5;upap=unbuildable;upat={texture};{more}"))
                .Footprints[texture] = new Footprint(cells, cells, [.. Enumerable.Repeat(true, cells * cells)]);
        Building("hhou", "4x4SimpleSolid.tga", 4, "ufma=6");
        Building("otrb", "6x6SimpleSolid.tga", 6, "ufma=10");
        Building("uzig", "6x6SimpleSolid.tga", 6, "upar=blighted;uabi=Abgs");
        Building("hbar", "12x12Simple.tga", 12, "ufma=0");
        Building("usep", "Crypt.tga", 12, "upar=blighted");
        Building("htow", "16x16Simple.tga", 16, "uabi=Argl");
        Building("unpl", "UndeadNecropolis.tga", 16, "uabi=Abgl");
        Building("ngol", "16x16Goldmine.tga", 16, "uabi=Agld");
        foreach (var (id, column, ability) in new[] { ("Ircd", "DataA", "AIrc"), ("irc2", "DataB", "AIrc") })
            data.Add(ObjectKind.Ability, id, new Field(column, PerLevel.Column, -1, "unreal", false, [Ids.Of(ability)]));
        foreach (var (id, column) in new[] { ("inv1", "DataA"), ("inv2", "DataB") })
            data.Add(ObjectKind.Ability, id, new Field(column, PerLevel.Column, -1, "int", false, [Ids.Of("Adrp")]));
        data.Add(ObjectKind.Ability, "Adrp", Values("code=AInv;alev=1;inv1:1=2;inv2:1=1")).Add(ObjectKind.Ability, "AIwd", Values("code=AIwd;alev=1"))
            .Add(ObjectKind.Ability, "code", new Field("code", PerLevel.None, -1));
        data.Add(ObjectKind.Ability, "AIrc", Values("alev=1;Ircd:1=7;irc2:1=500")).Add(ObjectKind.Ability, "AInv", Values("code=AInv;alev=1"));
        foreach (var (id, column) in new[] { ("aare", "Area"), ("adur", "Dur") })
            data.Add(ObjectKind.Ability, id, new Field(column, PerLevel.Column, -1, "unreal", false, []));
        data.Add(ObjectKind.Ability, "Bgl1", new Field("DataA", PerLevel.Column, -1, "unreal", false, [Ids.Of("Abgl"), Ids.Of("Abgs")]));
        data.Add(ObjectKind.Ability, "Agld", Values("code=Agld;alev=1")).Add(ObjectKind.Ability, "Argl", Values("code=Artn;alev=1"))
            .Add(ObjectKind.Ability, "Abgl", Values(FormattableString.Invariant($"code=Abli;alev=1;aare:1={necropolisArea};adur:1=0.08;Bgl1:1=64")))
            .Add(ObjectKind.Ability, "Abgs", Values("code=Abli;alev=1;aare:1=768;adur:1=0.08;Bgl1:1=64"));
        data.PathingSizes["4x4Default.tga"] = (4, 4);
        return data;
    }

    List<string> Run(string main, double seconds = 0.5, float area = 960, Action<Simulation>? after = null)
    {
        using var simulation = Simulation.Load(_maps.Build($$"""
            local p, e, neutral = Player(0), Player(1), Player(PLAYER_NEUTRAL_PASSIVE)
            local worker
            local function money(gold, lumber)
                SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, gold)
                SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, lumber)
            end
            local function state() return GetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD) .. "/" .. GetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER) end
            local function make(id, x, y, owner) return CreateUnit(owner or p, FourCC(id), x, y, 0) end
            local function ask(id, x, y)
                local taken = IssueBuildOrderById(worker, FourCC(id), x, y)
                IssueImmediateOrder(worker, "stop")
                return taken and "t" or "f"
            end
            local function row(id, y, ...)
                local s = ""
                for _, x in ipairs({...}) do s = s .. ask(id, x, y) end
                return s
            end
            function config() end
            function main()
                money(1000, 1000)
                worker = make("hpea", -1900, -1900)
            {{main}}
            end
            """), "", data: Standard(area));
        simulation.Advance(TimeSpan.FromSeconds(seconds));
        after?.Invoke(simulation);
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..])];
    }

    [Fact]
    public void A_building_s_cells_may_touch_another_s_or_a_tree_s_and_not_overlap_them() =>
        Assert.Equal(["fftt ftt ffft", "ft", "fftt", "fft ft"], Run("""
            local farm = make("hhou", 0, 0, e)
            print(row("hhou", 0, 0, 127, 128, -128) .. " " .. row("otrb", 64, 96, 128, 160) .. " " .. row("hbar", 0, 0, 128, 192, 256))
            RemoveUnit(farm)
            CreateDestructable(FourCC("LTlt"), 1024, 0, 0, 1, 0)
            print(row("hhou", 0, 1024 + 127, 1024 + 128))
            make("htow", 512, 1024)
            print(row("hhou", 1024, 512 + 255, 512 + 319, 512 + 320, 512 - 320))
            print(row("htow", 1024, 512 + 448, 512 + 511, 512 + 512) .. " " .. row("unpl", 1024, 512 + 511, 512 + 512))
            """));

    [Fact]
    public void A_dead_tree_and_a_removed_building_are_not_in_the_way() =>
        Assert.Equal(["f f", "t t"], Run("""
            local tree, farm = CreateDestructable(FourCC("LTlt"), 0, 0, 0, 1, 0), make("hhou", 512, 0)
            print(ask("hhou", 0, 0) .. " " .. ask("hhou", 512, 0))
            KillDestructable(tree)
            RemoveUnit(farm)
            print(ask("hhou", 0, 0) .. " " .. ask("hhou", 512, 0))
            """));

    [Fact]
    public void A_cell_that_is_not_buildable_refuses_a_building_with_a_cell_on_it_and_the_other_kinds_refuse_none() =>
        Assert.Equal(["tfft tfft", "tttt tttt", "t"], Run("""
            SetTerrainPathable(0, 0, PATHING_TYPE_BUILDABILITY, false)
            print(row("hhou", 0, -64, 0, 64, 128) .. " " .. row("htow", 0, -256, -192, 256, 320))
            SetTerrainPathable(0, 0, PATHING_TYPE_BUILDABILITY, true)
            SetTerrainPathable(0, 0, PATHING_TYPE_WALKABILITY, false)
            SetTerrainPathable(0, 0, PATHING_TYPE_FLYABILITY, false)
            print(row("hhou", 0, -64, 0, 64, 128) .. " " .. row("htow", 0, -256, -192, 256, 320))
            print(ask("hhou", 5000, 0))
            """));

    [Theory]
    [InlineData("hfoo", 95, 96)]
    [InlineData("hrif", 95, 96)]
    [InlineData("otau", 127, 128)]
    public void Another_player_s_unit_refuses_a_building_its_square_meets(string id, int refused, int taken) =>
        Assert.Equal(["f", "t"], Run($$"""
            local u = make("{{id}}", {{refused}}, 0, e)
            print(ask("hhou", 0, 0))
            SetUnitX(u, {{taken}})
            print(ask("hhou", 0, 0))
            """));

    [Fact]
    public void Its_own_free_units_hidden_ones_fliers_and_the_builder_refuse_none_and_the_others_do() =>
        Assert.Equal(["t f", "f f", "t t", "f f f", "t"], Run("""
            local function with(id, owner, change)
                local u = make(id, 0, 0, owner)
                if change then change(u) end
                local taken = ask("hhou", 0, 0)
                RemoveUnit(u)
                return taken
            end
            local function pause(u) PauseUnit(u, true) end
            print(with("hfoo", p) .. " " .. with("hfoo", p, pause))
            print(with("hfoo", e) .. " " .. with("hfoo", e, pause))
            print(with("hfoo", e, function(u) ShowUnit(u, false) end) .. " " .. with("hgry", e))
            local aggressive = with("hfoo", Player(PLAYER_NEUTRAL_AGGRESSIVE))
            SetPlayerAlliance(p, e, ALLIANCE_PASSIVE, true)
            SetPlayerAlliance(e, p, ALLIANCE_PASSIVE, true)
            print(with("hfoo", neutral) .. " " .. aggressive .. " " .. with("hfoo", e))
            SetUnitX(worker, 0)
            SetUnitY(worker, 0)
            print(ask("hhou", 0, 0))
            """));

    [Fact]
    public void A_building_that_needs_blight_is_taken_where_all_its_cells_have_it() =>
        // The blight is x and y -128 to 128; a Ziggurat's cells reach 96 round its place (32 and 96)
        Assert.Equal(["f", "ftf", "t t", "f"], Run("""
            print(ask("uzig", 0, 0))
            SetBlightRect(p, Rect(-128, -128, 127, 127), true)
            print(row("uzig", 0, -64, 0, 64))
            print(ask("hhou", 0, 0) .. " " .. ask("unpl", 0, 0))
            SetBlightRect(p, Rect(-128, -128, 127, 127), false)
            print(ask("uzig", 0, 0))
            """));

    [Fact]
    public void A_hall_that_takes_gold_in_is_kept_768_from_a_gold_mine_and_a_necropolis_by_its_cells() =>
        Assert.Equal(["fft ft", "ft ft"], Run("""
            local mine = make("ngol", 0, 0, neutral)
            print(row("htow", 0, 704, 767, 768) .. " " .. row("htow", 384, 640, 704))
            SetUnitOwner(mine, e, false)
            print(row("htow", 0, 767, 768) .. " " .. row("unpl", 0, 511, 512))
            """));

    [Fact]
    public void A_building_stands_on_the_64_grid_toward_0_and_32_further_out_for_an_odd_half() =>
        Assert.Equal(["384 128", "-448 -192", "-192 64", "416 -96", "-416 -96", "64 0", "2784 1632", "32 32"], Run("""
            for _, at in ipairs({ { "hhou", 431, 167 }, { "hhou", -465, -199 }, { "hhou", -233, 100 }, { "otrb", 431, -99 }, { "otrb", -401, -100 }, { "hbar", 100, -50 }, { "otrb", 2767, 1615 }, { "otrb", 0, 0 } }) do
                local b = make(at[1], at[2] > 2000 and 1743 or at[2], at[3])
                print(string.format("%.0f %.0f", GetUnitX(b) + (at[2] > 2000 and 1024 or 0), GetUnitY(b)))
                RemoveUnit(b)
            end
            """));

    // probe units-build-places (a paused builder) and game-facts, Builders and their orders: no event, and the builder keeps its order
    [Fact]
    public void A_refused_order_fires_no_event_costs_nothing_and_leaves_the_builder_on_its_order_however_it_is_given() =>
        Assert.Equal(["point true", "false false false false false", "true 1000/1000", "false", "true"], Run("""
            make("hhou", 0, 0, e)
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER, nil)
            TriggerAddAction(t, function() print("point " .. tostring(GetIssuedOrderId() == 851986)) end)
            IssuePointOrder(worker, "move", -1000, -1900)
            print(tostring(IssueBuildOrder(worker, "hhou", 0, 0)) .. " " .. tostring(IssueBuildOrderById(worker, FourCC("hhou"), 0, 0))
                .. " " .. tostring(IssuePointOrderById(worker, FourCC("hhou"), 0, 0)) .. " " .. tostring(IssueNeutralPointOrderById(p, worker, FourCC("hhou"), 0, 0))
                .. " " .. tostring(BlzQueueBuildOrderById(make("hpea", -1900, -1700), FourCC("hhou"), 0, 0)))
            print(tostring(GetUnitCurrentOrder(worker) == 851986) .. " " .. state())
            DestroyTrigger(t)
            PauseUnit(worker, true)
            print(IssueBuildOrderById(worker, FourCC("hhou"), 512, 0))
            PauseUnit(worker, false)
            print(IssueBuildOrderById(worker, FourCC("hhou"), 512, 0))
            """));

    // game-facts, What changes a player's gold and lumber (11-29): the cost after the order event, all back before the next order's event
    [Fact]
    public void A_build_order_is_paid_after_its_event_and_given_back_before_the_order_that_replaces_it() =>
        Assert.Equal(["build 1000/1000", "920/980", "build 1000/1000", "920/980", "move 1000/1000", "1000/1000", "build 0/0", "true 0 0/0"], Run("""
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER, nil)
            TriggerAddAction(t, function() print((GetIssuedOrderId() == 851986 and "move " or "build ") .. state()) end)
            IssueBuildOrder(worker, "hhou", 0, 0)
            print(state())
            IssueBuildOrder(worker, "hhou", 512, 0)
            print(state())
            IssuePointOrder(worker, "move", 0, 0)
            print(state())
            money(0, 0)
            local taken = IssueBuildOrder(worker, "hhou", 0, 0)
            print(tostring(taken) .. " " .. GetUnitCurrentOrder(worker) .. " " .. state())
            """));

    // game-facts, the same: when another building takes the site the cost comes back as the worker gets there, with no event
    [Fact]
    public void A_worker_that_finds_another_building_on_its_site_gets_its_cost_back_and_stops() =>
        Assert.Equal(["true 920/980", "0 1000/1000"], Run("""
            local w = make("hpea", 600, 0)
            print(tostring(IssueBuildOrder(w, "hhou", 0, 0)) .. " " .. state())
            make("hbar", 128, 128, e)
            SetUnitX(w, 30)
            local t = CreateTrigger()
            for _, kind in ipairs({ EVENT_PLAYER_UNIT_CONSTRUCT_START, EVENT_PLAYER_UNIT_CONSTRUCT_CANCEL }) do
                TriggerRegisterPlayerUnitEvent(t, p, kind, nil)
            end
            TriggerAddAction(t, function() print("event") end)
            TimerStart(CreateTimer(), 1, false, function() print(GetUnitCurrentOrder(w) .. " " .. state()) end)
            """, 2));

    // game-facts, What changes a player's gold and lumber (11-29): back before a killed builder's death event and inside RemoveUnit
    [Fact]
    public void A_builder_that_goes_on_its_way_gives_its_cost_back_once() =>
        Assert.Equal([
            "kill: death 1000/1000, 1000/1000", "explode: death 1000/1000, 1000/1000", "remove: 1000/1000", "remove and kill: death 1000/1000, 1000/1000",
            "kill and remove: death 1000/1000, 1000/1000",
            "later 1000/1000", "timed: death 1000/1000,",
        ], Run("""
            local said
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_DEATH, nil)
            TriggerAddAction(t, function()
                if said then said = said .. " death " .. state() .. "," else print("timed: death " .. state() .. ",") end
            end)
            local function go(name, f)
                local w = make("hpea", 800, 800)
                IssueBuildOrder(w, "hhou", 0, 0)
                said = name .. ":"
                f(w)
                print(said .. " " .. state())
            end
            go("kill", KillUnit)
            go("explode", function(w) SetUnitExploded(w, true) KillUnit(w) end)
            go("remove", RemoveUnit)
            go("remove and kill", function(w) RemoveUnit(w) KillUnit(w) end)
            go("kill and remove", function(w) KillUnit(w) RemoveUnit(w) end)
            said = nil
            TimerStart(CreateTimer(), 1, false, function()
                print("later " .. state())
                local w = make("hpea", 800, 800)
                IssueBuildOrder(w, "hhou", 0, 0)
                UnitApplyTimedLife(w, FourCC("BTLF"), 1)
            end)
            """, 4));

    // An item's drop and use replace a build order without giving an order, and the cost comes back there too, once, before the order event and the item's events
    [Theory]
    [InlineData("UnitDropItemPoint(w, i, 800, 1600)", "852001", "")]
    [InlineData("UnitDropItemTarget(w, i, worker)", "852001", "")]
    [InlineData("UnitUseItem(w, i)", "0", " order 1000/1000 use 1000/1000")]
    public void A_builder_sent_to_drop_or_use_an_item_gets_its_cost_back_once(string call, string order, string events) =>
        Assert.Equal(["920/980", $"true {order} 1000/1000{events}", "1000/1000 2 changes", "0 farms"], Run($$"""
            local w = make("Hpal", 800, 800)
            local i = UnitAddItemById(w, FourCC("wand"))
            IssueBuildOrder(w, "hhou", 0, 0)
            print(state())
            local changes, log = 0, ""
            for _, s in ipairs({ PLAYER_STATE_RESOURCE_GOLD, PLAYER_STATE_RESOURCE_LUMBER }) do
                local t = CreateTrigger()
                TriggerRegisterPlayerStateEvent(t, p, s, GREATER_THAN, 0)
                TriggerAddAction(t, function() changes = changes + 1 end)
            end
            for name, e in pairs({ order = EVENT_PLAYER_UNIT_ISSUED_ORDER, use = EVENT_PLAYER_UNIT_USE_ITEM }) do
                local t = CreateTrigger()
                TriggerRegisterPlayerUnitEvent(t, p, e, nil)
                TriggerAddAction(t, function() log = log .. " " .. name .. " " .. state() end)
            end
            local taken = {{call}}
            print(tostring(taken) .. " " .. GetUnitCurrentOrder(w) .. " " .. state() .. log)
            TimerStart(CreateTimer(), 8, false, function()
                local g, farms = CreateGroup(), 0
                GroupEnumUnitsOfPlayer(g, p, nil)
                ForGroup(g, function() if GetUnitTypeId(GetEnumUnit()) == FourCC("hhou") then farms = farms + 1 end end)
                print(state() .. " " .. changes .. " changes")
                print(farms .. " farms")
            end)
            """, 9));

    // The order an action gives inside the event of the gold that comes back is the builder's, and is paid: the drop or the use is over. Killed there, it
    // does neither, and reads the order it had, as any dead unit does here
    [Theory]
    [InlineData("UnitDropItemPoint(w, i, 800, 1600)", "IssueBuildOrder(w, 'hhou', 512, 0)", "true build 920/980 true 3")]
    [InlineData("UnitUseItem(w, i)", "IssueBuildOrder(w, 'hhou', 512, 0)", "true build 920/980 true 3")]
    [InlineData("UnitUseItem(w, i)", "KillUnit(w)", "false build 1000/1000 true 3")]
    public void An_order_given_as_a_builder_s_cost_comes_back_is_kept_and_paid(string call, string action, string after) =>
        Assert.Equal([after], Run($$"""
            local w = make("Hpal", 800, 800)
            local i = UnitAddItemById(w, FourCC("wand"))
            IssueBuildOrder(w, "hhou", 0, 0)
            local t = CreateTrigger()
            TriggerRegisterPlayerStateEvent(t, p, PLAYER_STATE_RESOURCE_LUMBER, EQUAL, 1000)
            TriggerAddAction(t, function() DisableTrigger(t) {{action}} end)
            {{call}}
            print(tostring(UnitAlive(w)) .. " " .. (GetUnitCurrentOrder(w) == FourCC("hhou") and "build" or "other") .. " " .. state()
                .. " " .. tostring(UnitHasItem(w, i)) .. " " .. GetItemCharges(i))
            """));

    // Not measured: an interrupted builder's order ends, so its cost comes back in the call, once, and it builds nothing
    [Fact]
    public void A_builder_interrupted_on_its_way_gets_its_cost_back_at_once_and_builds_nothing() =>
        Assert.Equal(["920/980", "0 1000/1000 1 1", "0 1000/1000 1 1 0 farms"], Run("""
            local w = make("hpea", 800, 800)
            IssueBuildOrder(w, "hhou", 0, 0)
            print(state())
            local gold, lumber = 0, 0
            local function count(s, f)
                local t = CreateTrigger()
                TriggerRegisterPlayerStateEvent(t, p, s, EQUAL, 1000)
                TriggerAddAction(t, f)
            end
            count(PLAYER_STATE_RESOURCE_GOLD, function() gold = gold + 1 end)
            count(PLAYER_STATE_RESOURCE_LUMBER, function() lumber = lumber + 1 end)
            local function all() return GetUnitCurrentOrder(w) .. " " .. state() .. " " .. gold .. " " .. lumber end
            BlzUnitInterruptAttack(w)
            print(all())
            BlzUnitInterruptAttack(w)
            TimerStart(CreateTimer(), 12, false, function()
                local g, farms = CreateGroup(), 0
                GroupEnumUnitsOfPlayer(g, p, nil)
                ForGroup(g, function() if GetUnitTypeId(GetEnumUnit()) == FourCC("hhou") then farms = farms + 1 end end)
                print(all() .. " " .. farms .. " farms")
            end)
            """, 13));

    // The order an action gives inside the event of what comes back, of the gold or of the lumber, is kept and paid, and the builder carries it out
    [Theory]
    [InlineData("GOLD")]
    [InlineData("LUMBER")]
    public void An_order_given_as_an_interrupted_builder_s_cost_comes_back_is_kept_and_paid(string state) =>
        Assert.Equal(["true 920/980", "done 920/980 at 512"], Run($$"""
            local w = make("hpea", 800, 300)
            IssueBuildOrder(w, "hhou", 0, 0)
            local t, d = CreateTrigger(), CreateTrigger()
            TriggerRegisterPlayerStateEvent(t, p, PLAYER_STATE_RESOURCE_{{state}}, EQUAL, 1000)
            TriggerAddAction(t, function() DisableTrigger(t) IssueBuildOrder(w, "hhou", 512, 0) end)
            TriggerRegisterPlayerUnitEvent(d, p, EVENT_PLAYER_UNIT_CONSTRUCT_FINISH, nil)
            TriggerAddAction(d, function() print("done " .. state() .. " at " .. math.floor(GetUnitX(GetTriggerUnit()))) end)
            BlzUnitInterruptAttack(w)
            print(tostring(GetUnitCurrentOrder(w) == FourCC("hhou")) .. " " .. state())
            """, 14));

    // A builder that has begun has spent its cost: a use leaves the building to go on and gives nothing back
    [Fact]
    public void A_builder_that_uses_an_item_at_its_site_gets_nothing_back_and_the_building_goes_on() =>
        Assert.Equal(["true 920/980", "done 920/980"], Run("""
            local w = make("Hpal", 100, 0)
            local i = UnitAddItemById(w, FourCC("wand"))
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_CONSTRUCT_FINISH, nil)
            TriggerAddAction(t, function() print("done " .. state()) end)
            IssueBuildOrder(w, "hhou", 0, 0)
            TimerStart(CreateTimer(), 2, false, function() print(tostring(UnitUseItem(w, i)) .. " " .. state()) end)
            """, 9));

    // Killed or removed on its way with items, a builder gives its cost back once, and its items drop as any unit's: a killed one's on the ground, a removed
    // one's after the call and gone with it. A killed one's items drop before the cost comes back, a removed one's after it
    [Theory]
    [InlineData("KillUnit(w)", "kill: drop wand 920/980 drop wand 920/980 death 1000/1000, 1000/1000", "later 1000/1000 2 on the ground")]
    [InlineData("RemoveUnit(w)", "kill:, 1000/1000", "later 1000/1000 0 on the ground drop wand 1000/1000 drop wand 1000/1000")]
    public void A_builder_that_goes_with_items_gives_its_cost_back_once_and_drops_them(string end, string inside, string later) =>
        Assert.Equal([inside, later], Run($$"""
            local w = make("hpak", 800, 800)
            UnitAddItemById(w, FourCC("wand"))
            UnitAddItemById(w, FourCC("wand"))
            IssueBuildOrder(w, "hhou", 0, 0)
            local said = ""
            local t, d = CreateTrigger(), CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_DROP_ITEM, nil)
            TriggerAddAction(t, function() said = said .. " drop wand " .. state() end)
            TriggerRegisterPlayerUnitEvent(d, p, EVENT_PLAYER_UNIT_DEATH, nil)
            TriggerAddAction(d, function() said = said .. " death " .. state() end)
            {{end}}
            print("kill:" .. said .. ", " .. state())
            said = ""
            TimerStart(CreateTimer(), 1, false, function()
                local n = 0
                EnumItemsInRect(GetWorldBounds(), nil, function() n = n + 1 end)
                print("later " .. state() .. " " .. n .. " on the ground" .. said)
            end)
            """, 2));

    // Not measured: whoever paid gets it back
    [Theory]
    [InlineData("IssueImmediateOrder(w, 'stop')")]
    [InlineData("KillUnit(w)")]
    [InlineData("RemoveUnit(w)")]
    public void The_player_who_paid_gets_the_cost_back_for_a_builder_given_away_on_its_way(string end) =>
        Assert.Equal(["920/980 0", "1000/1000 0"], Run($"""
            local w = make("hpea", 800, 800)
            IssueBuildOrder(w, "hhou", 0, 0)
            SetUnitOwner(w, e, true)
            print(state() .. " " .. GetPlayerState(e, PLAYER_STATE_RESOURCE_GOLD))
            {end}
            print(state() .. " " .. GetPlayerState(e, PLAYER_STATE_RESOURCE_GOLD))
            """));

    [Theory]
    [InlineData("EVENT_PLAYER_UNIT_CONSTRUCT_START")]
    [InlineData(null)]
    public void Nothing_comes_back_once_construction_has_started(string? inEvent) =>
        Assert.Equal(["920/980", "920/980"], Run($$"""
            local w = make("hpea", 100, 0)
            local function kill() KillUnit(w) print(state()) end
            if "{{inEvent}}" ~= "" then
                local t = CreateTrigger()
                TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_CONSTRUCT_START, nil)
                TriggerAddAction(t, kill)
            else
                -- a region's filter runs as the building enters the world, before its start event
                local t, r = CreateTrigger(), CreateRegion()
                RegionAddRect(r, Rect(-32, -32, 32, 32))
                TriggerRegisterEnterRegion(t, r, Filter(function() if GetUnitTypeId(GetFilterUnit()) == FourCC("hhou") then kill() end return false end))
            end
            IssueBuildOrder(w, "hhou", 0, 0)
            TimerStart(CreateTimer(), 2, false, function() print(state()) end)
            """, 3));

    [Fact]
    public void A_hero_its_ankh_brings_back_builds_nothing_for_the_cost_it_gave_back() =>
        Assert.Equal(["920/980", "1000/1000 false", "true 0 1000/1000 0"], Run("""
            local h = make("Hpal", 800, 0)
            SetItemCharges(UnitAddItemById(h, FourCC("ankh")), 1)
            IssueBuildOrder(h, "hhou", 0, 0)
            print(state())
            KillUnit(h)
            print(state() .. " " .. tostring(UnitAlive(h)))
            -- the engine rests while nothing moves, and the hero comes back 7 s later
            TimerStart(CreateTimer(), 8, false, function() IssuePointOrder(worker, "move", 1000, -1900) end)
            TimerStart(CreateTimer(), 12, false, function()
                local g, farms = CreateGroup(), 0
                GroupEnumUnitsOfPlayer(g, p, nil)
                ForGroup(g, function() if GetUnitTypeId(GetEnumUnit()) == FourCC("hhou") then farms = farms + 1 end end)
                print(tostring(UnitAlive(h)) .. " " .. GetUnitCurrentOrder(h) .. " " .. state() .. " " .. farms)
            end)
            """, 13));

    [Fact]
    public void A_queued_build_order_refused_at_its_turn_gives_way_to_the_next() =>
        Assert.Equal(["true true", "true 1000/1000"], Run("""
            make("hhou", 0, 0, e)
            IssuePointOrder(worker, "move", -1880, -1900)
            print(tostring(BlzQueueBuildOrderById(worker, FourCC("hhou"), 0, 0)) .. " " .. tostring(BlzQueuePointOrderById(worker, 851986, -1000, -1900)))
            TimerStart(CreateTimer(), 1, false, function() print(tostring(GetUnitCurrentOrder(worker) == 851986) .. " " .. state()) end)
            """, 2));

    // Probe units-blight-growth: the Necropolis half a tile from its corner, as there; the Crypts on both sides of its reach, along the
    // axis, the diagonal and past the place (256, 576; its farthest cell 867 away) one was built at in a replay of a played game
    [Fact]
    public void A_crypt_is_taken_out_to_the_blight_a_necropolis_grows_and_refused_just_past_it() =>
        Assert.Equal(["tf tf ttf"], Run("""
            local hall = make("unpl", -64, -64)
            local function crypt(dx, dy) return ask("usep", GetUnitX(hall) + dx, GetUnitY(hall) + dy) end
            TimerStart(CreateTimer(), 2.6, false, function()
                print(crypt(896, 0) .. crypt(960, 0) .. " " .. crypt(512, 512) .. crypt(576, 576)
                    .. " " .. crypt(256, 576) .. crypt(256, 768) .. crypt(256, 832))
            end)
            """, 3));

    // Probe units-blight-growth: a corner at once, then a ring of 128 each 0.16 s, from the second (0.16 s in) to the eighth (1.12 s)
    [Fact]
    public void A_necropolis_s_blight_grows_ring_by_ring() =>
        Assert.Equal(["0.00 176", "0.10 176", "0.20 432", "0.40 560", "1.10 1072", "1.20 1200", "5.00 1200"], Run("""
            make("unpl", -64, -64)
            local function reach()
                local last
                for at = 16, 1408, 32 do if IsPointBlighted(-64 - at, -48) then last = at end end
                return last
            end
            print("0.00 " .. reach())
            for _, t in ipairs({ 0.1, 0.2, 0.4, 1.1, 1.2, 5 }) do
                TimerStart(CreateTimer(), t, false, function() print(string.format("%.2f ", t) .. reach()) end)
            end
            """, 6));

    // Probe units-blight-growth: a Ziggurat's smaller area (Abgs, 768) ends at six tiles, and a Necropolis being built has no blight
    // until it is done
    [Fact]
    public void A_ziggurat_s_blight_ends_at_six_tiles_and_a_built_necropolis_s_starts_when_it_is_done() =>
        Assert.Equal(["912 848", "none", "true"], Run("""
            local z = make("uzig", 1120, 1120)
            local function reach(sign)
                local last
                for at = 16, 1200, 32 do if IsPointBlighted(GetUnitX(z) + sign * at, GetUnitY(z) + 16) then last = at end end
                return last
            end
            TimerStart(CreateTimer(), 2, false, function() print(reach(1) .. " " .. reach(-1)) end)
            local w, b = make("hpea", -1500, -1300), nil
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_CONSTRUCT_START, nil)
            TriggerAddAction(t, function() b = GetConstructingStructure() end)
            IssueBuildOrder(w, "unpl", -1408, -1408)
            TimerStart(CreateTimer(), 4, false, function()
                print(IsPointBlighted(GetUnitX(b), GetUnitY(b)) and "blight" or "none")
                UnitSetConstructionProgress(b, 100)
                print(IsPointBlighted(GetUnitX(b), GetUnitY(b)))
            end)
            """, 5));

    // A region's filter runs as the worker's building enters the world: what it makes isn't the worker's, so its blight grows at once
    [Fact]
    public void A_necropolis_a_filter_makes_as_a_worker_s_enters_grows_its_blight_and_the_worker_s_waits() =>
        Assert.Equal(["true", "false", "true"], Run("""
            local made
            local t, r = CreateTrigger(), CreateRegion()
            RegionAddRect(r, Rect(-1100, -1100, -900, -900))
            TriggerRegisterEnterRegion(t, r, Filter(function()
                if not made and GetUnitTypeId(GetFilterUnit()) == FourCC("unpl") then made = make("unpl", 1152, 1152) end
                return false
            end))
            IssueBuildOrder(make("hpea", -1500, -1000), "unpl", -1024, -1024)
            TimerStart(CreateTimer(), 4, false, function()
                print(made ~= nil and IsPointBlighted(1152, 1152))
                print(IsPointBlighted(-1024, -1024))
                print(IsPointBlighted(1152 + 1000, 1152) == false and IsPointBlighted(1152 - 1000, 1152))
            end)
            """, 5));

    // How many of the map's cells differ from the rule written out over all of them: a cell has blight when a corner of its tile is within
    // the ring and 0.35 of the middle corner (mx and my, in tiles)
    const string AgainstTheRule = """
            local function differ(mx, my, ring)
                local wrong, reach = 0, (ring + 0.35) * (ring + 0.35)
                for x = -2032, 2032, 32 do
                    for y = -2032, 2032, 32 do
                        local tx, ty, want = math.floor(x / 128) - mx, math.floor(y / 128) - my, false
                        for i = tx, tx + 1 do
                            for j = ty, ty + 1 do if i * i + j * j <= reach then want = true end end
                        end
                        if IsPointBlighted(x, y) ~= want then wrong = wrong + 1 end
                    end
                end
                return wrong
            end

        """;

    // By the map's right and bottom edges (2048 and -2048), where most of each ring is off the map: the same cells at the same times
    [Theory]
    [InlineData(960, 8)]
    [InlineData(3000, 23)]
    [InlineData(99999, 781)]
    public void Blight_near_the_map_s_edge_grows_as_the_rule_says_at_every_ring(float area, int rings) =>
        Assert.Equal(["0 0", "0 0 0 0 0 0 0 0"], Run(AgainstTheRule + $$"""
            make("unpl", 1728, -1728)
            local mx, my, s = 14, -14, ""
            print(differ(mx, my, 0) .. " " .. (IsPointBlighted(1728, -1728) and 0 or 1))
            -- In the middle of the time of rings 2, 3, 5, 8, 9, 20, 30 and 44 (a ring each 162 steps from ring 2, 162 steps in)
            for _, ring in ipairs({ 2, 3, 5, 8, 9, 20, 30, 44 }) do
                TimerStart(CreateTimer(), ((ring - 1) * 162 + 80) / 1024, false, function()
                    s = s .. (s == "" and "" or " ") .. differ(mx, my, math.min(ring, {{rings}}))
                    if ring == 44 then print(s) end
                end)
            end
            """, 8, area));

    // An area far larger than the map: it all has blight when the ring of its last corner comes, and growth schedules no ring after it and
    // looks at each of the 33 by 33 corners once and at each ring's rows. The middle is 16 tiles from each edge: the last corner is 22.6
    // away, so ring 23 is the last, 22 rings of 162 steps in
    [Fact]
    public void A_huge_area_costs_no_more_than_covering_the_map() =>
        Assert.Equal(["16384"], Run("""
            make("unpl", 0, 0)
            TimerStart(CreateTimer(), 22 * 162 / 1024 + 0.01, false, function()
                local n = 0
                for x = -2032, 2032, 32 do for y = -2032, 2032, 32 do if IsPointBlighted(x, y) then n = n + 1 end end end
                print(n)
            end)
            """, 5, 99999, simulation =>
        {
            Assert.Equal(22, simulation.Natives.BlightRings);
            Assert.InRange(simulation.Natives.BlightLooked, 33 * 33, 33 * 33 + 23 * 33);
        }));

    // The last rings still blight again what was cleared after every tile had blight and before the last corner's ring
    [Fact]
    public void The_last_rings_blight_again_what_was_cleared_before_them() =>
        Assert.Equal(["false", "true"], Run("""
            make("unpl", 0, 0)
            TimerStart(CreateTimer(), (21 * 162 + 80) / 1024, false, function()
                SetBlightRect(p, Rect(1920, 1920, 2047, 2047), false)
                print(IsPointBlighted(2032, 2032))
            end)
            TimerStart(CreateTimer(), (22 * 162 + 80) / 1024, false, function() print(IsPointBlighted(2032, 2032)) end)
            """, 5, 99999));

    // game-facts, Terrain changes: probe of 11-09 (about 800 out within 5 s); probe units-build-reach (a crypt 550 away refused at once)
    [Fact]
    public void A_necropolis_blights_the_ground_round_it_once_its_growth_has_had_its_time() =>
        Assert.Equal(["f", "t f"], Run("""
            make("unpl", 0, 0)
            print(ask("uzig", 512, 0))
            TimerStart(CreateTimer(), 5, false, function() print(ask("uzig", 512, 0) .. " " .. ask("uzig", 1200, 0)) end)
            """, 6));
}
