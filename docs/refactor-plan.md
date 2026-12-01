# Refactor plan for `rw`

This plan reorders the code in `rimworld_agent/`, `scripts/` and `tests/` so that a new command, a new colony problem, or a new fight script takes one new file and one new line. No step changes what `rw` prints, except one named item in step 7 that adds the game's reply to the error output of `rw order`. Nothing here is built yet.

I read `main` and the branch `mcp-pr4-6` in `/Users/tessaro/rimworld-agent-mcp2`. I made no game calls. On `main`, `uv run pytest` passes 79 tests and `uv run pyright` reports 0 errors. On the branch, 121 tests pass. While I read the branch, its last two commits were rebased and their hashes changed, so this plan names files, not commits.

## Words used here

- **Reader.** Code that calls the game and turns each reply into dataclasses. Example: `read_colonist` in `state.py`.
- **Rule.** A function that takes a `GameSnapshot` and returns `Problem` values. It makes no game calls. Example: `find_cold_room_problems`.
- **Formatter.** Code that turns dataclasses into the text that `rw` prints. Example: `format_state` in `cli.py`.
- **Fix line.** The `fix:` text under each problem, often a `uv run rw call ...` command.
- **Registry.** One list, in one file, that names every item of a kind. Code reads the list instead of naming each item. Example: `ALL_COMMANDS = (state, call, tools, ...)`.
- **Pin.** A check that records what the code does now, so that a move can prove it changed nothing.
- **Effort.** S is under half a day. M is one or two days. L is longer.

## How the code fits together today

`rw` starts in `cli.py`. Each command makes its own `GameClient`, calls one module, and prints the result.

```
uv run rw state ──> cli.run_state ──> state.read_game ──> client.GameClient.call_tool ──> game server :8787
                                  ──> state.find_problems
                                  ──> cli.format_state ──> state.describe_thoughts, describe_fuel, ...
uv run rw wait  ──> state.wait_game_hours, then the same as rw state
uv run rw call  ──> client.GameClient.call_tool ──> arguments.check_arguments
uv run rw order ──> orders.order_by_text
uv run rw save  ──> saves.save_and_check
uv run rw map   ──> area_map.read_area_map, format_area_map
uv run rw fight ──> pawn_facts.read_pawn_facts, format_fight

orders.py, saves.py, area_map.py, pawn_facts.py ──import ToolCaller from──> state.py

scripts/ambush.py, door_defense.py, kite.py, duo_fight.py, ascii_map.py
    ──start a new process "uv run rw call TOOL JSON" for every game call, then parse its stdout

scripts/record_game.py ──> read_game, read_area_map, read_pawn_facts with a transport that records replies
tests/                 ──> tests/replay.py ReplayTransport plays recorded replies back, so no test calls the game
```

The branch `mcp-pr4-6` adds `waits.py`, `pawn_log.py`, `why.py` and `hold.py`. All four import from `state.py`. It also adds three commands to `cli.py` and a rank 1 problem to `state.py`. After the merge, `state.py` has 1396 lines and `cli.py` has 475.

## What I found

### 1. `state.py` does five jobs

`state.py` has 1343 lines on `main`. Each part answers a different question:

| Lines | Job | Example |
| --- | --- | --- |
| [10-180](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L10) | Tables of game names and advice | `MOOD_FIXES`, `TRAIT_NOTES`, `ADDICTION_DRUGS` |
| [182-434](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L182) | Dataclasses | `Colonist`, `GameSnapshot`, `Problem` |
| [444-480](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L444) | Pausing and waiting | `pause_if_running`, `wait_game_hours`, `WaitAlreadyRunning` |
| [483-876](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L483) | Readers | `read_game` makes about 15 kinds of call |
| [879-1343](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L879) | Rules, plus text helpers | `find_food_problems`, `describe_food_plants` |

The text for `rw state` is split across two files. `format_state` and its sections are in [cli.py lines 38-169](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L38). The helpers they call, such as `describe_fuel` and `describe_food_plants`, are in `state.py`. So `cli.py` imports 16 names from `state.py` at [lines 18-35](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L18).

The same calculation is written twice, once for the text and once for the rule:

- "Is food low?" is `food_days(snapshot) >= SAFE_FOOD_DAYS` in [cli.py line 78](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L78) and in [state.py lines 1106-1107](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1106).
- "Sort animals by distance from the base" is in [cli.py lines 90-93](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L90) and [state.py lines 1115-1118](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1115).
- "How many trees are left" is in [cli.py line 58](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L58) and [state.py line 1224](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1224).
- "Is this item food" is `nutrition_by_def.get(def_name, 0.0) > 0` in [cli.py line 83](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L83), [state.py line 1111](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1111) and [state.py line 1249](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1249).

Every other module depends on `state.py` for one small piece. `ToolCaller` is defined at [state.py line 182](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L182), but it describes `GameClient`, so it belongs in `client.py`. On the branch, `waits.py` imports `wait_game_hours`, `rw_call` and `ToolCaller` from `state.py`, and `why.py` and `hold.py` import `hold_area_label` and `read_hold_areas` from it.

`find_problems` at [line 1329](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1329) adds each rule by hand. A new rule needs a new function, a new line in `find_problems` and a new line in `PROBLEM_RANKS`. That is three places, which is acceptable once the rules sit in one file.

`FoodPlant.growth_percent` at [line 361](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L361) is read from the game, but no rule and no formatter uses it. Only one test assertion reads it.

### 2. `cli.py` grows by three edits per command

Each command needs a `run_*` function, a block in `build_parser`, and usually a new import. The branch shows this pattern three more times for `log`, `why` and `hold`. Every `run_*` starts with `GameClient(load_tool_list())`, 7 times on `main` ([line 195](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L195) to [line 264](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L264)) and 10 times on the branch.

Because each command builds its own client, a test can swap in a fake game only by replacing names inside `cli`:

```python
monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
```

These lines appear 6 times on `main` and 24 times on the branch. A move of `run_wait` out of `cli.py` breaks every one of them.

### 3. The fight scripts copy the same helpers and drop errors

Five scripts each define their own `game()`. Four of them also define their own `order()`. Each copy handles failure in a different way:

| Script | What `game()` does when a call fails |
| --- | --- |
| [ambush.py line 18](file:///Users/tessaro/rimworld-agent/scripts/ambush.py#L18), [door_defense.py line 19](file:///Users/tessaro/rimworld-agent/scripts/door_defense.py#L19) | Stops the script with the error |
| [kite.py line 22](file:///Users/tessaro/rimworld-agent/scripts/kite.py#L22), [duo_fight.py line 21](file:///Users/tessaro/rimworld-agent/scripts/duo_fight.py#L21) | Returns `{}` for any error |
| [ascii_map.py line 16](file:///Users/tessaro/rimworld-agent/scripts/ascii_map.py#L16) | Ignores the exit code and fails on the empty output |

The `{}` is a bug. In [duo_fight.py line 41](file:///Users/tessaro/rimworld-agent/scripts/duo_fight.py#L41), `if not foe` reads an empty reply as "target out", so one failed `get_pawn` ends the fight script while the raider still fights. [kite.py line 43](file:///Users/tessaro/rimworld-agent/scripts/kite.py#L43) does the same.

`order()` throws away its output in `door_defense.py`, `kite.py` and `duo_fight.py`. When the game refuses "Fire at" with "Out of range", which `notes.md` line 100 records, the script never knows.

The scripts give move orders with `"index": 0` in `order_pawn`, for example [kite.py line 60](file:///Users/tessaro/rimworld-agent/scripts/kite.py#L60). `AGENTS.md` says to give orders by text, because the index changes between calls.

The scripts also repeat the same loop: read my pawn, read the foe, find the distance, decide, order, wait 0.02 game hours with `maxSeconds` 15. The decision is a small state machine that no test can reach, because each loop runs when Python loads the file. Example: `kite.py` switches between `run`, `approach` and `shoot` at [lines 50-55](file:///Users/tessaro/rimworld-agent/scripts/kite.py#L50).

`scripts/ascii_map.py` does what `rw map` now does, and `notes.md` line 84 still tells the agent to run it.

I timed `uv run rw tools`, which starts a process and reads the cached tool list without a game call. It took 0.05 to 0.06 seconds three times (measured). So a new process per call is not slow. The case for a shared module is the error handling and the copied code, not speed.

### 4. Numbers and names are hard-coded in many places

These facts about RimWorld appear in more than one place, or disagree:

- **Bow range.** `BOW_RANGE = 22` in [duo_fight.py line 10](file:///Users/tessaro/rimworld-agent/scripts/duo_fight.py#L10) and `BOW_RANGE = 23` in [kite.py line 12](file:///Users/tessaro/rimworld-agent/scripts/kite.py#L12).
- **Who counts as a person.** [ambush.py line 35](file:///Users/tessaro/rimworld-agent/scripts/ambush.py#L35) and [door_defense.py line 37](file:///Users/tessaro/rimworld-agent/scripts/door_defense.py#L37) check `id.startswith("Human")`. [area_map.py line 107](file:///Users/tessaro/rimworld-agent/rimworld_agent/area_map.py#L107) checks `def == "Human"`. The two checks can disagree, because an id is the def name plus a number only by habit.
- **Cell distance.** `math.dist` is called in [state.py line 1079](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1079), [area_map.py line 119](file:///Users/tessaro/rimworld-agent/rimworld_agent/area_map.py#L119), `waits.py` on the branch, and 7 times in the scripts.
- **Hidden blood loss.** The branch's `waits.py` has `HIGHEST_HIDDEN_BLOOD_LOSS = 0.15`. [pawn_facts.py line 84](file:///Users/tessaro/rimworld-agent/rimworld_agent/pawn_facts.py#L84) writes the same 0.15 inside a sentence.
- **Time.** `HOURS_PER_DAY = 24` is in `pawn_facts.py`. `TICKS_PER_GAME_HOUR = 2500` is in the branch's `waits.py`.

These values belong to one fight, but the scripts hard-code them:

- the pawn id `Human997` in four scripts,
- the club id `MeleeWeapon_Club46112` in `ambush.py`,
- the cells `DOOR = (121, 109)` and `SAFE_SPOT = (120, 112)` in `door_defense.py`,
- the folder `/Users/tessaro/rimworld-agent` in five scripts.

`state.py` names its policy numbers at the top, such as `SAFE_FOOD_DAYS`. A few still sit inline: `limit` 1000 and 2000 at [lines 600, 665 and 787](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L600), freezing as `< 0` at [line 1153](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1153), and `[:3]` worst thoughts at [line 992](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L992). `forbidden_item_group` at [line 1244](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L1244) is an `if` chain that ranks items in a fixed order. An ordered tuple can hold that order.

### 5. Errors come in several shapes

The game refuses a call in two reply shapes, and `is_refusal` at [client.py line 92](file:///Users/tessaro/rimworld-agent/rimworld_agent/client.py#L92) accepts both:

```json
{"ok": false, "error": "A wait is already in progress."}
{"error": "Pawn not found. Provide a valid 'id' or 'name'."}
```

A third path is a reply with `isError: true`. [client.py line 131](file:///Users/tessaro/rimworld-agent/rimworld_agent/client.py#L131) turns it into a `GameServerError` with the JSON as plain text. So `wait_game_hours` must find a stale wait by searching the message text, at [state.py line 465](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L465).

On the `rw` side there are two kinds of "no":

- **Nothing was sent.** `RefusedCall` means the arguments were wrong. `OrderNotChosen` means the order text matched zero or several options. Both exit 2. But they share no type. `OrderNotChosen` is a plain `Exception` at [orders.py line 16](file:///Users/tessaro/rimworld-agent/rimworld_agent/orders.py#L16).
- **The game said no or failed.** `GameRefused`, `SaveNotWritten`, `WaitAlreadyRunning` and `GameServerError` exit 1.

`cli.main` at [lines 350-375](file:///Users/tessaro/rimworld-agent/rimworld_agent/cli.py#L350) builds the text for `RefusedCall` itself. Other errors build their own text.

[orders.py lines 100-103](file:///Users/tessaro/rimworld-agent/rimworld_agent/orders.py#L100) turns a `GameRefused` into a plain `GameServerError`. So for `rw order`, `cli.main` never prints the game's reply, while for `rw call` it does.

### 6. Tests miss the text and the error paths, and copy fixtures

Coverage on `main`, measured with `uv run --with pytest-cov pytest --cov`:

| Module | Covered | Not run by any test |
| --- | --- | --- |
| `cli.py` | 44% | all of `format_state` and its sections, `rw tools`, the `RefusedCall` exit 2 path |
| `client.py` | 62% | `read_json_rpc_reply` for `data:` lines, `load_tool_list` and its cache |
| `state.py` | 93% | `read_material_needs`, the generator branch of `find_fuel_problems` |
| `area_map.py` | 72% | `compass_direction`, which is logic, and the text |
| the four fight scripts | 0% | everything, because they run on import |

Fixture handling repeats itself:

- A `replay` fixture is defined in 8 test files, and a `client` fixture in 5.
- `FIXTURES` is defined in both [conftest.py line 7](file:///Users/tessaro/rimworld-agent/tests/conftest.py#L7) and [replay.py line 5](file:///Users/tessaro/rimworld-agent/tests/replay.py#L5).
- [test_colony_problems.py line 31](file:///Users/tessaro/rimworld-agent/tests/test_colony_problems.py#L31) imports `EMPTY_SNAPSHOT` and `make_colonist` from `test_state.py`, so one test file is a library for another.
- `kinds()` is defined twice. Fix lines are parsed two ways, with `shlex` in `test_state.py` and with a regex in `test_colony_problems.py`.
- `record_game.py` picks its mode with `sys.argv` checks at [lines 75-83](file:///Users/tessaro/rimworld-agent/scripts/record_game.py#L75). The branch adds a fourth mode, and each new reader also needs a hand edit to `READ_ONLY_TOOLS`.

### 7. Dicts travel where a small dataclass would be clearer

pyright is clean, because `call_tool` returns `Any` and every reader reaches into it with `.get`. Most readers turn a reply into a dataclass at once, which is right. These do not:

- `read_player_buildings` returns `list[dict]` at [state.py line 662](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L662). Four places read `building["def"]`, `["x"]` and `["z"]` from it, although a `Building` dataclass already exists at [line 340](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L340).
- `unmanaged_rows` at [line 786](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L786) is passed raw to `read_stock`, `read_drug_items` and the forbidden filter. Each one reads `row["def"]` and `row.get("count") or 1` again.
- The `status` dict from `pause_if_running` is read for `paused`, `_dialogOpen` and `colonyName` far below, at [lines 848-863](file:///Users/tessaro/rimworld-agent/rimworld_agent/state.py#L848).
- `pawn_facts.py` keys its calls and facts by strings such as `"card"` and `"moveSpeedCellsPerSecond"`. `show_fact` at [line 219](file:///Users/tessaro/rimworld-agent/rimworld_agent/pawn_facts.py#L219) is an `if` chain on those strings. A new fact needs an edit in four places: `PawnFacts`, `facts_by_key`, `FACT_ROWS` and `show_fact`.
- `Problem.kind` is a plain `str`, so a typo in `make_problem("cold_rom", ...)` fails only when the code runs. And `ProblemKind` already names something else, the kinds of argument problem in [arguments.py line 7](file:///Users/tessaro/rimworld-agent/rimworld_agent/arguments.py#L7).
- In the scripts, `me` and `foe` are raw reply dicts.

## The target structure

When every step is done, the files look like this. Each file does one job, and the arrows run one way.

```
rimworld_agent/
  cli.py              main(): parse the arguments, make the client, run the command, print the error
  commands/
    __init__.py       ALL_COMMANDS, the registry of commands
    state.py  call.py  tools.py  order.py  wait.py  save.py
    map.py  fight.py  log.py  why.py  hold.py         one file per command
  client.py           GameClient, ToolCaller, and the error classes
  arguments.py        unchanged
  game_facts.py       RimWorld facts used in more than one file, cells_between, is_person
  command_lines.py    rw_call and rw_order, which write fix lines
  snapshot.py         GameSnapshot, its parts, and questions such as food_days and stock_count
  read_game.py        read_game and every read_* for rw state
  problems.py         PROBLEM_RANKS, PROBLEM_FINDERS, every find_*, MOOD_FIXES
  state_text.py       format_state and every describe_* for rw state
  waits.py            wait_game_hours, WaitAlreadyRunning, wait_until
  fight_steps.py      what the fight scripts share
  area_map.py  pawn_facts.py  pawn_log.py  why.py  hold.py  orders.py  saves.py

scripts/
  ambush.py  door_defense.py  kite.py  duo_fight.py   only the fight decisions, with ids and cells as arguments
  record_game.py  keep_playing.py
```

This is how `rw state` runs after the change:

```
commands/state.py ──> read_game.read_game ──> client.GameClient
                  ──> problems.find_problems ──> snapshot questions
                  ──> state_text.format_state ──> snapshot questions
```

To add a command, you write one file in `commands/` and add one name to `ALL_COMMANDS`. To add a problem, you write one `find_*` function in `problems.py` and add one line to `PROBLEM_FINDERS` and one to `PROBLEM_RANKS`. To add a fight script, you write only its decisions and call `fight_steps.py` for the rest.

## The steps

Run the steps in this order. Step 1 comes first. Steps 1 and 2 touch only files that the branch `mcp-pr4-6` leaves alone, so they can start now. Steps 3 to 11 wait until that branch is merged into `main`, because they move code that the branch edits. Two agents that edit the same files at the same time make merge conflicts, so each agent keeps to its own files until the merge.

```
now:            1 pins ──> 2 subtract
after merge:    3 move shared pieces out of state.py ──> 4 split state.py ──> 5 commands registry
                4 ──> 6 game facts ──> 9 fight scripts
                5 ──> 7 errors
                4 ──> 8 dataclasses
                5 ──> 10 tests tidy (folded into 5)      11 record_game modes
```

Each step ends with `uv run pytest` and `uv run pyright` green. A step that moves text output also ends with an empty diff from the output check in step 1.

### Step 1. Pin what `rw` prints and does (S, now, first)

**Example.** No test runs `format_state`. A move of `format_wood` from `cli.py` to `state_text.py` that drops the "could deconstruct for wood" line would pass all 79 tests.

**Change.**

1. Write `tests/print_every_output.py`. It feeds each recording in `tests/fixtures/` through `read_game` with `format_state`, through `read_area_map` with `format_area_map`, and through `read_pawn_facts` with `format_fight`. It writes each text into a folder named on the command line. Pytest does not collect it, because its name does not start with `test_`. It is the pin for the text, used to diff before and after a step, and not a test. `CLAUDE.md` says "Write no test that reads CSS, markup or copy as text", so the text pin stays a diff tool and is deleted after step 9.
2. Add behavior tests for the code that later steps move and that no test runs today:
   - `read_material_needs` reads "Wood: 5 / 20" from an inspect string. Add it to `tests/test_colony_problems.py`.
   - A wood-fired generator that is off with wood in stock gets a refuel fix that lists the orders. Add it to `tests/test_colony_problems.py`.
   - `read_json_rpc_reply` takes the last `data:` line of a stream reply. Add it to `tests/test_client.py`.
   - `rw call` with a wrong argument exits 2 and sends nothing. Add it to `tests/test_client.py`.
   - `compass_direction((0, 0), (3, -2))` is `"south-east"`. Add it to `tests/test_area_map.py`.

**Files.** New `tests/print_every_output.py`. Edits to `tests/test_colony_problems.py`, `tests/test_client.py` and `tests/test_area_map.py`. The branch edits none of these.

**Proof.** The new tests pass on today's code. Run `uv run python -m tests.print_every_output /tmp/before` once and keep the folder.

### Step 2. Delete what `rw map` replaced, and write down the words (S, now)

**Example.** `notes.md` line 84 says to run `scripts/ascii_map.py`, which draws doors as `D` and pawns as `S`. `rw map` draws doors as `+` and pawns as `@`, and it says which side of a door is inside.

**Change.**

1. Delete `scripts/ascii_map.py`.
2. Change `notes.md` line 84 to point at `uv run rw map X Z RADIUS`. The playing agent writes `notes.md`, so make this one-line edit after `STOP` exists.
3. Create `GLOSSARY.md` with the words from the top of this plan, plus the two meanings that collide today. A **problem** is a ranked colony problem with a fix line. An **argument problem** is a wrong argument in a tool call. A **refusal by rw** means nothing was sent. A **refusal by the game** means the game answered `ok: false`. Keep code details out of it.

**Files.** `scripts/ascii_map.py`, `notes.md`, new `GLOSSARY.md`.

**Proof.** `rg ascii_map` finds no reference. The suite passes.

### Step 3. Move the shared pieces out of `state.py` (S, after merge)

**Example.** `orders.py` places an order. It imports `ToolCaller` from `state.py`, a 1396-line file about the colony.

**Change.** Move each piece to the module that owns its job. Update every import in the same commit, and leave no forwarding names in `state.py`.

| Piece | From | To |
| --- | --- | --- |
| `ToolCaller` | `state.py` | `client.py` |
| `wait_game_hours`, `WaitAlreadyRunning`, `is_stale_wait_error`, `LONGEST_WAIT_SECONDS`, `OLDEST_WAIT_CAP_SECONDS` | `state.py` | `waits.py` |
| `rw_call`, `rw_order` | `state.py` | new `command_lines.py` |
| `hold_area_label`, `read_hold_areas`, `HOLD_AREA_PREFIX` | `state.py` | `hold.py` |
| `COLOR_TAG` | `area_map.py`, used by `why.py` | stays, no change needed |

**Files.** `state.py`, `client.py`, `waits.py`, `hold.py`, `why.py`, `orders.py`, `saves.py`, `pawn_facts.py`, `pawn_log.py`, `area_map.py`, `cli.py`, new `command_lines.py`, and the tests that import these names.

**Proof.** The move changes no function body, so the suite and pyright prove it. Then `rg "from rimworld_agent.state import"` lists only `cli.py`, `scripts/record_game.py` and the state tests.

**Depends on.** The merge.

### Step 4. Split `state.py` into reader, snapshot, rules and text (M, after step 3)

**Example.** To learn why `rw state` printed "Food lasts 1.6 days", you read `find_food_problems` in `state.py`, then `format_food_sources` in `cli.py`, then `describe_food_plants` back in `state.py`.

**Change.**

1. Move the dataclasses to `snapshot.py`. Give `GameSnapshot` the questions that the rules and the text both ask, as methods: `food_days()`, `food_is_low()`, `stock_count(def_name)`, `distance_from_base(x, z)`, `trees_left()`, `is_food(def_name)`, `animals_nearest_first()`. Each question then has one answer.
2. Move `read_game` and every `read_*` to `read_game.py`.
3. Move every `find_*` with `MOOD_FIXES`, `ALERT_KINDS` and `PROBLEM_RANKS` to `problems.py`. Replace the hand-written sum in `find_problems` with a registry:

   ```python
   PROBLEM_FINDERS = (
       find_hostile_problems,
       find_hold_problems,
       find_colonist_problems,
       find_food_problems,
       ...
   )
   FINDERS_THAT_SKIP_KINDS_ALREADY_FOUND = (find_mood_problems, find_alert_problems)
   ```

   The two lists keep today's rule. The mood and alert finders run last and skip a kind that an earlier finder found.
4. Move `format_state` and its sections from `cli.py`, and every `describe_*` from `state.py`, to `state_text.py`.
5. Delete `FoodPlant.growth_percent` and its one assertion in `test_colony_problems.py`.
6. Move `EMPTY_SNAPSHOT`, `make_colonist`, `kinds` and one fix-line parser into `tests/snapshots.py`. Both state test files import from there, not from each other.

`state.py` is gone at the end. Its parts are about 260, 420, 520 and 190 lines (estimated).

**Files.** `state.py` (deleted), new `snapshot.py`, `read_game.py`, `problems.py` and `state_text.py`, `cli.py`, `scripts/record_game.py`, `tests/test_state.py`, `tests/test_colony_problems.py`, new `tests/snapshots.py`.

**Proof.** The suite passes with only import lines changed, apart from the one deleted assertion. `print_every_output` gives an empty `diff -r` against `/tmp/before`. Do the move in three commits, one each for readers, rules and text, and run the diff after each.

**Depends on.** Step 3.

### Step 5. A registry of commands (M, after step 3)

**Example.** This is the whole `save` command in its own file:

```python
NAME = "save"
HELP = "Save the game under a new NAME, then check that the save file is new."


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("name", help="Save file name, such as pre-raid-day44")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    print(json.dumps(save_and_check(client, arguments.name, datetime.now())))


SAVE = Command(NAME, HELP, add_arguments, run)
```

**Rule.** Each command is one file in `rimworld_agent/commands/` that ends with one `Command` value. `commands/__init__.py` lists them in `ALL_COMMANDS`. `cli.py` loops over that list to build the parser, makes one client, and passes it to `run`. Name the list by hand. Do not scan the folder for files, because a reader can then see every command in one place.

**Change.**

1. Add `Command`, a frozen dataclass with `name`, `help`, `add_arguments` and `run`.
2. Move each `run_*` and its parser block into its own file. `--until` parsing goes with `wait.py`. The `tools` command uses `client.tool_list`, and fetches again only with `--refresh`.
3. Give `main` two parameters with defaults: `main(argv=None, make_client=connect_to_game)`. The `rw` entry point in `pyproject.toml` still calls `main()`.
4. Add one test helper to `tests/conftest.py`: `run_rw(argv, transport)`, which returns the exit code, stdout and stderr. Replace all 24 `monkeypatch.setattr(cli, ...)` lines with it. Put the shared `replay` and `client` fixtures in `conftest.py`, and drop the 8 and 5 copies.

**Files.** `cli.py`, new `commands/` package, every test file that runs `cli.main`, `tests/conftest.py`, `tests/replay.py`.

**Proof.** Every CLI test still asserts the same exit code, stdout and stderr. `uv run rw --help` lists the same commands in the same order. Compare it before and after with `diff`.

**Depends on.** Step 3. It can run before or after step 4, but not at the same time, because both edit `cli.py`.

### Step 6. One home for RimWorld facts (S, after step 4)

**Example.** `duo_fight.py` says the bow reaches 22 cells, and `kite.py` says 23.

**Rule.** A number has one of three homes:

1. A fact about RimWorld that two or more files use goes in `game_facts.py`. Examples are `TICKS_PER_GAME_HOUR`, `HOURS_PER_DAY` and `HIDDEN_BLOOD_LOSS_SEVERITY`.
2. A choice that only `rw` makes stays at the top of the one module that uses it. Examples are `SAFE_FOOD_DAYS` in `problems.py` and the step sizes in `fight_steps.py`.
3. A value that belongs to one fight, such as a pawn id or a door cell, becomes a command-line argument. It never becomes a constant.

**Change.**

1. Add `game_facts.py` with these values, `cells_between(first, second)` and `is_person(thing)`. `is_person` checks the def, as `area_map.py` does.
2. Replace the three `math.dist` helpers in `area_map.py`, `snapshot.py` and `waits.py` with `cells_between`.
3. Use `HIDDEN_BLOOD_LOSS_SEVERITY` in `waits.py` and in the source sentence in `pawn_facts.py`.
4. Name the inline `limit` values and the freezing point. Turn `forbidden_item_group` into an ordered tuple of tests.
5. Do not type the bow range from memory. Record one `get_info_card` reply for the bow after `STOP` exists, and read its range from the reply. `fight_steps.py` can read the range from the pawn's weapon in each fight.

**Files.** New `game_facts.py`, `area_map.py`, `snapshot.py`, `waits.py`, `pawn_facts.py`, `problems.py`.

**Proof.** The suite passes. The `print_every_output` diff is empty.

**Depends on.** Step 4, because it edits `snapshot.py` and `problems.py`. It goes before step 9.

### Step 7. Two kinds of "no" in the code (S, after step 5)

**Example.** `rw order Human300 Human45697 "rescue"` exits 2 through `OrderNotChosen`. `rw call draft '{"id": "Human1"}'` exits 2 through `RefusedCall`. The two mean the same thing, "nothing was sent", but `cli.main` handles them in two separate branches.

**Change.**

1. Add a base class `NothingSent` in `client.py`. `RefusedCall` and `OrderNotChosen` both extend it. `cli.main` catches `NothingSent` once and exits 2. `GameServerError` stays the base for "the game said no or failed", with exit 1.
2. Move the text that `cli.main` builds for `RefusedCall` into `RefusedCall.__str__`, so that every error prints itself.
3. When a reply has `isError: true` and its text is JSON, raise `GameRefused` with the parsed reply. `WaitAlreadyRunning` then checks `reply["error"]`, not the whole message.
4. This item is a behavior change, so it goes in its own commit with a failing test first. `orders.py` lets `GameRefused` pass through, so `rw order` prints the game's reply on stderr as `rw call` does.

Keep `RefusedCall` and `GameRefused` as two classes. They mean different things, and exit codes 2 and 1 tell a script which one happened.

**Files.** `client.py`, `orders.py`, `waits.py`, `cli.py`, `tests/test_client.py`, `tests/test_orders.py`, `tests/test_wait.py`.

**Proof.** The tests assert the error type and the exit code, not the message. The existing wait tests for the two stale-wait shapes still pass.

**Depends on.** Step 5, because step 5 rewrites `cli.main`.

### Step 8. Small dataclasses where dicts travel (M, after step 4)

**Example.** `read_graves` reads `building["def"] != "Grave"`, `read_fuel_buildings` reads `building["def"] not in WOOD_FUELED_DEFS`, and `read_game` reads `building["x"]` twice more. All four read the same raw dict.

**Rule.** Parse a reply into a dataclass once, in the reader that receives it. Pass the dataclass on from there.

**Change.**

1. `read_player_buildings` returns `tuple[Building, ...]`, using the existing `Building`.
2. Add `LooseItem` for the rows of `list_unmanaged_items`. Pass it to `read_stock`, `read_drug_items` and the forbidden filter.
3. Add `GameStatus` with `paused`, `dialog_open` and `colony_name`.
4. In `pawn_facts.py`, add a `FactRow` table with the label, the JSON key, the attribute and a show function per row. Then the `show_fact` `if` chain goes away, and a new fact is one row.
5. Rename `ProblemKind` in `arguments.py` to `ArgumentProblemKind`. Add `ProblemKind` as a `Literal` of the keys of `PROBLEM_RANKS` in `problems.py`. pyright then catches `"cold_rom"`.

**Files.** `read_game.py`, `snapshot.py`, `pawn_facts.py`, `arguments.py`, `problems.py`.

**Proof.** The suite passes. The `print_every_output` diff is empty. The JSON from `rw fight --json` is the same before and after.

**Depends on.** Step 4.

### Step 9. One shared module for the fight scripts (M, after step 6)

**Example.** This is `kite.py` after the change. Only the decisions remain:

```python
def next_mode(mode: str, cells: float) -> str:
    if cells > BOW_RANGE:
        return "approach"
    if mode in ("run", "approach") and cells >= SHOOT_GAP:
        return "shoot"
    if mode == "shoot" and cells <= SAFE_GAP:
        return "run"
    return mode
```

A test calls `next_mode("shoot", 10)` and expects `"run"`, with no game.

**Change.**

1. Add `rimworld_agent/fight_steps.py` with:
   - `PawnNow`, a dataclass with `id`, `x`, `z`, `health`, `job`, `downed` and `dead`,
   - `read_pawn_now`, `standing_hostiles` and `nearest`,
   - `is_attacking` and `is_moving`, which replace the four copies of `"attacking" in str(job)`,
   - `move_to(client, pawn_id, cell)`, which picks the move option by its label, not by index,
   - `step_time(client, hours)`, which calls `waits.wait_game_hours` with a short `max_seconds`.

   `move_to` needs `order_by_text` to accept a cell as the target. Read the label of the move option from one recorded `order_pawn` listing first. Do not guess it.
2. Before the rewrite, write a failing test for the bug in section 3. A failed `get_pawn` must stop the script with the error. It must not read as "target out".
3. Rewrite `ambush.py`, `door_defense.py`, `kite.py` and `duo_fight.py`. Each one gets a `main()`, `argparse` for pawn ids, cells and step count, a pure `next_*` decision function, and a loop that calls `fight_steps.py`.
4. Run the scripts with `uv run python scripts/kite.py ...`. Change the commands in `notes.md` lines 50, 83 and 100 after `STOP` exists.

**Files.** New `fight_steps.py`, `orders.py`, the four scripts, new `tests/test_fight_steps.py` and `tests/test_fight_decisions.py`, `notes.md`.

**Proof.** The decision tests cover every switch in each script. Example: for `door_defense.py`, a foe at 7 cells while the pawn holds the door gives "retreat inside". A loop test drives one script against the `FakeGame` from the branch's `tests/test_wait_until.py`, with a raider that walks closer on each step. Do a live run only after `STOP` exists, on a save made for the test.

**Depends on.** Step 6, which comes after steps 3 and 4. It needs `wait_game_hours(..., max_seconds=...)`, which the branch adds.

### Step 10. Tidy the test fixtures (S, folded into step 5)

Step 5 already moves the shared `replay` and `client` fixtures into `conftest.py` and adds `run_rw`. In the same step, keep one `FIXTURES` path in `tests/replay.py` and have `conftest.py` import it.

### Step 11. Modes of `record_game.py` as subcommands (S, after the merge, any time)

**Example.** `uv run python scripts/record_game.py fight Human997 Thrumbo114757 out.json` works only because [line 79](file:///Users/tessaro/rimworld-agent/scripts/record_game.py#L79) reads `sys.argv[4]` as the output path.

**Change.** Use `argparse` subcommands `state`, `map`, `fight` and `log`, each with a named `--out`. Keep `READ_ONLY_TOOLS` as it is. It is a deliberate safety list, and a hand edit is the right gate for a new tool.

**Proof.** Record each mode against a replay transport in a test, and compare the calls with the fixture that the mode made before.

## Summary of the steps

| Step | What | Effort | When | Value |
| --- | --- | --- | --- | --- |
| 1 | Pin the text and the untested paths | S | now, first | Needed by every later step |
| 2 | Delete `ascii_map.py`, add `GLOSSARY.md` | S | now | Small |
| 3 | Move shared pieces out of `state.py` | S | after merge | High, because it unblocks 4 to 9 |
| 4 | Split `state.py` | M | after 3 | Highest reader gain |
| 5 | Command registry | M | after 3 | High, one file per command |
| 6 | `game_facts.py` and the rule for numbers | S | after 4 | Medium |
| 7 | Two kinds of "no" | S | after 5 | Medium |
| 8 | Dataclasses for raw dicts | M | after 4 | Medium |
| 9 | `fight_steps.py` and testable scripts | M | after 6 | High, it fixes a bug |
| 10 | Test fixtures | S | inside 5 | Medium |
| 11 | `record_game.py` subcommands | S | after merge | Small |

## What not to refactor

- **`arguments.py`, `saves.py` and `keep_playing.py`.** Each one is short, has one job, and has tests. `keep_playing.py` runs as a Stop hook from `.claude/settings.json`. It must keep working on its own.
- **The printed text of `rw state`.** The playing agent reads it line by line, and `AGENTS.md` describes it. Every step keeps it the same, and the step 1 diff proves it.
- **`MOOD_FIXES` and `PROBLEM_RANKS`.** They are already tables, which is the right shape. Move them, but leave their contents alone.
- **`Trait.note`.** The note comes from a table at read time, so advice sits in a reader. Moving it to the text would change a dataclass and a test for no visible gain.
- **One file per problem.** Thirteen tiny files and a loader that finds them would add a layer and delete nothing. One `problems.py` with a `PROBLEM_FINDERS` list is enough.
- **A typed model of all 109 tool replies.** Parse only the fields `rw` reads, in the reader that reads them.
- **A new command-line library such as `click`.** `argparse` with a registry does the job and adds no dependency.
- **One constants file for every number.** Step 6 gives three homes on purpose. A single file of unrelated numbers is harder to search than a number next to its only user.
- **Merging `RefusedCall` and `GameRefused`.** They mean "nothing was sent" and "the game said no". Scripts tell them apart by exit code.
- **`waits.py`, `pawn_log.py`, `why.py` and `hold.py` before the merge.** The other agent owns them until then. Its `Detail = dict[str, Any]` in `waits.py` can wait for a later look.
- **Turning the fight scripts into `rw` commands.** Each script is one tactic for one kind of fight. They are scripts on purpose.

## How to check the whole plan

1. Before step 1, run `uv run pytest` and `uv run pyright`. Expect 79 passed and 0 errors on `main`, or the counts after the merge.
2. After each step, run both again and paste the output into the commit message body.
3. After steps 4, 6 and 8, run `uv run python -m tests.print_every_output /tmp/after` and `diff -r /tmp/before /tmp/after`. Expect no output.
4. After step 5, `diff` the output of `uv run rw --help` before and after.
5. Make no game call during any step. After `STOP` exists, run `uv run rw state` once, read-only, and compare it with the last state the playing agent printed.
