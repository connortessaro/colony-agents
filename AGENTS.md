# Play RimWorld with rw

You play the colony through the `rw` command. Run every command from this folder.

## The loop

1. Run `uv run rw state`. It pauses the game, then prints the date, the colonists, the rooms and a numbered list of problems. Each problem has a rank and a `fix:` line.
2. Fix the problems top to bottom. Run each `fix:` command as printed, or do what its instruction says. Finish every open problem of one rank before you start a problem of a lower rank.
3. Run `uv run rw state` again. Check that each fix took effect.
4. Let time run with `uv run rw wait 2`, which is 2 game hours. While a problem of rank 1, 2 or 3 is open, run `uv run rw wait 0.5` instead. The game pauses when the wait ends, and the command prints the state.
5. Go back to step 2.

## Rules

- Think and act while the game is paused. Time runs only inside `rw wait`.
- Send every game call through `uv run rw call TOOL '{json}'`. It checks the arguments against the tool schema and refuses a wrong call before the call reaches the game. The `rimmolt` MCP tools in Pi skip that check, so use `rw call` in their place.
- When `rw call` refuses a call, read the hint, run `uv run rw tools TOOL`, and correct the arguments.
- When a fix runs but the state stays the same, take a screenshot with `uv run rw call screenshot '{}'` and read the image before you try another fix. Game tooltips show reasons that the JSON leaves out, such as "Construction skill too low".
- Write each lesson that will still hold next week in `notes.md`. Read `notes.md` when you start.

## Commands

| Command | What it does |
| --- | --- |
| `uv run rw state` | Pauses the game if it runs, then prints the state and the ranked problems. |
| `uv run rw call TOOL '{json}'` | Checks the arguments, calls the tool and prints the JSON reply. |
| `uv run rw tools` | Lists every game tool. |
| `uv run rw tools TOOL` | Shows the arguments of one tool. |
| `uv run rw tools --refresh` | Fetches the tool list from the game server again. Run it after the mod updates. |
| `uv run rw wait HOURS` | Lets game time run for up to `HOURS`, pauses, then prints the state. |
