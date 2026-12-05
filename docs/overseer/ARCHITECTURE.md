# Overseer architecture

A crop failure shows how the pieces should work together. RimWorld reports that the harvest will be late. The scheduler moves food ahead of routine work. The model inspects reachable food and chooses among harvesting, hunting, cooking, and buying. The game applies the chosen player order. The overseer checks whether the colony actually gained usable food and updates the objective.

## Who does what

| Part | Responsibility |
| --- | --- |
| **Player interface** | Expose Play, Observe, and Take control. Show current priority, objective progress, recent decisions, and game locations. |
| **Overseer controller** | Own the mode, active save, model budget, and request lifecycle. Confirm authority again before applying an order. The controller shares transport code where useful and has its own enabled and failure states. |
| **Colony view** | Keep a compact snapshot of current facts and changes. Provide focused reads for rooms, terrain, routes, resources, pawns, workstations, threats, and projects. Track which map and game tick an observation comes from. |
| **Agent loop** | Use one planning model to choose priorities, inspect what matters, issue player orders, and reconsider when a result changes the decision. Limit follow-up calls by time, budget, and game deadlines. |
| **Game actions** | Resolve the map and target, validate against current RimWorld rules, and apply orders on the game thread. Use stable game IDs where a label could refer to more than one target. |
| **Objectives and memory** | Save the objective, relevant orders, blockers, deadlines, and confirmed progress. Use the existing goal list, order outcomes, and day log as the starting point. |
| **Scheduler** | Choose when to act using game events, their deadlines, objective progress, and a routine timer. Track escalation and carry unresolved decisions through a failed request. |
| **RimWorld** | Execute normal colonist work, pathfinding, combat mechanics, construction, and simulation. |

Start Releases 1 and 2 with one controller, the smallest colony view that can explain a food shortage, and one complete decision loop. Later releases add observations and player actions to the same controller. Each gameplay area can have its own rules and tools for reading and writing game state.

## An order has two results

In the freezer example, RimWorld first accepts a cooler blueprint. Later, the cooler is built, powered, and keeping the room cold. The first result tells the overseer whether it issued a valid order. The second tells it whether the objective is complete.

- Return immediate results to the model when another decision depends on them. Keep the tool-call ID so the result matches the right request.
- Track work that takes game time with a target and observable completion condition. Record a blocker when the game can explain it.
- Before retrying or resuming after load, read the target again. If the desired result is already true, mark the order complete.
- Recheck replies against the current save, authority, map, and relevant facts. After takeover, reload, or an urgent change, discard replies that have lost their authority or usefulness.

## Decide when to think and when to wait

Keep a routine turn as a fallback. Wake earlier for a decision with a deadline, a threat that worsens, or a project that becomes blocked or ready to continue. One active planner is enough for the initial design. The controller can supersede a routine request and protect game time while it handles an urgent decision.

Distinguish a player pause, an overseer pause, and a window that pauses the simulation. Only resume pauses the overseer owns or resolve dialogs the mod knows how to handle. Keep one active writer on the game thread. Run inference off that thread, and measure snapshot and order execution costs separately.

Use deterministic calculations for food runway, reachability, resource commitments, deadlines, and verification. Let the model choose strategies using those facts. Add a new algorithm or a second model when a repeatable gameplay case shows what the current approach cannot solve.

## How we verify the loop

Use core tests for rule boundaries, saved in-game scenarios for action outcomes, and an observer-only runner for campaign results. The runner can prepare the starting save. After handoff, count every gameplay intervention as a failure of autonomy. Keep the existing one-turn model evaluation for comparing decisions on the same input.

Pin the scenario, seed, difficulty, game version, model settings, and speed policy when comparing changes. Record survival, progression, recovery time, duplicate orders, stalled time, and completed objectives. Report input tokens and inference time alongside cost per successful campaign. First-winter and later milestones are proposed targets in the vision.

[Product vision and release gates](VISION.md) · [Current capabilities and source references](CAPABILITIES.md)
