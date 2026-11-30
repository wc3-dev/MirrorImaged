namespace MirrorImaged.Natives;

// The passive abilities of an attack's chance (wave 4): Bash (a chance of a hit of its own and a stun), Critical Strike (a chance of a multiple of the
// damage) and Evasion (a chance that the attack of an enemy misses), and every ability made from them, the creeps', the items' and a map's (their code
// column: ACes, ACev and AIev are AEev's, ACbh, ANbh, ANb2 and AIbx AHbh's, ACct and AIcs AOcr's). Each draws from the game's random numbers when its
// unit attacks or is attacked, reading its chance and numbers from the ability's data by level, or what was set on it (decisions D384, D930, D931).
// Close: the passives made from other codes (Orb of Venom, Pulverize, Cleave, Pillage...) are not here.
public sealed partial class GameNatives
{
    const int BashDamage = 17; // force

    static readonly int BashBase = Code("AHbh"), CriticalBase = Code("AOcr"), EvasionBase = Code("AEev");

    // The unit's ability made from the code
    // shortcut: of several, the one with the best chance alone counts; upgrade when how the game adds them up is measured
    ability? Passive(unit u, int code) => u.Abilities.Where(a => !a.Disabled && a.Level > 0 && Coded(a.Type) == code).MaxBy(a => Datum(a, 'A'));

    // Whether the target gets out of the attack, by its Evasion
    bool Evades(unit target, unit attacker) =>
        Passive(target, EvasionBase) is { } evasion && _game.RandomInt(1, 100) <= Datum(evasion, 'A') * 100;

    // What Critical Strike does to the damage of a hit about to land, and the Bash that comes with it, if one does: DataC as a hit of its own before
    // the attack's, of force, not an attack, and a stun, which an attack's amount set to 0 doesn't stop (probe abilities-effect-fields; game-facts, 11-20)
    ability? PassivesOfAttack(unit attacker, bool ranged, ref float damage)
    {
        if (Passive(attacker, CriticalBase) is { } critical && _game.RandomInt(1, 100) <= Datum(critical, 'A')) damage *= Math.Max(Datum(critical, 'B'), 1);
        return !ranged && Passive(attacker, BashBase) is { } bash && _game.RandomInt(1, 100) <= Datum(bash, 'A') ? bash : null;
    }
}
