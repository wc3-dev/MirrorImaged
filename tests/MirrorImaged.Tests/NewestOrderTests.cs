using MirrorImaged.Data;

namespace MirrorImaged.Tests;

/// <summary>
/// An order, a kill or a removal an action does to a unit as a cost comes back, a load comes in or a tree falls: the unit's newest order wins, each cost is
/// given back once, and a load comes in once (the model's rule, not measured).
/// </summary>
public sealed class NewestOrderTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    static Dictionary<string, string> Values(string pairs) =>
        pairs.Split(';', StringSplitOptions.TrimEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    static Field Column(string column, string type, params string[] specific) => new(column, PerLevel.Column, -1, type, false, [.. specific.Select(Ids.Of)]);

    static StandardData Standard()
    {
        var data = new StandardData();
        foreach (var (id, field) in new (string, Field)[]
        {
            ("alev", new("levels", PerLevel.None, -1, "int")), ("code", new("code", PerLevel.None, -1)), ("aord", new("Order", PerLevel.None, -1, "string")),
            ("acas", Column("Cast", "unreal")), ("aran", Column("Rng", "unreal")), ("acdn", Column("Cool", "unreal")), ("amcs", Column("Cost", "int")), ("atar", Column("targs", "string")),
            ("Dta1", Column("DataA", "unreal", "Sch5")), ("Ircd", Column("DataA", "unreal", "AIrc")), ("irc2", Column("DataB", "unreal", "AIrc")),
        })
            data.Add(ObjectKind.Ability, id, field);
        data.Footprints["4x4SimpleSolid.tga"] = new Footprint(4, 4, [.. Enumerable.Repeat(true, 16)]);
        return data
            .Add(ObjectKind.Ability, "Sch5", Values("code=Sch5;alev=1;Dta1:1=2"))
            .Add(ObjectKind.Ability, "Agld", Values("code=Agld;alev=1"))
            .Add(ObjectKind.Ability, "Ahar", Values("code=Ahar;alev=1"))
            .Add(ObjectKind.Ability, "AInv", Values("code=AInv;alev=1"))
            .Add(ObjectKind.Ability, "AIls", Values("code=Alsh;alev=1;aord=lightningshield;atar:1=ground,friend,enemy,neutral;aran:1=600;acas:1=0;acdn:1=0;amcs:1=0"))
            .Add(ObjectKind.Ability, "AIrc", Values("code=AIrc;alev=1;Ircd:1=2;irc2:1=500"))
            .Add(ObjectKind.Ability, "AHtb", Values("code=AHtb;alev=1;aord=thunderbolt;acas:1=0.3;aran:1=600;acdn:1=0;amcs:1=0"))
            .Add(ObjectKind.Ability, "AHhb", Values("code=AHhb;alev=1;aord=holybolt;acas:1=0.3;aran:1=600;acdn:1=0;amcs:1=0"))
            .Add(ObjectKind.Item, "wand", Values("unam=Wand;icla=Charged;iuse=3;iper=1;iusa=1;iabi=AIls"))
            .Add(ObjectKind.Item, "ankh", Values("unam=Ankh;icla=Charged;iuse=1;iper=1;iusa=1;iabi=AIrc"))
            .Add(ObjectKind.Unit, "hpea", Values("unam=Peasant;uhpm=220;umvs=190;umvt=foot;ubui=hhou;uaen=0;ucol=16;udtm=3;uabi=Ahar"))
            .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;uhpm=100;umvs=270;umvt=foot;ubui=hhou;uaen=0;ucol=32;ustr=20;uagi=10;uint=10;uabi=AInv,AHtb,AHhb"))
            .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umvs=270;umvt=foot;uaen=0;ucol=31"))
            .Add(ObjectKind.Unit, "hhou", Values("unam=Farm;uhpm=500;ubdg=1;umvs=0;uaen=0;ucol=72;ugol=80;ulum=20;ubld=5;upap=unbuildable;upat=4x4SimpleSolid.tga;ufma=6"))
            .Add(ObjectKind.Unit, "htow", Values("unam=Hall;uhpm=1500;ubdg=1;umvs=0;uaen=0;ucol=100;utyp=townhall"))
            .Add(ObjectKind.Unit, "ngol", Values("unam=Mine;uhpm=500;ubdg=1;umvs=0;uaen=0;ucol=60;uabi=Agld"))
            .Add(ObjectKind.Unit, "hbot", Values("unam=Ship;uhpm=500;umvs=270;umvt=float;uaen=0;ucol=32;uabi=Sch5"))
            .Add(ObjectKind.Destructable, "LTlt", Values("bnam=Tree;bhps=50;btar=tree"));
    }

    // Each run: what the main code prints, and at the end the worker's order, the gold and lumber, the farms, how often a farm's 80 gold came back, and
    // whether the worker lives. act is the action's order, kill or removal, done once
    List<string> Run(string act, string main, double seconds, string type = "hpea")
    {
        using var simulation = Simulation.Load(_maps.Build($$"""
            local p, w = Player(0)
            local function gold() return GetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD) end
            local function state() return gold() .. "/" .. GetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER) end
            local function order()
                local o = GetUnitCurrentOrder(w)
                return o == 0 and "none" or o == FourCC("hhou") and "build" or OrderId2String(o) or tostring(o)
            end
            local function farm(x, y) return IssueBuildOrder(w, "hhou", x, y) end
            local acts = {
                build = function() farm(512, 0) end,
                move = function() IssuePointOrder(w, "move", 800, 350) end,
                kill = function() KillUnit(w) end,
                remove = function() RemoveUnit(w) end,
                cancel = function() IssueImmediateOrderById(w, 851976) end, -- refused, and replaces nothing
                none = function() end,
            }
            local function act() acts["{{act}}"]() end
            local function once(s, amount, f)
                local t = CreateTrigger()
                TriggerRegisterPlayerStateEvent(t, p, s, EQUAL, amount)
                TriggerAddAction(t, function() DisableTrigger(t) f() end)
            end
            local function refunded(f) once(PLAYER_STATE_RESOURCE_LUMBER, 1000, f) end
            local function on(e, f)
                local t = CreateTrigger()
                TriggerRegisterPlayerUnitEvent(t, p, e, nil)
                TriggerAddAction(t, f)
            end
            function config() end
            function main()
                SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 1000)
                SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, 1000)
                local had, refunds = 1000, 0
                local changed = CreateTrigger()
                TriggerRegisterPlayerStateEvent(changed, p, PLAYER_STATE_RESOURCE_GOLD, GREATER_THAN_OR_EQUAL, 0)
                TriggerAddAction(changed, function()
                    if gold() == had + 80 then refunds = refunds + 1 end
                    had = gold()
                end)
                w = CreateUnit(p, FourCC("{{type}}"), 800, 300, 0)
                TimerStart(CreateTimer(), {{seconds - 0.5}}, false, function()
                    local g, farms = CreateGroup(), ""
                    GroupEnumUnitsOfPlayer(g, p, nil)
                    ForGroup(g, function()
                        local u = GetEnumUnit()
                        if GetUnitTypeId(u) == FourCC("hhou") then farms = farms .. " " .. math.floor(GetUnitX(u)) .. "," .. math.floor(GetUnitY(u)) end
                    end)
                    print("end " .. order() .. " " .. state() .. " farms" .. farms .. " refunds " .. refunds .. (UnitAlive(w) and "" or " gone"))
                end)
            {{main}}
            end
            """), "", data: Standard());
        simulation.Advance(TimeSpan.FromSeconds(seconds));
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..])];
    }

    [Theory]
    [InlineData("build", "move", "true build 920/980 build512 1000/1000 | end none 920/980 farms 512,0 refunds 1")]
    [InlineData("move", "move", "true move 1000/1000 move800 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "move", "false build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("remove", "move", "false build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("cancel", "move", "true move 1000/1000 move700 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("build", "build", "true build 920/980 build512 1000/1000 | end none 920/980 farms 512,0 refunds 1")]
    [InlineData("move", "build", "true move 1000/1000 move800 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "build", "false build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("remove", "build", "false build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    public void An_order_replacing_a_build_order_gives_way_to_one_given_as_the_cost_comes_back(string act, string outer, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, $$"""
            farm(0, 0)
            local said = ""
            on(EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER, function()
                said = said .. " " .. (GetIssuedOrderId() == FourCC("hhou") and "build" or "move") .. math.floor(GetOrderPointX()) .. " " .. state()
            end)
            refunded(act)
            local taken
            if "{{outer}}" == "build" then taken = farm(0, 512) else taken = IssuePointOrder(w, "move", 700, 300) end
            print(tostring(taken) .. " " .. order() .. " " .. state() .. said)
            """, 14));

    // Its cost doesn't come back for the older order's, so the move there isn't given
    [Fact]
    public void A_build_order_given_as_a_cost_comes_back_is_paid_once_and_not_given_back() =>
        Assert.Equal(["build 920/980", "end none 920/980 farms 0,512 refunds 1"], Run("move", """
            farm(0, 0)
            refunded(function()
                refunded(act)
                farm(0, 512)
            end)
            farm(512, 512)
            print(order() .. " " .. state())
            """, 14));

    [Theory]
    [InlineData("build", "true build 920/980 | end none 920/980 farms 512,0 refunds 1")]
    [InlineData("move", "true move 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "true build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("remove", "true build 1000/1000 | end none 1000/1000 farms refunds 1 gone")]
    public void What_an_action_does_as_the_gold_is_paid_leaves_no_cost_behind(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            once(PLAYER_STATE_RESOURCE_GOLD, 920, act)
            print(tostring(farm(0, 0)) .. " " .. order() .. " " .. state())
            """, 14));

    [Theory]
    [InlineData("build", "build 920/980 2 | build 920/980 2 | end none 920/980 farms 512,0 refunds 1")]
    [InlineData("move", "move 1000/1000 2 | move 1000/1000 2 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "none 1000/1000 1 | none 1000/1000 1 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("remove", "none 1000/1000 1 | none 1000/1000 0 | end none 1000/1000 farms refunds 1 gone")]
    public void An_order_given_as_a_build_order_ends_is_not_replaced_by_the_queued_one(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            SetUnitX(w, 400)
            SetUnitY(w, 0)
            farm(0, 0)
            BlzQueuePointOrderById(w, 851986, 400, 900)
            CreateUnit(Player(1), FourCC("hhou"), 0, 0, 0)
            refunded(function()
                act()
                print(order() .. " " .. state() .. " " .. BlzGetUnitOrderCount(w))
                TimerStart(CreateTimer(), 0.5, false, function() print(order() .. " " .. state() .. " " .. BlzGetUnitOrderCount(w)) end)
            end)
            """, 18));

    [Fact]
    public void An_order_queued_as_a_stopped_builder_s_cost_comes_back_stays_in_the_queue() =>
        Assert.Equal(["2", "2 move 1000/1000", "end move 1000/1000 farms refunds 1"], Run("move", """
            farm(0, 0)
            BlzQueuePointOrderById(w, 851986, 400, 900)
            refunded(function()
                act()
                BlzQueueImmediateOrderById(w, 851993)
                print(BlzGetUnitOrderCount(w))
            end)
            BlzUnitForceStopOrder(w, true)
            print(BlzGetUnitOrderCount(w) .. " " .. order() .. " " .. state())
            """, 0.5));

    [Theory]
    [InlineData("none", "harvest 1010/1000 | end none 1010/1000 farms refunds 0")]
    [InlineData("cancel", "harvest 1010/1000 | end none 1010/1000 farms refunds 0")]
    [InlineData("build", "build 930/980 | end none 930/980 farms 512,0 refunds 0")]
    [InlineData("move", "move 1010/1000 | end none 1010/1000 farms refunds 0")]
    [InlineData("kill", "returnresources 1010/1000 | end none 1010/1000 farms refunds 0 gone")]
    [InlineData("remove", "none 1010/1000 | end none 1010/1000 farms refunds 0 gone")]
    public void An_order_given_as_gold_comes_in_stays_and_the_load_comes_in_once(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            CreateUnit(p, FourCC("htow"), 1400, 300, 0)
            local mine = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("ngol"), 600, 300, 0)
            SetResourceAmount(mine, 10)
            once(PLAYER_STATE_RESOURCE_GOLD, 1010, function()
                SetResourceAmount(mine, 10)
                act()
                TimerStart(CreateTimer(), 0.1, false, function()
                    print(order() .. " " .. state())
                    SetResourceAmount(mine, 0)
                end)
            end)
            IssueTargetOrder(w, "harvest", mine)
            """, 25));

    [Theory]
    [InlineData("build", "build 920/990 | end none 920/990 farms 512,0 refunds 0")]
    [InlineData("move", "move 1000/1010 | end none 1000/1010 farms refunds 0")]
    [InlineData("kill", "returnresources 1000/1010 | end none 1000/1010 farms refunds 0 gone")]
    [InlineData("remove", "none 1000/1010 | end none 1000/1010 farms refunds 0 gone")]
    public void An_order_given_as_lumber_comes_in_stays_and_the_load_comes_in_once(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            CreateUnit(p, FourCC("htow"), 1400, 300, 0)
            local tree = CreateDestructable(FourCC("LTlt"), 700, 300, 0, 1, 0)
            SetDestructableLife(tree, 20)
            once(PLAYER_STATE_RESOURCE_LUMBER, 1010, function()
                act()
                TimerStart(CreateTimer(), 0.1, false, function() print(order() .. " " .. state()) end)
            end)
            IssueTargetOrder(w, "harvest", tree)
            """, 28));

    [Fact]
    public void A_worker_told_to_build_as_soon_as_its_load_pays_for_it_builds() =>
        Assert.Equal(["85/1000", "build 5/980", "end none 5/980 farms 512,0 refunds 0"], Run("build", """
            CreateUnit(p, FourCC("htow"), 1400, 300, 0)
            local mine = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("ngol"), 600, 300, 0)
            SetResourceAmount(mine, 1000)
            SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 75)
            local t = CreateTrigger()
            TriggerRegisterPlayerStateEvent(t, p, PLAYER_STATE_RESOURCE_GOLD, GREATER_THAN_OR_EQUAL, 80)
            TriggerAddAction(t, function()
                DisableTrigger(t)
                print(state())
                act()
                TimerStart(CreateTimer(), 0.1, false, function() print(order() .. " " .. state()) end)
            end)
            IssueTargetOrder(w, "harvest", mine)
            """, 25));

    [Theory]
    [InlineData("none", "returnresources 1000/1000 | none 1000/1001 | end none 1000/1001 farms refunds 0")]
    [InlineData("build", "build 920/980 | none 920/980 | end none 920/981 farms 512,0 refunds 0")]
    [InlineData("move", "move 1000/1000 | none 1000/1000 | end none 1000/1001 farms refunds 0")]
    [InlineData("kill", "harvest 1000/1000 | none 1000/1000 | end none 1000/1000 farms refunds 0 gone")]
    [InlineData("remove", "none 1000/1000 | none 1000/1000 | end none 1000/1000 farms refunds 0 gone")]
    public void An_order_given_as_a_tree_falls_stays_and_its_lumber_is_carried_once(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            CreateUnit(p, FourCC("htow"), 1400, 300, 0)
            local tree = CreateDestructable(FourCC("LTlt"), 700, 300, 0, 1, 0)
            SetDestructableLife(tree, 1)
            local t = CreateTrigger()
            TriggerRegisterDeathEvent(t, tree)
            TriggerAddAction(t, function()
                act()
                TimerStart(CreateTimer(), 0, false, function() print(order() .. " " .. state()) end)
                TimerStart(CreateTimer(), 13, false, function()
                    print(order() .. " " .. state())
                    IssueImmediateOrder(w, "returnresources")
                end)
            end)
            IssueTargetOrder(w, "harvest", tree)
            """, 24));

    [Theory]
    [InlineData("none", "true none 1000/1000 true queued 0 loaded 1000/1000 then 0 | end none 1000/1000 farms refunds 1")]
    [InlineData("build", "false build 920/980 false queued 2 then 2 | end none 920/980 farms 512,0 refunds 1")]
    [InlineData("move", "false move 1000/1000 false queued 2 then 2 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "false none 1000/1000 false queued 0 then 0 | end none 1000/1000 farms refunds 1 gone")]
    [InlineData("remove", "false none 1000/1000 false queued 0 then 0 | end none 1000/1000 farms refunds 1 gone")]
    public void A_builder_given_an_order_as_its_cost_comes_back_is_not_loaded(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, $$"""
            local ship = CreateUnit(p, FourCC("hbot"), 850, 300, 0)
            local said = ""
            on(EVENT_PLAYER_UNIT_LOADED, function() said = said .. " loaded " .. state() end)
            farm(0, 0)
            BlzQueuePointOrderById(w, 851986, 100, 100)
            refunded(function()
                act()
                if "{{act}}" ~= "none" then BlzQueuePointOrderById(w, 851986, 400, 900) end
                said = said .. " queued " .. BlzGetUnitOrderCount(w)
            end)
            print(tostring(IssueTargetOrder(ship, "load", w)) .. " " .. order() .. " " .. state() .. " " .. tostring(IsUnitInTransport(w, ship)) .. said .. " then " .. BlzGetUnitOrderCount(w))
            """, 14));

    [Theory]
    [InlineData("none", "effect bolt | true thunderbolt 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("move", "true move 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("holybolt", "effect heal | true holybolt 1000/1000 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "false build 1000/1000 | end none 1000/1000 farms refunds 1")]
    public void A_spell_s_order_that_gives_way_casts_nothing(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, $$"""
            acts.holybolt = function() IssueTargetOrder(w, "holybolt", w) end
            local foe = CreateUnit(Player(1), FourCC("hfoo"), 900, 300, 0)
            UnitAddItemById(w, FourCC("ankh"))
            on(EVENT_PLAYER_UNIT_SPELL_EFFECT, function() print("effect " .. (GetSpellAbilityId() == FourCC("AHtb") and "bolt" or "heal")) end)
            farm(0, 0)
            refunded(act)
            print(tostring(IssueTargetOrder(w, "thunderbolt", foe)) .. " " .. order() .. " " .. state())
            -- the engine rests while nothing moves, and the hero comes back 2 s later
            TimerStart(CreateTimer(), 3, false, function() IssuePointOrder(foe, "move", 900, 400) end)
            """, 6, "Hpal"));

    [Theory]
    [InlineData("none", "effect item | use Wand | true none 1000/1000 | charges 2 | end none 1000/1000 farms refunds 1")]
    [InlineData("move", "true move 1000/1000 | charges 3 | end none 1000/1000 farms refunds 1")]
    [InlineData("thunderbolt", "effect bolt | true thunderbolt 1000/1000 | charges 3 | end none 1000/1000 farms refunds 1")]
    [InlineData("kill", "use Ankh | false build 1000/1000 | charges 3 | end none 1000/1000 farms refunds 1")]
    public void An_item_s_use_that_gives_way_uses_nothing_and_a_spell_given_then_is_its_own(string act, string lines) =>
        Assert.Equal(lines.Split(" | "), Run(act, """
            local foe = CreateUnit(Player(1), FourCC("hfoo"), 900, 300, 0)
            acts.thunderbolt = function() IssueTargetOrder(w, "thunderbolt", foe) end
            local i = UnitAddItemById(w, FourCC("wand"))
            UnitAddItemById(w, FourCC("ankh"))
            on(EVENT_PLAYER_UNIT_SPELL_EFFECT, function() print("effect " .. (GetSpellAbilityId() == FourCC("AHtb") and "bolt" or "item")) end)
            on(EVENT_PLAYER_UNIT_USE_ITEM, function() print("use " .. GetItemName(GetManipulatedItem())) end)
            farm(0, 0)
            refunded(act)
            print(tostring(UnitUseItemTarget(w, i, foe)) .. " " .. order() .. " " .. state())
            TimerStart(CreateTimer(), 3, false, function() IssuePointOrder(foe, "move", 900, 400) end)
            TimerStart(CreateTimer(), 5, false, function() print("charges " .. GetItemCharges(i)) end)
            """, 6, "Hpal"));
}
