## Progress `███████████████░░░░░` 74%

Each row lists what it covers. An item is done when the check below found no difference in it, partly done (half) when it works but differs from the game, and missing (0) when it isn't there. A row's percentage is the average of its items, and the total is the average of the rows.

The check compared MirrorImaged 1.0.1 with the game (3.0.1.24371, classic graphics) on recorded facts about the game. Of 1,195 results, 407 matched and 291 differed. In 40, the game's result didn't match the recorded fact, in some cases because the setup differed. Another 56 weren't reproduced, 201 weren't run and 200 aren't about a running map. 19 of the 291 turned out to be by design, not real differences or not proven. The facts lean towards edge cases, and an area they didn't test counts as done, so this page shows what is known to be left, not how accurate MirrorImaged is. The differences found before the check are in `probes/differences`.

| #                             | Description                                                                                                                   | Progress                                                       |
| ----------------------------- | ----------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------- |
| 0. Foundation                 | Repository, CI, natives gen, Lua, loading maps, main runner                                                                   | `██████████████████░░` 92% (5 of 6 done, 1 partly)             |
| 1. Core                       | Triggers, threads, timers, hashtables, strings, random numbers, time of day, players, files, cache, handles, JASS             | `█████████████░░░░░░░` 63% (3 of 12 done, 9 partly)            |
| 2. Data and units             | Map files, game data, units, heroes, items, destructables, damage, groups, regions, unit abilities, transports                | `███████████░░░░░░░░░` 55% (1 of 11 done, 10 partly)           |
| 3. Orders, movement, combat   | Orders, pathfinding, combat, splash, regeneration, building placement, construction, upgrades, training, research, harvesting | `████████░░░░░░░░░░░░` 41% (0 of 11 done, 9 partly, 2 missing) |
| 4. Abilities and buffs        | Casting, ability effects, buffs and auras                                                                                     | `██████████░░░░░░░░░░` 50% (0 of 3 done, 3 partly)             |
| 5. Presentation and interface | Cameras, sounds, visual effects, text, frames, the game's own frames, dialogs, multiboards                                    | `███████████░░░░░░░░░` 56% (2 of 8 done, 5 partly, 1 missing)  |
| 6. Players, input, visibility | Chat, keys, mouse, selection, sync, leaving, fow, desyncs                                                                     | `███████████████░░░░░` 75% (4 of 8 done, 4 partly)             |
| 7. AI                         | `common.ai`, melee AI, campaign AI, creeps                                                                                    | `███████████████░░░░░` 75% (2 of 4 done, 2 partly)             |
| 8. Test tools                 | C# API, Lua API, commands, snapshots, recordings                                                                              | `████████████████████` 100% (5 of 5 done)                      |
| 9. Viewer                     | Webapp for watching/scrubbing recordings                                                                                      | `████████████████████` 100% (1 of 1 done)                      |
| 10. Accuracy and speed        | More probes, whole-corpus runs, benchmarks, linux/macOS                                                                       | `██████████████████░░` 88% (3 of 4 done, 1 partly)             |
| 11. Docs and release          | docs, guides, examples, 1.0 release                                                                                           | `████████████████████` 100% (4 of 4 done)                      |

### Natives

Every native in `common.j` and `common.ai` has a level. A level is about the native alone, so an Exact native can still read a wrong number from a Close model.

| Level    | Meaning                                                 | Count | Share                      |
| -------- | ------------------------------------------------------- | ----- | -------------------------- |
| Exact    | Matches the game on every case a probe measured         | 445   | `█████░░░░░░░░░░░░░░░` 24% |
| Close    | A documented model, not fully measured                  | 1,042 | `███████████░░░░░░░░░` 57% |
| Recorded | Changes nothing a map can read back; the call is logged | 348   | `████░░░░░░░░░░░░░░░░` 19% |
| Missing  | Stops the run with the native's name                    | 0     | `░░░░░░░░░░░░░░░░░░░░` 0%  |
