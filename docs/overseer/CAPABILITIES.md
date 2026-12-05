# Overseer capabilities

This snapshot describes source at `ceb19b0`. Use the [vision](VISION.md) for release goals and the [architecture](ARCHITECTURE.md) for how the next pieces fit together.

| Status | Evidence required |
| --- | --- |
| **Implemented** | The stated behavior is wired from its entry point to the mod or game handler. |
| **Partial** | The source implements part of the behavior. The entry names what is available and what still needs work. |
| **Missing** | The current overseer has no path for the stated behavior. |
| **Unverified** | The required behavior still needs a current live game result. |

## Player controls and autonomy

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Independent overseer and Play, Observe, Take control | Partial | The overseer has its own switch, `OverseerPlays`, and pawn AI has its own, `PawnMindsPlay`. A failure on one side turns off only that side's switch. Clearing **Let the overseer play the colony** stops new overseer turns. The overseer also refuses the orders in a reply that arrives after that. Observe and a one-click Take control in the game view are missing. Live run `overseer-only-1` played 1 day of `starting-save-3` at `ceb19b0` with `glm-5.3-flash`, the overseer on and pawn AI off. Pawn AI made 0 model calls and the overseer made 5. Verify that the overseer writes nothing after takeover. [Overseer switch](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L67) · [Overseer shutdown](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L171) · [Pawn shutdown](../../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L214) |
| Status panel, objectives, and activity | Partial | Saved goals, order outcomes, and a day log exist. The planned player panel and map links still need implementation. [Memory and progress](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponentMemory.cs#L27) · [Saved memory](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponentMemory.cs#L136) |
| Game time and blocking dialogs | Partial | The overseer can answer eligible choice letters, including during a recognized paused window. General pause ownership, resume, speed, and other blocking dialogs need support. [Paused turns](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L41) · [Choice letters](../../mods/ColonyAgents/Source/ColonyAgents.Game/ChoiceLetters.cs#L24) |
| Stand-alone opening, winter, and full campaign | Unverified | The existing game runner advances time and dismisses windows. An observer-only campaign must establish stand-alone results. [Runner](../../scripts/run_game.py#L409) |

## Game awareness and decision loop

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Colony snapshot | Partial | Each turn sees a text summary of the selected home map, colonists, stock, jobs, power, traps, weather, and other local facts. Food demand includes prisoners and animals that eat stored food. Reachable food and harvest timing still need better estimates. [Snapshot](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L110) · [Food reading](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L276) |
| On-demand inspection | Missing | The overseer has no read-only query for a map rectangle, room, resource path, or project. The external map reader can inform the first in-game inspection tool. [Overseer tools](../../mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs#L20) · [External map reader](../../scripts/game.py#L479) |
| Routine turns and emergency scheduling | Partial | Timed turns, early wakes, and a faster fight interval exist. The real-time gate and in-flight request still limit urgent turns. Escalation, stale-request rejection within a save, and objective deadlines need tests in game. [Tick and wake handling](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L59) · [Turn rules](../../mods/ColonyAgents/Source/ColonyAgents.Core/Overseer/OverseerTurn.cs#L5) |
| Tool validation and feedback | Partial | Calls are parsed, validated, and applied in order. The model sees results in later snapshots. A bounded follow-up with tool-call IDs and immediate results is planned. [Apply](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L179) · [Reply parser](../../mods/ColonyAgents/Source/ColonyAgents.Core/ModelReplyParser.cs#L71) |
| Objectives and outcome verification | Partial | Goals, day history, and tracked orders are saved. Blueprint, bill, stockpile, and research progress readers can explain some blockers. Dependencies, shared commitments, and completion checks for objectives such as a working freezer need expansion. [Save and restore](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponentMemory.cs#L136) · [Progress readers](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OrderProgressReader.cs#L27) |

## Player orders

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Work, schedules, apparel, and restrictions | Implemented | Can assign work and timetable hours, change clothing policies, and manage allowed areas. Verify these player actions in overseer-only mode with vanilla pawn jobs. [Order dispatch](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L35) |
| Construction, power, and room climate | Partial | Builds and cancels plans, places rooms, floors, and fixtures, and routes conduits. General site inspection, temperature controls, and working-room verification need coverage. [Construction orders](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L20) · [Temperature readings](../../mods/ColonyAgents/Source/ColonyAgents.Game/RoomTemperatures.cs#L13) |
| Food, supplies, and production | Partial | Can make a starter rice farm, add growing and stockpile zones, mark harvest or hunt targets, and set production bills. Crop choices and broader production and hauling controls are open. [Farming](../../mods/ColonyAgents/Source/ColonyAgents.Game/Farming.cs#L21) · [Production orders](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L28) |
| Defense, care, and prisoners | Partial | Can draft, move, stand down, rescue, tend, mark prison beds, capture, and set prisoner interactions. Verify reachability, retreat, care completion, and the return to work under time pressure. [Defense and care orders](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L49) · [Prisoner orders](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L36) |
| Animal management | Partial | Can inspect animals, tame, slaughter, release, and build pens. Verify feed and pen management as the population changes. [Animal orders](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerOrders.cs#L40) |
| Research | Partial | Can select projects and read progress, prerequisites, and some locks. Verify a sustained research objective with a missing prerequisite and competing work. [Researching](../../mods/ColonyAgents/Source/ColonyAgents.Game/Researching.cs#L11) |
| Local and orbital trade | Implemented | Can buy and sell supported goods with visiting and orbital traders. Verify stock and silver changes in a live scenario. [Trading](../../mods/ColonyAgents/Source/ColonyAgents.Game/Trading.cs#L20) |
| World map and endgame | Missing | The current overseer reads one home map and has no dedicated actions for quests, diplomacy, outbound caravans, or an ending. [Home-map selection](../../mods/ColonyAgents/Source/ColonyAgents.Game/Overseer/OverseerComponent.cs#L110) · [Full tool registry](../../mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs#L20) |

When a release changes a row, update the status and link the evidence. For a live result, record the scenario, save or seed, source revision, model, and what the game confirmed. Unit tests and accepted orders establish narrower claims than a completed campaign.
