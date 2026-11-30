using MirrorImaged.Data;
using War3Net.Build;
using War3Net.Build.Object;
using War3Net.Common.Extensions;

namespace MirrorImaged.Tests;

/// <summary>
/// Effects and passives read the values set on one ability (BlzSetAbility*LevelField), at its level, and no other unit's; passives work for every
/// ability made from their code, and for no other.
/// </summary>
public sealed class EffectFieldTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    static Dictionary<string, string> Values(string pairs) =>
        pairs.Split(';', StringSplitOptions.TrimEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    static Field Column(string column, string type, params string[] specific) =>
        new(column, PerLevel.Column, -1, type, false, specific.Length == 0 ? null : [.. specific.Select(Ids.Of)]);

    const string Spell = "acas:1=0.1;acas:2=0.1;aran:1=900;aran:2=900;acdn:1=0;amcs:1=0;aare:1=200;aare:2=200";

    static StandardData Standard()
    {
        var data = new StandardData();
        foreach (var (id, field) in new (string, Field)[]
        {
            ("alev", new("levels", PerLevel.None, -1, "int")), ("code", new("code", PerLevel.None, -1)), ("aord", new("Order", PerLevel.None, -1, "string")),
            ("acas", Column("Cast", "unreal")), ("aran", Column("Rng", "unreal")), ("aare", Column("Area", "unreal")), ("acdn", Column("Cool", "unreal")),
            ("amcs", Column("Cost", "int")), ("adur", Column("Dur", "unreal")), ("ahdu", Column("HeroDur", "unreal")), ("abuf", Column("BuffID", "buffList")),
            ("Hhb1", Column("DataA", "unreal", "AHhb")), ("Hbz1", Column("DataA", "int", "AHbz")), ("Hbz2", Column("DataB", "unreal", "AHbz")),
            ("Hbh1", Column("DataA", "unreal", "AHbh")), ("Hbh3", Column("DataC", "unreal", "AHbh")), ("Eev1", Column("DataA", "unreal", "AEev")),
            ("Ocr1", Column("DataA", "unreal", "AOcr")), ("Ocr2", Column("DataB", "unreal", "AOcr")), ("Oae1", Column("DataA", "unreal", "AOae")),
        })
            data.Add(ObjectKind.Ability, id, field);
        foreach (var (id, values) in new (string, string)[]
        {
            ("AHhb", "code=AHhb;alev=2;aord=holybolt;Hhb1:1=200;Hhb1:2=400;" + Spell),
            ("AHbz", "code=AHbz;alev=1;aord=blizzard;Hbz1:1=1;Hbz2:1=30;" + Spell),
            ("AOae", "code=AOae;alev=1;Oae1:1=0.1;aare:1=900"),
            // The heroes' passives, never going off by their data, then the creeps' made from them
            ("AEev", "code=AEev;alev=1;Eev1:1=0"),
            ("AHbh", "code=AHbh;alev=1;Hbh1:1=0;Hbh3:1=25;adur:1=2;ahdu:1=1;abuf:1=BPSE"),
            ("AOcr", "code=AOcr;alev=1;Ocr1:1=0;Ocr2:1=2"),
            ("ACes", "code=AEev;alev=1;Eev1:1=1"),
            ("ACbh", "code=AHbh;alev=1;Hbh1:1=100;Hbh3:1=25;adur:1=2;ahdu:1=2;abuf:1=BPSE"),
            ("ACct", "code=AOcr;alev=1;Ocr1:1=100;Ocr2:1=3"),
            // Of other codes, though the code or the id is like theirs, with the same numbers
            ("AEeV", "code=AEeV;alev=1;Eev1:1=1"),
            ("ACbx", "code=AHbx;alev=1;Hbh1:1=100;Hbh3:1=25;adur:1=2"),
            ("AOcx", "code=ACct;alev=1;Ocr1:1=100;Ocr2:1=3"),
        })
            data.Add(ObjectKind.Ability, id, Values(values));
        return data
            .Add(ObjectKind.Unit, "Hpal", Values("unam=Paladin;uhpm=1000;umpm=500;umpi=500;ustr=10;uagi=0;uint=10;uhab=AHhb;umvs=270;umvt=foot;uaen=0;ucol=31"))
            .Add(ObjectKind.Unit, "hfoo", Values("unam=Footman;uhpm=1000;umvs=200;umvt=foot;uaen=0;ucol=31;udef=0"))
            .Add(ObjectKind.Unit, "hatk", Values("unam=Attacker;uhpm=1000;umvs=200;umvt=foot;uacq=0;uaen=1;ua1w=normal;ua1t=normal;ua1g=ground;ua1b=10;ua1d=1;ua1s=1;ua1c=1;ua1r=90;udp1=0.5;ucol=31;udef=0"));
    }

    List<string> Run(string main, double seconds, Action<Map>? map = null)
    {
        using var simulation = Simulation.Load(_maps.Build($$$"""
            local function f1(x) return string.format("%.1f", x) end
            local function unit(p, id, x, y) return CreateUnit(Player(p), FourCC(id), x, y, 0) end
            local function after(s, f) TimerStart(CreateTimer(), s, false, f) end
            local function ability(u, id) return BlzGetUnitAbility(u, FourCC(id)) end
            local function set(u, id, field, level, value) return BlzSetAbilityRealLevelField(ability(u, id), field, level, value) end
            -- One attack by a unit with the ability: the target's damage events, and whether Bash's stun is on it
            local function attack(label, id, x, setup, zero)
                local a, t = unit(0, "hatk", x, 0), unit(1, "hfoo", x + 70, 0)
                UnitAddAbility(a, FourCC(id))
                if setup then setup(a) end
                local seen = {}
                for _, e in ipairs({{"ing", EVENT_UNIT_DAMAGING}, {"ed", EVENT_UNIT_DAMAGED}}) do
                    local trigger = CreateTrigger()
                    TriggerRegisterUnitEvent(trigger, t, e[2])
                    TriggerAddAction(trigger, function()
                        seen[#seen + 1] = e[1] .. " " .. f1(GetEventDamage()) .. " d" .. GetHandleId(BlzGetEventDamageType()) .. (BlzGetEventIsAttack() and " attack" or "")
                        if zero then BlzSetEventDamage(0) end
                    end)
                end
                IssueTargetOrder(a, "attack", t)
                after(0.9, function()
                    PauseUnit(a, true)
                    print(label, table.concat(seen, ", "), "stunned", GetUnitAbilityLevel(t, FourCC("BPSE")))
                end)
            end
            function config() SetPlayers(2) end
            function main()
            {{{main}}}
            end
            """, map: map), "", data: Standard());
        simulation.Advance(TimeSpan.FromSeconds(seconds));
        return [.. simulation.Log.Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..])];
    }

    [Fact]
    public void A_set_before_the_skill_is_learned_is_lost_and_one_after_it_is_what_the_spell_gives()
    {
        var lines = Run("""
            local function heal(label, x, learnt)
                local paladin, ally = unit(0, "Hpal", x, 0), unit(0, "hfoo", x, 100)
                SetWidgetLife(ally, 300)
                print(label, "before", ability(paladin, "AHhb"), set(paladin, "AHhb", ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 0, 50))
                SelectHeroSkill(paladin, FourCC("AHhb"))
                if learnt then print(label, "after", set(paladin, "AHhb", ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 0, -100)) end
                IssueTargetOrder(paladin, "holybolt", ally)
                after(1, function() print(label, f1(GetWidgetLife(ally))) end)
            end
            heal("lost", -800, false)
            heal("kept", 800, true)
            """, 2);

        Assert.Equal(["lost\tbefore\tnil\tfalse", "kept\tbefore\tnil\tfalse", "kept\tafter\ttrue", "lost\t500.0", "kept\t200.0"], lines);
    }

    [Fact]
    public void A_set_counts_at_its_own_level_alone_and_for_its_own_unit_alone()
    {
        var lines = Run("""
            local function heal(label, x, level, setup)
                local caster, ally = unit(0, "hfoo", x, 0), unit(0, "hfoo", x, 100)
                SetWidgetLife(ally, 300)
                UnitAddAbility(caster, FourCC("AHhb"))
                if setup then setup(caster) end
                SetUnitAbilityLevel(caster, FourCC("AHhb"), level)
                IssueTargetOrder(caster, "holybolt", ally)
                after(1, function() print(label, f1(GetWidgetLife(ally))) end)
            end
            local function second(u) set(u, "AHhb", ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 1, 50) end
            heal("made before", -1200, 2)
            heal("set at 2, cast at 1", -600, 1, second)
            heal("set at 2, cast at 2", 0, 2, second)
            heal("made after", 600, 2)
            """, 2);

        Assert.Equal(["made before\t700.0", "set at 2, cast at 1\t500.0", "set at 2, cast at 2\t350.0", "made after\t700.0"], lines);
    }

    [Fact]
    public void A_whole_number_set_counts_as_a_real_one_does()
    {
        var lines = Run("""
            local function storm(label, x, waves, damage)
                local caster, foe = unit(0, "hfoo", x, -300), unit(1, "hfoo", x, 0)
                UnitAddAbility(caster, FourCC("AHbz"))
                if waves then BlzSetAbilityIntegerLevelField(ability(caster, "AHbz"), ABILITY_ILF_NUMBER_OF_WAVES, 0, waves) end
                if damage then set(caster, "AHbz", ABILITY_RLF_DAMAGE_HBZ2, 0, damage) end
                IssuePointOrder(caster, "blizzard", x, 0)
                after(6, function() print(label, f1(1000 - GetWidgetLife(foe))) end)
            end
            storm("plain", -1000)
            storm("waves", 100, 3)
            storm("both", 1200, 3, 7)
            """, 7);

        Assert.Equal(["plain\t30.0", "waves\t90.0", "both\t21.0"], lines);
    }

    [Fact]
    public void An_auras_set_reaches_its_own_allies_and_not_another_givers()
    {
        var lines = Run("""
            local mine, near, other, far = unit(0, "hfoo", -1500, 0), unit(0, "hfoo", -1500, 200), unit(0, "hfoo", 1500, 0), unit(0, "hfoo", 1500, 200)
            UnitAddAbility(mine, FourCC("AOae")) UnitAddAbility(other, FourCC("AOae"))
            set(mine, "AOae", ABILITY_RLF_MOVEMENT_SPEED_INCREASE_PERCENT_OAE1, 0, 0.5)
            after(1.2, function() print(f1(GetUnitMoveSpeed(near)), f1(GetUnitMoveSpeed(far))) end)
            """, 2);

        Assert.Equal(["300.0\t220.0"], lines);
    }

    [Fact]
    public void A_passives_set_chance_and_numbers_count_for_its_own_unit_alone()
    {
        var lines = Run("""
            attack("crit", "AOcr", -1500, function(a) set(a, "AOcr", ABILITY_RLF_CHANCE_TO_CRITICAL_STRIKE, 0, 100) set(a, "AOcr", ABILITY_RLF_DAMAGE_MULTIPLIER_OCR2, 0, 4) end)
            attack("crit unset", "AOcr", -500)
            attack("bash", "AHbh", 500, function(a) set(a, "AHbh", ABILITY_RLF_CHANCE_TO_BASH, 0, 100) set(a, "AHbh", ABILITY_RLF_DAMAGE_BONUS_HBH3, 0, 40) end)
            attack("bash unset", "AHbh", 1500)
            """, 2);

        Assert.Equal([
            "crit\ting 44.0 d4 attack, ed 44.0 d4 attack\tstunned\t0", "crit unset\ting 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t0",
            "bash\ting 40.0 d17, ed 40.0 d17, ing 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t1", "bash unset\ting 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t0"], lines);
    }

    [Fact]
    public void Evasion_reads_the_chance_set_on_its_unit_and_a_hit_from_code_is_not_evaded()
    {
        var lines = Run("""
            local function dodge(label, id, x, chance)
                local a, t = unit(0, "hatk", x, 0), unit(1, "hfoo", x + 70, 0)
                UnitAddAbility(t, FourCC(id))
                if chance then set(t, id, ABILITY_RLF_CHANCE_TO_EVADE_EEV1, 0, chance) end
                IssueTargetOrder(a, "attack", t)
                after(0.9, function()
                    PauseUnit(a, true)
                    local attacked = 1000 - GetWidgetLife(t)
                    UnitDamageTarget(a, t, 100, true, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL, nil)
                    print(label, f1(attacked), f1(1000 - GetWidgetLife(t)))
                end)
            end
            dodge("set", "AEev", -1500, 1)
            dodge("unset", "AEev", -500)
            dodge("copy", "ACes", 500)
            dodge("copy set to 0", "ACes", 1500, 0)
            """, 2);

        Assert.Equal(["set\t0.0\t100.0", "unset\t11.0\t111.0", "copy\t0.0\t100.0", "copy set to 0\t11.0\t111.0"], lines);
    }

    [Fact]
    public void Abilities_made_from_a_passives_code_work_and_a_maps_copy_of_one_too()
    {
        var lines = Run("""
            attack("crit", "ACct", -1500)
            attack("bash", "ACbh", -500)
            attack("map's", "A000", 500)
            """, 2, map => map.AbilityObjectData = new AbilityObjectData(ObjectDataFormatVersion.v3)
        {
            NewAbilities = { new LevelObjectModification { OldId = "ACbh".FromRawcode(), NewId = "A000".FromRawcode(), Unk = { 0 } } },
        });

        Assert.Equal([
            "crit\ting 33.0 d4 attack, ed 33.0 d4 attack\tstunned\t0",
            "bash\ting 25.0 d17, ed 25.0 d17, ing 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t1",
            "map's\ting 25.0 d17, ed 25.0 d17, ing 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t1"], lines);
    }

    [Fact]
    public void Abilities_of_another_code_do_not_count_however_like_it_is()
    {
        var lines = Run("""
            attack("crit", "AOcx", -1500)
            attack("bash", "ACbx", -500)
            local a, t = unit(0, "hatk", 500, 0), unit(1, "hfoo", 570, 0)
            UnitAddAbility(t, FourCC("AEeV"))
            IssueTargetOrder(a, "attack", t)
            after(0.9, function() print("evasion", f1(1000 - GetWidgetLife(t))) end)
            """, 2);

        Assert.Equal([
            "crit\ting 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t0", "bash\ting 11.0 d4 attack, ed 11.0 d4 attack\tstunned\t0", "evasion\t11.0"], lines);
    }

    [Fact]
    public void A_bash_whose_hits_are_set_to_0_still_stuns()
    {
        var lines = Run("""attack("bash", "ACbh", 0, nil, true)""", 2);

        // Each event reads the amount before its action changes it
        Assert.Equal(["bash\ting 25.0 d17, ed 0.0 d17, ing 11.0 d4 attack, ed 0.0 d4 attack\tstunned\t1"], lines);
    }

    [Fact]
    public void Of_two_abilities_of_one_code_the_one_with_the_best_chance_counts_whichever_was_added_first()
    {
        var lines = Run("""
            attack("copy first", "ACct", -500, function(a) UnitAddAbility(a, FourCC("AOcr")) end)
            attack("copy last", "AOcr", 500, function(a) UnitAddAbility(a, FourCC("ACct")) end)
            """, 2);

        Assert.Equal(["copy first\ting 33.0 d4 attack, ed 33.0 d4 attack\tstunned\t0", "copy last\ting 33.0 d4 attack, ed 33.0 d4 attack\tstunned\t0"], lines);
    }
}
