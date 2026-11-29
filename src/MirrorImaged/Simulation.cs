using System.Reflection;
using MirrorImaged.Data;
using MirrorImaged.Lua;
using MirrorImaged.Natives;
using MirrorImaged.World;
using War3Net.Build.Info;

namespace MirrorImaged;

/// <summary>How hard the computer players play, as the lobby names it.</summary>
public enum Difficulty
{
    /// <summary>Easy.</summary>
    Easy,
    /// <summary>Normal.</summary>
    Normal,
    /// <summary>Insane.</summary>
    Insane,
}

/// <summary>A race a player plays, as the lobby offers it; each is the game's <c>RACE_*</c> number.</summary>
public enum Race
{
    /// <summary>Human (<c>RACE_HUMAN</c>).</summary>
    Human = 1,
    /// <summary>Orc (<c>RACE_ORC</c>).</summary>
    Orc = 2,
    /// <summary>Undead (<c>RACE_UNDEAD</c>).</summary>
    Undead = 3,
    /// <summary>Night elf (<c>RACE_NIGHTELF</c>).</summary>
    NightElf = 4,
}

/// <summary>How a run is set up.</summary>
public sealed class SimulationOptions
{
    /// <summary>The seed of the game's random numbers: the same map, seed and input give the same run.</summary>
    public int Seed { get; init; }

    /// <summary>
    /// The slots people play, 0 to 23, the first of them the local player, whose game the run is; null for a
    /// single-player game in the map's first user slot. Empty for a game of computers only, which is seen from the
    /// first computer's slot.
    /// </summary>
    public IReadOnlyList<int>? Users { get; init; }

    /// <summary>The slots computers play; null for the map's computer slots that aren't among <see cref="Users"/>.</summary>
    public IReadOnlyList<int>? Computers { get; init; }

    /// <summary>The difficulty the computers play at.</summary>
    public Difficulty Difficulty { get; init; } = Difficulty.Normal;

    /// <summary>
    /// The graphics mode the local player has chosen in the game's options, whose data the run reads: a unit's scale and
    /// animation speeds, the game camera, the sound files found. Reforged unless given (decisions D680).
    /// </summary>
    public GraphicsMode Graphics { get; init; }

    /// <summary>The race of a slot, where the lobby chose it; null for the map's.</summary>
    public IReadOnlyDictionary<int, Race>? Races { get; init; }

    /// <summary>The start location of a slot, where the lobby placed it; null for the one the map's <c>config</c> gives.</summary>
    public IReadOnlyDictionary<int, int>? StartLocations { get; init; }

    /// <summary>
    /// The simulated <c>Documents\Warcraft III</c> the run reads and writes: its <c>CustomMapData</c> files and saved
    /// game caches. Give the same one to the next run to keep them.
    /// </summary>
    public Documents Documents { get; init; } = new();

    /// <summary>
    /// Natives to run as Missing: calling one stops the run with its name, as a native MirrorImaged does not have would. For testing how a map or a
    /// tool copes with one. The <c>MIRROR_MISSING</c> environment variable, names separated by commas, adds to it.
    /// </summary>
    public IReadOnlyList<string>? TreatAsMissing { get; init; }

    /// <summary>The desync check's: which machine the run is on (<see cref="GameNatives.Machine"/>).</summary>
    internal int Machine { get; init; }

    /// <summary>The desync check's: runs once before any of the script, then after each C# function the script calls, where <see cref="Simulation.Stack"/> reads that call's Lua stack.</summary>
    internal Action<Simulation>? Called { get; init; }
}

/// <summary>
/// A map's script running on a simulated game, with no game open. <see cref="Load(string, SimulationOptions?)"/> sets <c>common.j</c>'s globals,
/// runs the installed game's <c>blizzard.j</c>, then the script, its <c>config</c> and <c>main</c>;
/// <see cref="Advance"/> moves the clock on and runs the timers that fall due. A Lua error goes in the log and the run
/// carries on, as the game drops it. A Missing native stops the run, and so does a call the game closes on:
/// <see cref="Stopped"/> is then a <see cref="LuaException"/> that starts with the calling line
/// (<c>war3map.lua:3: The native ...</c>), whose inner exception is the <see cref="MissingNativeException"/> or the
/// <see cref="GameClosedException"/>, and <see cref="Advance"/> throws it. The log keeps what came before.
/// </summary>
public sealed partial class Simulation : IDisposable
{
    readonly Game _game;
    readonly GameNatives _natives;
    readonly LuaState _lua = new() { Halts = e => e is MissingNativeException or GameClosedException };
    readonly bool _jass;
    TimeSpan _time;
    readonly HashSet<string> _treatAsMissing;
    Func<SimulationOptions?, Simulation> _reload = _ => throw new InvalidOperationException("The simulation was not loaded from a map");
    // The documents as the run was given them, before its script ran: what a run made again starts from (decisions D901)
    readonly Documents _startDocuments;
    readonly int _machine;

    // script: the map's Lua, for a JASS map made from its war3map.j with JASS's rules, which the run keeps (decisions D130)
    Simulation(GameData data, byte[] script, string blizzard, SimulationOptions options)
    {
        var info = data.Map!.Files.Info;
        _jass = data.Map.Jass;
        _game = new Game(options.Seed);
        (_startDocuments, _machine) = (options.Documents.Copy(), options.Machine);
        _treatAsMissing = [.. options.TreatAsMissing ?? [], .. (Environment.GetEnvironmentVariable("MIRROR_MISSING") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        _natives = new GameNatives(_game) { Threads = new ScriptThreads(this), Documents = options.Documents, RunPreloadFile = RunPreloadFile, AiLoader = LoadAi, Data = data, Jass = _jass, Difficulty = (int)options.Difficulty, Machine = options.Machine };
        try
        {
            var (users, computers, others) = Lineup(info, options);
            foreach (var file in data.Map.Unread) _game.Write("map", "left out, as it can't be read: " + file);
            _natives.Place();
            // Each machine's memory is laid out its own way (D740): the first machine's is the arena's own, so a lone run is unchanged
            if (options.Machine > 0) _lua.Run($"local t = {{}} for i = 1, {options.Machine * 37} do t[i] = {{i}} end", "layout");
            foreach (var native in NativeMethods.OrderBy(method => method.Name, StringComparer.Ordinal))
                _lua.Register(native.Name, Bind(native));
            foreach (var (name, value) in _natives.Globals())
                _lua[name] = value is handle h ? ToLua(h, h.GetType()) : value;
            if (options.Called is { } called)
            {
                called(this);
                _lua.Called = () => called(this);
            }
            AddLuaExtras();
            AddPreloader();
            if (_jass) AddJassRules();
            _lua.Run(blizzard, "blizzard.lua");
            if (_jass) (_lua.OperationLimit, _lua.NestsInMain) = (OperationLimit, true);
            Protect(() => _lua.Run(script, "war3map.lua"));
            Protect(() => _lua.Call("config"));
            var flags = info?.MapFlags ?? 0;
            _natives.Seat(users, computers, others, flags.HasFlag(MapFlags.UseCustomForces), flags.HasFlag(MapFlags.FixedPlayerSettingsForCustomForces),
                info?.Players.Where(p => p.Controller == PlayerController.Computer).DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => data.Map.Resolve(p.Name)));
            foreach (var (slot, race) in options.Races ?? new Dictionary<int, Race>())
                if (_natives.Player(slot) is { } player) player.Race = (int)race;
            foreach (var (slot, start) in options.StartLocations ?? new Dictionary<int, int>())
                if (_natives.Player(slot) is { } player) player.StartLocation = start;
            Protect(() => _lua.Call("main"));
        }
        catch (LuaException e) when (_lua.Halted is not null)
        {
            Stopped = e;
        }
        catch
        {
            _lua.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Loads the map at <paramref name="path"/> and runs <c>blizzard.j</c>, its script and <c>config</c> (a JASS map's
    /// <c>war3map.j</c> made into Lua that keeps JASS's rules, and blizzard.j likewise), seats the
    /// players as the lobby does (<see cref="SimulationOptions.Users"/>, from the map's <c>war3map.w3i</c> unless the
    /// options say), and runs <c>main</c>; if a Missing native stops the run there, the simulation comes back
    /// <see cref="Stopped"/>.
    /// </summary>
    /// <exception cref="FileNotFoundException">The map has no <c>war3map.lua</c> or <c>war3map.j</c>.</exception>
    /// <exception cref="InvalidDataException">
    /// The map's <c>war3map.j</c> isn't JASS the game loads, or a file of the map can't be read, other than the terrain,
    /// doodad and placed-unit files, which are left out (<see cref="Unread"/>); the message names it.
    /// </exception>
    /// <exception cref="NotSupportedException">MirrorImaged can't make the map's <c>war3map.j</c> into Lua.</exception>
    /// <exception cref="DirectoryNotFoundException">No Warcraft III is installed, whose <c>blizzard.j</c> and standard data every run needs.</exception>
    /// <exception cref="LuaException"><c>blizzard.j</c>'s Lua doesn't load or run (<c>blizzard.lua:N: ...</c>), so no map can.</exception>
    /// <exception cref="ArgumentException">
    /// The options seat no person, a slot twice, a slot the map's <c>war3map.w3i</c> doesn't have, a person in a slot
    /// the map gives a computer, or anyone in its neutral or rescuable slots; checked before any of the map's Lua runs.
    /// </exception>
    public static Simulation Load(string path, SimulationOptions? options = null)
    {
        var map = Read(path); // first, so a missing map says so whether or not the game is installed
        var blizzard = Blizzard.Lua(map.Jass);
        var script = map.Jass ? JassLua(path, map.Script!, Blizzard.Syntax()) : map.Script!;
        return Recorded(new(new GameData(StandardData.Installed(GameInstall.Require(), map.Files.Info, options?.Graphics ?? default), map), script, blizzard, options ?? new SimulationOptions()), path, options, o => Load(path, o));
    }

    /// <summary>
    /// As <see cref="Load(string, SimulationOptions?)"/>, with <paramref name="blizzard"/> run in place of the
    /// installed game's <c>blizzard.j</c> and <paramref name="data"/> in place of its standard data (none when null):
    /// <c>""</c> and the data a test gives for the tests of the runtime itself, which run without the game. A JASS map's
    /// script is then made into Lua knowing only common.j.
    /// </summary>
    /// <exception cref="ArgumentException">The data was read for another graphics mode than the options give.</exception>
    internal static Simulation Load(string path, string blizzard, SimulationOptions? options = null, StandardData? data = null)
    {
        var graphics = options?.Graphics ?? default;
        if (data is not null && data.Graphics != graphics)
            throw new ArgumentException($"The data was read for {data.Graphics} graphics and the run is in {graphics} graphics", nameof(data));
        var map = Read(path);
        var script = map.Jass ? JassLua(path, map.Script!, null) : map.Script!;
        return Recorded(new(new GameData(data ?? new StandardData { Graphics = graphics }, map), script, blizzard, options ?? new SimulationOptions()), path, options, o => Load(path, blizzard, o, data));
    }

    // The recording starts with the map and everything else the run was given that it can keep (decisions D900)
    static Simulation Recorded(Simulation simulation, string path, SimulationOptions? options, Func<SimulationOptions?, Simulation> reload)
    {
        simulation._reload = reload;
        var recording = simulation._recording;
        (recording.Map, recording.Seed) = (path, options?.Seed ?? 0);
        (recording.Users, recording.Computers) = (options?.Users?.ToArray(), options?.Computers?.ToArray());
        recording.Difficulty = options?.Difficulty ?? Difficulty.Normal;
        recording.Graphics = options?.Graphics ?? default;
        (recording.Races, recording.StartLocations) = (options?.Races?.ToDictionary(), options?.StartLocations?.ToDictionary());
        recording.TreatAsMissing = simulation._treatAsMissing.Count > 0 ? [.. simulation._treatAsMissing.Order(StringComparer.Ordinal)] : null;
        return simulation;
    }

    static MapArchive Read(string path) =>
        MapArchive.Read(path) is { Script: not null } map ? map : throw new FileNotFoundException($"{path} has no war3map.lua or war3map.j", path);

    // Who the lobby seats: the people and computers the options name, else the map's first user and its computers, and
    // the map's neutral and rescuable slots, which always play. Checked against war3map.w3i's slots before any Lua runs:
    // a person only where the map has a user, a computer where it has a user or a computer.
    static (IReadOnlyList<int> Users, IReadOnlyList<int> Computers, IReadOnlyList<int> Others) Lineup(MapInfo? info, SimulationOptions options)
    {
        var players = info?.Players ?? [];
        var users = options.Users ?? [players.FirstOrDefault(p => p.Controller == PlayerController.User)?.Id ?? 0];
        var computers = options.Computers ?? [.. players.Where(p => p.Controller == PlayerController.Computer).Select(p => p.Id).Except(users)];
        GameNatives.CheckSeats(users, computers);
        if (info is not null)
            foreach (var (slot, person) in users.Select(slot => (slot, true)).Concat(computers.Select(slot => (slot, false))))
            {
                var controller = players.FirstOrDefault(p => p.Id == slot)?.Controller;
                if (controller is null or PlayerController.None)
                    throw new ArgumentException($"Slot {slot} isn't one of the map's players in war3map.w3i ({string.Join(", ", players.Select(p => p.Id))})");
                if (controller != PlayerController.User && (person || controller != PlayerController.Computer))
                    throw new ArgumentException($"A {(person ? "person" : "computer")} can't play slot {slot}: the map gives it to a {controller.ToString()!.ToLowerInvariant()} player");
            }
        return (users, computers, [.. players.Where(p => p.Controller is PlayerController.Neutral or PlayerController.Rescuable).Select(p => p.Id)]);
    }

    /// <summary>
    /// Whether the map has paused the game (<c>PauseGame</c>): its clock doesn't move, and only the map can go on, as in
    /// the game. While it is paused, an advance runs only what was due in the step it paused in, and input (a dialog's
    /// button, chat, a key) still fires the map's events, from which it can go on.
    /// </summary>
    public bool Paused => _game.Paused;

    /// <summary>
    /// The map's files left out as they can't be read (<see cref="MapArchive.Unread"/>), each also the run's first log
    /// entries: <c>0.000 map: left out, as it can't be read: war3map.w3e: ...</c>.
    /// </summary>
    public IReadOnlyList<string> Unread => _natives.Data.Map!.Unread;

    /// <summary>
    /// Whether the map has ended the game (<c>EndGame</c>): the rest of that step ran, and the clock doesn't move again.
    /// </summary>
    public bool Ended => _game.Ended;

    /// <summary>The documents the run reads and writes, <see cref="SimulationOptions.Documents"/>.</summary>
    public Documents Documents => _natives.Documents;

    /// <summary>The natives the run's script calls.</summary>
    internal GameNatives Natives => _natives;

    /// <summary>The Lua stack of the call a native is running for now (<see cref="LuaState.Traceback"/>).</summary>
    internal string Stack() => _lua.Traceback();

    /// <summary>A hash of the world now (time, players, units): equal for two runs of a map with one seed and the same input at every step.</summary>
    public string StateHash() => _natives.Hash();

    /// <summary>The player says the message, as if typed in the game: the chat events registered for it fire.</summary>
    public void Say(int player, string message)
    {
        Apply(new(_game.Step, "say", player, Text: message), true);
    }

    /// <summary>
    /// What the run showed, an entry each: the time in seconds, where it came from (<c>print</c>, <c>player 0</c> for
    /// text shown to a player, <c>error</c> for a Lua error) and the text, every line of it so marked.
    /// </summary>
    public IReadOnlyList<string> Log => _game.Log;

    /// <summary>
    /// Every call of a Recorded native, and of a native marked <see cref="NativeAttribute.KeepCalls"/>, in order: kept
    /// apart from <see cref="Log"/>, which is what the map shows (D98, D820).
    /// </summary>
    public IReadOnlyList<RecordedCall> RecordedCalls => _recordedCalls;

    readonly List<RecordedCall> _recordedCalls = [];

    /// <summary>What stopped the run, if something has: no more of it can run.</summary>
    public LuaException? Stopped { get; private set; }

    /// <summary>
    /// Moves the clock on by <paramref name="time"/>. The clock moves in whole steps of 1/1024 s, to the step nearest
    /// all the time asked for so far, so many short advances add up as one long one. A paused game's clock doesn't
    /// move, and once the game goes on it moves from where it stopped; an ended game's never moves again.
    /// </summary>
    /// <exception cref="LuaException">The run has stopped, or a Missing native stopped it now: <see cref="Stopped"/>.</exception>
    public void Advance(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);
        if (Stopped is not null) throw Stopped;
        _time += time;
        try { _game.Advance(Game.Steps(_time.TotalSeconds) - _game.Step); }
        catch (LuaException e) when (_lua.Halted is not null)
        {
            Stopped = e;
            throw;
        }
        // Paused time isn't the game's, so the next advance goes on from where it stopped.
        if (_game.Paused || _game.Ended) _time = TimeSpan.FromSeconds((double)_game.Step / Game.StepsPerSecond);
    }

    /// <summary>Ends the run and frees what it holds.</summary>
    public void Dispose() => _lua.Dispose();

    // Runs Lua with os.clock and os.time on the game's clock; an error goes in the log, unless it stops the run.
    void Protect(Action run)
    {
        // Each machine's wall clock runs a second ahead of the one before (D741)
        _lua.Clock = TimeSpan.FromMilliseconds(_game.Step * 1000 / Game.StepsPerSecond) + TimeSpan.FromSeconds(_natives.Machine);
        try { run(); }
        catch (LuaException e) when (_lua.Halted is null)
        {
            _game.Write("error", Environment.GetEnvironmentVariable("MIRROR_TRACEBACK") is null ? e.Message.Split("\nstack traceback:")[0] : e.Message);
        }
    }

    // Runs a Lua thread as Protect runs Lua: null when it failed
    LuaThread? Started(Func<LuaThread> start)
    {
        LuaThread? thread = null;
        Protect(() =>
        {
            try { thread = start(); }
            // A thread nested past Lua's limit of C calls doesn't start: a Lua map's game drops it, but a JASS map's
            // closes (probes destructables-remove and destructables-remove-jass), here from about 190 threads deep, as
            // they nest from the main thread, where the game's JASS machine ran 900 and closed by 1000 (decisions D277)
            catch (LuaException e) when (_jass && e.Message.Contains("C stack overflow"))
            {
                throw new GameClosedException("The game closes: JASS threads nested too deep, each started inside the one before");
            }
        });
        return thread;
    }

    /// <summary>
    /// A Lua function a native keeps, such as a timer's or a condition's. It runs in a thread of its own, as the game
    /// runs a callback, where a wait never ends, unless a native starts it to run it on (decisions D70).
    /// </summary>
    sealed class LuaCode(Simulation simulation, LuaFunction function) : IScriptFunction, IDisposable
    {
        public void Run() => simulation.Started(function.Start)?.Dispose();

        // A condition passes on true or a number other than 0, and fails on anything else (probes triggers, triggers-2)
        public bool Evaluate()
        {
            using var thread = simulation.Started(function.Start);
            return thread is { Waiting: false, Results: [true or int and not 0 or float and not 0f, ..] };
        }

        // The integer a function gives, 0 for anything else (the AI's hero levels)
        public int EvaluateInt()
        {
            using var thread = simulation.Started(function.Start);
            return thread is { Waiting: false, Results: [int n, ..] } ? n : thread is { Waiting: false, Results: [float f, ..] } ? (int)f : 0;
        }

        public IScriptThread? Start() => Waiting.Of(simulation, simulation.Started(function.Start));

        public void Dispose() => function.Dispose();
    }

    /// <summary>A Lua thread waiting, which runs on as Protect runs Lua.</summary>
    sealed class Waiting(Simulation simulation, LuaThread thread) : IScriptThread
    {
        public static Waiting? Of(Simulation simulation, LuaThread? thread) => thread is { Waiting: true } ? new(simulation, thread) : null;

        public bool Resume()
        {
            simulation.Protect(thread.Resume);
            return thread.Waiting;
        }

        public void Dispose() => thread.Dispose();
    }

    /// <summary>The threads ExecuteFunc's function runs in, and the wait of any of the script's threads.</summary>
    sealed class ScriptThreads(Simulation simulation) : IScriptThreads
    {
        public IScriptThread? Start(string name) => Waiting.Of(simulation, simulation.Started(() => simulation._lua.Start(name)));

        public void Yield() => simulation._lua.Yield();
    }
}
