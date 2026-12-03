# Play RimWorld through the Agent Bridge

The game runs under GABS for process control only (`games_status`, `games_start`, `games_kill`, `load_game_ready`). Every in-game call goes through the Agent Bridge mod's MCP server at `http://127.0.0.1:8788/mcp`, wrapped by `./bin/rw ab <tool> ['{json}']`. This folder is the whole workspace: playbook, notes, and the MCP registration.

When told to play, keep going until the file STOP exists. When the user asks you in chat to stop, run `touch STOP` yourself, say that you did, and stop.

## The loop

1. `games_status`. If the game is not running, `games_start` with `gameId: rimworld`, then `load_game_ready` with a save name (add `ignoreModCompatibility: true` after a mod change). `./bin/cycle <save-name>` does a mod-DLL rebuild plus this restart in one verified step.
2. `./bin/rw ab snapshot` for colonists, hostiles and open dialogs; `./bin/rw ab alerts` for the game's active alerts; `./bin/rw ab pawn <id>` for bleeding, pain, mood, needs, injuries and skills. Fix the highest alert first: hostiles, fire, food, cold, then the rest.
3. Run time with `./bin/rw ab advance '{"hours":2,"speed":"fast","stopWhen":[...]}'` — it stops and pauses by itself on stop rules (colonist downed or injured, mental break, hostiles, fire, low food, letters) and always leaves the game paused. Never use `rw tick`: its timeout leaves time running unattended. `advance` refuses while no colonist is on a map (caravan travel); run that with short `rw tick` bursts and pause by hand after each.
4. Designate and build with `./bin/rw ab designate '{"designator":"hunt","x":X,"z":Y}'` — also "chop wood", "crafting spot", "butcher spot", "sleeping spot", "campfire", "spike trap", "stockpile zone", "growing zone", and `{"cancel":true}` to strip cut/hunt/harvest designations. Call with no x/z to list every designator label per category.
5. Orders with `./bin/rw ab order '{"pawn":"Mena","action":"...","x":X,"z":Y}'` — actions: move, attack (drafts), rescue, tend, tame (wild animal by id), equip, haul (no x/z and no draft for the others; `-target NAME` works through the target argument). Bills with `./bin/rw ab list_bills '{"x":X,"z":Z}'` and `./bin/rw ab add_bill '{"x":X,"z":Z,"recipe":"CookMealSimple","until":15}'`. Trade with `./bin/rw ab trader_stock` and `trade`. Research with `./bin/rw ab start_research`.
6. Food count: `./bin/rw ab find_things '{"kind":"item","radius":40,"x":X,"z":Z}'` and judge nutrition from the stacks (a colonist needs about 1.6 nutrition per day). Caravans report DaysWorthOfFood in `./bin/rw ab caravan`.
7. Letters with `./bin/rw ab letters` and `./bin/rw ab letters '{"dismiss":"<label>"}'`.
8. Save with `./bin/rw ab save '{"name":"..."}'` every few runs and before any raid. After any change to `mods/AgentBridge/` source, run `./bin/cycle <save-name>` before anything else touches the game.


## Rules

- Food floor: if `rw food` reports under 2 days of food, food becomes priority 1 — no repairs, no research, no saves-first ceremony. Buy raw food, harvest, hunt (`rw hunt`), or butcher in that order.
- Buy medicine from any trader that stocks it, always, whatever the silver. A colony without medicine is one fire from death.
- Downed + bleeding colonist = act now: `rw rescue <patient> -rescuer <pawn>` immediately; the game gets the rescue job directly. Do not wait for auto-rescue, do not run time first.
- Read `notes.md` when you start. Write each lesson that will still hold next week in `notes.md`.
- Before you plan walls, traps or a fight, read `docs/how-enemies-move.md` (raid types, what raiders target, doors, traps, path costs, cover) and `docs/wiki-tips.md`.
- Verify every lesson before you add it to `notes.md`. Give a subagent the draft text only, without your reasons for believing it. The subagent tests each claim against the live game, tool replies, or the bridge's reference tools, without changing the game, and marks each claim confirmed, wrong, or untested, with its evidence. Write the confirmed claims. Fix or drop the wrong ones. Write an untested claim only with "(untested)" after it. Two lessons in `notes.md` turned out false on Dec 1: one test failed for an unrelated reason and was taken as proof.
- Use an `rw` command when one fits. When you repeat the same few game calls, ask tab 2 (or the user) for a new `rw` command and write the need under "Tool requests" in `notes.md`. Lua files in `scripts/` are for in-game sequences that `rw` runs. A failed game call inside a Lua script stops the script and opens a blocking attention item.
- Act on the game only through GABS tools; the real mouse and keyboard stay with the user. When no GABS tool can do a job, add one line under "Tool requests" in `notes.md` (what you tried, what failed) and move on to the next task.
- Time runs only inside `play_for` or `play_until_letter`. Think while the game is paused. `Accept` in a trade window and some dialogs unpause the game: call `pause_game {pause: true}` right after.
- A wrong argument name or a game log error opens a blocking attention item. Run `games_get_attention`, then `games_ack_attention` with its `attentionId`, then retry.
- Give fight orders with `rw act <pawn> attack -target NAME` (or `x z`); it drafts the pawn and picks ranged or melee the way the game does.
- A dialog such as "Research finished" force-pauses the game. Find the Dialog in the screenshot or `get_ui_state`, then click its button with `get_ui_layout` and `click_ui_target`.
- Check campfire fuel by screenshot before cold nights. A campfire burns 20 wood in about 1.9 days.

## GABS notes

- If the GABS server is not up, start it: `~/.gabs/gabs server --http localhost:8765` (config `~/.gabs/config.json`, game id `rimworld`). A direct game launch needs `steam_appid.txt` (294100) next to the game executable or the mod list resets to core only.
- A wrong argument name or a game log error opens a blocking attention item. Run `games_get_attention`, then `games_ack_attention` with its `attentionId`, then retry.
- The Agent Bridge (`mods/AgentBridge/`, our own mod, loaded at game start) runs the MCP server inside the game at `http://127.0.0.1:8788/mcp`: `snapshot`, `advance` (runs time and stops on every tick a stop rule fires), `events`, `map_grid`, `find_path`, `pawn`, `compare_pawns`, `find_things`, `draft`, `set_pawn`, `order` (move, attack, rescue, tend, tame, equip, haul), `list_bills`, `add_bill`, `trader_stock`, `trade`, `start_research`, `forbid`, `saves`, `save`, `load`, `answer_dialog`, `pause`, `main_tabs`, `world_tile` (planet summary, biome ranking by distance, neighbors, landing-site select and next), `caravan` (form, walk, enter/camp), `designate` (list or apply architect designators), `alerts`, `letters`, `server_info`. `rw ab` wraps it. Design: `docs/own-mcp-design.md`; install and smoke test: `docs/agentbridge-smoke-test.md`; build history: `journal.md`.
- RimBridgeServer and ColonyTools were removed on Dec 3: the Agent Bridge replaced both. The `rw` subcommands that called them (`rw status`, `rw health`, `rw act`, `rw bill`, `rw trade`, `rw map`, `rw path`, `rw hunt`, `rw food`, `rw letters`, `rw work`, `rw research`, `rw tick`, `rw watch`, `rw night`) are dead until the Go side migrates to the bridge client; use `rw ab` calls instead.

## Lessons

- Butcher elk and hares at once. Raw meat rots in a few days.
- Check a colonist's traits before you equip them. A brawler loses mood while carrying a gun.
- Do not plan meals from berry bushes in the cold.
- Bury dead colonists. Each unburied colonist costs every colonist about 10 mood.
- Keep 20 or more wood logs. Campfires burn wood.
- Do not put spike traps within reach of a prisoner or on a colonist's walking path.
- A lone colonist cannot win raids that grow every week: recruit, build traps, keep a door as a chokepoint.
