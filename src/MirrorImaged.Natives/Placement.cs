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
        // What was paid comes back first, and an action inside its events may give another order, end this one or spend the gold
        if (!Refund(builder) || builder.Order != id) return;
        if (!CanPay(builder.Owner, gold, lumber))
        {
            Finish(builder);
            return;
        }
        builder.Paid = (builder.Owner, gold, lumber);
        Pay(builder.Owner, gold, lumber);
    }

    // A worker that won't start its building has its whole cost given back, with no cancel event: when it is ordered elsewhere, killed
    // (before its death event) or removed. It goes to the player who paid, whoever owns the worker by then (not measured), and where
    // it comes among a death's other events isn't measured. False when
    // an action inside its events replaced the worker's order, killed it or removed it
    bool Refund(unit builder)
    {
        if (builder.Paid is not var (by, gold, lumber)) return true;
        var replaced = builder.Replaced;
        builder.Paid = null;
        SetPlayerState(by, Convert<playerstate>(Gold), by.States[Gold] + gold);
        SetPlayerState(by, Convert<playerstate>(Lumber), by.States[Lumber] + lumber);
        return Unchanged(builder, replaced);
    }

    // Whether no action inside the events since then replaced the unit's order, killed it or removed it. If one did, what the unit was doing must
    // not go on over it: the newest order wins (not measured)
    static bool Unchanged(unit u, int replaced) => u.Replaced == replaced && !u.Dead && !u.Removed;

    // Blight Growth (probe units-blight-growth): the corner of the 128 grid nearest the building, a half away from 0, is blighted at once,
    // and from there the corners within a radius that grows a tile (128) at a time, each corner with the four tiles round it. The radius is
    // two tiles after the time of one and one more each time after (the data's step, 64, takes its duration, 0.08 s cut to whole steps of
    // the clock, so 162 steps a tile: the times the rings were read at leave 161 to 163), up to the data's area in whole tiles (960 is 8,
    // 768 is 6), and takes 0.35 of a tile past them: every cell of the four shapes measured. It starts when a building that is made is
    // done. Close: areas other than 960 and 768 aren't measured, and some corners of the first ring came up to 0.2 s later in the game.
    // shortcut: Blight Dispel does nothing; revisit when a probe measures it
    const int Tile = 128;
    const float PastTheRing = 0.35f;
    // The buildings to grow blight made while a worker's building enters the world: its own waits until it is done, and the others, which
    // a region's filter made, start once it is in
    List<unit>? _laying;

    static float NearestTile(float at) => MathF.Round(at / Tile, MidpointRounding.AwayFromZero) * Tile;

    // What growth has scheduled and looked at, so a test can hold its cost down: rings, and rows and corners
    internal int BlightRings;
    internal long BlightLooked;

    void GrowBlight(unit building)
    {
        if (_laying is not null)
        {
            _laying.Add(building);
            return;
        }
        foreach (var a in building.Abilities.Where(a => BlightGrowth.Contains(a.Type.BaseId)))
        {
            var (area, step, every) = (TagValue(a.Type, "Area1"), TagValue(a.Type, "DataA1"), TagValue(a.Type, "Dur1"));
            if (area <= 0) continue;
            var (x, y) = (NearestTile(building.X), NearestTile(building.Y));
            if (MapCorners(x, y) is not { } map) return;
            // No further than the last corner that touches the map, however large the area
            double far = Math.Max(Math.Abs((double)map.Left), Math.Abs((double)map.Right)), up = Math.Max(Math.Abs((double)map.Bottom), Math.Abs((double)map.Top));
            var reach = Math.Ceiling(Math.Sqrt(far * far + up * up));
            var tiles = (int)Math.Min(NearestTile(area) / Tile, reach);
            BlightCorners(x, y, -1, 0, map);
            var ring = step > 0 ? (long)Math.Clamp(Tile / step * MathF.Floor(every * Game.StepsPerSecond), 0, 1 << 30) : 0;
            for (int k = 1, last = 0; last < tiles; k++)
            {
                var (from, to) = (last, Math.Min(k + 1, tiles));
                BlightRings++;
                _game.At(_game.Step + Math.Max(1, k * ring), () =>
                {
                    if (!building.Dead && !building.Removed) BlightCorners(x, y, from, to, map);
                });
                last = to;
            }
        }
    }

    // The corners, counted in tiles from the middle one, with a tile of theirs on the pathing grid; null on a map with no ground
    (int Left, int Bottom, int Right, int Top)? MapCorners(float x, float y)
    {
        StartGrid();
        if (Data.Terrain is not { } terrain || PathSize(terrain) is not var (width, height)) return null;
        var (_, _, left, bottom) = terrain.Grid;
        static int From(float edge, float middle) => (int)MathF.Floor((edge - middle) / Tile);
        static int To(float edge, float middle) => (int)MathF.Ceiling((edge - middle) / Tile);
        return (From(left, x), From(bottom, y), To(left + width * PathCell, x), To(bottom + height * PathCell, y));
    }

    // The corners on the map past one ring round the middle one (-1 for none), up to another, each with its four tiles: along each row,
    // only those between the two rings
    void BlightCorners(float x, float y, int past, int upTo, (int Left, int Bottom, int Right, int Top) map)
    {
        // The squared distances are whole numbers, so the rings' can be cut to whole ones
        var inner = past < 0 ? -1 : (long)MathF.Floor((past + PastTheRing) * (past + PastTheRing));
        var outer = (long)MathF.Floor((upTo + PastTheRing) * (upTo + PastTheRing));
        for (var j = Math.Max(-upTo, map.Bottom); j <= Math.Min(upTo, map.Top); j++)
        {
            BlightLooked++;
            var row = (long)j * j;
            if (row > outer) continue;
            var end = Root(outer - row);
            if (row > inner) Corners(-end, end);
            else
            {
                var start = Root(inner - row) + 1;
                Corners(-end, -start);
                Corners(start, end);
            }

            void Corners(int first, int final)
            {
                for (var i = Math.Max(first, map.Left); i <= Math.Min(final, map.Right); i++)
                {
                    BlightLooked++;
                    for (var dx = -Tile; dx < Tile; dx += (int)Blighting)
                        for (var dy = -Tile; dy < Tile; dy += (int)Blighting)
                            Blighted(x + i * Tile + dx, y + j * Tile + dy, true);
                }
            }
        }
    }

    // The largest whole number whose square is no more than the value
    static int Root(long value)
    {
        var root = (long)Math.Sqrt(value);
        while (root * root > value) root--;
        while ((root + 1) * (root + 1) <= value) root++;
        return (int)root;
    }
}
