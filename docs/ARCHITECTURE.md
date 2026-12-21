# Colony Agents architecture

A raid shows how the pieces work together. A raider walks into Shad's sight. Shad's mind sees a new hostile within 12 cells and wakes early. It writes Shad's prompt from what Shad perceives and remembers, and it sends the prompt to the model on a background thread. The model calls `take_shelter`. Back on the game thread, the mind turns the call into a RimWorld job and gives it to Shad's think tree ahead of normal work. RimWorld walks Shad to a roofed cell. Shad's next prompt shows how that job ended.

Anna's mind wakes on its own when Stanley goes down. No part of the mod tells Anna what Shad is doing. Anna sees it in her own prompt, and Shad can tell her with `say`.

## Who does what

| Part | Responsibility |
| --- | --- |
| **Mind** | One per colonist. A mind holds its wake times, its request in flight, its memory, and the job waiting to start. |
| **Wake rules** | Decide when a mind asks the model. Something changed for the colonist, or the routine wait ran out. A pacing limit in game time and in real time keeps a fast or paused game from flooding the model. |
| **Perception** | Write the prompt from what this colonist could know: what they are doing, marked idle when they wander idly and on fire when they burn, body, needs, mood, skills, gear and the temperatures it keeps them comfortable in, whether they stand outdoors or in a room and how warm it is there, what is in sight (burning cells first, on one line), other colonists, how cold each stays comfortable and whether one who needs tending lies in a bed, their own work priorities and schedule, the colony's needs (fires burning in the home area or within 2 cells of a colony building, nearest first, with how many cells burned when the colonist last looked, days of food, beds against colonists and how many stand in a roofed bedroom, ripe crops, wood against what the colony burns a day, colonists dressed for the coldest part of the year, and the campfires and stoves with their meal bills and who has Cooking work), the coming season with the days until winter and how cold the year gets, the colony nearest them first (stock, zones, the nearest fertile soil, buildings, blueprints and bills, each capped), the colony's research (the current project and the cheapest projects that can start), what they heard, and their memory. |
| **Actions** | Turn the model's tool call into a RimWorld job. The job enters the colonist's think tree at `Humanlike_PreMain`, ahead of normal work. When RimWorld has the colonist answer a hostile on its own, through the colonist's hostility response or by fighting back against a melee attacker, the mind gives the job as an order instead, as a player would, so the colonist can flee or take a weapon mid-fight. `keep_going` leaves the colonist with RimWorld's own choice. `set_work_priority`, `set_schedule`, `place_zone`, `add_bill` and `start_research` change the colonist's work settings, their timetable, the map's zones, a bench's bills, or the colony's research project at once, and start no job. `build`, `build_room` and `place_heater` place blueprints at once; colonists with Construction work build them. A `build` on a cell that cannot take the building names the nearest cell within 8 that can. A `build_room` whose walls land on furniture names a bigger room of at most 12 by 12 that takes the furniture and its work spots inside, in a material the colony has enough of. `place_heater` refuses a cell outdoors or in a room open to the sky, and places an electric heater when the colony has electricity, a powered conduit within 6 cells, a builder with the skill for it and the heater's materials on the map, otherwise a campfire facing the first way its cooking spot fits. A standing `add_bill` for clothes counts the clothes colonists wear. An `add_bill` at a bench colonists have not built yet names its blueprint and cell. `rescue` and `tend` start the carry or tend job on the named colonist; the colonist acting is always the carrier or the doctor. `rescue`, `tend` and `say` find a colonist by name or by the label the prompt shows, title and all, and `attack` also finds a hostile by the title after its name. A label copied from the prompt with its cell and distance still finds the thing. A rescue or tend of a colonist someone carries names the carrier, and a hostile carrier comes with the advice to attack it; the carrier asked again to rescue the colonist they carry keeps carrying. `take_cover_at` and `retreat_to` draft the colonist and walk them to a cell: behind cover near the named cell that faces the nearest hostile, or the named cell itself. `fight_fire` starts the game's own extinguish-fires-nearby job at a burning cell, which beats out that fire and the fires near it, nearest first. A call that repeats the running job, the same kind of job on the same target, leaves that job running. |
| **Speech** | `say` puts words into another colonist's heard list. Heard words wake the listener and appear in their next prompt. |
| **Shared projects** | When a mind places a zone, a building, a room, a bill or a research project, the colony's project list records who placed it. Each prompt lists the projects other colonists placed in the last day, newest first and capped, so two colonists do not start the same room. The list is saved with the game. |
| **Memory** | Keep each mind's recent decisions, thoughts, failures, plan note, self-description, and the player's orders, and save them with the game. A mind leaves with its colonist: when the colonist dies or leaves the colony, the mind is removed and is not saved. A colonist away in a caravan or a transporter keeps their mind. |
| **Model calls and budget** | Send one request per mind at a time, apply replies on the game thread, and cap calls per colonist per in-game day. |
| **RimWorld** | Run pathfinding, combat, construction, work, and the rest of the simulation. |

## Many minds share one game

Cost grows with the colony. Each mind can ask the model every 10 to 30 seconds, measured in both game time and real time, and earlier when something happens to its colonist or a fire near the colony's buildings starts or goes out. The call budget is a number of calls per colonist per in-game day. First wakes are spread across 600 ticks so that the minds do not all call at once.

The minds share no planner. They coordinate the way people do. Each prompt lists the other colonists with their jobs and plan notes, and colonists can talk to each other. A colony decision that needs agreement, such as who builds the freezer, should come from that talk.

Two minds can want the same thing. RimWorld reservations stop two colonists from taking the same target. The mind that loses sees a refusal or a failed job in its next prompt.

The game thread is the only writer. Model requests run on background threads, and replies wait in a queue until the next frame applies them. A reply can be stale by the time it arrives. A reply that belongs to an earlier loaded game is never applied, because the in-flight table and the reply queue belong to that game. A reply that arrives after the minds were turned off gives no order. A reply is also dropped when its colonist died, left the colony, went down, broke mentally, was drafted or undrafted, or got a player order while the model was answering. The decision log records the reason.

## The player and the minds

The player keeps every normal RimWorld control. A direct player order wins over a mind's choice. While a colonist carries out a player order, or has one waiting in their job queue, their mind does not ask the model and refuses any action that would change the job. The next prompt lists the order and how it ended. RimWorld marks jobs the mind orders for a drafted colonist, or for one RimWorld has answering a hostile, the same way as player orders, so each mind remembers the job it ordered last and does not count it as the player's. Turning the minds off stops new choices. A job that a mind started runs to its end. Work priorities and other settings that the mod changed stay as they are.

The Mind tab on a colonist's inspect pane shows the player what the mind is doing: whether it waits, asks the model, or follows a player order. It also shows the last thought, the plan note, what the colonist heard, and the last 100 decisions with their results and how their jobs ended. The decisions are saved with the game.

The on switch and the call limit are mod settings, the player's choice for every game. When the mod has to stop the minds, it stops them only in the game that hit the problem: a full call budget, a refused API key, or a missing model file. The reason is saved with that game, shown in the settings window and the Mind tab with a button to resume, and written to `state.json`.

While the minds play, the mod keeps two RimWorld windows from pausing the game. A finished research project arrives as a letter instead of a dialog. A letter with a deadline, such as a wanderer asking to join, stays in the stack and expires unanswered. Without the minds, RimWorld opens that letter on its last tick and pauses until the player answers. The mod makes both changes with the Harmony patches in `NoWaitingForThePlayer.cs`.

## A decision has two results

When a mind chooses `eat`, RimWorld first accepts or refuses the job. Later the job ends: finished, interrupted, or failed. The first result tells the mind whether its choice was possible. The second tells it what happened. The colonist's next prompt lists both under their last decisions.

- Refusals name a cause the model can act on, such as "no food the colonist can reach".
- A job that is still running when the game saves is reported as "not known" after the load.
- A mind that repeats the same refused action sees the count in "What did not work lately".

## Growing what a mind decides

The vision adds decisions in stages: moments first, then work priorities and schedules, then colony projects. Each stage adds tools to the colonist tool set. No stage adds a second controller.

Colony projects add colonist actions for zones, rooms, buildings, bills, and research. Each action keeps its rules in Core, where they can be tested without the game, such as a rule that refuses a wall that would close off a door. A colonist who places a project tells the others with `say`, so two colonists do not start the same room. An earlier overseer design had handlers for these orders. They were removed in the commit that removed the overseer, and git history has them.

Deterministic code computes the facts: food runway, reachability, doors, and job outcomes. The model chooses what the colonist does with those facts.

## How we verify the minds

Use Core tests for rule boundaries and for the facts in model-facing text. Use saved scenarios in the live game for action outcomes. Use the game runner for runs that last several days.

`scripts/scenarios.py` makes the saved raid and fire scenarios, each from a fresh debug colony, so each save has its own map. `scripts/run_game.py --scenario` plays one with the minds on. The run passes once no hostile threatens the colony, no fire burns, and every starting colonist is on the map with no untended wound, not downed, not drafted, and not in a mental state. A raid gets 24 in-game hours and a fire gets 3. The rule reads `state.json`, where the mod writes the colony's active threats, burning cells, and each colonist's condition every 250 ticks.

A run of whole days ends with the verdict of its `--goal`. The default, `stay-alive-and-fed`, passes when every starting colonist lives and the colony holds at least 6 usable meals. `feed-the-colony` passes when nobody dies, nobody stays urgently hungry or starving for more than 3 in-game hours, the colony holds a usable meal, and a mind changed a work priority or a schedule. `settle-in` passes when the colony has a roofed bedroom, a crop sown in a growing zone, and a meal bill at a cooking bench. `survive-the-year` passes when no colonist dies of the cold or of hunger. The goals read each colonist's hunger, the roofed bedrooms, the meal bills, and each dead colonist with the cause of death from `state.json`. `scripts/scenarios.py start` saves fresh starts for long runs.

During setup the runner accepts the faction and settlement names RimWorld suggests. RimWorld would otherwise open its naming dialog on day 4 and pause a hands-off run. The mod keeps the research and deadline windows shut, as described under The player and the minds.

Pin the scenario, seed, game version, model, and mod settings when you compare changes. Record calls per colonist per day, tokens, latency, refusals, and every input from outside the minds, including the runner moving time forward or closing a window.

[Product vision and release plan](VISION.md)
