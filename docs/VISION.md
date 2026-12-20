# Colony Agents vision

Every colonist in a RimWorld colony gets an AI mind of their own. A mind sees what its colonist sees, remembers what happened to them, and decides what they do next. RimWorld still runs the simulation: walking, combat, construction, and every job a colonist carries out.

This is what a raid could look like.

```text
Day 14, 9 PM. Two raiders come from the east.

Shad      "Raiders at the east wall. I'm getting behind it."
          takes cover at (104,98)
Stanley   downed by the stockpile, bleeding
Anna      "Stanley is down. I'm bringing him inside."
          carries Stanley to his bed
Anna      "He's in bed. Tending him now."
          tends Stanley
```

No colony-wide planner gives these orders. Each line comes from one colonist's own mind, and each colonist can hear the others talk.

## What you do in the game

- **Turn the minds on.** Set up the model once in the mod settings, then turn on **Let AI minds play the colonists**. Each mind asks the model when something happens to its colonist.
- **Watch.** See what each colonist decided and why. Each colonist's latest decision, its reason, and what they heard will appear in a panel.
- **Play alongside them.** The normal RimWorld controls still work. You can draft a colonist, place blueprints, and change work. The minds react to what you change.
- **Turn them off.** Clear the setting, and the minds stop asking the model. Each colonist goes back to RimWorld's own behavior when their current job ends.

## Decisions

- A mind's reach grows in stages. First come moments: needs, danger, fights, gear, and talk. Then come the colonist's own work priorities and schedule, where RimWorld still picks the jobs. Last come colony projects.
- From Release 3, colonists plan the colony's builds, zones, bills, and research themselves. They agree by talking. The player keeps every normal control and plays alongside them.
- The minds are the only controller. The overseer and its order handlers were removed in `4c071c8`. When a colonist action needs one of those handlers, take it from that commit's parent and reshape it into a colonist tool.

## Releases

| Release | What it proves |
| --- | --- |
| **1. Minds a player can watch** | A fresh save plays 3 in-game days with minds on. There are zero mod errors, every call stays inside the budget, and every decision shows in the panel. |
| **2. Minds choose their work** | The colonists keep the colony fed through the opening 5 days. The player changes no work priorities or schedules. |
| **3. Colonists plan the colony** | From a fresh start, the colonists build shelter, a farm, and a kitchen with no player input. |
| **4. Protect each other** | Saved raid and fire scenarios end with the threat handled, the injured tended, and every colonist back at work. |
| **5. Finish the first winter** | A full seasonal cycle on fixed seeds, with no player input after setup. |

Release 1 is the first version worth showing a player. A player can watch a colonist decide something, read why, and turn the minds off with one switch.

## Plan

Each milestone is one branch and one pull request. A milestone is done when `mods/ColonyAgents/build.sh` passes and its check passes. A check that the game can run is a `scripts/verify.py` check. See [verifying a change](../AGENTS.md#verifying-a-change). The pull request records the check: the scenario or save, the revision, the model, and what the game confirmed. Tick the milestone here in the same pull request.

### Release 1: Minds a player can watch

- [x] **1.1 A stop belongs to the save.** The on switch and the call limit stay mod settings. A full budget, a refused key, or a missing model file stops the minds only in the game that hit it. The reason is saved with that game, shown in the settings window with a resume button, and written to `state.json`, which the runner reads. The settings window describes the 10 to 30 second wait and the early wakes. *Check:* `scripts/verify.py stop-per-save`. A refused key stops one game, the stop survives save and load, and another save still plays.
- [x] **1.2 Stale replies are dropped.** When a reply arrives, drop it if its colonist died, went down, broke mentally, or got a player order while the call was in flight. Log why. Move the in-flight table from a static into the component. *Check:* `scripts/verify.py stale-replies`. While the fake model is slow, it downs one colonist, breaks one, drafts one, kills one, and orders one, and drops each of those replies. A colonist nothing happened to still acts.
- [x] **1.3 Player orders win.** A mind does not replace a job the player ordered until that job ends. The colonist's next prompt says what the player ordered. *Check:* `scripts/verify.py player-orders`. A right-click order runs to its end while the mind waits, and the next prompt names it.
- [x] **1.4 Minds leave with their colonists.** Remove the mind of a colonist who died or left the colony, and do not save it. *Check:* `scripts/verify.py minds-leave`. After a colonist dies, the next save has no mind for them, and the other colonists keep theirs.
- [x] **1.5 The mind panel.** Add a tab on the colonist's inspect pane. It shows the latest decisions with their results, the last thought, the plan note, and what the colonist heard. *Check:* `scripts/verify.py mind-panel`. In a live run, every line in `minds.jsonl` for that colonist appears in the tab.
- [x] **1.6 A colonist eval.** Add a fixed set of written situations, each made of perception text and memory, with the tools a sensible colonist would choose. Examples: a starving colonist with food in reach should eat, and an unarmed colonist with a raider in sight should flee or take shelter. A script sends each situation to the model and reports the pass rate for each model. *Check:* the eval runs against the configured model and prints a pass rate. Later prompt changes report the pass rate before and after.
- [ ] **1.7 Release run.** Run `scripts/run_game.py --pawn-minds on --days 3 --hands-off` on a fresh save. *Check:* the verdict passes, and the game log has zero `[ColonyAgents]` errors. Tag `v0.1`.

### Release 2: Minds choose their work

- [x] **2.1 A colonist sees the colony's needs.** Add the colonist's own work priorities and schedule to the prompt. Add the colony needs a colonist could act on: days of food, beds against colonists, and crops waiting for harvest. *Check:* `scripts/verify.py colony-needs`. A colonist's prompt shows their work priorities as the game holds them, their schedule, days of food, one bed for three colonists, and three ripe rice plants.
- [x] **2.2 `set_work_priority`.** A colonist sets their own priority for one work type. Refusals name the cause, such as a work type the colonist is incapable of. *Check:* `scripts/verify.py set-work-priority`. A colonist puts a work type first and the game holds it; a work type they are incapable of is refused with that cause, and the next prompt shows both.
- [x] **2.3 `set_schedule`.** A colonist sets their own sleep, work, and recreation hours. *Check:* `scripts/verify.py set-schedule`. A colonist turns hours 18 to 21 into recreation and the game holds it; a day left with too little sleep is refused, naming the sleep hours left, and the next prompt shows the schedule the game holds.
- [ ] **2.4 Release run.** Run 5 in-game days on a fresh save with the player hands off: `scripts/run_game.py --pawn-minds on --days 5 --hands-off --goal feed-the-colony`. *Check:* no colonist starves or reaches the urgent hunger threshold for long, and meals stay above zero by day 5. The minds changed priorities or schedules at least once.

### Release 3: Colonists plan the colony

- [x] **3.1 A colonist sees the colony.** Add a short colony section to the prompt: stock, zones, buildings, blueprints, and bills near the colonist, capped so the prompt stays small. *Check:* `scripts/verify.py colony-view`. A colonist's prompt shows the stock, a stockpile and a growing zone with their sizes, a stove where it stands, four wall blueprints, and a meal bill with the meals left, in under 2000 characters.
- [x] **3.2 `place_zone`.** Stockpile and growing zones, with the soil and size rules. *Check:* `scripts/verify.py place-zone`. A colonist makes a stockpile and a growing zone on the fertile soil their prompt names, and the game holds both; the same zone again, a growing zone on a concrete floor, and a zone over 144 cells are refused with their causes, and the next prompt lists the zones.
- [x] **3.3 `build` and `build_room`.** Single buildings and walled rooms with a door. Refuse a wall that would close off a door. *Check:* `scripts/verify.py build`. A colonist places a bed blueprint and a 3x3 room of 15 wall blueprints and a door, and the game holds them; a wall that closes off the room's door and an unknown building are refused with their causes, and the next prompt lists the blueprints.
- [x] **3.4 `add_bill`.** A bill at a bench, refused with the missing bench or ingredient named. *Check:* `scripts/verify.py add-bill`. A colonist adds a meal bill at a stove to keep 10 in stock, then changes it to 20, and the stove holds one bill; a bench the map lacks, a recipe the bench lacks, and a butcher bill with no corpses are refused with their causes, and the next prompt lists the bill.
- [x] **3.5 `start_research`.** The prompt shows the colony's current research project and the cheapest projects that can start. *Check:* `scripts/verify.py start-research`. A colonist starts the first project their prompt lists, and the next prompt shows it as the current project; a project that needs research first and an unknown project are refused with their causes.
- [x] **3.6 Shared projects.** Each prompt lists the projects other colonists placed in the last day, with who placed them, so two colonists do not start the same room. *Check:* `scripts/verify.py shared-projects`. One colonist places a room, and another colonist's next prompt names the room and who placed it, also after save and load; the placer's own prompt and a refused building leave it out.
- [ ] **3.7 Release run.** Run from a fresh start with no player input: `scripts/run_game.py --pawn-minds on --days 10 --hands-off --goal settle-in`. *Check:* by day 10 the colony has a roofed bedroom, a sown growing zone, and a cooking bench with a meal bill.

### Release 4: Protect each other

- [x] **4.1 `rescue` and `tend`.** Carry a downed colonist to a bed, and tend a wounded one.
- [x] **4.2 `take_cover_at` and `retreat_to`.** Move to a named cell during a fight.
- [x] **4.3 `fight_fire`.** Beat out a fire and the fires near it. A fire in sight wakes the colonist's mind, and the prompt lists the burning cells. *Check:* `scripts/verify.py fight-fire`. A colonist woken by three fires in a wood pile beats them all out within 90 seconds, while the same pile left alone spreads to 23 burning cells; a cell with no fire near is refused with that cause.
- [x] **4.4 Saved scenarios.** Make a raid save and a fire save, each with a pass rule that the runner checks. `scripts/scenarios.py raid fire` makes the saves, and `scripts/run_game.py --scenario` plays one: it passes once the threat is gone, nobody has an untended wound, and every colonist is back at work, within 24 in-game hours for a raid and 3 for a fire. *Check:* `scripts/verify.py saved-scenarios`. The fire save fails at its 3-hour limit when nobody fights the fire and passes when the colonists beat it out. On the raid save, the rule counts the raiders, passes once they are dead, and names a drafted colonist and a downed one with untended wounds.
- [ ] **4.5 Release run.** `scripts/scenarios.py raid fire` makes the saves, and `scripts/run_game.py --pawn-minds on --hands-off --scenario raid --save scenario-raid-1` plays each. *Check:* both scenarios pass on 3 seeds.

### Release 5: Finish the first winter

- [x] **5.1 Seasonal needs in the prompt.** Add the coming season, the days until winter, fuel, and warm clothing for each colonist. *Check:* `scripts/verify.py seasonal-needs`. In a fresh colony with a campfire, the prompt names the season after the current one, the days until winter and how cold the year gets, counts the wood against the 10 a day the campfire burns, and gives the colonist's comfortable temperatures in their gear and how cold each other colonist stays comfortable.
- [x] **5.2 Heat and clothing actions.** Place heaters and set tailoring bills. *Check:* `scripts/verify.py heat-and-clothing`. In a fresh colony with all research done, `place_heater` refuses a wooden hut open to the sky. Once the hut has a roof, a colonist teleported into it reads that they stand indoors in a room of 9 cells and how warm it is there, and how many colonists are dressed for the coldest part of the year. `place_heater` then puts a campfire that burns 10 wood a day by the hut's south wall, facing a way its cooking spot fits, while no powered conduit runs near, and an electric heater once one does. A parka bill kept at 3 counts the parkas colonists wear, in the game and in the save.
- [ ] **5.3 Release run.** `scripts/scenarios.py start` saves 3 fresh starts, and `scripts/run_game.py --pawn-minds on --days 60 --hands-off --goal survive-the-year --save scenario-start-1` plays each. *Check:* a full year on 3 fixed seeds with no player input after setup, and no colonist dies of cold or hunger.

[Architecture](ARCHITECTURE.md)
