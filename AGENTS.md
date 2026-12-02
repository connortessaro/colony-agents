# Play RimWorld with GABS

The game runs under GABS (`mcp__gabs__*`) with RimBridgeServer loaded. This folder is the whole workspace: playbook, notes, and the MCP registration.

When told to play, keep going until the file STOP exists. When the user asks you in chat to stop, run `touch STOP` yourself, say that you did, and stop.

## The loop

1. `games_status`. If the game is not running, `games_start` with `gameId: rimworld`, then `load_game_ready` with a save name (add `ignoreModCompatibility: true` after a mod change).
2. `./bin/rw status` for people, alerts, letters, food, and how many cells are on fire. If `bin/rw` is missing or older than the files in `cmd/` and `internal/`, run `go build -o bin/rw ./cmd/rw` first. Fix the highest alert first: hostiles, fire, food, cold, then the rest.
3. `./bin/rw health [pawn]` for bleeding, hours until bleed-out, pain, mood, needs, injuries and work priorities. Take a screenshot (`take_screenshot`, then read the png) only for a map picture.
4. Run time with `./bin/rw tick -ms 8000`, or `./bin/rw watch -ms 60000` which advances time in chunks and stops by itself on: a downed pawn, an untreated bleed, fire, hostiles, low food (< -min-food-days), a new letter, or a parked game. `rw night` remains the dusk-to-dawn driver. Other commands: `rw work <pawn> <workType> <0-4>`, `rw research <project>`, `rw draft <pawn> [-off]`, `rw order <pawn> <x> <z>` (drafts first), `rw rescue <patient> -rescuer <pawn> [-save NAME]` (right-clicks the patient for the Rescue menu; use this FIRST for any downed pawn — do not run time while a colonist is downed and bleeding), `rw letters` (dismisses dismissible letters), `rw ack`, `rw food [-range 30]` (food items + days-of-food estimate), `rw hunt [-range 60]` (Hunt-designates animals), `rw bills <x> <z> [-add Recipe]` (workbench bills; table must be clickable), `rw map [-x X -z Z] [-r 30] [-scale N] [-whole]` (ASCII map with coordinates, every pawn, and the routes pawns are walking), `rw path <fromX> <fromZ> <toX> <toZ> [-mode doors|walls|normal]` (the route a raider would walk between two cells, drawn on the map).
5. During a raid or fight, use `play_for` with `forceRequestedSpeed: true` in short steps (150 to 600 ms) and take a screenshot between steps. Send an attack order once, then only wait.
6. Save with `save_game` every few runs and before any raid.

## Rules

- Food floor: if `rw food` reports under 2 days of food, food becomes priority 1 — no repairs, no research, no saves-first ceremony. Buy raw food, harvest, hunt (`rw hunt`), or butcher in that order.
- Buy medicine from any trader that stocks it, always, whatever the silver. A colony without medicine is one fire from death.
- Downed + bleeding colonist = act now: `rw rescue <patient> -rescuer <pawn>` immediately; the doctor marches and right-clicks the patient. Do not wait for auto-rescue, do not run time first.
- Read `notes.md` when you start. Write each lesson that will still hold next week in `notes.md`.
- Verify every lesson before you add it to `notes.md`. Give a subagent the draft text only, without your reasons for believing it. The subagent tests each claim against the live game, tool replies, or the bridge's reference tools, without changing the game, and marks each claim confirmed, wrong, or untested, with its evidence. Write the confirmed claims. Fix or drop the wrong ones. Write an untested claim only with "(untested)" after it. Two lessons in `notes.md` turned out false on Dec 1: one test failed for an unrelated reason and was taken as proof.
- Use an `rw` command when one fits. When you repeat the same few game calls, ask tab 2 (or the user) for a new `rw` command and write the need under "Tool requests" in `notes.md`. Lua files in `scripts/` are for in-game sequences that `rw` runs. A failed game call inside a Lua script stops the script and opens a blocking attention item.
- Act on the game only through GABS tools; the real mouse and keyboard stay with the user. When no GABS tool can do a job, add one line under "Tool requests" in `notes.md` (what you tried, what failed) and move on to the next task.
- Time runs only inside `play_for` or `play_until_letter`. Think while the game is paused. `Accept` in a trade window and some dialogs unpause the game: call `pause_game {pause: true}` right after.
- A wrong argument name or a game log error opens a blocking attention item. Run `games_get_attention`, then `games_ack_attention` with its `attentionId`, then retry.
- Draft a colonist before you give a fight order. Undrafted colonists have no "Melee attack" or "Fire at".
- A dialog such as "Research finished" force-pauses the game. Find the Dialog in the screenshot or `get_ui_state`, then click its button with `get_ui_layout` and `click_ui_target`.
- Check campfire fuel by screenshot before cold nights. A campfire burns 20 wood in about 1.9 days.

## GABS notes

- If the GABS server is not up, start it: `~/.gabs/gabs server --http localhost:8765` (config `~/.gabs/config.json`, game id `rimworld`). A direct game launch needs `steam_appid.txt` (294100) next to the game executable or the mod list resets to core only.
- Argument names differ per tool: `select_pawn` takes `pawnId` or `pawnName`, `open_inspect_tab` takes `inspectTabId` (a label like "Health" works), `open_main_tab` takes `mainTabId`, `screenshot_cell_rect` takes `x, z, width, height, paddingCells`.
- `play_for` and `play_until_letter` at `Ultrafast` cover about 24000 ticks (10 game hours) per 8 real seconds; `Fast` manages about 150 ticks per second. Always pass `timeout` 45. A letter stop is the only threat stop, so keep each run near 8 seconds and read `list_alerts` after it.
- Companion tools (`tools/ColonyTools/`, loaded at game start): `colony/pawn_status`, `colony/set_work_priority`, `colony/start_research`. `rw health`, `rw work` and `rw research` call them. `set_camera_zoom {"rootSize": 60}` shows the whole base.
- Harvest every ripe plant at once: `apply_architect_designator` with the Harvest designator over a big rectangle; only `acceptedCellCount` in the reply matters.
- Trade: select the colonist, `open_context_menu {targetPawnId: trader}`, `execute_context_menu_option {optionIndex: 1}`, `play_for` about 2 s until `Dialog_Trade` opens in `get_ui_state`. Rows are set with `set_text_field` (types into the focused field) and the `<` button. `Accept` closes the window and unpauses the game, so call `pause_game {"pause": true}` right after.

## Lessons

- Butcher elk and hares at once. Raw meat rots in a few days.
- Check a colonist's traits before you equip them. A brawler loses mood while carrying a gun.
- Do not plan meals from berry bushes in the cold.
- Bury dead colonists. Each unburied colonist costs every colonist about 10 mood.
- Keep 20 or more wood logs. Campfires burn wood.
- Do not put spike traps within reach of a prisoner or on a colonist's walking path.
- A lone colonist cannot win raids that grow every week: recruit, build traps, keep a door as a chokepoint.
