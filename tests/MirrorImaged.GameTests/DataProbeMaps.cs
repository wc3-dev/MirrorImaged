using War3Net.Build;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Build.Object;
using War3Net.Build.Script;
using War3Net.Common.Extensions;

namespace MirrorImaged.GameTests;

// The maps of W2-1's probes (facts, "The game's data"), each the probe map changed (ProbeComparison.Change).
public static class DataProbeMaps
{
    /// <summary>The probe map (info format 28, which has no data version, and the Default data set) with the melee flag.</summary>
    public static void Melee(Map map) => map.Info!.MapFlags |= MapFlags.MeleeMap;

    /// <summary>The probe map with the melee flag in info format 31, as World Editor 2.0 writes it, The Frozen Throne's data.</summary>
    public static void FrozenThroneMelee(Map map)
    {
        Melee(map);
        var info = map.Info!;
        info.FormatVersion = MapInfoFormatVersion.v31;
        info.GameDataVersion = GameDataVersion.TFT;
        info.Players[0].EnemyLowPriorityFlags = new Bitmask32(0);
        info.Players[0].EnemyHighPriorityFlags = new Bitmask32(0);
    }

    /// <summary>The probe map in info format 31 with Forsaken Kingdom's data version, the base tables, not melee.</summary>
    public static void ForsakenKingdom(Map map)
    {
        FrozenThroneMelee(map);
        map.Info!.GameDataVersion = GameDataVersion.Unset;
        map.Info.MapFlags &= ~MapFlags.MeleeMap;
    }

    /// <summary>W1-9's map with a computer (D140), its computer named <c>TRIGSTR_001</c>, string 1 "The Horde".</summary>
    public static void Names(Map map)
    {
        map.Info!.Players.Single(player => player.Id == 1).Name = "TRIGSTR_001";
        map.TriggerStrings = new TriggerStrings { Strings = { String(1, "The Horde") } };
    }

    /// <summary>
    /// The data and tags probes' map: slot 0 named <c>TRIGSTR_001</c> and a computer slot 2 named <c>TRIGSTR_002</c> in
    /// <c>war3map.w3i</c>, the computer seated in <c>config</c>, four strings in <c>war3map.wts</c>, hfoo renamed
    /// <c>TRIGSTR_003</c>, hkni renamed in the object data and again in the skin file, h000 made from hfoo, Holy Light's
    /// level 1 healing 250, Rhme given 5 levels and R000 made from Rhme. Each object has one set flag, 0, as World
    /// Editor writes it (the facts: a run without, whose ids were also reversed, closed the game).
    /// </summary>
    public static void Data(Map map)
    {
        var info = map.Info!;
        info.Players[0].Name = "TRIGSTR_001";
        info.Players.Add(new PlayerData
        {
            Id = 2, Controller = PlayerController.Computer, Race = PlayerRace.Orc, Name = "TRIGSTR_002",
            AllyLowPriorityFlags = new Bitmask32(0), AllyHighPriorityFlags = new Bitmask32(0),
            EnemyLowPriorityFlags = new Bitmask32(0), EnemyHighPriorityFlags = new Bitmask32(0),
        });
        info.Forces[0].Players = new Bitmask32(0b101);
        // config seats the computer as World Editor's InitCustomPlayerSlots does: the lobby takes config's slots (facts).
        map.Script = map.Script!.Replace("SetPlayers(1)", "SetPlayers(2)").Replace("    InitGenericPlayerSlots()", """
                DefineStartLocation(1, 0.0, 0.0)
                SetPlayerStartLocation(Player(2), 1)
                SetPlayerColor(Player(2), ConvertPlayerColor(2))
                SetPlayerRacePreference(Player(2), RACE_PREF_ORC)
                SetPlayerRaceSelectable(Player(2), false)
                SetPlayerController(Player(2), MAP_CONTROL_COMPUTER)
                InitGenericPlayerSlots()
            """);
        map.TriggerStrings = new TriggerStrings
        {
            Strings =
            {
                String(0, "Zero String"), String(1, "Probe Alpha"), String(2, "The Horde"), String(3, "Probe Footman"),
                String(4, "Fourth string"), String(5, "42"),
            },
        };
        map.UnitObjectData = new UnitObjectData(ObjectDataFormatVersion.v3)
        {
            BaseUnits = { Named("hfoo", "TRIGSTR_003"), Named("hkni", "Main Knight") },
            NewUnits = { new SimpleObjectModification { OldId = Id("hfoo"), NewId = Id("h000"), Unk = { 0 } } },
        };
        map.UnitSkinObjectData = new UnitObjectData(ObjectDataFormatVersion.v3) { BaseUnits = { Named("hkni", "Skin Knight") } };
        map.AbilityObjectData = new AbilityObjectData(ObjectDataFormatVersion.v3)
        {
            BaseAbilities =
            {
                new LevelObjectModification
                {
                    OldId = Id("AHhb"),
                    Unk = { 0 },
                    Modifications = { new LevelObjectDataModification { Id = Id("Hhb1"), Type = ObjectDataType.Unreal, Value = 250f, Level = 1, Pointer = 1 } },
                },
            },
        };
        map.UpgradeObjectData = new UpgradeObjectData(ObjectDataFormatVersion.v3)
        {
            BaseUpgrades =
            {
                new LevelObjectModification
                {
                    OldId = Id("Rhme"),
                    Unk = { 0 },
                    Modifications = { new LevelObjectDataModification { Id = Id("glvl"), Type = ObjectDataType.Int, Value = 5 } },
                },
            },
            NewUpgrades = { new LevelObjectModification { OldId = Id("Rhme"), NewId = Id("R000"), Unk = { 0 } } },
        };
    }

    /// <summary>
    /// The probe map with copies of Item Heal/Mana Regain (A008: 500 and 200) and Item Permanent Life Gain (A009: 100), and of the
    /// Potion of Healing with both, in either order (I000 and I001), and with the heal alone (I002).
    /// </summary>
    public static void TwoAbilities(Map map)
    {
        map.AbilityObjectData = new AbilityObjectData(ObjectDataFormatVersion.v3)
        {
            NewAbilities =
            {
                Ability("AIre", "A008", ("Ihps", 1, 500), ("Imps", 2, 200)),
                Ability("AImh", "A009", ("Ilif", 1, 100)),
            },
        };
        map.ItemObjectData = new ItemObjectData(ObjectDataFormatVersion.v3)
        {
            NewItems = { Potion("I000", "A008,A009"), Potion("I001", "A009,A008"), Potion("I002", "A008") },
        };
    }

    // A copy of an ability, each field an integer of its first level at its data column (1 is A)
    static LevelObjectModification Ability(string from, string id, params (string Field, int Column, int Value)[] fields)
    {
        var ability = new LevelObjectModification { OldId = Id(from), NewId = Id(id), Unk = { 0 } };
        foreach (var (field, column, value) in fields)
            ability.Modifications.Add(new LevelObjectDataModification { Id = Id(field), Type = ObjectDataType.Int, Value = value, Level = 1, Pointer = column });
        return ability;
    }

    static SimpleObjectModification Potion(string id, string abilities) => new()
    {
        OldId = Id("phea"),
        NewId = Id(id),
        Unk = { 0 },
        Modifications = { new SimpleObjectDataModification { Id = Id("iabi"), Type = ObjectDataType.String, Value = abilities } },
    };

    static TriggerString String(uint key, string value) => new() { Key = key, Value = value };

    static SimpleObjectModification Named(string id, string name) => new()
    {
        OldId = Id(id),
        Unk = { 0 },
        Modifications = { new SimpleObjectDataModification { Id = Id("unam"), Type = ObjectDataType.String, Value = name } },
    };

    static int Id(string id) => id.FromRawcode();
}
