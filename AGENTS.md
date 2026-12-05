# Agent rules for this repo

## Overseer work

The overseer acts as the player. RimWorld runs ordinary colonist behavior.

After reading the relevant code, read the [vision](docs/overseer/VISION.md), [architecture](docs/overseer/ARCHITECTURE.md), and [capabilities](docs/overseer/CAPABILITIES.md). Update the capabilities file when a change adds a capability or verifies it in a live game.

Start with [Core/Overseer](mods/ColonyAgents/Source/ColonyAgents.Core/Overseer) for the prompt, turn rules, and goals. Open [Game/Overseer](mods/ColonyAgents/Source/ColonyAgents.Game/Overseer) for the controller, saved memory, and order dispatch.

## Tests on model-facing text

Model-facing text is this mod's output: the pawn prompt, the overseer prompt, and every action result the model reads. Test it the way you test an API's response body. Assert the facts the model needs, such as the cause a refusal names, a cell, or a count, and let the rest of the wording change freely.

Connor's rule "Write no test that reads CSS, markup or copy as text" covers everything else.

## Adding a tool

1. Put the action record and `<Name>Tool.Definition` in the matching `OverseerTools` or `PawnTools` folder under `mods/ColonyAgents/Source/ColonyAgents.Core/`. The definition holds the name, description, parameters, and `Make`. Set `TextHelp` or `ReadLine` when the hotkey needs custom wording or syntax.
2. Register the definition in `ToolSets.Overseer` or `ToolSets.Pawn` in `mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs`. The model sees the tools in registry order.
3. Route an overseer action through `OverseerOrders.Order`. Reuse the game handler for the same responsibility when one exists. Route a pawn action through `Hands.Plan` or `MindsComponent.Offer`.
4. Add behavior tests for the tool. For an overseer tool, also add its name to `colonyTools` in `mods/ColonyAgents/Tests/ColonyAgents.Core.Tests/Overseer/OverseerTests.cs`.

## Verifying a change

Run `mods/ColonyAgents/build.sh` for the build and the full C# and Python suites. For game-facing changes, report what happened in a live scenario when possible. Describe what the game confirmed. For autonomy runs, record any outside input, including the runner advancing time or dismissing a window.
