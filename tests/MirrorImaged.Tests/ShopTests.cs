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

    static StandardData Standard() => new StandardData()
        .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=420;umpm=0;umpi=0;umvs=270;umvt=foot;ugol=135;ufoo=2;uaen=0;ucol=31"))
        .Add(ObjectKind.Unit, "nmrk", Values("unam=Marketplace;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea;uabi=Apit,Asid;ucol=80"))
        .Add(ObjectKind.Unit, "ngme", Values("unam=Goblin Merchant;uhpm=1500;umpm=0;umpi=0;ubdg=1;umvs=0;usei=phea;ucol=80"))
        .Add(ObjectKind.Ability, "Asid", Values("anam=Sell Items;alev=1"))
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
    public void A_player_buys_an_item_from_a_shop_for_its_price_when_a_unit_of_it_is_near_and_a_unit_from_a_tavern()
    {
        var lines = Run("""
            local shop, tavern = CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("nmrk"), 0, 0, 0), CreateUnit(Player(PLAYER_NEUTRAL_PASSIVE), FourCC("ntav"), 2000, 0, 0)
            local far = CreateUnit(Player(0), FourCC("hfoo"), 4000, 4000, 0)
            local t, u = CreateTrigger(), CreateTrigger()
            TriggerRegisterPlayerUnitEvent(t, Player(0), EVENT_PLAYER_UNIT_SELL_ITEM, nil)
            TriggerAddAction(t, function() print("item", GetItemName(GetSoldItem()), GetUnitName(GetSellingUnit()), GetUnitName(GetBuyingUnit())) end)
            TriggerRegisterPlayerUnitEvent(u, Player(0), EVENT_PLAYER_UNIT_SELL, nil)
            TriggerAddAction(u, function() print("unit", GetUnitName(GetSoldUnit()), GetUnitName(GetSellingUnit()), GetUnitName(GetBuyingUnit())) end)
            print("no one near", IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            local buyer = CreateUnit(Player(0), FourCC("hfoo"), 100, 0, 0)
            print("bought", IssueNeutralImmediateOrderById(Player(0), shop, FourCC("phea")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD), UnitItemInSlot(buyer, 0) ~= nil)
            SetUnitPosition(buyer, 2100, 0)
            print("recruited", IssueNeutralImmediateOrderById(Player(0), tavern, FourCC("hfoo")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            print("poor", IssueNeutralImmediateOrderById(Player(0), tavern, FourCC("hfoo")), GetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD))
            """, 2);

        Assert.Equal(["no one near\tfalse\t300", "item\tPotion of Healing\tMarketplace\tFootman", "bought\ttrue\t200\tfalse", "unit\tFootman\tTavern\tFootman", "recruited\ttrue\t65", "poor\tfalse\t65"], lines);
    }

    // probe items-stock: a good added to a shop with Sell Items comes on sale once the game is 2 s old, as many times as its stock says, and the data's goods stay
    [Fact]
    public void A_good_added_to_a_shops_stock_is_sold_from_two_seconds_into_the_game_as_many_times_as_its_stock_says()
    {
        var lines = Run("""
            local shop = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("nmrk"), 0, 0, 0)
            local claws, potion = FourCC("ratc"), FourCC("phea")
            SetPlayerState(Player(0), PLAYER_STATE_RESOURCE_GOLD, 1000)
            CreateUnit(Player(0), FourCC("hfoo"), 100, 0, 0)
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
            CreateUnit(Player(0), FourCC("hfoo"), 100, 0, 0)
            CreateUnit(Player(0), FourCC("hfoo"), 2100, 0, 0)
            local claws = FourCC("ratc")
            AddItemToAllStock(claws, 3, 3)
            local later
            TimerStart(CreateTimer(), 1, false, function()
                later = CreateUnit(Player(PLAYER_NEUTRAL_AGGRESSIVE), FourCC("nmrk"), 4000, 0, 0)
                CreateUnit(Player(0), FourCC("hfoo"), 4100, 0, 0)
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
