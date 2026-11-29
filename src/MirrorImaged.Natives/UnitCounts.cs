using MirrorImaged.Data;

namespace MirrorImaged.Natives;

public partial class player
{
    internal readonly Dictionary<int, int> UnitCounts = []; // its living units by type, a removed one until it is gone
}

// Units by name, the player's unit counts and food, as the probe units-more measures them (facts, "Units").
public sealed partial class GameNatives
{
    const int FoodCap = 4, FoodUsedState = 5; // PLAYER_STATE_RESOURCE_FOOD_*
    static readonly int OwnName = Code("name"), UpgradesTo = Code("uupt"); // name: unitui.slk's, which the data keeps as a field of its own
    Dictionary<string, int>? _unitIds;

    // A living unit counts, and its food, from when it is made until it dies or is gone, for its owner: +1 as it starts,
    // -1 as it stops. Each food change fires the player's state events inside the call (probe units-more).
    void Counting(unit u, int sign) => Announce(u.Owner, Count(u.Owner, u, sign));

    // The count and food kept at once, before any event, so a handler that gives the unit away finds them whole
    (int Used, int Made) Count(player p, unit u, int sign)
    {
        var type = u.Type.Id;
        p.UnitCounts[type] = p.UnitCounts.GetValueOrDefault(type) + sign;
        var (used, made) = (u.UsesFood ? sign * u.Type.Integer(FoodUsed) : 0, sign * u.Type.Integer(FoodMade));
        p.States[FoodUsedState] += used;
        p.States[FoodCap] += made;
        return (used, made);
    }

    // Takes back what Count counted for p, whatever changed since
    (int Used, int Made) Uncount(player p, unit u, (int Used, int Made) counted)
    {
        p.UnitCounts[u.Type.Id]--;
        p.States[FoodUsedState] -= counted.Used;
        p.States[FoodCap] -= counted.Made;
        return (-counted.Used, -counted.Made);
    }

    void Announce(player p, (int Used, int Made) change)
    {
        if (change.Used != 0) PlayerStateChanged(p, Convert<playerstate>(FoodUsedState), p.States[FoodUsedState]);
        if (change.Made != 0) PlayerStateChanged(p, Convert<playerstate>(FoodCap), p.States[FoodCap]);
    }

    void Food(player p, int state, int change)
    {
        if (change != 0) SetPlayerState(p, Convert<playerstate>(state), p.States[state] + change);
    }

    /// <summary>
    /// The unit type with the name, in any case (footman, Footman), as unitui.slk names it; two types of one name give
    /// the first in the tables (paladin is Hpal, not Hssa); 0 for an id or anything else (probe units-more).
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Units: probes units-more and units-more-2 (11-08)).</remarks>
    [Native(Level.Exact, Fact = MoreProbe)]
    public int UnitId(string? unitIdString)
    {
        if (_unitIds is null)
        {
            _unitIds = new(StringComparer.OrdinalIgnoreCase);
            foreach (var type in Data.Objects(ObjectKind.Unit))
                if (type.Text(OwnName) is { } name) _unitIds.TryAdd(name, type.Id);
        }
        return unitIdString is null ? 0 : _unitIds.GetValueOrDefault(unitIdString);
    }

    /// <summary>
    /// The unit type's name (footman); "" for an id that is no unit's, an item's or an ability's (probe units-more). Not
    /// measured: a map's own unit type reads its base type's name, and a JASS map gets null.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Units: probes units-more and units-more-2 (11-08)).</remarks>
    [Native(Level.Exact, Fact = MoreProbe)]
    public string? UnitId2String(int unitId) => Data.Object(ObjectKind.Unit, unitId)?.Text(OwnName) ?? (Jass ? null : "");

    /// <summary>CreateUnit of the type UnitId names; nil for a name no type has, an id too (probe units-more).</summary>
    /// <remarks>Close: as CreateUnit; the name is found by the unit type's own name, and a map's own type's name is not measured.</remarks>
    [Native(Level.Close)]
    public unit? CreateUnitByName(player? whichPlayer, string? unitname, float x, float y, float face) => CreateUnit(whichPlayer, UnitId(unitname), x, y, face);

    /// <summary>
    /// The player's living units but structures, hidden and paused ones too, and one removed until it is gone (probe
    /// units-more). <paramref name="includeIncomplete"/> is not read.
    /// </summary>
    /// <remarks>Close: includeIncomplete is not read: with true the game counts the units queued in training too (7 where 5 stood and two were queued), and here they are not counted (probe units-scores; facts check 11-28, Trust-17).</remarks>
    [Native(Level.Close, Fact = MoreProbe, Reason = "includeIncomplete is not read: with true the game counts the units queued in training too (7 where 5 stood and two were queued), and here they are not counted (probe units-scores; facts check 11-28, Trust-17)")]
    public int GetPlayerUnitCount(player? whichPlayer, bool includeIncomplete) => Count(whichPlayer, structures: false);

    /// <summary>The player's living structures, as GetPlayerUnitCount counts units (probe units-more). <paramref name="includeIncomplete"/> is not read.</summary>
    /// <remarks>Close: includeIncomplete is not read: a structure under construction counts with true, as in the game (probe units-scores), and with false too, where the game's answer is not measured.</remarks>
    [Native(Level.Close, Fact = MoreProbe, Reason = "includeIncomplete is not read: a structure under construction counts with true, as in the game (probe units-scores), and with false too, where the game's answer is not measured")]
    public int GetPlayerStructureCount(player? whichPlayer, bool includeIncomplete) => Count(whichPlayer, structures: true);

    int Count(player? p, bool structures) =>
        p?.UnitCounts.Where(c => (Data.Object(ObjectKind.Unit, c.Key)?.Integer(IsBuilding) != 0) == structures).Sum(c => c.Value) ?? 0;

    /// <summary>
    /// The player's living units of the type UnitId names, with the types it upgrades to when asked (townhall counts a
    /// keep and a castle), as GetPlayerUnitCount counts them (probe units-more). <paramref name="includeIncomplete"/> is not read.
    /// </summary>
    /// <remarks>Close: includeIncomplete is not read: a building under construction always counts and a unit in training never does; the game's answers for them are not measured.</remarks>
    [Native(Level.Close, Fact = MoreProbe, Reason = "includeIncomplete is not read: a building under construction always counts and a unit in training never does; the game's answers for them are not measured")]
    public int GetPlayerTypedUnitCount(player? whichPlayer, string? unitName, bool includeIncomplete, bool includeUpgrades) =>
        Typed(whichPlayer, UnitId(unitName), includeUpgrades);

    // The units of a type, and with its upgrades the types it upgrades to, theirs too, each once
    int Typed(player? p, int type, bool upgrades)
    {
        if (p is null || type == 0) return 0;
        var types = new List<int> { type };
        for (var i = 0; upgrades && i < types.Count; i++)
            foreach (var next in (Data.Object(ObjectKind.Unit, types[i])?.Text(UpgradesTo) ?? "").Split(',', StringSplitOptions.TrimEntries))
                if (next.Length == 4 && !types.Contains(Code(next))) types.Add(Code(next));
        return types.Sum(t => p.UnitCounts.GetValueOrDefault(t));
    }

    /// <summary>
    /// Whether the unit uses food: off, its food goes back to its owner, and on again it uses it; the food it makes
    /// stays (probe units-more).
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Units: probes units-more and units-more-2 (11-08)).</remarks>
    [Native(Level.Exact, Fact = MoreProbe)]
    public void SetUnitUseFood(unit? whichUnit, bool useFood)
    {
        if (whichUnit is null || whichUnit.UsesFood == useFood) return;
        whichUnit.UsesFood = useFood;
        if (!whichUnit.Dead) Food(whichUnit.Owner, FoodUsedState, (useFood ? 1 : -1) * whichUnit.Type.Integer(FoodUsed));
    }

    /// <summary>The food the unit type uses; 0 for an unknown type.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Units: probes units-more and units-more-2 (11-08)).</remarks>
    [Native(Level.Exact, Fact = MoreProbe)]
    public int GetFoodUsed(int unitId) => Data.Object(ObjectKind.Unit, unitId)?.Integer(FoodUsed) ?? 0;

    /// <summary>The food the unit type makes; 0 for an unknown type.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Units: probes units-more and units-more-2 (11-08)).</remarks>
    [Native(Level.Exact, Fact = MoreProbe)]
    public int GetFoodMade(int unitId) => Data.Object(ObjectKind.Unit, unitId)?.Integer(FoodMade) ?? 0;
}
