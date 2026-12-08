# Colony Agents capabilities

This snapshot describes the source in this repository. Use the [vision](VISION.md) for release goals and the [architecture](ARCHITECTURE.md) for how the pieces fit together.

| Status | Evidence required |
| --- | --- |
| **Implemented** | The stated behavior is wired from its entry point to the game handler. |
| **Partial** | The source implements part of the behavior. The entry names what still needs work. |
| **Missing** | The source has no path for the stated behavior. |
| **Unverified** | The behavior still needs a current live game result. |

## Colonist minds

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Switch | Partial | The mod setting **Let AI minds play the colonists** (`PawnMindsPlay`, off by default) turns every mind on or off. It is one setting for the whole game, not one per save. The settings window still describes the overseer switch, and it says each colonist asks at most once every 10 seconds, which early wakes and longer waits make untrue. [Setting](../mods/ColonyAgents/Source/ColonyAgents.Game/ColonyAgentsSettings.cs#L8) · [Settings window](../mods/ColonyAgents/Source/ColonyAgents.Game/ColonyAgentsMod.cs#L48) |
| Hook into RimWorld | Implemented | A think tree insert at `Humanlike_PreMain`, priority 100, asks the mind for a waiting job. With no waiting job, RimWorld's think tree runs as usual. Drafted colonists and `attack` use an ordered job instead. [Think tree insert](../mods/ColonyAgents/1.7/Defs/ThinkTreeDefs/AgentChoice.xml#L4) · [Job giver](../mods/ColonyAgents/Source/ColonyAgents.Game/JobGiver_AgentChoice.cs#L8) · [Offer](../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L118) |
| Waking and pacing | Implemented | Every 60 ticks, each awake, able colonist outside a lord job can wake. The routine wait after an answer is 10 s, growing to 20 s and 30 s while the mind keeps changing nothing. It must pass in both game time and real time. These events wake a mind early: a colonist dies, goes down, or has a mental break, the colonist's own health falls, a new hostile comes into sight within 12 cells, someone speaks to the colonist, or a thought changes mood by 10 or more. Early wakes are at least 2 s of real time apart. First wakes are spread over 600 ticks. [Tick loop](../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L43) · [Wake reasons](../mods/ColonyAgents/Source/ColonyAgents.Core/PawnWakeReasons.cs#L21) · [Pacing](../mods/ColonyAgents/Source/ColonyAgents.Core/PawnWakePacing.cs#L11) · [Early wakes](../mods/ColonyAgents/Source/ColonyAgents.Game/WakeWatcher.cs#L11) |
| Call budget | Implemented | The colony may make `MostCallsPerDay` (250 by default) times the colonist count calls per in-game day. A call counts when it starts, and the count is saved with the game. Reaching the limit turns the minds off. [Limit](../mods/ColonyAgents/Source/ColonyAgents.Core/CallsPerDay.cs#L23) · [Turn off](../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L215) |
| Requests and failures | Partial | Each mind has at most one request in flight, with a 60 s timeout. Replies are applied on the game thread, and a reply from an earlier loaded game is dropped. Only the first tool call in a reply is used. A failed request tries again after 30 s. HTTP 401 or 403, or a missing model file, turns the minds off in every save. The in-flight table is static. A reply is not checked against a colonist who died, went down, or got a player order while it waited. [Wake](../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L223) · [Apply](../mods/ColonyAgents/Source/ColonyAgents.Game/MindsComponent.cs#L264) · [Model call](../mods/ColonyAgents/Source/ColonyAgents.Game/ModelCall.cs#L12) |
| Perception | Implemented | The prompt names the colonist, their age, cell, and job, and their backstory and traits. It gives health, conditions, and impaired capacities, needs and mood with break thresholds, thoughts, and skills with passions. It lists up to 12 relationships and up to 10 other colonists, each with cell, job, needs, wounds, top work priorities, and plan note. It ends with gear, up to 30 things in sight within 12 cells, and the time and weather. [Colonist reader](../mods/ColonyAgents/Source/ColonyAgents.Game/ColonistReader.cs#L13) · [Perception text](../mods/ColonyAgents/Source/ColonyAgents.Core/PerceptionText.cs#L13) · [Sight](../mods/ColonyAgents/Source/ColonyAgents.Game/SightReader.cs#L13) |
| System prompt | Partial | The colonist speaks in the first person, knows only the prompt, and calls exactly one tool per turn. Two paragraphs still say that the overseer sets the colony's work and explain `tell_overseer`. [System prompt](../mods/ColonyAgents/Source/ColonyAgents.Core/PawnPrompt.cs#L18) |
| Memory and saving | Implemented | Each mind keeps 8 recent decisions with their job endings, 5 thoughts, a plan note of 600 characters, a self-description of 400 characters, and failures for one in-game day. These are saved with the game. Wake times, heard words, and the waiting job are not saved. Minds of dead or departed colonists are never removed. [Saved mind](../mods/ColonyAgents/Source/ColonyAgents.Game/SavedMind.cs#L47) · [Recent decisions](../mods/ColonyAgents/Source/ColonyAgents.Core/RecentDecisions.cs#L9) · [User message](../mods/ColonyAgents/Source/ColonyAgents.Core/PawnPrompt.cs#L31) |
| Speech between colonists | Implemented | `say` reaches a free colonist on the same map within 20 cells. The text is cut to 200 characters and floats over the speaker. The listener keeps 3 heard lines, without repeats, and wakes unless asleep. When the list is full, new speech does not wake the listener. [Say](../mods/ColonyAgents/Source/ColonyAgents.Game/Speech.cs#L12) · [Speech rules](../mods/ColonyAgents/Source/ColonyAgents.Core/Speech.cs#L30) |
| Panel for the player | Missing | Decisions appear only in the log, in `minds.jsonl`, and as floating thought text over the colonist. |

## Colonist actions

The model sees the tools in the order of [`ToolSets.Pawn`](../mods/ColonyAgents/Source/ColonyAgents.Core/ToolSets.cs#L5). Every action that starts a job first passes [`Hands.Plan`](../mods/ColonyAgents/Source/ColonyAgents.Game/Hands.cs#L16), which refuses a colonist who is dead, downed, or in a mental break.

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Needs | Implemented | `eat` uses RimWorld's own food choice. It refuses above 90% food, and it names the reason when no food fits. `rest` lies down in a bed, or on the ground when no bed is free. It refuses above 90% sleep. |
| Danger | Implemented | `flee` runs from hostiles in sight. `take_shelter` walks to a reachable roofed cell. |
| Fights | Implemented | `attack` drafts the colonist, shoots with a loaded ranged weapon or fights in melee, and refuses out of range, without a clear shot, or for a colonist who cannot do violence. `undraft` ends a draft. |
| Gear | Implemented | `equip` and `wear` pick up a weapon or apparel by label, with refusals for reach, claims, fire, capacity, and locked apparel. |
| Talk | Implemented | `say` speaks to one colonist. `tell_overseer` sends a message to the overseer, even when the overseer is off. |
| Keep going | Implemented | `keep_going` leaves the current job running. It is the only tool that offers the `about_me` rider in its schema. |
| Work priorities and schedules | Missing | Minds cannot change work or schedules. The mod sets starting priorities once, as the next section describes. |
| Colony projects | Missing | Minds cannot place blueprints, zones, bills, or research. Handlers for these exist for the overseer. See [shared code](#shared-code-to-keep). |

## What turning the minds on changes

- Every second, the mod unforbids every haulable item on home maps. [Allow everything](../mods/ColonyAgents/Source/ColonyAgents.Game/Allowing.cs#L11)
- Once per game, the mod turns on manual work priorities and self-tend.
- Once per mind, the mod seeds work priorities from passions and sets the hostility response to attack, or to flee for a colonist who cannot do violence. [Seeding](../mods/ColonyAgents/Source/ColonyAgents.Game/WorkSettings.cs#L70)

## Logs and tools

| Capability | Status | Current behavior and next check |
| --- | --- | --- |
| Decision log | Implemented | `~/colony-agents/minds.jsonl` gets one line per decision with the tick, colonist, model, prompt without the system prompt, thinking, action, result, latency, tokens, error, and riders. `state.json` has no mind fields. [Log line](../mods/ColonyAgents/Source/ColonyAgents.Core/MindLogLine.cs#L21) |
| Action hotkey | Implemented | Ctrl+Shift+H runs the first line of `~/colony-agents-action.txt` as an action for the selected colonist. [Hotkey](../mods/ColonyAgents/Source/ColonyAgents.Game/ActionFileHotkey.cs#L24) |
| Game runner | Partial | `run_game.py` takes `--pawn-minds` and `--call-cap` and stops on `call_cap` and `pawn_minds_stopped`. It still presses the overseer's strip during setup and exits when the strip is missing, and its call count includes overseer lines. [Runner setup](../scripts/run_game.py#L449) |
| Model evaluation | Missing | The one-turn evaluation reads only overseer turns. [Eval turns](../scripts/evals/turns.py#L35) |

## Overseer code to remove

The overseer is the earlier design: one model that played the whole colony through player orders. Its code is under `Core/Overseer`, `Game/Overseer`, and `Core/OverseerTools`. It gets no new features. Remove it in this order.

1. Move the pieces the minds use out of `Core/Overseer`: `RequestRules` and `ModelCallResult` from [RequestRules.cs](../mods/ColonyAgents/Source/ColonyAgents.Core/Overseer/RequestRules.cs#L12), and `OwedTurn`, which `MessagesToOverseer` uses in [ColonyMessages.cs](../mods/ColonyAgents/Source/ColonyAgents.Core/ColonyMessages.cs#L21).
2. Remove the links between minds and the overseer: `tell_overseer` and `HearFromColonist`, `HearFromOverseer` and the overseer's `tell`, the two overseer paragraphs in the system prompt, and the overseer line in the settings window.
3. Remove the overseer's reach into shared files: `ToolSets.Overseer`, overseer verbs in `ActionText.TryParse` and the hotkey, `overseerStatus` in `state.json`, and the `Day` and `Goal` writers in `MindLogLine`.
4. Remove the overseer from the scripts: the strip press and `--overseer` in `run_game.py`, the overseer evaluation in `scripts/evals/`, and `Tools/OverseerRequest`.
5. Delete `Core/Overseer`, `Game/Overseer`, the overseer tools, and their tests.

## Shared code to keep

These parts serve the minds or Release 3 colony projects.

- `Hands` helpers, `WorkSettings`, `Allowing`, the readers, and the model pipeline (`ModelCall`, `ChatRequest`, `ModelReplyParser`, `MindsLog`).
- The game handlers for zones, rooms, buildings, designations, and bills, with their rules in Core, such as `RoomRules`, `BuildRules`, and `DoorRules`. [Door rule](../mods/ColonyAgents/Source/ColonyAgents.Core/DoorRules.cs#L11)

When a change adds a capability or verifies one in a live game, update its row and link the evidence. For a live result, record the scenario, save or seed, source revision, model, and what the game confirmed.
