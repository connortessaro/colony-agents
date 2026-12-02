# Design spec: our own RimWorld mod and game server for the agent

Connor asked for this: "i think we should build our own mcp and mod to connect an ai agent to play rimworld."

This file is a design. Nobody has built any of it yet. Nothing gets built until Connor reads the spec and says go. Nothing gets installed until Connor says go a second time, because an install needs a game restart.

## Summary on one page

**What we build.** We build a RimWorld mod called Agent Bridge. It runs a small game server inside RimWorld at `http://127.0.0.1:8788/mcp`. An AI agent (Claude Code, Pi, or our `rw` command) talks to that server. The server speaks MCP, the Model Context Protocol, which is the standard way an AI client calls tools.

**Why we build it.** The server we use today is RimMolt. It lost us fights and saves. Its wait did not stop when a muffalo went mad. It marked refused calls as successes. It accepted arguments it did not know. It kept a dead wait open for up to 600 seconds. Our `rw` command patches these problems from outside, but `rw` can look at the game only between waits, never on every game tick. Section 1 lists every failure.

**What the server looks like.** Version 1 has 26 tools in four groups:

- Ten observe tools read the game and never change it. The main one is `snapshot`, which returns the whole colony in one call, with derived facts and a ranked list of problems.
- Eleven act tools change the game. Each one replies with what changed.
- Two time tools control the clock. The main one is `advance`. It lets time run and checks a list of stop conditions on every game tick, such as "a hostile came within 15 cells".
- Three save tools save, load, and list saves, and each save is checked on disk.

**The four safety rules.**

1. A read tool never changes the game.
2. A write tool replies with what changed.
3. Every reply says whether the game is paused, why, and what time it is.
4. The server refuses an argument that the tool does not know, and the refusal is marked as an error.

**How it runs.** RimWorld code may run only on the main game thread. The HTTP server runs on a second thread. It checks each request, puts it on a queue, and waits. The game's frame update takes requests off the queue and runs them. A per-tick hook checks the stop conditions.

**How we get there.** We build it in six phases. Each phase ends in something Connor can watch work. Phase 1 is a read-only `snapshot` and a guarded `advance`. Both servers run side by side until ours does everything the agent needs. Then `rw` becomes a thin client of our server.

**What Connor decides.** Section 12 lists 11 questions, each with a recommended answer.

## Words used here

Each word has one meaning in this file.

- **Tick.** The game's smallest step of time. One game hour is 2500 ticks. At speed 1 the game runs 60 ticks per real second, so one game hour takes about 42 real seconds.
- **Main thread.** The one line of execution that runs RimWorld's code. A second thread that touches a pawn can crash the game.
- **Tool.** One command that the server offers, such as `snapshot`.
- **Read tool.** A tool that only looks.
- **Write tool.** A tool that changes the game.
- **Reply.** The JSON that a tool sends back.
- **Refusal.** A reply that says no. The tool changed nothing. MCP marks it with `isError: true`.
- **Clock stamp.** The `clock` object at the top of every reply. For example, `{"tick": 4135246, "date": "13 Aprimay 5501", "hour": 14.2, "paused": true, "pausedBy": "agent"}`.
- **Force-pause.** RimWorld pauses itself while some windows are open, such as a "Research finished" letter. Time cannot run until someone answers the window.
- **Hostile.** Any pawn that will attack the colony. Raiders are hostile. A manhunter animal is hostile too.
- **Stop condition.** One rule that ends an `advance`, written as data. For example, `{"kind": "hostile_within", "cells": 15}`.
- **Edge.** A stop condition fires when something becomes true during the advance. A condition that was already true when the advance began does not fire again. Example: a raider stands 12 cells away when you start. `hostile_within 15` does not stop at tick 0. It stops when a second raider comes within 15 cells.
- **Derived fact.** A number that the game knows but does not show, worked out from game data. For example, the hours until a colonist bleeds out.
- **Problem.** One item in the ranked list in `snapshot`, with a rank from 1 to 7, a summary, and a fix.
- **Fix.** The tool call that solves a problem, written as data: `{"tool": "draft", "arguments": {...}}`.
- **Event.** One thing that happened in the game, stored with a sequence number.
- **Sequence number.** A counter that goes up by 1 for each new event. Event 1205 happened after event 1204.

## The clean-room rule

RimMolt is the Workshop mod by leopoko that we use today. Its `About.xml` names no license and links to no source code ([About.xml](file:///Users/tessaro/Library/Application%20Support/Steam/steamapps/workshop/content/294100/3796006886/About/About.xml)). Its folder has no LICENSE file. So we treat its code as off limits.

- We do not copy RimMolt code.
- We do not copy its tool list or its argument lists.
- We use what our agent saw from outside as requirements. That means the replies recorded in `tests/fixtures/`, the calls in `rimworld_agent/`, and the failures in `notes.md`.
- Our tool names and shapes come from what the agent needs. They do not mirror RimWorld's menus. A few plain game verbs match RimMolt names, such as `draft` and `build`. The argument shapes differ.
- An earlier plan decompiled RimMolt to find bugs ([docs/mcp-improvement-plan.md](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L12)). That decompiled copy sits in the session scratchpad under `decomp/` and `decomp2/`. Whoever builds our mod must not open it. Question 11 in section 12 asks to delete it first.

Reading Ludeon's own game code is different. Every RimWorld mod builds against `Assembly-CSharp.dll`. This spec names RimWorld members, such as `TickManager.DoSingleTick`, after a check that they exist in this game's `Assembly-CSharp.dll`. The tool for that check was `ilspycmd` 9.1.

## Facts checked for this spec

| Fact | Value | Where it was read |
| --- | --- | --- |
| RimWorld version, running game | `1.6.4871 rev597` | `Player.log` line 22 in `~/Library/Logs/Ludeon Studios/RimWorld by Ludeon Studios/` |
| RimWorld version, file on disk | `1.6.4871 rev595` | [RimWorldMac.app/Version.txt](file:///Users/tessaro/Library/Application%20Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Version.txt). It disagrees with the log, so we read the version at runtime. |
| Game DLLs | `RimWorldMac.app/Contents/Resources/Data/Managed/` holds `Assembly-CSharp.dll`, `UnityEngine.CoreModule.dll`, `mscorlib.dll`, and `netstandard.dll` | directory listing |
| Unity version | 2022.3.35f1 | `Info.plist` and `Player.log` line 4 |
| Runtime | Mono, from `Contents/MonoBleedingEdge` | `Player.log` lines 1 and 2 |
| Local mods folder | `RimWorldMac.app/Mods/` | the file `Place mods here.txt` in that folder |
| Workshop folder | `~/Library/Application Support/Steam/steamapps/workshop/content/294100/` | directory listing |
| Active mods | Core, Royalty, RimMolt, Cinematic Camera, Harmony | [ModsConfig.xml](file:///Users/tessaro/Library/Application%20Support/RimWorld/Config/ModsConfig.xml) |
| Harmony installed | Yes. Mod 3.0.4.0, Workshop item 2009463077, library `0Harmony.dll` 2.4.3.0 in `1.6/Assemblies/` | Harmony's `About/About.xml` and the assembly attributes |
| RimMolt build target | `.NETFramework,Version=v4.7.2` | the `TargetFramework` attribute of `RimMolt.dll`, read with `ilspycmd`. Only the attributes were read, not the logic. |
| RimMolt references | `0Harmony`, `Assembly-CSharp`, `UnityEngine.CoreModule`, `mscorlib` | `strings` on `RimMolt.dll` |
| Harmony build target | `.NETFramework,Version=v4.7.2` | the attributes of `0Harmony.dll` |
| JSON library in the game | None. `Managed/` has no `Newtonsoft.Json.dll` | directory listing |
| An in-game HTTP server works on this Mono | Yes. RimMolt serves `http://localhost:8787/mcp` | `Player.log` line 30 |
| .NET SDK on this Mac | 9.0.203 | `dotnet --list-sdks` |
| Official C# MCP SDK | `ModelContextProtocol.Core` 2.4.0 targets netstandard2.0, but needs 10 packages, such as `System.Text.Json` and `System.IO.Pipelines`. Its HTTP host needs ASP.NET Core. | the package's `.nuspec` on nuget.org |
| MCP versions | The newest is 2026-07-28, which has no `initialize` step and no sessions. 2025-11-25 and earlier use `initialize`. A server must check the `Origin` header and should bind to 127.0.0.1. | [Streamable HTTP](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http), [Tools](https://modelcontextprotocol.io/specification/2026-07-28/server/tools) |

These facts come from RimWorld's code in `Assembly-CSharp.dll`:

| Fact | Member |
| --- | --- |
| `GameComponentTick` runs inside every game tick | `Verse.TickManager.DoSingleTick` calls `GameComponentUtility.GameComponentTick()` |
| The tick loop stops in the same frame when the game pauses | `TickManager.TickManagerUpdate` breaks its loop when `Paused` is true |
| Speeds | Normal is 1 times, Fast 3 times, Superfast 6 times (12 times when nothing happens), Ultrafast 15 times | `TickManager.TickRateMultiplier` |
| Why the game is force-paused | `TickManager.ForcePaused` is true when `WindowStack.WindowsForcePause`, `LongEventHandler.ForcePause`, or the tile picker is active |
| Version at runtime | `RimWorld.VersionControl.CurrentVersionStringWithRev` |
| Bleed-out time | `Verse.HealthUtility.TicksUntilDeathDueToBloodLoss(Pawn)` |
| Manhunter animals count as hostile | `RimWorld.GenHostility` checks `MentalState.ForceHostileTo` |
| Letters and messages are kept | `RimWorld.Archive` keeps up to 200 letters and messages that are not pinned, in `ArchivablesListForReading` |
| The full combat log | `Verse.BattleLog.Battles` |
| A colonist can spring his own trap | `RimWorld.Building_Trap.SpringChance` gives a pawn of the trap's own faction who knows the trap a chance of 0.005 for each step onto it, times two stats. Unknown traps spring at full chance. A sprung trap sends the letter `LetterFriendlyTrapSprung`. |
| Paths are computed later in 1.6 | `Verse.AI.Pawn_PathFollower` holds a `curPathRequest`. The path is ready some frames after the order. |
| A trade window is open | `RimWorld.TradeSession.Active` |
| A missing mod's game component does not stop a load | `Verse.Game` removes `null` components after it loads the list |

## 1. Goals and non-goals

### Goals

Each failure the agent had becomes one requirement. The table names the failure, where it is written down, and the part of this design that fixes it.

| Failure | Evidence | Requirement | Fixed by |
| --- | --- | --- | --- |
| The wait stopped only when the hostile count went from 0 to more than 0. A mad muffalo did not stop it while a raider was on the map. | [notes.md line 104](file:///Users/tessaro/rimworld-agent/notes.md#L104), [plan addendum](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L358), [journal.md line 69](file:///Users/tessaro/rimworld-agent/journal.md#L69) | A wait stops when the count goes up, from any number. Manhunter animals count. | `advance` with `hostile_count_up` |
| A wait stepped in big jumps. A pirate crossed the whole bow range in 0.1 game hours. | [notes.md line 50](file:///Users/tessaro/rimworld-agent/notes.md#L50), [waits.py](file:///Users/tessaro/rimworld-agent/rimworld_agent/waits.py#L176) | Check stop conditions on every tick, inside the game. | `advance` |
| A refused call looked like a success. A save failed, and a retry loaded an 11-day-old save. | [notes.md line 74](file:///Users/tessaro/rimworld-agent/notes.md#L74), [plan item 1](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L22) | Every refusal has `ok: false` and `isError: true`. | the reply rules in section 3 |
| A tool ignored an unknown argument, such as `action` in place of `op`. | [notes.md line 35](file:///Users/tessaro/rimworld-agent/notes.md#L35), [plan item 8](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L24) | The server refuses unknown arguments and names the closest known one. | the schema check in section 3 |
| No map showed pawns. The agent put traps on the wrong side of a door. | [notes.md line 81](file:///Users/tessaro/rimworld-agent/notes.md#L81), [plan item 2](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L21) | A text map shows pawns, traps, doors, and which side of each door is inside. | `map_grid` |
| Derived facts were hidden. The agent guessed that Smith outran a raider. He was slower. | [notes.md line 78](file:///Users/tessaro/rimworld-agent/notes.md#L78), [fixture: move speed is the string "3.53 c/s"](file:///Users/tessaro/rimworld-agent/tests/fixtures/pawn_facts_replies.json) | Replies carry move speed, hours to bleed out, and fight numbers as numbers. | `snapshot`, `pawn`, `compare_pawns` |
| Every order restarted the pawn's job, so aim timers reset. | [notes.md line 102](file:///Users/tessaro/rimworld-agent/notes.md#L102), [journal.md line 66](file:///Users/tessaro/rimworld-agent/journal.md#L66) | An order that matches the current job changes nothing and says so. | `order` |
| A dialog force-paused the game. The wait returned after 0 ticks with no word about it. Time stood still for about 30 loops. | [notes.md line 72](file:///Users/tessaro/rimworld-agent/notes.md#L72), [notes.md line 91](file:///Users/tessaro/rimworld-agent/notes.md#L91) | The clock stamp says `pausedBy: "dialog"`. `advance` stops with the dialog's text and choices. | clock stamp, `advance`, `answer_dialog` |
| Trade data was stale. `list_trade` showed a deal from an earlier game. | [notes.md line 68](file:///Users/tessaro/rimworld-agent/notes.md#L68) | Trade tools refuse when no trade window is open. | `trade_offer`, `trade` |
| A wait stayed open after the client died. The game refused new waits for up to 600 seconds. | [state.py WaitAlreadyRunning](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L474), [AGENTS.md lessons](file:///Users/tessaro/rimworld-agent/AGENTS.md) | A new `advance` replaces an old one. An advance always ends by a real-time limit and always pauses. | `advance` |
| Smith sprang his own door trap twice. | [notes.md line 94](file:///Users/tessaro/rimworld-agent/notes.md#L94), [notes.md line 98](file:///Users/tessaro/rimworld-agent/notes.md#L98) | A move onto or across an own trap is refused unless the agent asks for it. | `move`, problem `trap_on_walked_path` |
| A downed colonist cannot tend himself. A lone colonist bled out because nobody else could. | [notes.md line 36](file:///Users/tessaro/rimworld-agent/notes.md#L36), [notes.md line 82](file:///Users/tessaro/rimworld-agent/notes.md#L82), [journal.md line 21](file:///Users/tessaro/rimworld-agent/journal.md#L21) | `snapshot` says who can tend whom, and says plainly when nobody can. `advance` stops before the colonist goes down. | `snapshot`, `bleed_out_under`, `colonist_injured` |
| The pawn log tab holds 30 lines, and social chat pushed out the combat lines. | [fixture: 30 entries, all `social`](file:///Users/tessaro/rimworld-agent/tests/fixtures/pawn_log_replies.json) | Combat lines come from RimWorld's full battle log, into an event log that keeps them. | `events` |
| Saves failed with no error. | [notes.md line 74](file:///Users/tessaro/rimworld-agent/notes.md#L74), [saves.py](file:///Users/tessaro/rimworld-agent/rimworld_agent/saves.py) | `save` checks the file on disk. It refuses to overwrite unless asked. | `save` |
| Work priority reads returned wrong values. | [notes.md line 31](file:///Users/tessaro/rimworld-agent/notes.md#L31) | A write tool reads the value back after the change and replies with it. | `set_pawn` |
| `rw state` needs about 20 kinds of call, and one call for each pawn and each building. | [state.py read_game](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L804) | One call returns the whole state. | `snapshot` |
| Labels carry Unity color tags, such as `Smith<color=#999999FF>, Computer</color>`. | [fixture](file:///Users/tessaro/rimworld-agent/tests/fixtures/area_map_replies.json) | The server strips rich-text tags from every string. | reply rules |

The success criteria for the whole project:

- A raid, a manhunter animal, a downed colonist, and a "Research finished" letter each stop `advance` within 1 tick of the event. The reply names the reason.
- `rw state` makes 1 game call, not about 20 kinds.
- No refusal reaches the agent as a success. A replay test checks each refusal code.
- A killed client never blocks the next `advance`.
- Rollback takes one menu change and a restart, and leaves every save loadable.

### Non-goals for version 1

- We do not cover every RimWorld feature. Stockpile filters, growing zones, research, caravans, quests, prisoners beyond recruit mode, and new-game setup stay on RimMolt during the migration.
- We do not stream events while the game runs. The agent reads replies only when a call ends, and the game stays paused while the agent thinks ([plan, streaming section](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L279)).
- We do not let the agent run time outside `advance`.
- We do not publish to the Steam Workshop.
- We do not patch RimWorld code with Harmony. Version 1 uses only the hooks that RimWorld offers to every mod. Section 7 says why.
- We do not judge fights with certainty. `compare_pawns` gives numbers and a labelled estimate.

## 2. The agent's day, in three walk-throughs

Each walk-through lists the calls in order and shows the important parts of each reply. Section 4 has the full shapes.

### A quiet day

It is 7:00 on 13 Aprimay. Nothing is wrong.

1. The agent calls `snapshot {}`.

	```json
	{"ok": true,
	 "clock": {"tick": 4135000, "date": "13 Aprimay 5501", "hour": 7.0, "paused": true, "pausedBy": "agent"},
	 "problems": [
	  {"rank": 4, "kind": "mood", "summary": "Smith mood 28. Worst thought: Recreation-deprived -10.",
	   "fix": {"tool": "set_pawn", "arguments": {"id": "Human997", "joyHours": [17, 18, 19, 20]}}}],
	 "events": {"lastSeq": 1180}}
	```

2. The agent runs the fix. The reply shows the schedule before and after.

	```json
	{"ok": true, "clock": {"...": "..."},
	 "changed": true,
	 "before": {"joyHours": []}, "after": {"joyHours": [17, 18, 19, 20]}}
	```

3. The agent calls `advance {"hours": 2}`. It gives no `stopWhen`, so the default stop list applies. After 0.8 game hours a letter opens a window that force-pauses the game.

	```json
	{"ok": true,
	 "clock": {"hour": 7.8, "paused": true, "pausedBy": "dialog"},
	 "stopped": {"because": "dialog_opened", "gameHoursRun": 0.8, "realSecondsRun": 11.2},
	 "facts": {"dialog": {"windowId": 41, "title": "Research finished", "text": "Pemmican is done.",
	   "choices": [{"index": 0, "label": "OK"}]}},
	 "events": [{"seq": 1181, "kind": "letter", "text": "Research finished: Pemmican"}]}
	```

4. The agent calls `answer_dialog {"windowId": 41, "choice": 0}`. The reply says `pausedBy: "agent"`, so time can run again.
5. The agent calls `advance {"hours": 2}`. It stops with `because: "hours_done"`. The agent goes back to step 1.

### A raid

It is 15:00 on 1 Septober. One raider comes.

1. `advance {"hours": 2}` stops with `hostile_count_up`.

	```json
	{"stopped": {"because": "hostile_count_up", "gameHoursRun": 0.4},
	 "facts": {"hostilesBefore": 0, "hostilesNow": 1,
	   "new": [{"id": "Human105790", "label": "Wasp", "kind": "raider", "x": 127, "z": 70,
	     "nearestColonist": {"id": "Human997", "cells": 41}, "weapon": "knife (poor)"}]},
	 "events": [{"seq": 1290, "kind": "letter", "text": "Raid: one pirate from the south"}]}
	```

2. `save {"name": "pre-raid-day44"}`. The reply has `"verified": {"bytes": 2914002, "writtenSecondsAgo": 1}`.
3. `compare_pawns {"a": "Human997", "b": "Human105790"}`. The reply says Wasp is faster by 0.49 cells per second, so Smith cannot outrun him. Section 4 shows the shape.
4. `map_grid {"minX": 113, "minZ": 102, "maxX": 129, "maxZ": 118}`. The reply shows the barracks door at (121,109), inside to the north, and the traps at (121,108) and (121,110).
5. `draft {"pawnIds": ["Human997"], "drafted": true}`.
6. `move {"pawnId": "Human997", "x": 121, "z": 110}` is refused, because (121,110) holds Smith's own spike trap.

	```json
	{"ok": false,
	 "error": {"code": "would_cross_trap", "message": "Cell (121,110) has your spike trap. Each step onto it can spring it on Smith.",
	   "hint": "Pick a cell off the trap, such as (120,111), or pass \"allowTraps\": true.", "nothingChanged": true}}
	```

7. `move {"pawnId": "Human997", "x": 120, "z": 111}` works. The reply lists the path's cells and `trapsOnPath: []`.
8. `order {"pawnId": "Human997", "targetId": "Human105790", "option": "Fire at"}`. The reply has `changed: true` and the new job.
9. `advance {"hours": 0.5, "stopWhen": [{"kind": "hostile_within", "cells": 7}, {"kind": "colonist_injured"}, {"kind": "fight_over"}]}` stops with `hostile_within` at 7 cells.
10. The agent sends the same `order` again by mistake. The reply has `changed: false` and `reason: "Smith is already doing this job. Nothing was sent, so the aim timer kept running."`
11. `advance` with the same stop list stops with `fight_over`. The facts say Wasp is downed.
12. `events {"since": 1290, "pawnId": "Human105790", "kinds": ["combat"]}` returns the combat lines, such as "Wasp stepped on a spike trap". The agent quotes them before it says what happened.

### A downed colonist

Ingrid fought a raider by the door. Smith is the only other colonist.

1. `advance` stops with `colonist_downed`.

	```json
	{"stopped": {"because": "colonist_downed"},
	 "facts": {"colonist": {"id": "Human157724", "name": "Ingrid", "x": 121, "z": 107,
	   "bleedRatePerDay": 1.9, "hoursToBleedOut": 3.1, "canTendSelf": false,
	   "whyNotSelfTend": "Ingrid is downed. Downed pawns do no work."},
	  "helpers": [{"id": "Human997", "name": "Smith", "canTend": true, "medicineSkill": 1, "cells": 4}]}}
	```

2. `snapshot {}` has a rank 1 problem.

	```json
	{"rank": 1, "kind": "downed", "summary": "Ingrid is downed and bleeds out in 3.1 hours. Smith can rescue and tend her.",
	 "fix": {"tool": "order", "arguments": {"pawnId": "Human997", "targetId": "Human157724", "option": "Rescue"}}}
	```

3. The agent runs the fix. The reply shows Smith's job before (`Haul`) and after (`Rescue Ingrid`).
4. `advance {"hours": 1, "stopWhen": [{"kind": "bleed_out_under", "hours": 1}, {"kind": "job_done", "pawnId": "Human997"}]}` stops with `job_done`. Ingrid is in bed.
5. `order {"pawnId": "Human997", "targetId": "Human157724", "option": "Tend"}`, then later `option: "Feed"`.

The lone-colonist case ends another way. When Smith is downed and alone, the problem says so with the time left and a fix that loads the newest save:

```json
{"rank": 1, "kind": "downed_alone",
 "summary": "Smith is downed and alone. Nobody can tend him. He bleeds out in 2.0 hours.",
 "fix": {"tool": "load", "arguments": {"name": "pre-raid-day44", "discardUnsaved": true}},
 "facts": {"newestSave": {"name": "pre-raid-day44", "gameHoursAgo": 1.2}}}
```

The better fix comes earlier. The default stop list has `colonist_injured` and `bleed_out_under`, so `advance` stops while Smith can still walk and tend himself.

## 3. Architecture, runtime limits, and safety rules

### What calls what

```
Claude Code, Pi, or rw (Python)
      |
      |  HTTP POST /mcp, one JSON-RPC message per request, to 127.0.0.1:8788
      v
+-------------------------- RimWorld process --------------------------+
|                                                                      |
|  Listener thread (a background thread we start)                      |
|    1. Reads the HTTP request. Checks the Origin header.              |
|    2. Parses the JSON-RPC message.            } pure code in         |
|    3. Checks the arguments against the schema.} AgentBridge.Core     |
|    4. Puts a work item on the work queue, then waits for its answer. |
|                 |                                     ^              |
|                 v                                     |              |
|  Main game thread                                     |              |
|    Pump.Update(), a Unity object that runs every frame,              |
|    also while the game is paused and at the main menu:               |
|      takes work items off the queue, runs each tool,                 |
|      reads RimWorld into plain records, and fills in the answer.     |
|                                                                      |
|    TickWatcher.GameComponentTick(), which runs on every game tick:   |
|      compares this tick with the last one, adds events to the        |
|      event log, checks the stop conditions of the running advance,   |
|      and on a stop calls TickManager.Pause() and fills the answer.   |
+----------------------------------------------------------------------+
```

Here is one `snapshot` call, step by step:

1. `rw` sends `{"jsonrpc": "2.0", "id": 7, "method": "tools/call", "params": {"name": "snapshot", "arguments": {}}}`.
2. The listener thread parses it and finds no unknown arguments.
3. It puts a work item on the queue and waits.
4. In the next frame, about 16 milliseconds later, `Pump.Update` takes the item. It reads the colonists, hostiles, rooms, and stock into plain records.
5. Pure code in `AgentBridge.Core` works out the derived facts and the problems from those records.
6. `Pump.Update` writes the JSON into the work item and signals it.
7. The listener thread wakes up and sends the HTTP reply.

### Thread rules

- Only the main thread touches RimWorld or Unity objects.
- The listener thread touches only the queue and its own request.
- The event log, the running advance, and every other piece of game state belong to the main thread alone. Reads of them also go through the queue. So there is no lock on game state, and two threads never share it. The queue is the only shared object.
- `Pump.Update` runs at most 20 milliseconds of work per frame. Leftover items wait for the next frame, so the game never freezes.
- When the main thread takes no item for 10 seconds, the listener replies with the refusal `game_busy`. A long load causes this.

### Projects

| Project | Target | Holds | References RimWorld? |
| --- | --- | --- | --- |
| `AgentBridge.Core` | netstandard2.0 | JSON reader and writer, JSON-RPC, schema check, reply envelope, stop-condition rules, problem rules, derived-fact formulas, event log, map drawing | No |
| `AgentBridge.Game` | net472 | the mod class, `Pump`, `TickWatcher`, the HTTP listener, one reader for each kind of game data, one class for each tool | Yes, `Assembly-CSharp` and `UnityEngine.CoreModule`, not copied into the output |
| `AgentBridge.Core.Tests` | net9.0 | xunit tests of Core | No |

Core targets netstandard2.0 because the game folder ships `netstandard.dll`. So the same Core DLL loads in the game and in tests on .NET 9.

### Runtime limits

- RimWorld on this Mac runs on Mono. Our game DLL targets .NET Framework 4.7.2, the same as RimMolt and Harmony.
- The newest C# syntax compiles for net472, but some features need small helper types. We avoid records and `init` so we need none.
- We write our own small MCP layer. The official C# SDK can target netstandard2.0, but it brings 10 extra DLLs, such as `System.Text.Json`, into a game where other mods may load other versions of them. Its HTTP host also needs ASP.NET Core, which does not run here.
- We write our own small JSON reader and writer in Core, about 300 lines with tests. The game ships no JSON library. Section 12 question 7 offers the other choice.
- The HTTP server is `System.Net.HttpListener` from Mono's `System.dll`. It binds only to `127.0.0.1`. It answers POST. It answers GET and DELETE with 405.
- MCP version 1 speaks protocol 2025-11-25. It accepts `initialize`, sends `application/json` replies, and keeps no sessions. Calls without `initialize` also work, because `rw` sends none today ([client.py](file:///Users/tessaro/rimworld-agent/rimworld_agent/client.py#L52)). The 2026-07-28 header checks come in phase 6.
- The server refuses a request whose `Origin` header is not a localhost origin, with HTTP 403. This blocks a web page in a browser from driving the game.

### Safe-by-design rules

These rules hold for every tool. The registry checks them in a test, so a new tool cannot skip them.

**Rule 1. A read tool never changes the game.** Example: `snapshot` while the game runs does not pause it. The clock stamp says `paused: false`, and the agent calls `pause` itself. Each tool declares `"changesGame": false` or `true` in its registry entry. A test runs every read tool on a fake game and checks that nothing changed.

**Rule 2. A write tool replies with what changed.** Example: `set_pawn {"id": "Human997", "work": {"Hunting": 4}}` replies `{"changed": true, "before": {"work": {"Hunting": 2}}, "after": {"work": {"Hunting": 4}}}`. The `after` value is read from the game after the change, not copied from the request. When nothing needed to change, the reply has `changed: false` and a reason.

**Rule 3. Every reply carries the clock stamp.** Example:

```json
"clock": {"tick": 4135246, "date": "13 Aprimay 5501", "hour": 14.2,
          "paused": true, "pausedBy": "dialog", "speed": "paused"}
```

`pausedBy` is one of `agent`, `player`, `dialog`, `loading`, or `null` while time runs. A refusal carries it too.

**Rule 4. The server refuses an argument the tool does not know.** Example:

```json
{"ok": false, "clock": {"...": "..."},
 "error": {"code": "unknown_argument", "message": "area does not take `action`.",
           "hint": "Did you mean `op`?", "nothingChanged": true}}
```

The schema check also refuses missing arguments, wrong types, and values outside a fixed list. Each tool's schema sets `"additionalProperties": false`, as the MCP tools page recommends.

**Every refusal has the same shape.** The reply has `ok: false`, an `error` with a `code`, a `message`, a `hint`, and `nothingChanged`, and MCP's `isError: true`. These are the codes:

| Code | Meaning |
| --- | --- |
| `unknown_argument`, `missing_argument`, `wrong_type`, `not_in_list` | The arguments do not fit the schema. Nothing ran. |
| `not_found` | No thing has that id. |
| `no_game` | No game is loaded. |
| `not_now` | The tool cannot run in this state, such as `trade` with no trade window open. |
| `game_busy` | The main thread did not take the request within 10 seconds. |
| `already_running` | Not used. A new `advance` replaces the old one. The code exists so that a test proves the server never sends it. |
| `would_cross_trap` | The move goes onto or across an own trap. |
| `refused_by_game` | RimWorld itself said no. `message` holds the game's own reason, such as "Construction skill too low". |
| `save_not_written` | The save file is missing, too small, or older than the call. |

An unknown tool name is a JSON-RPC protocol error with code -32602, as the MCP tools page says.

**Two more rules.** Every string has its rich-text tags removed. Every number is a JSON number with its unit in the field name, such as `moveSpeedCellsPerSecond: 3.53`, never the string `"3.53 c/s"`.

**Replies have two copies.** The JSON object goes in `structuredContent`. The same JSON as text goes in `content[0].text`, as the MCP tools page says a server should do for older clients.

## 4. The tool list for version 1

The tools come in four groups. Each tool lists its arguments, its reply, and the failure it fixes. Arguments marked `?` are optional. Every reply also has `ok` and `clock`, which the shapes below leave out.

Each tool is one entry in a registry, written as data. Example:

```csharp
public static readonly ToolSpec Advance = new ToolSpec(
	name: "advance",
	changesGame: true,
	arguments: new[] {
		Arg.Number("hours", required: true, min: 0.01, max: 24),
		Arg.Choice("speed", new[] { "normal", "fast", "superfast" }),
		Arg.List("stopWhen", StopConditionSchema),
		Arg.Number("maxRealSeconds", min: 5, max: 100)
	});
```

The registry gives the MCP tool list, the schema check, and the rule 1 test. A new tool is one new entry and one new class.

### Observe tools (10)

#### `server_info`

- Arguments: none.
- Reply:

	```json
	{"server": {"name": "agentbridge", "modVersion": "0.1.0", "protocolVersion": "2025-11-25"},
	 "game": {"version": "1.6.4871 rev597", "supported": true, "loaded": true, "colony": "New Arrivals"},
	 "mods": ["ludeon.rimworld", "ludeon.rimworld.royalty", "leopoko.rimmolt", "brrainz.harmony"],
	 "selfCheck": {"passed": 41, "failed": []},
	 "disabledTools": []}
	```

- Fixes: the agent and Connor cannot tell which game version and mods are live. Section 7 explains `selfCheck`.

#### `snapshot`

- Arguments: `sections?`, a list from `colonists`, `hostiles`, `animals`, `rooms`, `stock`, `food`, `dialogs`, `problems`, `buildings`. Leave it out to get all.
- Reply: section 5.
- Fixes: about 20 kinds of call for one look, and hidden derived facts.

#### `pawn`

- Arguments: `id`.
- Reply: everything in the `snapshot` colonist entry, plus every injury by body part, every skill, the work priorities as the game holds them, and the need levels.

	```json
	{"pawn": {"id": "Human997", "name": "Smith", "faction": "player",
	  "injuries": [{"part": "left leg", "label": "Cut", "severity": 6, "bleeding": true, "tended": false}],
	  "bloodLoss": 0.18, "bleedRatePerDay": 0.42, "hoursToBleedOut": 46.9,
	  "moveSpeedCellsPerSecond": 3.82, "skills": {"Shooting": 3, "Melee": 5, "Medicine": 1},
	  "work": {"Hunting": 4, "Construction": 1}, "selfTend": true, "canTendSelf": true}}
	```

- Fixes: the log tab and health tab answers spread over four calls, and move speed as text.

#### `compare_pawns`

- Arguments: `a`, `b`, both pawn ids.
- Reply:

	```json
	{"a": {"id": "Human997", "moveSpeedCellsPerSecond": 3.82, "healthPercent": 51, "hoursToBleedOut": 46.9,
	       "weapon": "short bow", "rangeCells": 23.9, "rangedDamagePerSecond": 2.1, "meleeDamagePerSecond": 1.4,
	       "armorSharpPercent": 0},
	 "b": {"id": "Human105790", "moveSpeedCellsPerSecond": 4.31, "healthPercent": 100, "hoursToBleedOut": null,
	       "weapon": "knife (poor)", "rangeCells": null, "rangedDamagePerSecond": null, "meleeDamagePerSecond": 3.9,
	       "armorSharpPercent": 0},
	 "cells": 41,
	 "faster": "b", "speedGapCellsPerSecond": 0.49,
	 "secondsUntilBReachesA": 9.5,
	 "estimate": {"label": "estimate, not a fact", "likelyFirstDowned": "a",
	   "basis": "b deals 3.9 melee damage per second against a's 51% health. a deals 2.1 ranged damage per second for 9.5 seconds before contact."}}
	```

- Fixes: the wrong speed claim, and fights the agent took without numbers ([notes.md line 78](file:///Users/tessaro/rimworld-agent/notes.md#L78)).

#### `map_grid`

`map_grid` replaced the first `map_view`. Both drew the map, with different symbols, so one tool now draws it with one cell classifier.

- Arguments: `minX?`, `minZ?`, `maxX?`, `maxZ?`. Each defaults to the map edge and is clamped to the map.
- Reply. `rows[0]` is the north row, `maxZ`. Pawns are listed, not drawn.

	```json
	{"mapWidth": 250, "mapHeight": 250, "minX": 115, "minZ": 106, "maxX": 127, "maxZ": 112,
	 "rows": ["...#######...", "...#.....x#..", "...###+###..."],
	 "legend": {" ": "fogged", "!": "fire", "+": "door", "%": "natural rock", "#": "wall or other impassable building",
	            "~": "impassable terrain", "x": "trap", "T": "tree", "=": "passable building", ",": "slow ground", ".": "open ground"},
	 "pawns": [{"id": "Human997", "name": "Smith", "kind": "colonist", "x": 121, "z": 111, "downed": false, "drafted": true,
	            "mentalState": null, "job": "standing", "lordJob": null, "lordToil": null, "destination": null, "path": []}],
	 "doors": [{"id": "Door38163", "x": 121, "z": 109, "inside": {"x": 121, "z": 110}, "outside": {"x": 121, "z": 108},
	            "forbiddenToColonists": true}],
	 "traps": [{"id": "TrapSpike1", "x": 121, "z": 110, "nextToDoor": true}]}
	```

- Fixes: no map with pawns, and traps on the wrong side of a door.

#### `find_things`

- Arguments: `kind` (`pawn`, `item`, `building`, `plant`, `corpse`), `def?`, `near?` as `{"x", "z", "radius"}`, `faction?` (`player`, `hostile`, `none`), `forbidden?`, `limit?` (default 50).
- Reply: `{"things": [{"id", "label", "def", "x", "z", "cells", "forbidden", "count"}], "more": 0}`.
- Fixes: ids found by guessing, such as `id.startswith("Human")` ([refactor plan](file:///Users/tessaro/rimworld-agent/docs/refactor-plan.md)).

#### `events`

- Arguments: `since` (a sequence number), `kinds?`, `pawnId?`, `limit?` (default 100).
- Reply: section 6.
- Fixes: the 30-line log tab, and events lost between calls.

#### `order_options`

- Arguments: `pawnId`, `targetId?`, or `x` and `z`.
- Reply: `{"options": [{"label": "Fire at Wasp", "enabled": true}, {"label": "Tend", "enabled": false, "why": "Smith is downed."}]}`.
- Fixes: disabled orders with no reason. The reason comes from the game's own float-menu text.

#### `trade_offer`

- Arguments: none.
- Reply: the trader, the silver on both sides, and each item with its price. It refuses with `not_now` and the hint "Open a trade with order, option \"Trade with\"" when `TradeSession.Active` is false.
- Fixes: a stale deal from an earlier game.

#### `screenshot`

- Arguments: `x?`, `z?`, `zoom?`.
- Reply: an MCP image item and the clock stamp.
- Fixes: reasons that the JSON still lacks. It is a last resort. Each time the agent needs one, we add the missing reason to a reply.

### Act tools (11)

#### `order`

- Arguments: `pawnId`, `targetId?` or `x` and `z`, `option` (text that must match exactly one enabled option), `queue?`.
- Reply:

	```json
	{"changed": true, "chose": "Fire at Wasp",
	 "before": {"job": "Wait_Combat"}, "after": {"job": "AttackStatic", "targetId": "Human105790"}}
	```

- When the pawn already does the same job on the same target, the reply has `changed: false` and the reason. Nothing is sent to the pawn.
- Fixes: a job restart on every order, and orders by index.

#### `move`

- Arguments: `pawnId`, `x`, `z`, `allowTraps?` (default false).
- Reply: `{"changed": true, "path": [[121, 111], [120, 111]], "trapsOnPath": [], "etaSeconds": 0.5}`.
- The pawn must be drafted. A destination on an own trap is refused at once. When the path is ready, a few frames later, a path that crosses an own trap is cancelled and refused.
- Fixes: Smith springing his own trap.

#### `draft`

- Arguments: `pawnIds`, `drafted`.
- Reply: `{"changed": ["Human997"], "unchanged": [], "refused": [{"id": "Human157724", "why": "Ingrid is downed."}]}`.

#### `designate`

- Arguments: `kind` (`hunt`, `cut`, `harvest`, `mine`, `haul`, `deconstruct`, `cancel`), `ids?`, or `rect?` as `{"minX", "minZ", "maxX", "maxZ"}`.
- Reply: `{"designated": 3, "skipped": [{"id": "Boar1", "why": "Fights back 80% of the time. Pass confirmDanger to hunt it."}]}`.
- Fixes: hunts of animals that fight back ([notes.md line 49](file:///Users/tessaro/rimworld-agent/notes.md#L49)).

#### `build`

- Arguments: `def`, `stuff?`, `x`, `z`, `rotation?`.
- Reply: `{"blueprintId": "Blueprint_Grave46834", "cost": {"WoodLog": 45}, "skillNeeded": {"Construction": 3}, "builders": [{"id": "Human997", "canBuild": true}], "warnings": ["(121,110) is on the door line. A colonist walks here."]}`.
- Fixes: "Construction skill too low" shown only in a tooltip ([notes.md line 30](file:///Users/tessaro/rimworld-agent/notes.md#L30)).

#### `set_pawn`

- Arguments: `id`, and any of `work` (work type to priority), `selfTend`, `hostilityResponse`, `allowedArea`, `foodPolicy`, `joyHours`, `medicalCare`, `prisonerMode`.
- Reply: `before` and `after` for each field sent, read back from the game.
- Fixes: wrong priority reads, self-tend left off on day 1, and settings spread over six tools.

#### `area`

- Arguments: `op` (`create`, `add`, `remove`, `clear`, `delete`), `name`, `rect?`.
- Reply: `{"name": "hold-Human997", "cells": 12}`.

#### `bill`

- Arguments: `op` (`add`, `change`, `remove`), `benchId`, `recipe?`, `billId?`, `count?`, `forever?`.
- Reply: the bench's bill list after the change.

#### `forbid`

- Arguments: `ids`, `forbidden`.
- Reply: `{"changed": [...], "unchanged": [...]}`.
- Fixes: drop-pod items that start forbidden ([notes.md line 24](file:///Users/tessaro/rimworld-agent/notes.md#L24)).

#### `answer_dialog`

- Arguments: `windowId`, `choice` (an index) or `close`.
- Reply: `{"closed": true, "chose": "OK", "stillOpen": []}`, with `pausedBy` in the clock stamp.
- A game paused before the call is paused after it. A force-pausing dialog can sit over a running speed, so closing it would let time run. The tool then sets the speed to paused in the same call, replies `pausedAgain: true`, and the clock stamp says `pausedBy: "agent"`.
- Fixes: dialogs that force-pause with no word.

#### `trade`

- Arguments: `op` (`set`, `accept`, `cancel`), `items?` as `[{"def", "count"}]`, where a negative count sells.
- Reply: the deal after the change, and on `accept` what came in and what went out.
- Refuses with `not_now` when no trade window is open.

### Time tools (2)

#### `advance`

- Arguments:
	- `hours`, from 0.01 to 24.
	- `speed?`, one of `normal`, `fast`, `superfast`. The default is `fast`.
	- `stopWhen?`, a list of stop conditions. Leave it out to get the default list.
	- `maxRealSeconds?`, from 5 to 100. The default is 90. It ends before the 120-second command timeout in [AGENTS.md](file:///Users/tessaro/rimworld-agent/AGENTS.md).

The stop conditions are data. Each kind is one row in a table in Core. Each row has a check function, its arguments, and how often it runs:

| Kind | Arguments | Fires when | Checked | In the default list |
| --- | --- | --- | --- | --- |
| `hostile_count_up` | none | the number of standing hostiles goes above its number at the start, from any number. Manhunter animals count. | every tick | yes |
| `hostile_within` | `cells` | a hostile comes within `cells` of a colonist, and that hostile was not within `cells` at the start | every tick | yes, 30 cells |
| `colonist_injured` | `minSeverity?` | a colonist gets a new injury | every tick | yes |
| `colonist_downed` | none | a colonist becomes downed | every tick | yes |
| `mental_break` | none | a colonist starts a mental break, or an animal on the map turns manhunter | every tick | yes |
| `fire_near_colonist` | `cells` | a new fire starts within `cells` of a colonist or a bed | every 60 ticks | yes, 12 cells |
| `dialog_opened` | none | a window opens that force-pauses the game | every frame | always on |
| `bleed_out_under` | `hours` | a colonist's time to bleed out falls below `hours` | every 60 ticks | yes, 8 hours |
| `food_runway_under` | `days` | the colony's food runway falls below `days` | every 250 ticks | yes, 2 days |
| `fight_over` | none | no standing hostile is left on the map | every tick | no |
| `job_done` | `pawnId` | that pawn's current job ends | every tick | no |
| `letter` | none | any letter arrives | every tick | yes |

The checks that run every 60 or 250 ticks are the costly ones. 60 ticks is 1 game second, and 250 ticks is 0.1 game hours.

Every condition fires on an edge. A condition that is true at the start goes into `alreadyTrueAtStart` in the reply. It does not stop the advance.

The advance also ends for these reasons, which the agent cannot turn off:

| Reason | When |
| --- | --- |
| `hours_done` | the hours ran out |
| `real_time_limit` | `maxRealSeconds` ran out |
| `replaced` | another `advance` started |
| `player_paused` | someone paused the game by hand |
| `game_unloaded` | the game went to the main menu or loaded a save |

The reply:

```json
{"stopped": {"because": "hostile_count_up", "atTick": 4137001, "gameHoursRun": 0.70, "realSecondsRun": 9.8},
 "facts": {"hostilesBefore": 1, "hostilesNow": 2,
   "new": [{"id": "Muffalo1234", "label": "Muffalo", "kind": "animal", "why": "manhunter", "x": 140, "z": 112,
            "nearestColonist": {"id": "Human997", "cells": 19}, "moveSpeedCellsPerSecond": 4.2}]},
 "alreadyTrueAtStart": [{"kind": "hostile_within", "detail": "Wasp was 12 cells from Smith."}],
 "events": [{"seq": 1301, "kind": "mental_break", "pawnId": "Muffalo1234", "text": "Muffalo went manhunter"}],
 "moreEvents": 0}
```

`facts` always fits the reason. A bleed stop shows the colonist's injuries and helpers. A dialog stop shows the dialog's text and choices.

How `advance` behaves:

- The game always ends paused. Every path out of an advance calls `TickManager.Pause()`.
- A new `advance` replaces a running one. The old one stops with `replaced`, and the new one starts. No advance is ever refused because an old one runs.
- An advance with a dead client still ends. The real-time limit pauses the game, and the stop goes into the event log as an `advance_stopped` event. The next client reads what happened from `events`.
- An advance that starts while a dialog is open is refused with `not_now`. The facts hold the dialog. The game cannot run until someone answers it.
- An advance that starts with no colonists on the map is refused with `not_now`.
- `realSecondsRun` and `gameHoursRun` are both in every reply, so the agent sees when time did not move.

Fixes: the 0-to-more-than-0 hostile rule, manhunter animals missed, big wait steps, a dead wait that blocks new ones, and the force-paused wait that returned silently.

#### `pause`

- Arguments: none.
- Reply: `{"changed": true}` and the clock stamp. When the speed was already paused, `changed` is false. Under a force-pausing dialog the speed may still be running, so `pause` sets it to paused and replies `changed: true`.

### Save tools (3)

#### `save`

- Arguments: `name`, `overwrite?` (default false).
- Reply: `{"saved": "pre-raid-day44", "path": ".../Saves/pre-raid-day44.rws", "verified": {"bytes": 2914002, "writtenSecondsAgo": 1}}`.
- It refuses with `not_now` when the name exists and `overwrite` is false. The reply names the old file's time.
- After RimWorld writes the file, the tool checks three things: the file exists, it is larger than 10 KB, and its write time is later than the start of the call. When a check fails, the reply is the refusal `save_not_written`. The save runs over several frames, so the reply waits until the file is written, for at most 30 seconds.
- Fixes: saves that failed with no error.

#### `load`

- Arguments: `name`, `discardUnsaved?` (default false).
- Reply: the clock stamp of the loaded game, and `{"loaded": "pre-raid-day44", "gameDate": "1 Septober 5500"}`. A running `advance` stops with `game_unloaded`.

#### `saves`

- Arguments: `limit?`.
- Reply: `{"saves": [{"name": "pre-raid-day44", "writtenAt": "2026-12-01 14:02", "gameDate": "1 Septober 5500", "bytes": 2914002}]}`, newest first.

That makes 10 observe tools, 11 act tools, 2 time tools, and 3 save tools, so 26 in all.

## 5. The snapshot tool

`snapshot` moves the idea behind `rw state` into the mod. One call returns everything that `rw state` builds today from about 20 kinds of call ([state.py read_game](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L804)).

Here is an abridged reply for a two-colonist colony during a manhunter attack:

```json
{"ok": true,
 "clock": {"tick": 4137001, "date": "12 Aprimay 5501", "hour": 15.3, "paused": true, "pausedBy": "agent"},
 "colony": {"name": "New Arrivals", "outdoorTempC": 14.0, "season": "spring", "dangerRating": "high"},
 "dialogs": [],
 "colonists": [
  {"id": "Human997", "name": "Smith", "x": 121, "z": 111, "room": "Barracks",
   "drafted": false, "downed": false, "mentalState": null,
   "job": {"kind": "Construct", "text": "constructing spike trap", "targetId": "Frame_TrapSpike2", "source": "work: Construction"},
   "healthPercent": 64, "painPercent": 12, "moveSpeedCellsPerSecond": 3.82,
   "bleedRatePerDay": 0.42, "hoursToBleedOut": 46.9,
   "selfTend": true, "canTendSelf": true, "medicineSkill": 1,
   "foodPercent": 55, "restPercent": 80, "mood": 50, "breakAt": 35,
   "worstThoughts": [{"label": "Ate raw food", "mood": -7}],
   "traits": [{"label": "Undergrounder", "note": "Unhappy outdoors. Very long outdoors is -7."}],
   "weapon": {"label": "short bow", "rangeCells": 23.9},
   "hostilityResponse": "Attack", "allowedArea": "unrestricted"}],
 "hostiles": [
  {"id": "Muffalo1234", "label": "Muffalo", "kind": "animal", "why": "manhunter", "x": 140, "z": 112,
   "nearestColonist": {"id": "Human997", "cells": 19}, "moveSpeedCellsPerSecond": 4.2, "downed": false}],
 "food": {"nutrition": 22.5, "eaters": 2, "runwayDays": 7.0,
          "sources": [{"def": "MealSimple", "count": 9}, {"def": "RawRice", "count": 120}]},
 "stock": {"WoodLog": 508, "MedicineHerbal": 4, "Steel": 30, "Silver": 120},
 "rooms": [{"id": "Room12", "role": "Barracks", "tempC": 26, "cells": 36}],
 "problems": [
  {"rank": 1, "kind": "hostile_near_worker",
   "summary": "Manhunter muffalo 19 cells from Smith. Smith is undrafted and building outside.",
   "facts": {"hostileId": "Muffalo1234", "cells": 19, "smithSpeed": 3.82, "muffaloSpeed": 4.2},
   "fix": {"tool": "draft", "arguments": {"pawnIds": ["Human997"], "drafted": true}},
   "then": "Move Smith indoors. Animals cannot open doors."}],
 "events": {"lastSeq": 1301}}
```

### Derived facts in the snapshot

Each derived fact has one formula in Core and one test. These are the facts and their sources:

| Fact | Source in the game |
| --- | --- |
| `moveSpeedCellsPerSecond` | the `MoveSpeed` stat, read as a number |
| `hoursToBleedOut` | `HealthUtility.TicksUntilDeathDueToBloodLoss` divided by 2500. It is `null` when the pawn does not bleed. |
| `canTendSelf` and the reason when false | the pawn is not downed, self-tend is on, and the pawn can do Doctor work |
| `job.source` | the job's `jobGiver` or `workGiverDef`, in plain words |
| `nearestColonist` and `cells` | straight-line distance between cells |
| `runwayDays` | total edible nutrition divided by eaters times 1.6, where 1.6 is the nutrition one adult needs per day ([wiki-tips.md](file:///Users/tessaro/rimworld-agent/docs/wiki-tips.md#L11)) |
| `breakAt` | the pawn's minor break threshold, as a mood number |
| `traps[].onColonistPath` | the trap is on a door line, or colonists stepped on its cell in the last game day |

### The problem list

Each problem rule is one row in a table in Core. A row has a kind, a rank, and a pure function. The function takes the plain records that the snapshot read, and it returns problems. It makes no game calls. Today's ranks carry over from [state.py](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L22), with five new kinds:

| Rank | Kinds |
| --- | --- |
| 1 | `hostiles`, `hostile_near_worker` (new, replaces `no_hold_area`), `downed`, `downed_alone` (new), `mental_break`, `dialog_open` (new) |
| 2 | `food_runway`, `bleeding` (new: bleeds out in under 12 hours) |
| 3 | `cold_room`, `no_fuel`, `no_wood` |
| 4 | `break_risk`, `mood`, `unburied`, `trap_on_walked_path` (new) |
| 5 | `forbidden_useful` |
| 6 | `missing_materials` |
| 7 | `alert` |

The thresholds, such as 5 safe food days and 20 wood logs, live in a settings file in the mod folder. A threshold change needs no new build.

Each fix is a tool call written as data. So `rw` can print it as a shell line, and Claude Code can run it as an MCP call.

## 6. Events

Example: the agent advances 2 hours. During the advance, Smith steps on a trap, a raider dies, and a letter arrives. The agent reads all three with one call:

```json
events {"since": 1290}

{"events": [
  {"seq": 1291, "tick": 4136100, "kind": "letter", "text": "Raid: one pirate from the south"},
  {"seq": 1292, "tick": 4136420, "kind": "combat", "battleId": 88, "pawnIds": ["Human105790"],
   "text": "Wasp stepped on a spike trap and was stabbed in the left leg"},
  {"seq": 1293, "tick": 4136425, "kind": "downed", "pawnId": "Human105790", "text": "Wasp is downed"}],
 "lastSeq": 1293, "missed": 0}
```

The rule is that no event is lost between calls, and when one is lost, the reply says so.

- **Where events come from.** `TickWatcher` compares each tick with the last one. It writes events for these changes: a new hostile, a downed pawn, a death, a new injury, a mental break that starts or ends, a fire that starts, a window that force-pauses, and a drafted pawn's job change. It also copies new entries from RimWorld's `Archive`, which holds letters and messages, and from `BattleLog`, which holds every combat line. Our own tools add events too, such as `save_written`, `game_loaded`, `advance_started`, and `advance_stopped`.
- **Sequence numbers.** The counter starts at 1 when the game starts and only goes up. A save load does not reset it. A load writes a `game_loaded` event, so the agent sees that the world changed.
- **Storage.** The last 5000 events stay in memory. Every event is also added to a file, one JSON object per line, in `~/Library/Application Support/RimWorld/AgentBridge/events-YYYY-MM-DD.jsonl`. The file is a record for Connor and for debugging. It is not read back.
- **Gaps.** When `since` is older than the oldest event in memory, the reply has `missed` set to the number of events that fell out. The count is never hidden.
- **Filters.** `kinds` keeps only some kinds. `pawnId` keeps events that name that pawn.
- **No duplicate events.** A combat line is copied once. The watcher remembers the last `BattleLog` entry and the last `Archive` entry it copied.
- **Not in the save.** Events never go into the save file. So a rollback leaves the saves clean.

## 7. Game versions and mod compatibility

### How we find the version

- At startup, the mod reads `RimWorld.VersionControl.CurrentVersionStringWithRev`. It does not read `Version.txt`, because that file says rev595 while the running game says rev597.
- The mod writes one line to `Player.log`, for example `[AgentBridge] loaded on RimWorld 1.6.4871 rev597, self-check 41 of 41`.
- `server_info` returns the version, the active mods, and the self-check.

### The self-check

Every RimWorld member our code touches goes on one list in `AgentBridge.Game`. At startup, the mod looks up each one by reflection, which means it asks the runtime whether that type, method, or field exists by name. Example entries: `Verse.TickManager.Pause`, `Verse.HealthUtility.TicksUntilDeathDueToBloodLoss`, and `RimWorld.TradeSession.Active`.

- When a member is missing, the self-check names it. The tools that need it go on `disabledTools`. Every other tool keeps working.
- A call to a disabled tool gets the refusal `not_now`, with the message "This tool needs Verse.X.Y, which this RimWorld version does not have."

### What breaks us, and what we do

| Change | Risk | What we do |
| --- | --- | --- |
| A RimWorld patch inside 1.6, such as rev597 to rev600 | Low. Members rarely change inside a version. | The self-check runs at each start. When it fails, Connor sees it in `server_info` and `Player.log`. We fix the failing reader. |
| RimWorld 1.7 | High. Harmony already ships a `1.7` folder, so 1.7 exists or is close. | Ludeon offers older versions as Steam beta branches. Check the branch list in Steam before you rely on it. Stay on 1.6 until our mod builds and passes the self-check on 1.7. Our mod uses `LoadFolders.xml` with a `1.6` folder, so a 1.7 build sits beside it. |
| A RimMolt Workshop update | Medium during the migration. It can change port 8787 or its pause behavior. | Our server does not depend on RimMolt. `rw` reads `server_info` from both servers and prints both versions in `rw state`. |
| Another mod that uses port 8788 | Low | The port is a mod setting. |
| Other mods that change pawns or jobs | Medium. A combat mod can change move speed or the bleeding formula. | Derived facts read the game's own stat and health functions, not our copies of the formulas. So a mod's change shows up in our numbers. |
| A Harmony update | None in version 1 | Version 1 uses no Harmony. When a later version needs a patch, it depends on the `brrainz.harmony` mod and never ships its own `0Harmony.dll`. |

Why no Harmony in version 1: Harmony changes RimWorld functions while the game runs. A patch on the wrong function breaks after a RimWorld update, and errors in it can hit every tick. `GameComponentTick`, a Unity `Update`, `Archive`, and `BattleLog` give us every hook version 1 needs.

## 8. Testing

There are four kinds of test. The first three run with no game. The fourth needs Connor.

### Pure-logic tests with xunit

`AgentBridge.Core` has no RimWorld types. Its tests run with `dotnet test` on .NET 9.

Example: a stop-condition test feeds the `hostile_count_up` rule three ticks of plain records. In tick 1 one raider stands on the map. In tick 2 the raider is still there. In tick 3 a manhunter muffalo arrives. The test checks that the rule fires at tick 3 and not before. That is the 12 Aprimay bug, written as a test.

These are the test groups:

- the JSON reader and writer, including numbers, escapes, and rich-text tag removal
- the schema check, with every refusal code
- every stop condition, including edges and `alreadyTrueAtStart`
- every derived-fact formula, using numbers from `notes.md`, such as 4.60, 3.82, and 4.31 cells per second
- every problem rule
- the event log: order, the `since` filter, `missed`, and no duplicates
- map drawing, including the door inside and outside cells from [plan item 2](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L85)
- a registry test: every tool has a schema with `additionalProperties: false`, and every tool declares `changesGame`

### Recorded-reply replay tests

`rw` already plays recorded replies back through [tests/replay.py](file:///Users/tessaro/rimworld-agent/tests/replay.py). We keep that design for our server.

- `scripts/record_game.py` gets a mode that records our server's replies. It records only read tools, so it can run while another agent plays.
- The replies go into `tests/fixtures/agentbridge/`.
- The Python tests of the thin `rw` client replay them. Example: replay a recorded `advance` reply that stopped with `dialog_opened`, and check that `rw wait` prints the dialog's choices and the `answer_dialog` fix.
- The RimMolt fixtures stay as evidence of the old shapes until the migration ends.

### A fake game for `rw` tests

`tests/fake_game.py` is a small HTTP server that speaks our protocol with a scripted clock. Example script: a raider starts 40 cells away and comes 1 cell closer each 0.01 game hours. The test runs `rw wait 2 --until hostile-within:15` against it and checks that the wait stops at 15 cells. The same fake tests that a killed `rw wait` does not block the next one.

### One manual smoke test for a human

`docs/agentbridge-smoke-test.md` lists steps for Connor. It needs a save made for the test, named `smoke-test`. Each step has a pass rule:

1. Start RimWorld with Agent Bridge enabled. Pass: `Player.log` has the `[AgentBridge] loaded` line, and its self-check lists no failures.
2. Run `uv run rw call --server own server_info '{}'`. Pass: the version matches the log.
3. Load `smoke-test` and run `uv run rw state`. Pass: the colonist names and positions match the game screen.
4. Open the dev menu and spawn one manhunter muffalo while a raider is on the map. Run `uv run rw wait 2`. Pass: the wait stops with `hostile_count_up` within 1 game minute.
5. Open a letter that force-pauses, then run `uv run rw wait 2`. Pass: it stops with `dialog_opened` and prints the choices.
6. Start `uv run rw wait 2` and press Control-C at once. Then run `uv run rw wait 0.1`. Pass: the second wait runs.
7. Run `uv run rw save smoke-a` twice. Pass: the first works, and the second is refused with the first file's time.
8. Order a drafted colonist onto an own trap cell. Pass: the refusal is `would_cross_trap`.

## 9. Build, install, and rollback

Do not install without Connor's go-ahead. The install needs a game restart, and another agent may be playing. Before any install, the playing agent stops with `touch STOP` and saves.

### Where the code lives

```
rimworld-agent/
  mod/
    AgentBridge.sln
    src/AgentBridge.Core/          pure logic, netstandard2.0
    src/AgentBridge.Game/          game code, net472
    tests/AgentBridge.Core.Tests/  xunit, net9.0
    AgentBridge/                   the mod folder that RimWorld loads
      About/About.xml              packageId rimworldagent.agentbridge, supportedVersions 1.6
      LoadFolders.xml
      1.6/Assemblies/              the build writes AgentBridge.Core.dll and AgentBridge.Game.dll here
```

The game project references the DLLs in `RimWorldMac.app/Contents/Resources/Data/Managed/` with `Private=false`, so the build does not copy them. It also needs the `Microsoft.NETFramework.ReferenceAssemblies.net472` package, because this Mac has no .NET Framework.

### Commands

```
dotnet build mod/AgentBridge.sln -c Release
dotnet test mod/AgentBridge.sln
uv run pytest
uv run pyright
```

### Install, after Connor says go

1. Stop the playing agent with `touch STOP`, and wait for its last `rw wait` to end.
2. Save the game under a new name.
3. Copy `~/Library/Application Support/RimWorld/Saves/` to `~/Library/Application Support/RimWorld/Saves-backup-YYYY-MM-DD/`.
4. Copy `~/Library/Application Support/RimWorld/Config/ModsConfig.xml` to the same backup folder.
5. Quit RimWorld.
6. Link the mod folder into the game: `ln -s /Users/tessaro/rimworld-agent/mod/AgentBridge "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Mods/AgentBridge"`.
7. Start RimWorld. Open **Mods**, enable **Agent Bridge** below Harmony and RimMolt, and restart when the game asks.
8. Run the smoke test in section 8.

A symbolic link means a new build reaches the game at the next restart, with no copy step.

### Rollback

1. Quit RimWorld.
2. Remove the link: `rm "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Mods/AgentBridge"`.
3. Start RimWorld.

RimWorld drops Agent Bridge from the active list when the folder is gone. Saves made with Agent Bridge store one empty game component, `AgentBridge.TickWatcher`. Without the mod, RimWorld logs one error for it at load and removes it, because `Verse.Game` drops `null` components after a load. The save loads. These two steps are inferred from the code, so phase 1 tests them on a copy of a save. When anything else goes wrong, put back `ModsConfig.xml` and the saves from the backup folder.

## 10. How `rw` changes

Today `rw` does the work. It makes about 20 kinds of call, computes the facts, ranks the problems, and loops short waits. After the migration, `rw` is a thin client. It makes one call, prints the reply as text, and turns each fix into a shell line.

| Command | Today | After |
| --- | --- | --- |
| `rw state` | `read_game` and `find_problems`, about 20 kinds of call | `snapshot`, then print |
| `rw wait HOURS` | `wait_for_event` steps, plus `waits.py` checks between steps | `advance`, then print the stop and the snapshot |
| `rw wait HOURS --until hostile-within:15` | Python loop of 0.02-hour steps | `advance` with `stopWhen` |
| `rw call TOOL JSON` | checks arguments, calls RimMolt | same, against whichever server owns the tool |
| `rw order` | lists options, matches the text, sends the index | `order` with `option` text |
| `rw save` | `save_game`, then `load_game {}` to check the time | `save` |
| `rw map` | three calls plus drawing in Python | `map_grid` |
| `rw fight` | eight calls | `compare_pawns` |
| `rw log` | the 30-line log tab | `events` with `pawnId` and `kinds` |

### Two servers side by side

RimMolt stays on port 8787 and ours runs on port 8788. Both mods load in the same game.

- `rw` gets a routing table in one file. It maps each `rw` command to `own` or `rimmolt`. One line changes a command's server.
- Only one server controls time. When `rw wait` moves to `own`, the agent stops calling RimMolt's `wait_for_event`, and `rw call` refuses it with a hint to use `rw wait`.
- `rw compare` runs the same read on both servers and prints the differences. Example: colonist positions, health percent, and hostile counts from RimMolt's tools and from `snapshot`. A difference is a bug in our reader, and it gets a test before the fix.
- Claude Code can add the second server with `claude mcp add --transport http agentbridge http://127.0.0.1:8788/mcp`. Pi gets the same entry in its config.

### Deleting the old code

When a command moves to `own` and a week of play shows no difference in `rw compare`, we delete the Python that the command no longer needs, in the same change. Example: when `rw wait` moves, `rimworld_agent/waits.py` goes. When `rw state` moves, the readers and rules in `state.py` go. We keep no fallback path. A fallback would need its own tests and would hide a broken reader. When every command is `own`, RimMolt is disabled in the Mods menu after Connor agrees.

## 11. Phases

Effort: S is under half a day, M is one or two days, and L is a week or more. Each phase ends in something Connor can watch work.

| Phase | What it builds | Effort | What Connor sees |
| --- | --- | --- | --- |
| 1 | The two projects, the JSON layer, the listener, the queue, `Pump`, `TickWatcher`, the self-check, `server_info`, `snapshot` with colonists, hostiles, dialogs, and derived facts but no problem list, `advance` with every stop condition, and `pause` | L | In a test save, a manhunter muffalo arrives while a raider is on the map. `rw call --server own advance` stops within 1 tick and names it. |
| 2 | The event log, `events`, `map_grid`, `pawn`, `compare_pawns`, and `find_things` | M | `rw log` shows the combat lines from the day-44 raid replay, and `rw map` shows the door's inside cell. |
| 3 | `order` without job restarts, `move` with the trap check, `draft`, `set_pawn`, `forbid`, `answer_dialog`, `order_options`, `save`, `load`, and `saves` | M | A second "Fire at" does not reset the aim. A move onto a trap is refused. A save over an old name is refused. |
| 4 | The problem rules in Core, thin `rw state` and `rw wait`, the routing table, and `rw compare` | M | `uv run rw state` makes one call and prints the same problems as before. |
| 5 | `designate`, `build`, `area`, `bill`, `trade_offer`, `trade`, and `screenshot` | M | The agent plays one full game day with RimMolt's tools turned off in the routing table. |
| 6 | MCP 2026-07-28 headers, deletion of the Python that `rw` no longer needs, and RimMolt disabled | S | `rw tools` lists only our tools, and the full test suite passes. |

Phase 1 is the smallest useful step, because it fixes the failure Connor reported last: the mad muffalo that did not stop the wait. It is read-only except for `advance` and `pause`. So the risk to the colony is low.

## 12. Risks and open questions

### Risks

| Risk | What we do |
| --- | --- |
| `snapshot` is slow on the main thread and the game stutters. | Budget 20 milliseconds per frame. Phase 1 measures `snapshot` on the current colony before and after each new section. A section that costs more than 5 milliseconds gets its own cache that refreshes every 250 ticks. |
| Per-tick checks slow the game at speed 3. | Cheap checks run every tick. Costly checks run every 60 or 250 ticks. Phase 1 measures the tick time with and without an advance running. It fails above 0.1 milliseconds per tick for 10 pawns. |
| The 1.6 path finder runs later, so `move` cannot see the path at once. | `move` checks the destination at once and the path when it is ready. Phase 3 tests whether the path is ready within 5 frames. |
| `HttpListener` on Mono has edge cases. | RimMolt shows that an in-game HTTP server works on this Mono. Our listener has a 10-second wait on the queue and closes every request it opens. |
| Two mods both pause the game. RimMolt has a "pause after loading" setting ([Player.log line 50](file:///Users/tessaro/Library/Logs/Ludeon%20Studios/RimWorld%20by%20Ludeon%20Studios/Player.log)). | The clock stamp says who paused. Only one server controls time during the migration. |
| Problem rules in C# need a game restart for each logic change. | Thresholds live in a settings file. Rules are pure functions with tests, so most changes are proven before a restart. |
| The clean-room rule fails because someone opens the decompiled RimMolt copy. | Delete the copy before phase 1, as question 11 asks. |

### Open questions for Connor

1. **What is the mod's name and port?** Recommended: "Agent Bridge" on port 8788. It is plain and does not clash with RimMolt's port 8787.
2. **Should the problem list live in the mod or in `rw`?** Recommended: in the mod. Then Claude Code and Pi get the same list. Thresholds stay in a settings file that needs no build.
3. **Should `compare_pawns` say who would win?** Recommended: yes, as a field labelled "estimate, not a fact", with the numbers it used. The earlier plan said no verdict ([plan item 3](file:///Users/tessaro/rimworld-agent/docs/mcp-improvement-plan.md#L154)). The label keeps the agent from quoting a guess as a fact.
4. **What license does our mod get?** Recommended: MIT. A clear license is what RimMolt lacks.
5. **When `stopWhen` is left out, should every stop condition be on?** Recommended: yes, with the defaults in section 4. A forgotten condition cost Smith his health twice.
6. **Should the agent be able to run time outside `advance`?** Recommended: no. Every lost fight in `notes.md` came from time that ran while nobody watched.
7. **Should we write our own JSON code or copy a small MIT library into the project?** Recommended: our own, about 300 lines with tests. Each line is ours to read, and no other mod can load a clashing version.
8. **Which MCP version comes first?** Recommended: 2025-11-25 in phase 1, and 2026-07-28 in phase 6. `rw`, Claude Code, and Pi all work with the older form today.
9. **When do we disable RimMolt?** Recommended: after phase 5 and a week of play with no differences in `rw compare`. Keep it installed but disabled until our server covers zones, research, and caravans.
10. **Should the mod go on the Steam Workshop?** Recommended: no. Publish only after version 1 has run for a month.
11. **Should we delete the decompiled RimMolt copy in the scratchpad (`decomp/` and `decomp2/`)?** Recommended: yes, before phase 1 starts. Then nobody who builds our mod can read RimMolt's code by accident.
