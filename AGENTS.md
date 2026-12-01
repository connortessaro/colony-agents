# Play RimWorld with GABS

The game runs under GABS (`mcp__gabs__*`) with RimBridgeServer loaded. RimMolt and the `rw` command were removed on 1 Dec 2026. Old copies of the mods are in `reference/`.

When told to play, keep going until the file STOP exists. When the user asks you in chat to stop, run `touch STOP` yourself, say that you did, and stop.

## The loop

1. `games_status`. If the game is not running, `games_start` with `gameId: rimworld`, then `load_game_ready` with a save name (add `ignoreModCompatibility: true` after a mod change).
2. `list_alerts`. Fix the highest alert first: hostiles, fire, food, cold, then the rest.
3. `list_colonists` for jobs and positions. Take a screenshot (`take_screenshot`, then read the png) when you need health, mood, needs, or a map picture.
4. Run time with `play_until_letter` (speed `Ultrafast`, `timeoutMs` 5000 to 8000, tool `timeout` 40). It stops on a new letter. Read `list_alerts` after each run.
5. During a raid or fight, use `play_for` with `forceRequestedSpeed: true` in short steps (150 to 600 ms) and take a screenshot between steps. Send an attack order once, then only wait.
6. Save with `save_game` every few runs and before any raid.

## Rules

- Read `notes.md` when you start. Write each lesson that will still hold next week in `notes.md`.
- Time runs only inside `play_for` or `play_until_letter`. Think while the game is paused. `Accept` in a trade window and some dialogs unpause the game: call `pause_game {pause: true}` right after.
- A wrong argument name or a game log error opens a blocking attention item. Run `games_get_attention`, then `games_ack_attention` with its `attentionId`, then retry.
- Draft a colonist before you give a fight order. Undrafted colonists have no "Melee attack" or "Fire at".
- A dialog such as "Research finished" force-pauses the game. Find the Dialog in the screenshot or `get_ui_state`, then click its button with `get_ui_layout` and `click_ui_target`.
- Check campfire fuel by screenshot before cold nights. A campfire burns 20 wood in about 1.9 days.
- Full command details and tool arguments are in `notes.md` under "GABS play" and in `docs/gabs-trial.md`.

## Lessons

- Butcher elk and hares at once. Raw meat rots in a few days.
- Check a colonist's traits before you equip them. A brawler loses mood while carrying a gun.
- Do not plan meals from berry bushes in the cold.
- Bury dead colonists. Each unburied colonist costs every colonist about 10 mood.
- Keep 20 or more wood logs. Campfires burn wood.
- Do not put spike traps within reach of a prisoner or on a colonist's walking path.
- A lone colonist cannot win raids that grow every week: recruit, build traps, keep a door as a chokepoint.
