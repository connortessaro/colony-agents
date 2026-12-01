# Play RimWorld with rw

When told to play, run the loop until the file STOP exists. Do not ask the user what to do. Never leave the game running while you think: use rw wait.

To end play, create the file STOP in this folder. When the user asks you in chat to stop playing, run `touch STOP` yourself, say that you did, and stop. The user will not run it. Run every command from this folder.

## The loop

1. Run `uv run rw state`. It pauses the game, then prints the date, the colonists, their traits and worst mood thoughts, the rooms, the wood, the food sources when food runs low, and a numbered list of problems. Each problem has a rank and a `fix:` line.
2. Fix the problems top to bottom. Run each `fix:` command as printed, or do what its instruction says. Finish every open problem of one rank before you start a problem of a lower rank.
3. Run `uv run rw state` again. Check that each fix took effect.
4. Let time run with `uv run rw wait 2`, which is 2 game hours. While a problem of rank 1, 2 or 3 is open, run `uv run rw wait 0.5` instead. The game pauses when the wait ends, and the command prints the state.
5. Go back to step 2.

## Rules

- Think and act while the game is paused. Time runs only inside `rw wait`.
- Run `rw wait` in the foreground with a command timeout of 120 seconds or more. It ends within 105 seconds.
- Send every game call through `uv run rw call TOOL '{json}'`. It checks the arguments against the tool schema and refuses a wrong call before the call reaches the game. The `rimmolt` MCP tools in Pi skip that check, so use `rw call` in their place.
- Give right-click orders with `uv run rw order PAWN_ID TARGET_ID "text"`, not with an option index. The index changes between calls.
- When `rw call` refuses a call, read the hint, run `uv run rw tools TOOL`, and correct the arguments.
- When a fix runs but the state stays the same, take a screenshot with `uv run rw call screenshot '{}'` and read the image before you try another fix. Game tooltips show reasons that the JSON leaves out, such as "Construction skill too low".
- Read `notes.md` when you start. Write each lesson that will still hold next week in `notes.md`.
- When `docs/wiki-tips.md` exists, read it when you start.

## Lessons

- Read what `rw state` says before you guess. It lists the thoughts, traits, wood, and food sources.
- Butcher elk and hares at once. Raw meat rots in a few days.
- Feed a downed colonist with another colonist: `uv run rw order HELPER_ID DOWNED_ID "feed"` runs the "Prioritize feeding" option. A downed colonist cannot eat alone.
- Let every `rw wait` finish. A killed wait stays open in the game, and the game refuses new waits until it times out.
- Expect a sleeping colonist to ignore most orders until morning.
- Check a colonist's traits before you equip them. A brawler loses mood while carrying a gun.
- Do not plan meals from berry bushes in the cold. They stop growing below their temperature range.
- Bury dead colonists. Each unburied colonist costs every colonist about 10 mood.
- Keep 20 or more wood logs. Campfires burn wood.

## Commands

| Command | What it does |
| --- | --- |
| `uv run rw state` | Pauses the game if it runs, then prints the state and the ranked problems. |
| `uv run rw call TOOL '{json}'` | Checks the arguments, calls the tool and prints the JSON reply. When the game refuses the call, it prints the reply to stderr and exits 1. |
| `uv run rw order PAWN_ID TARGET_ID "text"` | Runs the one right-click order whose label contains the text. It refuses and lists the orders when no order matches or several do. Add `--queue` to run it after the current job. |
| `uv run rw tools` | Lists every game tool. |
| `uv run rw tools TOOL` | Shows the arguments of one tool. |
| `uv run rw tools --refresh` | Fetches the tool list from the game server again. Run it after the mod updates. |
| `uv run rw wait HOURS` | Lets game time run for up to `HOURS` game hours or 90 seconds, pauses, then prints the state. |
| `uv run rw wait HOURS --until CONDITION` | Lets game time run in short steps and stops as soon as the condition holds. `hostile-within:N` stops when a hostile is N cells or fewer from a colonist. `hurt` stops when a colonist loses health. `bleeding-under:H` stops when a colonist would die from bleeding in under H hours. It also stops on any game event, after `HOURS` or after 90 seconds. |
| `uv run rw save NAME` | Saves the game under a new name, then checks that the save file is from this minute. Exits 1 when the name exists or the file is old. |
| `uv run rw map X Z [RADIUS]` | Prints a text map around a cell with walls, doors, buildings and pawns, and says which side of each door is inside. Add `--json` for JSON. |
| `uv run rw fight PAWN_ID OTHER_ID` | Prints two pawns' health, move speed, bleeding, time to death from bleeding, weapon and combat stats side by side, the last three combat lines of each, and where each number comes from. Add `--json` for JSON. Quote these numbers before a claim about speed, health or a fight. |
| `uv run rw log PAWN_ID` | Prints the combat lines of a pawn's log, newest first. Add `--last N` for N lines and `--json` for JSON. Read both pawns' logs before a claim about what happened in a fight. The game keeps only the 30 newest log entries, social chat included. |
| `uv run rw why PAWN_ID` | Prints what decides a pawn's next job: the job, drafted or not, the hostility response, the hold area, the nearest hostile and the last five log lines, with warnings. Add `--json` for JSON. The game does not send the allowed area or the work priorities. |
| `uv run rw hold PAWN_ID minX minZ maxX maxZ` | Keeps an undrafted colonist inside the rectangle: makes or repaints the area `hold-PAWN_ID`, assigns it, and sets the hostility response to Flee. `uv run rw hold PAWN_ID --off` unassigns and deletes the area and restores the earlier response. |

## Fight scripts

Run a fight script with `uv run python scripts/NAME.py`, and read its arguments with `--help` first. The scripts are `ambush.py`, `door_defense.py`, `kite.py` and `duo_fight.py`. Each takes the pawn ids and cells as arguments. `kite.py` and `duo_fight.py` also need `--weapon-range`, the range in cells from the weapon's info card.

## Changing rw

`GLOSSARY.md` names the words the code uses. To add a command, add one file in `rimworld_agent/commands/` and its name to `ALL_COMMANDS`. To add a problem, add a `find_*` function in `rimworld_agent/problems.py` and one line each in `PROBLEM_FINDERS` and `PROBLEM_RANKS`. To add a fight script, write only its decisions and call `rimworld_agent/fight_steps.py` for the game steps. Run `uv run pytest` and `uv run pyright` before you commit.
