using MirrorImaged.Data;
using MirrorImaged.World;

namespace MirrorImaged.Natives;

public partial class unit
{
    internal (player By, int Gold, int Lumber)? Paid; // what the building a worker is on its way to make cost, and who paid it
}

// Where a worker may be sent to build, as game-facts' "Where a building can be placed (11-28)" and probe units-build-places measure it:
// the order is refused, with no event and the builder left on its order, for a paused builder and where the building's cells (its pathing
// texture's, 32 a pixel, centred on its place on the build grid) meet another building's, a living tree's, a cell that isn't buildable or
// a unit's square, where a building that needs blight has a cell without it, and where one that takes gold in stands within 768 of a
// gold mine. Its gold and lumber are taken in the order, after its event, and come back when the worker leaves it or finds another
// building on the site. Close: not measured are shipyards (cells that must not be walkable, the water near them), destructables other
// than trees, a type that is built on another unit, and units, trees, ground, blight and mines looked at again on arrival.
public sealed partial class GameNatives
{
    const float MineRoom = 768;
    static readonly int PlacePrevented = Code("upap"), PlaceRequired = Code("upar"), BuiltOn = Code("uibo");
    static readonly int[] BlightGrowth = [Code("Abgl"), Code("Abgs")];

    // What stands near a place: the cells taken and the gold mines
    sealed class Surroundings
    {
        public readonly HashSet<(int Column, int Row)> Taken = [];
        public readonly List<(float X, float Y)> Mines = [];

        // So many cells from a first one, all of them or those a texture takes
        public void Take(int column, int row, int across, int up, Footprint? shape = null)
        {
            for (var r = 0; r < up; r++)
                for (var c = 0; c < across; c++)
                    if (shape is null || shape.Unbuildable(c, r)) Taken.Add((column + c, row + r));
        }
    }

    // The first column or row of so many cells of 32 centred on a place
    static int FirstCell(float at, int cells) => (int)MathF.Floor((at - cells * 16 + 16) / 32);

    Footprint? FootprintOf(GameObject type) => type.Text(UnitPathTexture) is { Length: > 4 } texture ? Data.Footprint(texture) : null;

    bool IsBuildOrder(int order) => order != 0 && !OrderNames.ContainsKey(order) && Data.Object(ObjectKind.Unit, order) is not null;

    static bool HasWord(GameObject type, int field, string word) =>
        (type.Text(field) ?? "").Split(',', StringSplitOptions.TrimEntries).Contains(word);

    static bool Haunts(GameObject type) => HasWord(type, AbilityList, "Abgm");

    // A haunted mine, and any type built on another unit, stands on what it is built on: its place isn't checked (not measured)
    static bool BuiltOnUnit(GameObject type) => Haunts(type) || type.Integer(BuiltOn) != 0;

    // What is round a place, out to the reach: the buildings, and, unless only those are asked for, the living trees, the gold mines and
    // the units that refuse the builder's building: all but the builder, its player's own unpaused ones (the game pushes them off when the
    // building is laid down), hidden ones and fliers. With ownUnits the player's own count too: a computer looks for a place clear of them
    // first, as pushing isn't modelled and a worker stops beside a unit that stands on its site
    Surroundings Around(unit builder, float x, float y, float reach, bool buildingsOnly = false, bool ownUnits = false)
    {
        var found = new Surroundings();
        var far = reach + MineRoom;
        bool Near(float ox, float oy) => MathF.Abs(ox - x) <= far && MathF.Abs(oy - y) <= far;
        foreach (var o in _units.Values)
        {
            if (o.Dead || o.Removed || !Near(o.X, o.Y)) continue;
            if (IsBuildingNow(o))
            {
                if (FootprintOf(o.Type) is { } shape) found.Take(FirstCell(o.X, shape.Across), FirstCell(o.Y, shape.Up), shape.Across, shape.Up, shape);
                if (!buildingsOnly && o.Abilities.Any(a => Mines.Contains(a.Type.BaseId))) found.Mines.Add((o.X, o.Y));
            }
            else if (!buildingsOnly && o != builder && !o.Hidden && !o.Locust && o.Transport is null && !Flies(o) && (ownUnits || o.Owner != builder.Owner || o.Paused))
            {
                // A unit's square on the world's cells, by its collision size (game-facts, Pathing: a ground unit takes a square of 32 cells)
                var cells = Math.Min((int)(o.Type.Real(Collision) / 16), 3) + 1;
                found.Take((int)MathF.Floor(o.X / 32) - cells / 2, (int)MathF.Floor(o.Y / 32) - cells / 2, cells, cells);
            }
        }
        if (!buildingsOnly)
            foreach (var d in _destructables)
                if (!d.Dead && Near(d.X, d.Y) && IsTree(d.Type) && d.Type.Text(PathTexture) is { } texture && Data.PathingSize(texture) is var (across, up))
                    found.Take(FirstCell(d.X, across), FirstCell(d.Y, up), across, up);
        return found;
    }

    // Whether the cells of the building standing at the place are clear of what is there
    bool ClearSite(GameObject type, float x, float y, Surroundings around)
    {
        if (FootprintOf(type) is not { } shape) return true;
        int column = FirstCell(x, shape.Across), row = FirstCell(y, shape.Up);
        for (var r = 0; r < shape.Up; r++)
            for (var c = 0; c < shape.Across; c++)
                if (shape.Unbuildable(c, r) && around.Taken.Contains((column + c, row + r))) return false;
        return true;
    }

    // Whether the game takes a building of the type ordered at the place, with what is round it
    bool Fits(GameObject type, float x, float y, Surroundings around)
    {
        (x, y) = (OnBuildGrid(type, x, true), OnBuildGrid(type, y, false));
        // Town and Great Halls, which take gold in (Argl); that it goes with the ability is inferred (game-facts, 11-28)
        if (HasWord(type, AbilityList, "Argl") && around.Mines.Any(m => Distance2(m.X - x, m.Y - y) < MineRoom * MineRoom)) return false;
        if (!ClearSite(type, x, y, around)) return false;
        bool buildable = HasWord(type, PlacePrevented, "unbuildable"), blighted = HasWord(type, PlaceRequired, "blighted");
        if (!buildable && !blighted || FootprintOf(type) is not { } shape) return true;
        int column = FirstCell(x, shape.Across), row = FirstCell(y, shape.Up);
        for (var r = 0; r < shape.Up; r++)
            for (var c = 0; c < shape.Across; c++)
            {
                if (!shape.Unbuildable(c, r)) continue;
                var (cx, cy) = ((column + c) * 32 + 16f, (row + r) * 32 + 16f);
                if (buildable && !Buildable(cx, cy) || blighted && !IsPointBlighted(cx, cy)) return false;
            }
        return true;
    }

    // Off the grid is refused on a map with a pathing file, and taken on a map with none (probe units-build-places)
    bool Buildable(float x, float y) =>
        CellAt(x, y) is var cell && cell < 0 ? Data.Map?.Files.PathingMap is null : Cells() is not { } cells || (cells[cell] & PathingBits[2]) == 0;

    static float Half(Footprint? shape) => shape is null ? 0 : 16 * MathF.Max(shape.Across, shape.Up);

    // Whether the game takes the build order
    bool MayBuild(unit builder, int id, float x, float y)
    {
        if (builder.Paused) return false;
        var type = Data.Object(ObjectKind.Unit, id)!;
        return BuiltOnUnit(type) || Fits(type, x, y, Around(builder, x, y, Half(FootprintOf(type))));
    }

    // Whether another building has taken the site when the worker gets there, the one thing measured then
    bool SiteTaken(unit builder, int id, float x, float y)
    {
        var type = Data.Object(ObjectKind.Unit, id)!;
        return !BuiltOnUnit(type) && !ClearSite(type, OnBuildGrid(type, x, true), OnBuildGrid(type, y, false), Around(builder, x, y, Half(FootprintOf(type)), buildingsOnly: true));
    }

    // The whole cost, taken inside the build order after its event; a worker whose player can't pay drops the order, which answers true
    void PayToBuild(unit builder, int id)
    {
        var type = Data.Object(ObjectKind.Unit, id)!;
        var (gold, lumber) = (type.Integer(Cost), type.Integer(LumberCost));
        if (!CanPay(builder.Owner, gold, lumber))
        {
            Finish(builder);
            return;
        }
        Refund(builder); // a build order given as the last one's cost came back
        builder.Paid = (builder.Owner, gold, lumber);
        Pay(builder.Owner, gold, lumber);
    }

    // A worker that won't start its building has its whole cost given back, with no cancel event: when it is ordered elsewhere, killed
    // (before its death event) or removed. It goes to the player who paid, whoever owns the worker by then (not measured), and where
    // it comes among a death's other events isn't measured
    void Refund(unit builder)
    {
        if (builder.Paid is not var (by, gold, lumber)) return;
        builder.Paid = null;
        SetPlayerState(by, Convert<playerstate>(Gold), by.States[Gold] + gold);
        SetPlayerState(by, Convert<playerstate>(Lumber), by.States[Lumber] + lumber);
    }

    // A building with Blight Growth blights the ability's area round it, as far as SetBlight reaches for that radius, once the growth has
    // had its time: the data's step (64) each of its durations (0.08 s), 1.2 s for a Necropolis, whose blight was about 800 out within 5 s
    // in the game (game-facts, Terrain changes: probe of 11-09). A building being made begins when it is done.
    // shortcut: the area comes at once at the end, not ring by ring, and Blight Dispel does nothing; revisit when a probe times them
    void GrowBlight(unit building)
    {
        foreach (var a in building.Abilities.Where(a => BlightGrowth.Contains(a.Type.BaseId)))
        {
            var (area, step, every) = (TagValue(a.Type, "Area1"), TagValue(a.Type, "DataA1"), TagValue(a.Type, "Dur1"));
            if (area <= 0) continue;
            var seconds = step > 0 ? MathF.Ceiling(area / step) * every : 0;
            _game.At(_game.Step + Math.Max(1, Game.Steps(seconds)), () =>
            {
                if (!building.Dead && !building.Removed && !building.Constructing) SetBlight(building.Owner, building.X, building.Y, area, true);
            });
        }
    }
}
