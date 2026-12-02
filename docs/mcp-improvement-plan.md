# Plan to improve the RimMolt game server and `rw`

This plan names eight changes, ranked by how much harm each one prevents. It ends with the first three to build and how to check them. Nothing here is built yet.

## What I found first

The server's source code is not on this machine. The mod is a compiled file from the Steam Workshop:

- `~/Library/Application Support/Steam/steamapps/workshop/content/294100/3796006886/Assemblies/RimMolt.dll`
- Author `leopoko`, package `leopoko.rimmolt`, for RimWorld 1.6. The mod's `About.xml` gives no source link.

To read it, I turned the compiled file back into C# with `ilspycmd` 9.1. The copy is in `/private/tmp/claude-501/-Users-tessaro-rimworld-agent/75480f00-e887-485a-8a2c-b8c2470a6f1a/scratchpad/decomp/`, and a reboot can clear that folder. The file paths and line numbers below point into that copy. To make it again, run this:

```
dotnet tool install ilspycmd --version 9.1.0.7988 --tool-path ./ilspy
DOTNET_ROLL_FORWARD=Major ./ilspy/ilspycmd -p -o decomp RimMolt.dll
```

Five facts from that code change the plan:

1. **The server already draws text maps.** `get_area` with `"render": "ascii"` returns a grid of walls, doors and traps. It draws no pawns. `notes.md` says `get_area` "returns a flat JSON list of things". That line is wrong, so the agent never used the map. See `RimMolt.Tools/EntityTools.cs` line 694.
2. **The server marks a refused call as a success.** A tool that fails returns `{"ok": false, "error": "..."}`, but the reply still says `"isError": false`. See `RimMolt.Server/McpHandler.cs` line 187. `rw` checks only `isError`, so `rw call` prints the refusal and exits 0. That is why the `pre-raid-auto` save "silently failed". A second `save_game` with the same name returns `ok: false` with `overwriteWarning`, and nothing reads it.
3. **The server has no streaming.** A `GET` request to `/mcp` returns error 405. See `RimMolt.Server/HttpServer.cs` line 146.
4. **The server never checks arguments.** It checks the tool name, then hands every argument to the tool, known or not. See `McpHandler.cs` line 172.
5. **Another mod can add tools.** `ToolRegistry.Register` is public. See `RimMolt.Server/ToolRegistry.cs` line 48. A small companion mod of our own could add new tools without changing RimMolt.

So each change below has two parts:

- **In `rw` now.** A new `rw` command in `rimworld_agent/` that calls and combines tools the server already has. We own this code, so we can build it today.
- **In the server later.** The same idea as a server change. We cannot edit RimMolt itself. We can ask the author, or we can write a companion mod that calls `ToolRegistry.Register`. A companion mod is C# built against the RimWorld 1.6 files, so each server item costs more.

## Words used here

- **Tool.** One game command the server offers, such as `get_pawn`. There are 109.
- **Reply.** The JSON a tool sends back.
- **Piggyback field.** Extra keys that the server adds to every reply. For example, `_threatWarning` lists hostiles near colonists on every reply, even a `get_area` reply. The keys are `_notifications`, `_delta`, `_paused`, `_dialogOpen` and `_threatWarning`.
- **Replay test.** A test that feeds `rw` a recorded set of replies instead of the live game. `tests/replay.py` already does this, and `scripts/record_game.py` records new sets.
- **Effort.** S is under half a day. M is one or two days. L is a week or more.

## The ranked list

### 1. A refused call must look like a failure

**Example.** `rw call save_game '{"name": "pre-raid-auto"}'` prints `{"ok": false, "overwriteWarning": true, ...}` and exits 0. The script reads exit 0 as success. A later reload loads an 11-day-old save.

**Rule.** When a reply has `"ok": false`, `rw` stops and says so.

- **In `rw` now.** `GameClient.call_tool` in `rimworld_agent/client.py` raises `GameRefused` when the reply has `"ok": false`. The name differs from `RefusedCall`, which means `rw` refused the call before sending it. `rw call` prints the error to stderr and exits 1. Add `rw save NAME`. It calls `save_game`, then `load_game {}` to list saves, and checks that the file for NAME has a timestamp from the last minute.
- **In the server later.** Set `isError: true` whenever a tool returns `ok: false`. In `save_game`, compare the file's timestamp before and after the save. Today the code at `GameSetupTools.cs` line 618 checks only that the file exists, so an old file passes.
- **New reply of `rw save`.**

```json
{"ok": true, "saved": "pre-raid-day44", "fileTime": "2026-12-01 14:02", "secondsAgo": 3}
```

  On failure, `rw save` exits 1 and prints a line like this one: `save "pre-raid-day44" failed: a save with that name already exists from 2026-11-30 09:12. Use a new name.`

- **Test.** A replay test feeds `call_tool` a reply with `ok: false` and checks that it raises `GameRefused`. A second test feeds `rw save` an old timestamp and checks exit code 1. Callers that expect `ok: false` must handle `GameRefused` themselves. Two callers do this today: `wait_game_hours` in `state.py` and `order_by_text` in `orders.py`. Their tests must still pass.
- **Effort.** S in `rw`. S in the server.

### 2. A text map with pawns on it

**Example.** This is the real `get_area` grid of the base on 1 Septober, with the pawn marks that `rw map` would add:

```
rw map 121 110 6

Map around 121,110, radius 6. North is up.
        x 115   121   127
  z 116   .............
  z 115   ...#######...
  z 114   ...#...a.#.e.
  z 113   ...#.a.a.#...
  z 112   ...#.ac..#...
  z 111   ...#..@.d#...
  z 110   ...#..b..#...
  z 109   ...###+###...
  z 108   ......b......
  z 107   .............

Legend: # wall, + door, a bed, b spike trap, c sleeping spot, d horseshoes pin, e crafting spot, @ colonist, ! hostile
Pawns:
  @ Smith (Human997) at 121,111, drafted
  ! Wasp (Human105790) at 127,101, 10 cells from Smith, off this map to the south-east
Doors:
  door 121,109: inside is north, with a trap at 121,110. Outside is south, with a trap at 121,108.
```

The `Doors` line says which side of each door is inside. The agent got that side wrong when it placed the traps.

**Rule.** Before placing traps or walls, look at `rw map` around the spot.

- **In `rw` now.** `rw map X Z [RADIUS]` makes three kinds of read-only call:
  1. `get_area` with `render: "ascii"` and `layer: "buildings"` for the grid.
  2. `list_things` with `category: "pawn"`, `nearX`, `nearZ` and `radius` for the pawns.
  3. `get_room` on the two cells beside each door. The side whose room is not outdoors is inside.

  `rw map` draws `@` for colonists, `!` for hostiles and `&` for animals over the grid. It prints rulers every 6 cells. Also fix the wrong line in `notes.md`.
- **In the server later.** Add `layer: "tactical"` to `get_area`. It draws walls, doors, traps, pawns, items on the ground and fire. Add `inside` and `outside` cells to each door in the legend.
- **New reply of `rw map --json`.**

```json
{
  "center": {"x": 121, "z": 110},
  "radius": 6,
  "rows": [{"z": 116, "cells": "............."}],
  "firstX": 115,
  "legend": {"#": "wall", "+": "door", "b": "spike trap", "@": "colonist", "!": "hostile", "&": "animal"},
  "pawns": [
    {"mark": "@", "id": "Human997", "name": "Smith", "x": 121, "z": 111, "drafted": true, "onMap": true},
    {"mark": "!", "id": "Human105790", "name": "Wasp", "x": 127, "z": 101, "nearestColonistCells": 10, "onMap": false}
  ],
  "doors": [{"x": 121, "z": 109, "inside": {"x": 121, "z": 110}, "outside": {"x": 121, "z": 108}}]
}
```

  `rows` has one entry per row, top row first. The example shows only the first row.

- **Test.** Replay tests built from a recording of these three calls. The tests check:
  - The `@` lands on the cell from `get_pawn`.
  - The door at 121,109 reports inside 121,110 and outside 121,108.
  - A pawn outside the radius is listed with `onMap: false` and is not drawn.
- **Effort.** M in `rw`. M in the server.

### 3. Pawn facts the agent can quote

**Example.** The agent said "healthy Smith outruns the raider". The game says otherwise:

```
rw fight Human997 Human105790

                          Smith (Human997)    Wasp (Human105790)
health                    51%                 100%
move speed                3.82 cells/s        4.31 cells/s
faster                    no                  yes, by 0.49 cells/s
bleeding                  0.42 per day        none
death from bleeding       in about 47 hours   none
tending                   self, Medicine 1    none
weapon                    short bow           knife, poor
melee damage per second   from the info card  from the info card
sharp armor               0%                  from the info card
Each number comes from the tool named in the --json output.
```

**Rule.** Before a claim about speed, health or who wins, run `rw fight` and quote its numbers.

- **In `rw` now.** `rw fight PAWN_ID OTHER_ID` reads each pawn with read-only calls:
  - `get_info_card` with `stat: "MoveSpeed"` gives the speed. The notes already record 4.60 for a healthy human, 3.82 for hurt Smith and 4.31 for Wasp.
  - `get_pawn` with `tab: "health"` gives `bleedRatePerDay` and the `Blood loss` severity.
  - `get_pawn` with `tab: "gear"` gives the weapon and armor.
  - `get_info_card` on the pawn gives the full stat list. Read the melee damage per second, the hit chance and the armor stats from that list.

  Death from bleeding is `(1 - bloodLossSeverity) / bleedRatePerDay * 24` hours. That is the formula RimWorld uses in `HealthUtility.TicksUntilDeathDueToBloodLoss`, and the server already calls that function for caravans at `WorldTools.cs` line 621. Before building, run one `get_info_card` on a pawn to confirm the stat names. Do not guess them.
- **Who would win.** Print only the numbers above. Do not print a verdict. RimWorld downs a pawn from pain, blood loss and part damage, not from a single hit-point total. A simple "seconds to kill" sum would be a guess dressed as a fact. Item 6 shows the agent what really happened after a fight.
- **In the server later.** Add `moveSpeed` and `bleedingHoursToDeath` to the `get_pawn` summary. Add a `get_combat_facts` tool that returns the reply below in one call.
- **New reply of `rw fight --json`.**

```json
{
  "pawns": [
    {
      "id": "Human997",
      "name": "Smith",
      "healthPercent": 51,
      "moveSpeedCellsPerSecond": 3.82,
      "bleedRatePerDay": 0.42,
      "bloodLossSeverity": 0.18,
      "hoursToDeathFromBleeding": 46.9,
      "selfTend": true,
      "medicineSkill": 1,
      "weapon": "short bow",
      "meleeDamagePerSecond": null,
      "sharpArmorPercent": 0,
      "from": {
        "moveSpeedCellsPerSecond": "get_info_card {\"id\":\"Human997\",\"stat\":\"MoveSpeed\"}",
        "bleedRatePerDay": "get_pawn {\"id\":\"Human997\",\"tab\":\"health\"}"
      }
    }
  ],
  "fasterId": "Human105790",
  "speedGapCellsPerSecond": 0.49
}
```

  The example lists only Smith. `null` means the game gave no number, and `rw` prints "unknown" for it.

- **Test.** Replay tests with recorded `get_info_card` and `get_pawn` replies for Smith and Wasp. The tests check that speed reads 3.82 and 4.31, that the faster pawn is Wasp, and that the hours to death follow the formula. Another test feeds a reply with no bleeding and checks for "none".
- **Effort.** M in `rw`. S for the two summary fields in the server, M for `get_combat_facts`.

### 4. Waits that stop at the right moment

**Example.** `scripts/ambush.py` steps time by 0.015 game hours and calls `list_things` after every step. It does this because a 0.1-hour wait let a pirate cross the whole bow range. Also, a letter opens a `Dialog_NodeTree` that force-pauses the game, and `rw wait` then returns `forcePaused` after 0 ticks with no word about the dialog.

**Rule.** Tell the wait what to stop for, then let it run.

- **In `rw` now.** `rw wait HOURS --until CONDITION` loops short `wait_for_event` steps and stops when the condition holds. Three conditions cover the failures in `notes.md`:
  - `hostile-within:N`, for a hostile N cells or fewer from any colonist.
  - `hurt`, for any colonist who lost health.
  - `bleeding-under:H`, for death from bleeding in under H hours.

  When a wait ends after 0 ticks with `forcePaused`, `rw wait` calls `list_windows`. It then prints the dialog title, its options and the fix line `uv run rw call window_action '{"option": "0"}'`.
- **In the server later.** Add a `stopWhen` argument to `wait_for_event` with the same three conditions. The server can check them every tick. `rw` can check them only between steps.
- **New reply of `rw wait --json`.**

```json
{"stoppedBecause": "hostile-within:15", "gameHours": 0.31, "detail": {"hostileId": "Human105790", "colonistId": "Human997", "cells": 14}}
```

- **Test.** A replay test with a fake game clock in which the hostile moves closer on each step. The test checks that the wait stops at the first step at or under 15 cells. A second test checks that a 0-tick `forcePaused` reply prints the dialog fix line.
- **Effort.** M in `rw`. M in the server.

### 5. Why a pawn does what it does, and a way to hold it

**Example.** Smith was undrafted with Construction and Plants work on while a raider was on the map. He walked up to the raider and started a melee.

**Rule.** When a hostile is on the map, a working colonist stays inside a small allowed area with the hostility response set to Flee.

- **In `rw` now.**
  - `rw why PAWN_ID` prints the facts that decide a pawn's next job. They are the current job, the drafted state, the hostility response, the allowed area, the work priorities and the last five entries of `get_pawn` with `tab: "log"`. The server does not say which part of RimWorld's job logic picked the job. `rw why` cannot show that part.
  - `rw hold PAWN_ID minX minZ maxX maxZ` makes or updates an allowed area named `hold-PAWN_ID` with `manage_area`. It assigns the area with `set_allowed_area` and sets the response to Flee with `set_hostility_response`. `rw hold PAWN_ID --off` clears all three. In `rw state`, add a rank 1 problem for each undrafted colonist who has no hold area while a hostile is on the map.
- **In the server later.** Add `jobSource` to the `get_pawn` summary. RimWorld stores it on each job in two fields: `job.jobGiver`, such as `JobGiver_AIFightEnemies`, and `job.workGiverDef`, such as `WorkGiver_ConstructFinishFrames`. A true hold that blocks all new jobs needs a Harmony patch, which is code that changes a RimWorld function while the game runs. That is effort L, and the allowed area does most of the job.
- **New reply of `rw why --json`.**

```json
{
  "id": "Human997",
  "job": "Construct spike trap",
  "drafted": false,
  "hostilityResponse": "Attack",
  "allowedArea": "unrestricted",
  "topWork": ["Construction 1", "Research 1", "PlantCutting 2"],
  "recentLog": ["Smith started melee with Wasp", "Wasp hit Smith with knife"],
  "jobSource": null,
  "warnings": ["Hostile Wasp is 10 cells away and Smith is undrafted with no hold area."]
}
```

  `jobSource` stays `null` until the server sends it.

- **Test.** Replay tests check that `rw why` lists the warning when a hostile is present and Smith is undrafted. Another test checks that `rw hold` sends the three calls with the right arguments. The game is never called in these tests.
- **Effort.** S for `rw why`, M for `rw hold`. L for a true server hold.

### 6. Check what happened before you claim it

**Example.** The agent said a trap killed the raider but never read the raider's log.

**Rule.** Before a claim about a fight, read both pawns' logs.

- **In `rw` now.** `rw log ID [--last N]` reads `get_pawn` with `tab: "log"` and prints the combat lines, newest first. `rw fight` includes the last three lines for each pawn.
- **In the server later.** Nothing new. The log tab has the facts.
- **New reply of `rw log --json`.**

```json
{"id": "Human105790", "name": "Wasp", "dead": true, "lines": [{"tick": 2716000, "text": "Wasp stepped on a spike trap and was killed"}]}
```

- **Test.** A replay test with a recorded log reply checks the order and the filter.
- **Effort.** S.

### 7. Refuse stale trade data

**Example.** `list_trade` returned a deal from an earlier game because no trade window was open.

**Rule.** Read a trade only while the `Dialog_Trade` window is open.

- **In `rw` now.** `rw trade` calls `list_windows` first. With no `Dialog_Trade` window, it exits 1 and prints this line: `No trade window is open. Open one with rw order NEGOTIATOR_ID TRADER_ID "Trade with"`. With the window open, it prints `list_trade`.
- **In the server later.** Make `list_trade` return `ok: false` when no trade window is open.
- **Test.** A replay test with no trade window checks for exit 1.
- **Effort.** S.

### 8. The server rejects unknown arguments

**Example.** `manage_area` takes `op`. A call that sends `action` in its place reaches the tool, and the tool never reads `action`. No error comes back.

- **In `rw` now.** Done. `rimworld_agent/arguments.py` checks every call against the tool schema.
- **In the server later.** In `ToolRegistry.Call`, compare the argument names to `InputSchema.properties` and return an error that names the unknown argument. This protects other clients, such as the Pi `rimmolt` tools.
- **Effort.** S for the author.

## Would streaming help?

No, not for this agent. These are the reasons:

- **The agent reads only at the end of a call.** Claude Code and Pi read a reply when a command finishes. A stream that sends events while the agent thinks has no reader. The events wait in a queue, which is what the `_notifications` piggyback field already does on every reply.
- **The game must stay paused while the agent thinks.** One game hour takes about 42 real seconds at speed 1. One turn of thinking takes 10 to 60 seconds. A raider at 4.31 cells per second crosses 35 cells of bow range in about 8 seconds at speed 1. Letting the game run during a turn loses fights.
- **The server cannot stream.** `GET /mcp` returns 405. Streaming would be a server change in a mod we do not own.

What helps instead is item 4. A wait that knows what to stop for gives the same early warning as a stream, and it keeps the game paused while the agent thinks.

## First three to build

Build items 1, 2 and 3. Item 1 makes every later command trustworthy, because a refused call can no longer pass as a success. Item 2 fixes the traps on the wrong side of the door. Item 3 fixes the wrong claim about speed.

### Landing order and dependencies

```
PR-1 fail on ok:false, rw save  ──┬──> PR-2 rw map
                                  └──> PR-3 rw fight
```

PR-2 and PR-3 both need PR-1, because their read calls must fail loudly. PR-2 and PR-3 do not depend on each other, so two people can build them at the same time.

These are the files each PR may touch:

| PR | Files |
| --- | --- |
| PR-1 | `rimworld_agent/client.py`, `rimworld_agent/cli.py`, `rimworld_agent/state.py`, `rimworld_agent/orders.py`, `scripts/ambush.py`, `tests/test_client.py`, `tests/test_save.py` |
| PR-2 | new `rimworld_agent/area_map.py`, `rimworld_agent/cli.py`, `scripts/record_game.py`, `tests/test_area_map.py`, `tests/fixtures/`, `notes.md` |
| PR-3 | new `rimworld_agent/pawn_facts.py`, `rimworld_agent/cli.py`, `scripts/record_game.py`, `tests/test_pawn_facts.py`, `tests/fixtures/` |

PR-2 and PR-3 both edit `cli.py` and `scripts/record_game.py`. Each adds its own lines, so a merge needs only a small fix.

### PR-1: a refused call fails, and `rw save` checks the file

- [ ] Depends on nothing.
- [ ] Change. `call_tool` raises `GameRefused` on `ok: false`. `rw call` exits 1. `rw save NAME` checks the file timestamp. `ambush.py` stops hiding errors behind `return {}`.
- [ ] Result you see. `rw call save_game` on a name that exists prints the warning and exits 1.
- [ ] Unit. New tests pass, and `uv run pytest` passes in full. `uv run pyright` is clean.
- [ ] Live, after `STOP` exists. Run `uv run rw save zz-rw-save-test` twice. Pass: the first run prints `"ok": true` with `secondsAgo` under 60. The second run exits 1 and names the old timestamp.
- [ ] Perf. Not needed. The change adds no calls to `rw call`, and `rw save` makes two.

### PR-2: `rw map`

- [ ] Depends on PR-1.
- [ ] Change. `rw map X Z [RADIUS]` and `--json` as in item 2. Add `get_area` and `get_room` to `READ_ONLY_TOOLS` in `scripts/record_game.py`. Fix the `get_area` line in `notes.md`.
- [ ] Result you see. The map above, with `@`, `!` and a `Doors` line.
- [ ] Unit. The three replay tests from item 2 pass. The full suite passes.
- [ ] Live, read-only, safe during play. Run `uv run rw map 121 110 6`. Pass: `+` sits at 121,109. The trap `b` sits at 121,110 and at 121,108. The `Doors` line says inside is north. `@` sits on Smith's cell from `uv run rw call get_pawn '{"id": "Human997"}'`.
- [ ] Perf. First measure `time uv run rw call get_area` with the same bounds. Fail if `rw map` takes more than 2 seconds longer than that baseline.

### PR-3: `rw fight`

- [ ] Depends on PR-1.
- [ ] Change. `rw fight PAWN_ID OTHER_ID` and `--json` as in item 3. Before writing the parser, record one `get_info_card` reply for a pawn and read the exact stat names from it.
- [ ] Result you see. The table above with real numbers and a `from` entry for each number.
- [ ] Unit. The replay tests from item 3 pass. The full suite passes.
- [ ] Live, read-only. Run `uv run rw fight Human997 HOSTILE_ID`, or name Smith twice when no hostile is on the map. Pass: the move speed equals the value from `uv run rw call get_info_card '{"id": "Human997", "stat": "MoveSpeed"}'`. When Smith bleeds, take a screenshot of his Health tab. Pass: the death time in the game matches `rw fight` within one hour.
- [ ] Perf. Count the calls. Fail if `rw fight` makes more than 8 game calls for two pawns.

## Verification plan

1. **Unit tests for every command.** Each new command gets replay tests built from recorded replies. Tests check the data that each command builds, not its printed text. Examples are the cell under `@` or the faster pawn's id.
2. **Fresh recordings.** `scripts/record_game.py` records only read-only tools, so recording is safe while the other agent plays. Record once per PR and commit the fixture.
3. **Full suite and types.** Run `uv run pytest` and `uv run pyright` before each PR is called done, and paste the output.
4. **Live checks that read only.** `rw map`, `rw fight`, `rw why` and `rw log` make read-only calls, so they can run during play. Run them sparingly.
5. **Live checks that write.** `rw save` and `rw hold` change the game. Run them only after the file `STOP` exists, on a save made for the test.
6. **A replay of the real failure.** After `STOP` exists, load `smith-day44-raid` and run `rw map 121 110 6` before the traps exist. The map must show the door row at z 109 and say which side is inside. Then run `rw fight` on Smith and the raider. The speed gap must match the 0.29 cells per second for healthy Smith and 0.49 for hurt Smith that `notes.md` records.

## What stays unproven

- The exact stat names for melee damage per second and armor on the pawn info card. PR-3 starts by reading them from one reply.
- Whether the `Blood loss` severity appears as a number in `get_pawn` with `tab: "health"`. If it does not, `rw fight` prints "unknown" for death from bleeding, and the server item becomes the only fix.
- Whether the author accepts server changes. No source link exists, so a companion mod may be the only route for the server items.

## Addendum, 12 Aprimay 5501: a mad muffalo did not stop the wait

Connor reported: "a muffalo just got mad and the rimmolt did not pause."

What the server code does (`RimMolt.Bridge/WaitController.cs`, `Tick`): a wait stops with `threatAppeared` only when the hostile count goes from 0 to more than 0 (`num > 0 && _startHostileCount == 0`). When a hostile was already on the map when the wait began, a second hostile adds nothing: 2 to 3 does not stop the wait. A muffalo that goes manhunter has no letter, so no `letter` stop either.

Two causes together on 12 Aprimay:
1. Server: the stop rule above. Fix in a companion mod: stop when `num > _startHostileCount`.
2. Harness: my wait loops filtered hostiles to ids that start with "Human", so a mad animal never counted. Fix: wait with `rw wait HOURS --until hostile-within:N`, which counts every hostile.
