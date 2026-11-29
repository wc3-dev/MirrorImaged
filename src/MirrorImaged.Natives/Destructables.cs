using System.Buffers.Binary;
using MirrorImaged.Data;
using MirrorImaged.World;

namespace MirrorImaged.Natives;

public partial class destructable
{
    internal GameObject Type = null!;
    internal float X, Y, Life, MaxLife, Occluder;
    internal bool Invulnerable, Listed = true;
    internal Deck? Deck;
    internal float Ground, Scale, Cos, Sin, Reach; // where its deck stands, how it is scaled and turned, how far it reaches
    internal bool WasDead; // dead or not before the step its life last changed in, which its deck shows until the next
    internal long Turned = -1, DeckFrom; // the step its deck first reads, as set when made

    internal bool Dead => Life <= 0;
}

// Destructables, trees and gates, as the destructables probe measures them (facts, "Destructables") with the
// facts' "Units". A destructable's data is its type's. The natives every widget takes are in Widgets.cs.
public sealed partial class GameNatives
{
    const string Destructables = "facts, Destructables: probe destructables (11-08)";

    static readonly int DestructableLife = Code("bhps"), Occlusion = Code("boch"), FixedRotation = Code("bfxr"), PathTexture = Code("bptx"),
        DestructableName = Code("bnam");

    const float ClassicDeckDelay = 0.1f; // classic graphics: a deck reads from 0.1 s after its destructable is made (D770)

    readonly List<destructable> _destructables = []; // in the order made
    readonly List<destructable> _decks = []; // those with a deck, which GetLocationZ reads
    destructable? _enumDestructable; // EnumDestructablesInRect's, for its filter and its callback

    /// <summary>
    /// Makes the map's placed destructables, as the game makes those of <c>war3map.doo</c> before the script runs: one
    /// whose state has bit 0 or 1 set, unlisted by the enumerations when bit 0 is (game-facts, "World Editor and map
    /// files"), at its life share (not measured).
    /// </summary>
    internal void Place()
    {
        foreach (var placed in Data.Map?.Files.Doodads?.Doodads ?? [])
        {
            var (state, id, facing) = ((int)placed.State, BinaryPrimitives.ReverseEndianness(placed.TypeId), placed.Rotation * 180 / MathF.PI);
            if ((state & 3) == 0 || NewDestructable(id, placed.Position.X, placed.Position.Y, facing, placed.Scale.X, false) is not { } d) continue;
            d.Listed = (state & 1) == 0;
            d.Life = d.MaxLife * Math.Min((int)placed.Life, 100) / 100;
        }
    }

    // A place is cut down to a quarter; then, for a type with a pathing texture, onto the 64 grid toward 0, or 32 off it
    // away from 0 when half the texture's cells across that way is odd (probe destructables). A type turned exactly 0 or
    // 180 degrees, by its fixed rotation or else its facing, has the texture's sides swapped. A deck turns with the facing
    // unless the rotation is fixed (D255).
    destructable? NewDestructable(int objectid, float x, float y, float face, float scale, bool dead)
    {
        if (Data.Object(ObjectKind.Destructable, objectid) is not { } type) return null;
        var fixedRotation = type.Real(FixedRotation);
        var rotation = fixedRotation >= 0 ? fixedRotation : face;
        var (across, up) = type.Text(PathTexture) is { } texture ? Data.PathingSize(texture) ?? (0, 0) : (0, 0);
        if (rotation is 0 or 180) (across, up) = (up, across);
        var turn = (fixedRotation >= 0 ? 0 : face - 270) * MathF.PI / 180;
        var d = Make(new destructable
        {
            Type = type, X = Snap(x, across), Y = Snap(y, up), MaxLife = type.Real(DestructableLife), Occluder = type.Real(Occlusion),
            Deck = Deck.Of(type.Id, Data.Graphics) ?? Deck.Of(type.BaseId, Data.Graphics), Scale = scale, Cos = MathF.Cos(turn), Sin = MathF.Sin(turn),
        });
        d.Life = dead ? 0 : d.MaxLife;
        _destructables.Add(d);
        if (d.Deck is not null)
        {
            (d.Ground, d.Reach) = (Data.Terrain?.Ground(d.X, d.Y) ?? 0, d.Deck.Reach * Math.Abs(scale));
            d.DeckFrom = _game.Step + (Data.Graphics == GraphicsMode.Classic ? Game.Steps(ClassicDeckDelay) : 0);
            _decks.Add(d);
        }
        return d;
    }

    static float Snap(float at, int cells)
    {
        at = MathF.Floor(at * 4) / 4;
        var grid = MathF.Truncate(at / 64) * 64 + 0f; // + 0 makes -0 0, as the game's place reads (probe destructables)
        return cells == 0 ? at : cells / 2 % 2 == 0 ? grid : grid + (at < 0 ? -32 : 32);
    }

    /// <summary>
    /// Nil for an id that isn't a destructable's (a unit's, 0); a variation past the type's count or below 0 makes one.
    /// It is put on the grid of its pathing texture, with its type's life, occluder height and name (decisions D251).
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? CreateDestructable(int objectid, float x, float y, float face, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height isn't read back.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? CreateDestructableZ(int objectid, float x, float y, float z, float face, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>Made dead, its life 0 of its most: KillDestructable fires nothing, and restoring brings it back.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? CreateDeadDestructable(int objectid, float x, float y, float face, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable (not measured).</summary>
    /// <remarks>Close: the height is not kept here, and the game's read of it is not measured.</remarks>
    [Native(Level.Close)]
    public destructable? CreateDeadDestructableZ(int objectid, float x, float y, float z, float face, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, true);

    // As CreateDestructable and CreateDeadDestructable: the height, skin, colour, pitch and roll aren't read back (not measured).

    /// <summary>As CreateDeadDestructable; the pitch and roll are not kept.</summary>
    /// <remarks>Close: the pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructablePitchRoll(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructablePitchRollWithColor(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the colour is not kept.</summary>
    /// <remarks>Close: the colour is not kept here, and the game's read of it is not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableWithColor(int objectid, float x, float y, float face, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the skin is not kept.</summary>
    /// <remarks>Close: the skin is not kept here, and the game's read of it is not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableWithSkin(int objectid, float x, float y, float face, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the skin and colour are not kept.</summary>
    /// <remarks>Close: the skin and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableWithSkinColor(int objectid, float x, float y, float face, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the skin, pitch and roll are not kept.</summary>
    /// <remarks>Close: the skin, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableWithSkinPitchRoll(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the skin, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the skin, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableWithSkinPitchRollColor(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height, pitch and roll are not kept.</summary>
    /// <remarks>Close: the height, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZPitchRoll(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the height, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZPitchRollWithColor(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height and colour are not kept.</summary>
    /// <remarks>Close: the height and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZWithColor(int objectid, float x, float y, float z, float face, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height and skin are not kept.</summary>
    /// <remarks>Close: the height and skin are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZWithSkin(int objectid, float x, float y, float z, float face, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height, skin and colour are not kept.</summary>
    /// <remarks>Close: the height, skin and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZWithSkinColor(int objectid, float x, float y, float z, float face, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height, skin, pitch and roll are not kept.</summary>
    /// <remarks>Close: the height, skin, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZWithSkinPitchRoll(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDeadDestructable; the height, skin, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the height, skin, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDeadDestructableZWithSkinPitchRollColor(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, true);

    /// <summary>As CreateDestructable; the pitch and roll are not kept.</summary>
    /// <remarks>Close: the pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructablePitchRoll(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructablePitchRollWithColor(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the colour is not kept.</summary>
    /// <remarks>Close: the colour is not kept here, and the game's read of it is not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableWithColor(int objectid, float x, float y, float face, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the skin is not kept.</summary>
    /// <remarks>Close: the skin is not kept here, and the game's read of it is not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableWithSkin(int objectid, float x, float y, float face, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the skin and colour are not kept.</summary>
    /// <remarks>Close: the skin and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableWithSkinColor(int objectid, float x, float y, float face, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the skin, pitch and roll are not kept.</summary>
    /// <remarks>Close: the skin, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableWithSkinPitchRoll(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the skin, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the skin, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableWithSkinPitchRollColor(int objectid, float x, float y, float face, float roll, float pitch, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height, pitch and roll are not kept.</summary>
    /// <remarks>Close: the height, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZPitchRoll(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the height, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZPitchRollWithColor(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height and colour are not kept.</summary>
    /// <remarks>Close: the height and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZWithColor(int objectid, float x, float y, float z, float face, float scale, int variation, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height and skin are not kept.</summary>
    /// <remarks>Close: the height and skin are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZWithSkin(int objectid, float x, float y, float z, float face, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height, skin and colour are not kept.</summary>
    /// <remarks>Close: the height, skin and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZWithSkinColor(int objectid, float x, float y, float z, float face, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height, skin, pitch and roll are not kept.</summary>
    /// <remarks>Close: the height, skin, pitch and roll are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZWithSkinPitchRoll(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, int skinId) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>As CreateDestructable; the height, skin, pitch, roll and colour are not kept.</summary>
    /// <remarks>Close: the height, skin, pitch, roll and colour are not kept here, and the game's reads of them are not measured.</remarks>
    [Native(Level.Close)]
    public destructable? BlzCreateDestructableZWithSkinPitchRollColor(int objectid, float x, float y, float z, float face, float roll, float pitch, float scale, int variation, int skinId, playercolor? color) =>
        NewDestructable(objectid, x, y, face, scale, false);

    /// <summary>
    /// Fires its death event inside the call, dead or not, reading the life it had; then it is gone, and every native
    /// reads it as nil (its type id, life and place 0). Removed again inside that event, it fires the event again
    /// there, nested, as many times as the event removes it (probe: three deep).
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08); game-facts.md, Units: RemoveDestructable fires the death event (10-23)).</remarks>
    [Native(Level.Exact, Fact = Destructables + "; game-facts.md, Units: RemoveDestructable fires the death event (10-23)")]
    public void RemoveDestructable(destructable? d)
    {
        if (d is null) return;
        FireDeath(d);
        if (!_destructables.Remove(d)) return; // a removal inside its death event has done it
        _decks.Remove(d);
        _widgetEvents.Remove(d);
        _game.Remove(d.Key);
    }

    /// <summary>
    /// Its life goes to 0 and its death event fires inside the call; a destructable whose life is 0 already, dead or
    /// with its most life set to 0, fires nothing.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public void KillDestructable(destructable? d)
    {
        if (d is { Dead: false }) Die(d);
    }

    void Die(destructable d)
    {
        Live(d, 0);
        FireDeath(d);
    }

    // A destructable is dead while its life is 0. Its deck shows the life it had at the start of the step its life
    // changed in until the next step (probe destructables: a killed bridge's deck still reads in that instant, a restored
    // one's not yet).
    void Live(destructable d, float life)
    {
        if (d.Turned != _game.Step) (d.WasDead, d.Turned) = (d.Dead, _game.Step);
        d.Life = life;
    }

    // Its own widget death registrations, in the order made (D225)
    void FireDeath(destructable d)
    {
        foreach (var (kind, registered) in _widgetEvents.GetValueOrDefault(d)?.ToArray() ?? [])
            if (kind == WidgetDeath) Fire(registered, Convert<widgetevent>(kind), destructable: d);
    }

    /// <summary>The life it has now; 0 for nil, and for a dead or removed one.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public float GetDestructableLife(destructable? d) => d?.Life ?? 0;

    /// <summary>
    /// Kept with its fraction, up to the most life. Below 0.405 a living one dies, its death event inside the call reading
    /// 0; a dead one stays at 0. At 0.405 or more a dead one reads that life and lives again, so KillDestructable fires
    /// again, though the game still shows it dead.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08); game-facts.md, Units: SetDestructableLife (11-02)).</remarks>
    [Native(Level.Exact, Fact = Destructables + "; game-facts.md, Units: SetDestructableLife (11-02)")]
    public void SetDestructableLife(destructable? d, float life)
    {
        if (d is null) return;
        if (life >= 0.405f) Live(d, Math.Min(life, d.MaxLife));
        else if (!d.Dead) Die(d);
    }

    /// <summary>Its most life: its type's until SetDestructableMaxLife; 0 for nil.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public float GetDestructableMaxLife(destructable? d) => d?.MaxLife ?? 0;

    /// <summary>
    /// The most life is rounded to a whole number, halves away from 0 (80.5 is 81), and may be 0 or below; the life
    /// keeps its share of it, at least 0, and nothing dies.
    /// </summary>
    /// <remarks>Close: 20 of 50 set to 80.5 reads 32 of 81 in the game and 32.4 here (facts check 11-28, Units-129).</remarks>
    [Native(Level.Close, Fact = Destructables + "; game-facts.md, Units: SetDestructableMaxLife (11-02)", Reason = "20 of 50 set to 80.5 reads 32 of 81 in the game and 32.4 here (facts check 11-28, Units-129)")]
    public void SetDestructableMaxLife(destructable? d, float max)
    {
        if (d is null) return;
        var most = MathF.Round(max, MidpointRounding.AwayFromZero);
        Live(d, d.MaxLife == 0 ? 0 : Math.Max(0, d.Life * most / d.MaxLife));
        d.MaxLife = most;
    }

    /// <summary>
    /// Brings a dead one back with <paramref name="life"/> from 0.5 up to its most, 0 giving the most; a living one is
    /// left as it is. Its death registrations still hold. Birth changes how it is drawn, which isn't simulated.
    /// </summary>
    /// <remarks>Close: With birth a bridge's deck rises over about 7 s, which GetLocationZ reads; here birth changes nothing (facts check 11-28, Units-40).</remarks>
    [Native(Level.Close, Fact = Destructables + "; game-facts.md, Units: DestructableRestoreLife (11-02)", Reason = "With birth a bridge's deck rises over about 7 s, which GetLocationZ reads; here birth changes nothing (facts check 11-28, Units-40)")]
    public void DestructableRestoreLife(destructable? d, float life, bool birth)
    {
        if (d is { Dead: true }) Live(d, life == 0 ? d.MaxLife : Math.Min(Math.Max(life, 0.5f), d.MaxLife));
    }

    /// <summary>A flag: an invulnerable destructable still dies to KillDestructable and to its life set below 0.405.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public void SetDestructableInvulnerable(destructable? d, bool flag)
    {
        if (d is not null) d.Invulnerable = flag;
    }

    /// <summary>The flag SetDestructableInvulnerable kept; false until set, and for nil.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public bool IsDestructableInvulnerable(destructable? d) => d?.Invulnerable ?? false;

    /// <summary>Its type's occluder height (<c>boch</c>) until set; a set is kept as given, below 0 too.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public float GetDestructableOccluderHeight(destructable? d) => d?.Occluder ?? 0;

    /// <summary>Keeps the occluder height as given, below 0 too.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public void SetDestructableOccluderHeight(destructable? d, float height)
    {
        if (d is not null) d.Occluder = height;
    }

    /// <summary>
    /// Its type's name (<c>bnam</c>), a World Editor string key read from the strings the game keeps
    /// (<c>WESTRING_DEST_BARREL</c> is "Barrel"), without the editor suffix; any other name as it is; "" for nil.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public string? GetDestructableName(destructable? d) =>
        d?.Type.Text(DestructableName) is { } name ? Data.EditorString(name) ?? name : "";

    /// <summary>The id of its type; 0 for nil, and for a removed one.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public int GetDestructableTypeId(destructable? d) => d?.Type.Id ?? 0;

    /// <summary>Its x, as put on the grid of its pathing texture when made; 0 for nil.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public float GetDestructableX(destructable? d) => d?.X ?? 0;

    /// <summary>Its y, as put on the grid of its pathing texture when made; 0 for nil.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public float GetDestructableY(destructable? d) => d?.Y ?? 0;

    /// <summary>
    /// The listed destructables whose 32 cell, the one holding its place, lies in the rect with its west and south edges
    /// past the rect's (a rect of 32 around one never finds it), each passed to the filter, then the callback, with
    /// GetFilterDestructable and GetEnumDestructable it; by squares of 256 world units, in rows from the south, west to
    /// east, the last made first in a square whatever its place in it. Hidden destructables are listed.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08); game-facts.md, Units: a rect of 32 finds none (10-26)).</remarks>
    [Native(Level.Exact, Fact = Destructables + "; game-facts.md, Units: a rect of 32 finds none (10-26)")]
    public void EnumDestructablesInRect(rect? r, boolexpr? filter, Action? actionFunc)
    {
        var outer = _enumDestructable;
        try
        {
            if (r is null) return;
            var found = _destructables.Where(d => d.Listed && Inside(r, d.X, d.Y))
                .OrderBy(d => MathF.Floor(d.Y / 256)).ThenBy(d => MathF.Floor(d.X / 256)).ThenByDescending(d => d.Key).ToList();
            foreach (var d in found)
            {
                if (_game.Handle(d.Key) is null) continue; // removed by a callback before it
                _enumDestructable = d;
                if (filter is null || Holds(filter, alone: true)) actionFunc?.Invoke();
            }
        }
        finally
        {
            _enumDestructable = outer;
            Release(actionFunc);
        }
    }

    // A place is in a rect when its 32 cell is, the cell's west and south edges past the rect's (probes destructables,
    // units-groups)
    static bool Inside(rect r, float x, float y)
    {
        float west = MathF.Floor(x / 32) * 32, south = MathF.Floor(y / 32) * 32;
        return west > r.MinX && west + 32 <= r.MaxX && south > r.MinY && south + 32 <= r.MaxY;
    }

    /// <summary>The destructable EnumDestructablesInRect is calling back for; nil outside it.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? GetEnumDestructable() => _enumDestructable;

    /// <summary>The destructable EnumDestructablesInRect's filter, and its callback, is running for; nil outside it.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? GetFilterDestructable() => _enumDestructable;

    /// <summary>The destructable of the death event that fired the trigger; nil outside one.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Destructables: probe destructables (11-08)).</remarks>
    [Native(Level.Exact, Fact = Destructables)]
    public destructable? GetTriggerDestructable() => Current.Destructable;

    // GetLocationZ: the ground, or a standing walkable destructable's deck where it is higher; the deck stands on the ground
    // beneath any water at its place, turned with its facing unless its type's rotation is fixed, and scaled about its
    // place (game-facts, "Units"; probe destructables).
    float Height(float x, float y)
    {
        var height = Ground(x, y);
        foreach (var d in _decks)
        {
            var (dx, dy) = (x - d.X, y - d.Y);
            if (_game.Step < d.DeckFrom || dx * dx + dy * dy > d.Reach * d.Reach || (_game.Step > d.Turned ? d.Dead : d.WasDead)) continue;
            (dx, dy) = (dx / d.Scale, dy / d.Scale);
            if (d.Deck!.Height(dx * d.Cos + dy * d.Sin, dy * d.Cos - dx * d.Sin) is { } deck && d.Ground + d.Scale * deck > height)
                height = d.Ground + d.Scale * deck;
        }
        return height;
    }

    /// <summary>Not simulated: only how it is drawn changes. It is still listed by the enumerations.</summary>
    /// <remarks>Recorded: Shows or hides how the destructable is drawn; it is still listed (probe destructables).</remarks>
    [Native(Level.Recorded, Reason = "Shows or hides how the destructable is drawn; it is still listed (probe destructables)")]
    public void ShowDestructable(destructable? d, bool flag) { }

    /// <summary>Changes nothing; no animation is played.</summary>
    /// <remarks>Recorded: Plays an animation, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Plays an animation, which nothing reads back")]
    public void SetDestructableAnimation(destructable? d, string? whichAnimation) { }

    /// <summary>Changes nothing; no animation is queued.</summary>
    /// <remarks>Recorded: Queues an animation, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Queues an animation, which nothing reads back")]
    public void QueueDestructableAnimation(destructable? d, string? whichAnimation) { }

    /// <summary>Changes nothing; no animation speed changes.</summary>
    /// <remarks>Recorded: Changes how fast its animations play, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Changes how fast its animations play, which nothing reads back")]
    public void SetDestructableAnimationSpeed(destructable? d, float speedFactor) { }

    /// <summary>Changes nothing; its colour is not changed.</summary>
    /// <remarks>Recorded: Changes its team colour, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Changes its team colour, which nothing reads back")]
    public void SetDestructableColor(destructable? d, playercolor? color) { }

    /// <summary>Changes nothing; its tint is not changed.</summary>
    /// <remarks>Recorded: Changes its tint, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Changes its tint, which nothing reads back")]
    public void SetDestructableVertexColor(destructable? whichDestructable, int red, int green, int blue, int alpha) { }

    /// <summary>Changes nothing; no doodad animation is played.</summary>
    /// <remarks>Recorded: Plays an animation of doodads near a point, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Plays an animation of doodads near a point, which nothing reads back")]
    public void SetDoodadAnimation(float x, float y, float radius, int doodadID, bool nearestOnly, string? animName, bool animRandom) { }

    /// <summary>Changes nothing; no doodad animation is played.</summary>
    /// <remarks>Recorded: Plays an animation of doodads in a rect, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Plays an animation of doodads in a rect, which nothing reads back")]
    public void SetDoodadAnimationRect(rect? r, int doodadID, string? animName, bool animRandom) { }

    /// <summary>Changes nothing; no doodad colour is changed.</summary>
    /// <remarks>Recorded: Gives doodads near a point a team colour, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Gives doodads near a point a team colour, which nothing reads back")]
    public void SetDoodadColor(float x, float y, float radius, int doodadID, bool nearestOnly, playercolor? whichColor) { }

    /// <summary>Changes nothing; no doodad colour is changed.</summary>
    /// <remarks>Recorded: Gives doodads in a rect a team colour, which nothing reads back.</remarks>
    [Native(Level.Recorded, Reason = "Gives doodads in a rect a team colour, which nothing reads back")]
    public void SetDoodadColorRect(rect? r, int doodadID, playercolor? whichColor) { }
}
