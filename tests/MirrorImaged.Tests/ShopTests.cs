using MirrorImaged.Data;

namespace MirrorImaged.Tests;

/// <summary>A shop sells the items and units it lists to a player with a unit near, for the price, and fires the sell events.</summary>
public sealed class ShopTests : IDisposable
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
        var data = Objects();
        foreach (var (id, field) in new (string, Field)[]
        {
            ("code", new("code", PerLevel.None, -1)), ("aran", new("Rng", PerLevel.Column, -1, "unreal")), ("Neu1", new("DataA", PerLevel.Column, -1, "unreal")), ("Neu2", new("DataB", PerLevel.Column, -1, "int")),
        })
            data.Add(ObjectKind.Ability, id, field);
        return data;
    }

    static StandardData Objects() => new StandardData()
        .Add(ObjectKind.Ability, "Aneu", Values("anam=Select Hero;alev=1;code=Aneu;aran:1=350;Neu1:1=450;Neu2:1=1"))
        .Add(ObjectKind.Ability, "Ane2", Values("anam=Select Unit;alev=1;code=Aneu;aran:1=350;Neu1:1=450;Neu2:1=16"))
        .Add(ObjectKind.Unit, "ncmp", Values("unam=Other Interaction;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea;uabi=Ane2;ucol=80"))
        .Add(ObjectKind.Unit, "nabi", Values("unam=No Interaction;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea;ucol=80"))
        .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umpm=0;umpi=0;umvs=270;umvt=foot;ugol=135;ufoo=2;uaen=0;ucol=31"))
        .Add(ObjectKind.Unit, "nmrk", Values("unam=Marketplace;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea;uabi=Apit,Asid,Aneu;ucol=80"))
        .Add(ObjectKind.Unit, "ngme", Values("unam=Goblin Merchant;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea,bspd,stwp;ucol=80"))
        .Add(ObjectKind.Ability, "Asid", Values("anam=Sell Items;alev=1"))
        .Add(ObjectKind.Ability, "AInv", Values("anam=Inventory;alev=1"))
        .Add(ObjectKind.Ability, "AIni", Values("anam=Extended Inventory;alev=1"))
        .Add(ObjectKind.Item, "bspd", Item("unam=Boots of Speed;igol=10;ilum=0;isst=0;istr=5;isto=1"))
        .Add(ObjectKind.Item, "stwp", Item("unam=Scroll of Town Portal;igol=10;ilum=0;isst=4;istr=5;isto=2"))
        .Add(ObjectKind.Item, "rde1", Item("unam=Ring of Protection;igol=50;ilum=0"))
        .Add(ObjectKind.Item, "ratc", Item("unam=Claws of Attack;igol=50;ilum=0;iabi=AIat"))
        .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;upro=Granis;uhpm=100;umpm=0;umpi=100;ustr=22;uagi=13;uint=17;ustp=2.7;uagp=1.5;uinp=1.8;umvs=320;uaen=0;ucol=31;udef=2"))
        .Add(ObjectKind.Ability, "Apit", Values("anam=Pawn Item;alev=1"))
        .Add(ObjectKind.Unit, "ntav", Values("unam=Tavern;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;useu=hfoo;ucol=80"))
        .Add(ObjectKind.Item, "phea", Item("unam=Potion of Healing;igol=100;ilum=0;iabi=AIh1"));

    List<string> Run(string main, double seconds)
    {
        using var simulation = Simulation.Load(_maps.Build($$"""
            function config() end
            function main()
                SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD, 300)
                SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_FOOD_CAP, 20)
            {{main}}
            end
            """), "", data: Standard());
        simulation.Advance(TimeSpan.FromSeconds(seconds));
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..])];
    }

    [Fact]
    public void A_player_buys_an_item_from_a_shop_for_its_price_when_a_hero_of_it_is_near_and_a_unit_from_a_tavern()
    {
        var lines = Run("""
            local shop, tavern = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0), CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("ntav"), 2000, 0, 0)
            local far = CreateUnit(Player(0), FourCC("hfoo"), 4000, 4000, 0)
            TimerStart(CreateTimer(), 3, false, function()
            local t, u = CreateTrigger(), CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(PLAYER_NEUTRAL_PASSIVE), EVENT_PLAYER_UNIT_SELL_ITEM, nil)
            TriggerAddAction(t, function() print("item", GetItemName(GetSoldItem()), GetUnitName(GetSellingUnit()), GetUnitName(GetBuyingUnit())) end)
            TriggerRegisterPlayerUnitEvent(u, Player(0), EVENT_PLAYER_UNIT_SELL, nil)
            TriggerAddAction(u, function() print("unit", GetUnitName(GetSoldUnit()), GetUnitName(GetSellingUnit()), GetUnitName(GetBuyingUnit())) end)
            print("no one near", IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            local buyer = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            print("bought", IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD), UnitItemInSlot(buyer, 0) ~= nil)
            SetUnitPosition(buyer, 2100, 0)
            print("recruited", IssueNeutralImmediateOrderById(Player(0), tavern, FourCC("hfoo")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            print("poor", IssueNeutralImmediateOrderById(Player(0), tavern, FourCC("hfoo")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            end)
            """, 4);

        Assert.Equal(["no one near\tfalse\t300", "item\tPotion of Healing\tMarketplace\tPaladin", "bought\ttrue\t200\ttrue", "unit\tFootman\tTavern\tPaladin", "recruited\ttrue\t65", "poor\tfalse\t65"], lines);
    }

    // probe items-shop-sales: an item's sell event is for the shop's owner, not the buyer's player, before the buyer picks the item up, with the gold taken; the
    // item is owned by no unit yet, and GetManipulatedItem is nil
    [Fact]
    public void An_items_sell_event_is_the_shops_owners_and_comes_before_the_pick_up()
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local function gold() return GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD) end
            for _, n in ipairs({ 0, PLAYER_NEUTRAL_PASSIVE }) do
                local t = CreateTrigger()
                TriggerRegisterPlayerUnitEvent(t, Player(n), EVENT_PLAYER_UNIT_SELL_ITEM, nil)
                TriggerAddAction(t, function()
                    local i = GetSoldItem()
                    print("sell " .. (n == 0 and "buyer" or "owner"), GetTriggerUnit() == shop, GetSellingUnit() == shop, GetBuyingUnit() == hero, IsItemOwned(i), GetManipulatedItem(), gold())
                end)
            end
            local p = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(p, Player(0), EVENT_PLAYER_UNIT_PICKUP_ITEM, nil)
            TriggerAddAction(p, function() print("pick", IsItemOwned(GetManipulatedItem()), gold()) end)
            TimerStart(CreateTimer(), 3, false, function()
                print(IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), UnitItemInSlot(hero, 0) ~= nil)
            end)
            """, 4);

        Assert.Equal(["sell owner\ttrue\ttrue\ttrue\tfalse\tnil\t200", "pick\ttrue\t200", "true\ttrue"], lines);
    }

    // An action inside the sell event that removes the item leaves nothing to pick up
    [Fact]
    public void An_item_removed_inside_its_sell_event_is_not_picked_up()
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(PLAYER_NEUTRAL_PASSIVE), EVENT_PLAYER_UNIT_SELL_ITEM, nil)
            TriggerAddAction(t, function() RemoveItem(GetSoldItem()) end)
            TimerStart(CreateTimer(), 3, false, function()
                print(IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), UnitItemInSlot(hero, 0))
            end)
            """, 4);

        Assert.Equal(["true\tnil"], lines);
    }

    // game-facts, 11-11: a hero with six full slots and no bag is refused, with no event, no item made and no gold taken; with a bag it goes there
    [Fact]
    public void A_buyer_with_no_room_is_refused_and_one_with_a_bag_buys_into_it()
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            for _ = 1, 6 do UnitAddItemById(hero, FourCC("ratc")) end
            local events = 0
            for _, e in ipairs({ EVENT_PLAYER_UNIT_SELL_ITEM, EVENT_PLAYER_UNIT_PICKUP_ITEM }) do
                local t = CreateTrigger()
                for _, n in ipairs({ 0, PLAYER_NEUTRAL_PASSIVE }) do TriggerRegisterPlayerUnitEvent(t, Player(n), e, nil) end
                TriggerAddAction(t, function() events = events + 1 end)
            end
            local function buy()
                local ground = 0
                local bought = IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea"))
                EnumItemsInRect(GetWorldBounds(), nil, function() ground = ground + 1 end)
                print(bought, events, ground, GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD), IsItemInBag(UnitItemInBagSlot(hero, 0)), UnitInventorySize(hero))
            end
            TimerStart(CreateTimer(), 3, false, function()
                buy()
                UnitAddAbility(hero, FourCC("AIni"))
                buy()
            end)
            """, 4);

        Assert.Equal(["false\t0\t0\t300\tfalse\t6", "true\t2\t0\t200\ttrue\t6"], lines);
    }

    // A shop of the game's start or one made later sells nothing 2 s after it was made, and its own goods and an added one at 2.1 s (probe items-shop-times:
    // at 2.05 s). One that has stood for longer sells an added good at once, and again in the same instant
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void A_shop_sells_its_goods_and_the_added_ones_two_seconds_after_it_was_made(int at)
    {
        var lines = Run($$"""
            SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD, 1000)
            local function open()
                local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
                CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
                local own, claws, armor = FourCC("phea"), FourCC("ratc"), FourCC("rde1")
                local function buy(i) return IssueNeutralImmediateOrderById(Player(0), shop, i) end
                AddItemToStock(shop, claws, 1, 1)
                for _, t in ipairs({ 0.5, 0.85, 2 }) do TimerStart(CreateTimer(), t, false, function() print(t, buy(own), buy(claws)) end) end
                TimerStart(CreateTimer(), 2.1, false, function()
                    print(2.1, buy(own), buy(claws), buy(claws))
                    AddItemToStock(shop, armor, 2, 2)
                    print("added", buy(armor), buy(armor), buy(armor))
                end)
            end
            if {{at}} == 0 then open() else TimerStart(CreateTimer(), {{at}}, false, open) end
            """, at + 3);

        Assert.Equal(["0.5\tfalse\tfalse", "0.85\tfalse\tfalse", "2\tfalse\tfalse", "2.1\ttrue\ttrue\tfalse", "added\ttrue\ttrue\tfalse"], lines);
    }

    // The rule that fits both the 2 s of a hero made with its shop and the buy taken at 0.8 s (game-facts, 11-08, its hero's age not written): an older hero at a new
    // shop buys from just after 0.5 s, and a new hero at an older shop at once. Neither is measured on its own
    [Fact]
    public void Only_a_shop_and_a_hero_that_are_both_new_are_refused_for_two_seconds()
    {
        var lines = Run("""
            SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD, 1000)
            local potion = FourCC("phea")
            local old = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 2000, 0, 0)
            CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            TimerStart(CreateTimer(), 5, false, function()
                local new = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
                CreateUnit(Player(0), FourCC("Hpal"), 2100, 0, 0)
                print("new hero", IssueNeutralImmediateOrderById(Player(0), old, potion))
                for _, t in ipairs({ 0.5, 0.8 }) do
                    TimerStart(CreateTimer(), t, false, function() print("new shop", t, IssueNeutralImmediateOrderById(Player(0), new, potion)) end)
                end
            end)
            """, 7);

        Assert.Equal(["new hero\ttrue", "new shop\t0.5\tfalse", "new shop\t0.8\ttrue"], lines);
    }

    // probe items-shop-sales: at a Marketplace, whose Neutral Building ability has interaction type 1, a footman doesn't buy, with an inventory or without, also when
    // it stands nearer. The hero must be nearer than the ability's range of 350: the game refused one down to 350, 0.5 s after each step nearer, and sold at
    // 300. The activation radius, 450, fits only with a delay that isn't measured
    [Theory]
    [InlineData("hfoo", 100, false)]
    [InlineData("Hpal", 100, true)]
    [InlineData("Hpal", 349, true)]
    [InlineData("Hpal", 350, false)]
    [InlineData("Hpal", 449, false)]
    [InlineData("Hpal", 1000, false)]
    public void Only_a_hero_nearer_than_the_range_buys_at_a_hero_shop(string unit, int away, bool buys)
    {
        var lines = Run($$"""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local near = CreateUnit(Player(0), FourCC("hfoo"), 0, 200, 0)
            UnitAddAbility(near, FourCC("AInv"))
            local u = CreateUnit(Player(0), FourCC("{{unit}}"), {{away}}, 0, 0)
            TimerStart(CreateTimer(), 3, false, function()
                print(IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), UnitItemInSlot(u, 0) ~= nil, UnitInventorySize(near), UnitItemInSlot(near, 0), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            end)
            """, 4);

        Assert.Equal([buys ? "true\ttrue\t6\tnil\t200" : "false\tfalse\t6\tnil\t300"], lines);
    }

    // Not measured, so not refused: a footman at a shop with another interaction type (a camp's is 16) or without the ability
    [Theory]
    [InlineData("ncmp")]
    [InlineData("nabi")]
    public void A_footman_buys_at_a_shop_of_another_kind(string type)
    {
        var lines = Run($$"""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("{{type}}"), 0, 0, 0)
            local u = CreateUnit(Player(0), FourCC("hfoo"), 100, 0, 0)
            UnitAddAbility(u, FourCC("AInv"))
            TimerStart(CreateTimer(), 3, false, function()
                print(IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), UnitItemInSlot(u, 0) ~= nil)
            end)
            """, 4);

        Assert.Equal(["true\ttrue"], lines);
    }

    // probe items-shop-sales: the nearest hero is the buyer, so with a full one nearer an empty one farther off doesn't buy. The game's was made 0.5 s before;
    // the same goes for an older one here
    [Theory]
    [InlineData(0)]
    [InlineData(2.5)]
    public void A_full_hero_nearer_is_refused_whatever_stands_farther_off(double made)
    {
        var lines = Run($$"""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local full, empty = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0), nil
            for _ = 1, 6 do UnitAddItemById(full, FourCC("ratc")) end
            TimerStart(CreateTimer(), {{made.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, false, function() empty = CreateUnit(Player(0), FourCC("Hpal"), 0, 250, 0) end)
            TimerStart(CreateTimer(), 3, false, function()
                print(IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), UnitItemInSlot(empty, 0), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            end)
            """, 4);

        Assert.Equal(["false\tnil\t300"], lines);
    }

    // The shop opens by the age of the unit that buys, the nearest one: a new hero that stands nearest at a new shop is refused, with an older one farther off
    [Fact]
    public void A_shop_not_open_to_the_nearest_hero_doesnt_sell_to_another()
    {
        var lines = Run("""
            local older = CreateUnit(Player(0), FourCC("Hpal"), 200, 0, 0)
            TimerStart(CreateTimer(), 5, false, function()
                local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
                local new = CreateUnit(Player(0), FourCC("Hpal"), -100, 0, 0)
                local function buy() return IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")) end
                TimerStart(CreateTimer(), 1, false, function()
                    print(buy(), UnitItemInSlot(older, 0), UnitItemInSlot(new, 0))
                    RemoveUnit(new)
                    TimerStart(CreateTimer(), 0.1, false, function() print(buy(), UnitItemInSlot(older, 0) ~= nil) end)
                end)
            end)
            """, 7);

        Assert.Equal(["false\tnil\tnil", "true\ttrue"], lines);
    }

    // game-facts, 11-08 (out of stock, one back after its replenish time, not sold before its start), with the counts of the game's data: a neutral shop's own good
    // is sold as often as its stock says. It comes back its replenish time after its own sale, the sooner of the two orders the fact leaves open. The second buy refused
    // in probe items-shop-times fits a stock of 1 but doesn't show it. A player's own shop has no such limit here (not measured)
    [Theory]
    [InlineData("Player(PLAYER_NEUTRAL_PASSIVE)", "true false false|false false|true true false|true false|true true")]
    [InlineData("Player(PLAYER_NEUTRAL_AGGRESSIVE)", "true false false|false false|true true false|true false|true true")]
    [InlineData("Player(1)", "true true true|true true|true true true|true true|true true")]
    public void A_neutral_shops_own_goods_have_a_stock_a_start_and_a_replenish_time(string owner, string bought)
    {
        var lines = Run($$"""
            local shop = CreateUnit({{owner}}, FourCC("ngme"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local function buy(i, n)
                local s = {}
                for k = 1, n do
                    s[k] = tostring(IssueNeutralImmediateOrderById(Player(0), shop, FourCC(i)))
                    RemoveItem(UnitItemInSlot(hero, 0))
                end
                return table.concat(s, " ")
            end
            local log = {}
            local function at(t, i, n) TimerStart(CreateTimer(), t, false, function() log[#log + 1] = buy(i, n) end) end
            at(3, "bspd", 3)
            at(3.5, "stwp", 2)
            at(4.5, "stwp", 3)
            at(8.5, "bspd", 2)
            at(10, "stwp", 2)
            TimerStart(CreateTimer(), 11, false, function() print(table.concat(log, "|")) end)
            """, 12);

        Assert.Equal([bought], lines);
    }

    // Trust-26 and Trust-27: blizzard.j's action takes every item a neutral passive shop sells out of its stock, so an added good is sold once there, and as
    // many times as its stock says by a hostile shop
    [Theory]
    [InlineData("PLAYER_NEUTRAL_PASSIVE", "true\tfalse")]
    [InlineData("PLAYER_NEUTRAL_AGGRESSIVE", "true\ttrue")]
    public void Blizzards_trigger_takes_what_a_passive_shop_sold_out_of_its_stock(string owner, string bought)
    {
        var lines = Run($$"""
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(PLAYER_NEUTRAL_PASSIVE), EVENT_PLAYER_UNIT_SELL_ITEM, nil)
            TriggerAddAction(t, function() RemoveItemFromStock(GetSellingUnit(), GetItemTypeId(GetSoldItem())) end)
            local shop = CreateUnit(Player({{owner}}), FourCC("nmrk"), 0, 0, 0)
            CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            AddItemToAllStock(FourCC("ratc"), 2, 2)
            local function buy() return IssueNeutralImmediateOrderById(Player(0), shop, FourCC("ratc")) end
            TimerStart(CreateTimer(), 3, false, function() print(buy(), buy()) end)
            """, 4);

        Assert.Equal([bought], lines);
    }

    // probe items-stock: a good added to a shop with Sell Items comes on sale once the game is 2 s old, as many times as its stock says, and the data's goods stay
    [Fact]
    public void A_good_added_to_a_shops_stock_is_sold_from_two_seconds_into_the_game_as_many_times_as_its_stock_says()
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("nmrk"), 0, 0, 0)
            local claws, potion = FourCC("ratc"), FourCC("phea")
            SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD, 1000)
            CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local function buy(item) return IssueNeutralImmediateOrderById(Player(0), shop, item) end
            AddItemToStock(shop, claws, 5, 3)
            print("early", buy(claws))
            TimerStart(CreateTimer(), 3, false, function()
                print("3,3", buy(claws), buy(claws), buy(claws), buy(claws))
                AddItemToStock(shop, claws, 0, 2)
                print("0,2", buy(claws))
                AddItemToStock(shop, claws, 2, 2)
                print("2,2", buy(claws), buy(claws), buy(claws))
                AddItemToStock(shop, claws, 1, 2)
                RemoveItemFromStock(shop, claws)
                AddItemToStock(shop, potion, 0, 2)
                RemoveItemFromStock(shop, potion)
                print("removed", buy(claws), "listed", buy(potion))
            end)
            """, 4);

        Assert.Equal(["early\tfalse", "3,3\ttrue\ttrue\ttrue\tfalse", "0,2\tfalse", "2,2\ttrue\ttrue\tfalse", "removed\tfalse\tlisted\ttrue"], lines);
    }

    // probe items-stock: a shop without Sell Items sells no added good; the "all" natives reach the shops there are, not the ones made after
    [Fact]
    public void A_shop_without_sell_items_sells_no_added_good_and_the_all_natives_reach_the_shops_that_stand()
    {
        var lines = Run("""
            local sells = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("nmrk"), 0, 0, 0)
            local merchant = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("ngme"), 2000, 0, 0)
            CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            CreateUnit(Player(0), FourCC("Hpal"), 2100, 0, 0)
            local claws = FourCC("ratc")
            AddItemToAllStock(claws, 3, 3)
            local later
            TimerStart(CreateTimer(), 1, false, function()
                later = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("nmrk"), 4000, 0, 0)
                CreateUnit(Player(0), FourCC("Hpal"), 4100, 0, 0)
            end)
            local function buy(shop) return IssueNeutralImmediateOrderById(Player(0), shop, claws) end
            TimerStart(CreateTimer(), 3, false, function() print(buy(sells), buy(merchant), buy(later)) end)
            TimerStart(CreateTimer(), 3.5, false, function() RemoveItemFromAllStock(claws) end)
            TimerStart(CreateTimer(), 4, false, function() print(buy(sells)) end)
            """, 5);

        Assert.Equal(["true\tfalse\tfalse", "false"], lines);
    }

    // The facts check's sale: nothing inside the call, then the pawn event for the hero that sells, the drop event with the item still in its slot, and the gold after both
    [Theory]
    [InlineData(100)]
    [InlineData(800)]
    public void A_hero_walks_to_a_shop_and_sells_it_an_item_for_half_its_price(int away)
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local item = UnitAddItemById(hero, FourCC("phea"))
            local function gold() return GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD) end
            local t, d = CreateTrigger(), CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(0), EVENT_PLAYER_UNIT_PAWN_ITEM, nil)
            TriggerAddAction(t, function()
                print("pawned", GetUnitName(GetTriggerUnit()), GetItemName(GetSoldItem()), GetUnitName(GetSellingUnit()), GetUnitName(GetBuyingUnit()), GetManipulatedItem(), UnitHasItem(hero, item), gold())
            end)
            TriggerRegisterPlayerUnitEvent(d, Player(0), EVENT_PLAYER_UNIT_DROP_ITEM, nil)
            TriggerAddAction(d, function() print("dropped", UnitHasItem(hero, item), gold()) end)
            print("pawn", UnitDropItemTarget(hero, item, shop), gold(), UnitHasItem(hero, item))
            TimerStart(CreateTimer(), 4, false, function() print("later", gold(), GetItemTypeId(item), GetUnitX(hero) <= 100 + 300 + 80) end)
            """.Replace("100, 0, 0)", away + ", 0, 0)"), 5);

        Assert.Equal([
            "pawn\ttrue\t300\ttrue", "pawned\tPaladin\tPotion of Healing\tPaladin\tMarketplace\tnil\ttrue\t300", "dropped\ttrue\t300", "later\t350\t0\ttrue",
        ], lines);
    }

    // An action that takes the item away inside either event leaves nothing to pay for
    [Theory]
    [InlineData("PAWN")]
    [InlineData("DROP")]
    public void A_sale_whose_item_is_removed_inside_its_events_pays_nothing(string when)
    {
        var lines = Run($$"""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0)
            local hero = CreateUnit(Player(0), FourCC("Hpal"), 100, 0, 0)
            local item = UnitAddItemById(hero, FourCC("phea"))
            local t = CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(0), EVENT_PLAYER_UNIT_{{when}}_ITEM, nil)
            TriggerAddAction(t, function() RemoveItem(item) end)
            UnitDropItemTarget(hero, item, shop)
            TimerStart(CreateTimer(), 1, false, function() print(GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD), GetItemTypeId(item)) end)
            """, 2);

        Assert.Equal(["300\t0"], lines);
    }
}
