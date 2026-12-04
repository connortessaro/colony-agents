# Agent rules for this repo

## Tests on model-facing text

Model-facing text is this mod's output: the pawn prompt, the overseer prompt, and every action result the model reads. Test it the way you test an API's response body. Assert the facts the model needs, such as the cause a refusal names, a cell, or a count, and let the rest of the wording change freely.

Connor's rule "Write no test that reads CSS, markup or copy as text" covers everything else.

## Adding a tool
- Core: add one file, `mods/ColonyAgents/Source/ColonyAgents.Core/OverseerTools/<Name>Tool.cs` or `PawnTools/<Name>Tool.cs`. It holds the action record and `<Name>Tool.Definition` with the name, description, parameters and `Make`. Set `TextHelp` or `ReadLine` only when the hotkey line needs its own wording or syntax.
- Registry: add one line, `<Name>Tool.Definition,`, to `ToolSets.Overseer` or `ToolSets.Pawn` in `mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs`. The model sees the tools in that order.
- Game: an overseer tool adds one line, `<Action> order => <Handler>.<Method>(...),`, to `OverseerOrders.Order` in `mods/ColonyAgents/Source/ColonyAgents.Game/OverseerOrders.cs`, and puts its handler in a new file. A pawn tool adds a case to `Hands.Plan` or `MindsComponent.Offer`.
- Tests: add the name to `colonyTools` in `mods/ColonyAgents/Tests/ColonyAgents.Core.Tests/OverseerTests.cs`, and put the tool's own tests in a new test file.
