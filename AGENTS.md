# Agent rules for this repo

## Colonist minds

Each colonist has their own AI mind. RimWorld runs the rest of the simulation.

After reading the relevant code, read the [vision](docs/VISION.md) and [architecture](docs/ARCHITECTURE.md). The vision's [plan](docs/VISION.md#plan) lists the milestones in order. Work on the next open milestone unless told otherwise, and tick it in the pull request that finishes it.

Start with these files under `mods/ColonyAgents/Source/`:

- `ColonyAgents.Game/MindsComponent.cs` for wakes, model calls, and applying replies.
- `ColonyAgents.Core/PawnPrompt.cs` and `ColonyAgents.Core/PerceptionText.cs` for the prompt.
- `ColonyAgents.Core/ToolSets.cs` and `ColonyAgents.Core/PawnTools/` for the actions.
- `ColonyAgents.Game/Hands.cs` for turning actions into RimWorld jobs.

## Tests on model-facing text

Model-facing text is this mod's output: the colonist prompt and every action result the model reads. Test it the way you test an API's response body. Assert the facts the model needs, such as the cause a refusal names, a cell, or a count, and let the rest of the wording change freely.

When you change the prompt or a tool description, run `scripts/colonist_eval.py` before and after the change, and put both pass rates in the pull request. The eval sends each situation in `scripts/colonist_situations.py` to the configured model, three times by default, and counts the sensible tool calls. `--models a,b` compares models on the same service.

For everything else, do not write a test that reads CSS, markup, or copy as text.

## Adding a colonist action

1. Put the action record and `<Name>Tool.Definition` in `mods/ColonyAgents/Source/ColonyAgents.Core/PawnTools/`. The definition holds the name, description, parameters, and `Make`. Set `TextHelp` or `ReadLine` when the hotkey needs custom wording or syntax.
2. Register the definition in `ToolSets.Pawn` in `mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs`. The model sees the tools in registry order.
3. Handle an action that starts a job with a case in `Hands.Plan`. Handle any other action with a case in `MindsComponent.Offer` before it calls `Hands.Plan`. Reuse the game handler for the same responsibility when one exists.
4. Add behavior tests for the tool, and a situation in `scripts/colonist_situations.py` where a sensible colonist calls it.

## Verifying a change

Run `mods/ColonyAgents/build.sh` for the build and the full C# and Python suites.

Verify a game-facing change in the live game with `scripts/verify.py <check>`. Run it with no check to list the checks. A check does the following:

1. Runs `build.sh`.
2. Restarts RimWorld, hidden, when the mod DLL is newer than the running game.
3. Plays a scripted scenario through GABS against a local fake model.
4. Writes a verdict to `data/verify/`.

The fake model answers `keep_going`. A check can make it refuse the key, answer slowly, or answer one colonist with a chosen tool. It knows which colonists are waiting for an answer and keeps each colonist's prompts. Checks run RimWorld in dev mode, so they can use debug actions such as Damage Until Down. `verify.py` turns dev mode on, the master volume to 0 and automatic pause to Never in RimWorld's `Prefs.xml`, and leaves all three that way. While a check runs, the mod reads `data/model-override.conf` and never reads `~/.colony-agents.conf`. The check removes the override file and restores the mod settings when it ends.

Work in a loop. Write the change and its check, then run the check. When a step fails, read it, fix the cause, and run the check again until every step passes. Each milestone in the [plan](docs/VISION.md#plan) names its check. Add the check to `CHECKS` in `scripts/verify.py` in the same pull request. Run `smoke` after any change to the minds. Put the verdict's steps in the pull request.

Release runs with the real model use `scripts/run_game.py`. For runs that last several days, record any input from outside the minds, including the runner moving time forward or closing a window.
