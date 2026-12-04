# Naked Brutality autonomous run plan

## What changes

Today the mod gives each colonist a mind that can do seven personal things: go to a cell, haul, eat, rest, flee, hunt, and keep going. It sees only what is within 12 cells. Vanilla pawn AI fills every gap between the model's answers. That is not enough for Naked Brutality.

The scenario starts one colonist, naked, with no possessions, arriving by drop pod. The game data defines it as `NakedBrutality` in `Data/Core/Defs/Scenarios/Scenarios_Classic.xml`, line 385. Nothing exists to work on until someone marks trees, plants and animals, places buildings, and queues crafting. The mod has no way to do any of that yet.

This plan gives the colonist-agent what a player has. It gets the same knowledge of the colony and the whole map, and the same orders: mark work, place buildings and zones, queue crafting, and set work priorities. Vanilla work AI does the labor once the work is marked. There is no second mind. The colonist-agent plans for itself and keeps a short plan note that survives a save. A run driver plays a game from a fresh save with no human input, saves every in-game day, and scores it.

The goal is the colony alive on in-game day 15 with no human input. Destroying other settlements needs the world map, caravans and a real combat model. It is out of scope here.

The benchmark start changed from one Naked Brutality colonist to the vanilla Crashlanded start with three colonists (`starting-save-3`, see Unproven). The text below was written for one colonist. Where it says "the colonist", read "each colonist" and let the three-colonist decisions in the next section win.

## Decisions already made

- Combat Extended stays in the mod list.
- The colonist knows the whole home map, as a player does.
- Success is at least one colonist alive on day 15. The scorecard records every colonist, and all three alive is the stretch goal. The pass rule and the cap below were the recommendation Connor accepted with "sure".
- The model call cap is a setting, default 250 per colonist per in-game day. The colony limit is that number times the colonists on the map, in the mod (`CallsPerDay.MostForColony`) and in the run driver. Cost is not a concern.
- No Overseer. One colonist-agent per colonist does everything.
- The earlier rule "a drafted colonist obeys the Overseer" cannot hold without an Overseer. Unit U9 replaces it: a drafted colonist stays its own agent and gets combat verbs.
- The longer goal is a pawn with five properties. It is sentient (vanilla mood and thoughts reach the prompt, and the colonist says how it feels), sapient (the model call reasons), self-aware (it keeps its own account of who it is), autonomous (it acts with no human input), and split between deliberate and instinctive (the model call decides, the vanilla think tree reacts). "Sentient" means believable feeling. Prompts and docs never claim consciousness. Unit U11 builds this.
- No limit on `say`. Asked whether to cap how often one colonist's words wake another, Connor answered "no i dont want to ristrict my pawns" and gave the goal as "model society, indivduality, consciousness". Colonists may talk back and forth. Baseline B measures how much `say` raises call volume: in `baseline-b-1` the model did not use `say`, so it raised nothing. The 250-call cap per colonist per day stays the only limit. The goal is a model: prompts and docs still never claim a colonist is conscious.
- Survival on day 15 stays the regression gate for every U11 step. The prompt never mentions day 15. The colonist wants to stay alive because it is hungry, hurt or afraid.

## Landing order and dependencies

Each unit lands as one commit with its own evidence. A unit is done only when its unit, live and perf boxes are all checked.

1. **U1** Truthful results and vanilla-style eating. Branches from trunk.
2. **U2** Live drill of hunt, flee and haul. Waits for U1.
3. **U3** Run driver, scorecard and baseline runs. Branches from trunk and touches only `scripts/` and the settings code, so it can run beside U1.
4. **U4** The colonist's knowledge of the colony and the map. Branches from trunk and adds new files, plus one new section in `PerceptionText.cs`, so it can run beside U1 and U3.
5. **U5** Mark work. Waits for U1 and U4.
6. **U6** Build and zone verbs. Waits for U5.
7. **U7** Bills and work priorities. Waits for U6, because both edit the same tool files.
8. **U8** Memory and the plan note, saved in the game file. Waits for U5.
9. **U9** Threat response and drafted play. Waits for U2 and U5.
10. **U10** Survival runs and tuning. Waits for U3, U5, U6, U7, U8 and U9.
11. **U11** A persistent pawn: journal and reflection. Waits for U10, because each step runs as a new arm against the best U10 arm.
12. **U12** Fixes from the two code reviews. Three units: M (memory, voice, self) and P (perception) run side by side on separate files, then V (speech, verbs, waking) after M. All three land before U10's arms, so the arms test the fixed mind.
13. **U13** Allow a forbidden item. Branches from trunk and depends on nothing.

The units that change what the model may do to the map or in a fight wait for Connor's review before they merge. They are **U5, U6, U7 and U9**. U11, U12 unit V and U13 also wait for Connor's review.

## Numbers this plan rests on

- Measured: a colonist prompt is 1,086 to 1,523 input tokens, and an answer takes 1.5 to 3 seconds.
- Measured: Normal speed runs 60 game ticks per real second. One in-game day is 60,000 ticks, so 1,000 real seconds, about 16.7 minutes.
- Measured: one colonist asks the model about every 10 real seconds, which is 6 calls a minute, before the backoff for repeated "keep going" answers.
- Estimate: knowledge of the colony and the map adds about 2,500 tokens to each prompt, so a prompt reaches about 4,000. With about 100 calls in the awake part of an in-game day, that is about 400,000 input tokens a day before backoff savings. U4 replaces this with a measurement.
- Finding: the current limit of 400 calls per game launch ends a one-colonist run after about 67 minutes, which is 4 in-game days. U3 replaces it.
- Measured, baseline A run `baseline-a-3h` on the first `starting-save-3`: every colonist was at food 0 by the end of day 1, and 3, 3, 2, 1, 1 colonists were alive on days 1 to 5. Cause: the starting items near the landing spot carried the forbidden mark, and vanilla AI never eats a forbidden item. Evidence: a starving colonist only wandered, a hand-ordered "Consume" ate and un-forbade one stack, and the other two colonists then ate from it. The old save is kept as `starting-save-3-forbidden-items`. `starting-save-3` now has all 17 item cells allowed, saved at tick 293. The mod has no verb to allow an item, so an agent could not have fixed this either.
- Measured, baseline B, `baseline-b-1` (switch on, every tool, Superfast, 5 days): 3, 3, 3, 3, 3 colonists alive on days 1 to 5, the same as vanilla. Lowest food: 44, 18, 14, 93, 21. Lowest mood: 71, 68, 70, 64, 72, better than vanilla's 63, 60, 54, 51, 56. 122 model calls in 5 days, 8.1 per colonist per day, because a call waits 10 real seconds and a Superfast day lasts about 167 real seconds. By the same pacing, Normal speed would give a colonist about 60 calls a day. That number is an estimate. 35 of the 122 calls were refused. Five refusals were the same order, to haul a dead hare, because no stockpile takes a corpse and the refusal text does not say so. The model did not use `say` once. Prompts were 5,163 to 5,992 tokens, median 5,768.
- Measured, the U10 arms (2026-12-04, 5 in-game days each, Superfast, one run per arm): every arm kept all three colonists alive. With the prompt cuts, all tools gave prompts of 4,105 to 4,892 tokens, median 4,712. Tools filtered by what can work now gave 3,390 to 4,871, median 4,157, and 36% of its calls were refused against 32% with all tools. The personal arm gave a median of 2,937 and 9% refusals.
- Measured, baseline A, `baseline-a-3j` on the fixed save (agents off, Superfast, 5 days): 3, 3, 3, 3, 3 colonists alive on days 1 to 5. Lowest food each day: 45, 95, 12, 16, 22. Lowest mood: 63, 60, 54, 51, 56. This is the vanilla floor that the agent arms must match or beat. A vanilla dialog that names the colony pauses the game and came back 42 times when only closed, so the driver now presses its OK button and closes any other pausing window.

## U1. Truthful results and vanilla-style eating

- [ ] Depends on: nothing.
- [ ] Files: `MindsComponent.cs`, `Mind.cs`, `Hands.cs`, new `Core/JobEnding.cs`, `Prompts.cs`, tests in `Tests/ColonyAgents.Core.Tests/`.
- [ ] Change. Today "Done" means the job started. After this unit, the next prompt also says how the last job ended: still running, finished, failed, or interrupted, with the reason. Eating calls the game's own food search, `JobGiver_GetFood`, with the hunger limit lifted, so the colonist eats like vanilla does: a corpse only when malnourished, a paste dispenser hopper filled first, a chair chosen. The queue and in-flight list become static, so loading a save does not double the calls. Colonists on a lord duty are not woken. These are items 4, 6, 7 and 8 of the Opus review. The exact API for a job's end condition is read from the decompiled `JobDriver` first, since I have not confirmed it.
- [ ] Result you see: after a `goto` arrives, the next log line says the last action succeeded. `eat` at 30 percent food, with a meal and a corpse nearby, picks the meal.
- [x] Unit: Core tests for the ending text and for the prompt line. 84 tests pass, 0 warnings.
- [x] Live: `day7-23-starving-night` has no food the game can reach, so `eat` there is refused with "there is no food you can reach", which is correct. On `day7-48-break-watch` (food 63) `eat` started "consuming simple meal". The ending line was read with an `eat` instead of a `goto`: the next prompts said "Outcome: still running", then "Outcome: finished". A refusal shows its reason in the next prompt. Two loads of `day7-45-tended` each made 2 calls in 30 seconds for the one colonist, 720 ticks apart, so none doubled. The written limit of one call in 30 seconds conflicts with the 10-second wake floor in the Perf line, so the real pass test is: no call within 600 ticks of another, and none repeated across loads. That test passes.
- [x] Perf: calls per colonist per real minute stay at or below 6. Measured over three 3-minute windows: 1, 1 and 1.7 calls per minute. Not measured over 5 minutes.

## U2. Live drill of hunt, flee and haul

- [ ] Depends on: U1.
- [ ] Files: none planned. `Hands.cs` if a drill fails.
- [ ] Change: run the three actions that have never run in a live game, and fix what breaks. The Opus review found two hunt bugs, a missing hunt designation and a wrong faction filter. Both are fixed in the working tree and untested live.
- [ ] Result you see: a transcript of each action returning Done, the right job running, and an ending line.
- [x] Unit: none new.
- [x] Live (run through the Ctrl+Shift+H path, so Done and the job name are read, the ending line is not): `haul` on `starting-save` with a new stockpile and 30 spawned steel: Done, job "hauling steel x30 to Stockpile zone 1" at once, steel ended in the stockpile. The first try was refused for the wrong reason: `PawnCanAutomaticallyHaul` rejects any loose item that has no haul designation and is not always-haulable, so `Hands.cs` now checks hauling-ever, forbidden and reserve/reach itself. `hunt` with no weapon is refused with the reason. With a short bow and no arrows it returns Done, then the job ends within seconds with no shot (Combat Extended needs ammo). With 40 arrows in inventory: Done, job "hunting hare", held for 16 seconds, hare 1 cell away at the end. The hunt tool text now says it needs ammo. `flee` on `d7-flee` with a pirate 9 cells away: Done, "fleeing to (99,147) from 1 hostile(s)", job "fleeing" at once. At 16 cells it is refused as not in sight, which is correct. Not read: the ending line for these three through a model-chosen action. Baseline B reads it.
- [ ] Perf: none.

## U3. Run driver, scorecard and baseline runs

- [ ] Depends on: nothing.
- [ ] Files: new `scripts/run_game.py` and `scripts/test_run_game.py`, `ColonyAgentsSettings.cs`, `ColonyAgentsMod.cs`, `MindsComponent.cs`.
- [ ] Change. A script loads `starting-save-3` (it was `starting-save`), sets the switch on or off through the bridge, and plays the game at a chosen speed in chunks of at most 25 seconds. At the end of each in-game day it appends one line to `~/colony-agents/runs/<id>/days.jsonl` and saves `run-<id>-day-<n>`. The line holds the day, whether the colonist is alive, food stock, mood, health, stocked items, buildings, model calls, tokens and errors. The run stops when every colonist has died, the day limit passes, or the call cap trips. The line also holds `livingColonists`. It never reloads a save on its own. The fixed 400-call limit becomes a setting, "Most model calls per in-game day", default 250.
- [ ] Result you see: a `days.jsonl` file and one save per day.
- [x] Unit: pytest for the scorecard line from a recorded status reply, and for each stop condition. 76 pass, pyright 0 errors.
- [x] Live: two baseline runs of 5 in-game days each from `starting-save-3`. Baseline A has the switch off, so vanilla AI plays alone. Baseline B has the switch on with every tool. Record days survived and the scorecard for each. Baseline A is done (switch off, `starting-save`, Superfast when fed, `--id baseline-a`): the vanilla colonist had food 0 from day 1, mood 49, 28 and 0 on days 1 to 3, and died on day 4 at tick 202,547. Scorecard in `~/colony-agents/runs/baseline-a/days.jsonl`. Baseline B is done (`baseline-b-1`, switch on, Superfast): 3, 3, 3, 3, 3 colonists alive on days 1 to 5. Lowest food each day: 44, 18, 14, 93, 21. Lowest mood: 71, 68, 70, 64, 72. The scorecard's `foodStock` reads from `state.json`: 38, 31, 23, 13, 8. The colony built a campfire, three sleeping spots and one wall. Two driver bugs found and fixed on the way: reading the colonist before the load finished, and the `pauseIfNeeded` load flag, which leaves the game at tick 17 with no colonist. A third fix is `636cc65`. After a fresh game start, the bridge blocks calls behind a startup error until someone acknowledges it. `./game` could not read the id from the bridge's plain text, so every call failed. It now acknowledges the item and retries. Checked live on 2026-12-04 at 06:42.
- [x] Perf: calls and tokens per in-game day from baseline B. Fail if calls per day pass the cap. Result: 30, 22, 21, 24 and 25 model calls on days 1 to 5, 122 in all. That is 8.1 calls per colonist per day against the cap of 250, and about 47,600 prompt and completion tokens per colonist per day. Errors: 0.

## U4. The colonist's knowledge of the colony and the map

- [ ] Depends on: nothing.
- [ ] Files: new `Core/ColonyFacts.cs`, `Core/ColonyText.cs`, `Game/ColonyReader.cs`, `Core/PerceptionText.cs`, `Core/ColonistFacts.cs`, tests.
- [ ] Change: a new section in the colonist's Perception, headed "What you know about the colony and the map". It holds the date, hour, season, temperature and weather. It lists stock counts by item, the nearest 10 trees, harvestable wild plants, wild animals with cells and distance (flagged predator or manhunter), buildings, blueprints, designations, zones, bills with progress, and open alerts. Each list is capped by count and distance. The existing sections, which cover the body, needs, mood and what is in sight, stay as they are.
- [ ] Result you see: one prompt in `minds.jsonl` with the new section, matching what the game shows.
- [x] Unit: golden-text tests built from hand-made facts, and a test that each list respects its cap. 26 new tests, 110 pass in all.
- [x] Live: on `day7-48-break-watch`, checked against the bridge: nearest animal (ostrich, 105 to 106 cells, sleeping, `./game animals`), campfire, butcher spots (3), embrasures (3), crafting spots (2), sleeping spot, sandbags, the carried simple meal, and the stockpile zone. All match. The stock list leaves out items a colonist carries; the prompt lists those under what the colonist carries.
- [x] Perf: prompt tokens per call. `starting-save` 1,622 to 1,692. `day7-48-break-watch` 2,171. Both under 4,000. The unit's worst-case text is 7,213 characters, not measured in tokens.

## U5. Mark work

- [ ] Depends on: U1 and U4.
- [ ] Files: new `Game/Designations.cs`, `Core/ColonistAction.cs`, `Core/ActionText.cs`, `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Game/Hands.cs`, `Core/Prompts.cs`.
- [ ] Change: one new verb, `designate`. It marks a tree to chop, a plant to harvest, an animal to hunt, or a rock to mine at a cell, and refuses with the reason when the cell holds no such thing. Vanilla work AI then does the work, if the colonist's work priorities allow it.
- [ ] Result you see: marked trees and plants on the map, and the colonist working them through vanilla AI.
- [x] Unit: tool mapping tests, refusal text tests, and a test that every tool name has a mapping. 10 new tests, 120 pass, 0 warnings. The files also include new `Core/MarkRules.cs` and `Game/MindsComponent.cs` (`Offer` sends `designate` to `Designations.Mark`, and a marking does not get a "still running" outcome). `Prompts.cs` is unchanged. The new tool is 111 tokens as compact JSON (o200k count), over the 60 aimed for: the JSON for three parameters alone is 66.
- [x] Live: on `starting-save`, designations appear and the colonist works them within 5 in-game hours. Fail if no designation appears in 10 model calls. Result: on `starting-save` with the switch on, the model's second call was `designate chop` on a saguaro cactus and returned Done. Vanilla harvested it (job started at tick 9,640) and hauled wood x9 to the stockpile by tick 13,248, inside 5 game hours. The model also set `work PlantCutting 1` first. A chopped stump was accepted as a chop target (the game's text says it yields very little wood); not fixed.
- [x] Perf: tokens per call stay at or below the U4 limit. Result: prompts were 2,476 to 2,614 tokens with all 17 tools, under the 4,000 limit.
- [ ] Review gate: this is the first unit where the model changes the map.

## U6. Build and zone verbs

- [ ] Depends on: U5.
- [ ] Files: `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, new `Game/Building.cs`, tests.
- [ ] Change: verbs that place a campfire, crafting spot, sleeping spot, wall, door, stockpile zone, or growing zone at a cell. Each verb checks the cell, the materials and the colonist's skill, and refuses with the reason. The old agent's notes record two such refusals, "Construction skill too low" and a blueprint holding 0 of 5 materials.
- [ ] Result you see: within one in-game day a campfire, a sleeping spot and a stockpile zone exist.
- [ ] Unit: tests for each refusal text.
- [x] Live: place each building type on `starting-save` and wait. Each one completes, or the refusal names the reason. Result on `starting-save`: sleeping spot, crafting spot and butcher spot placed at once; wall (5 wood) and door (25 wood) blueprints built within about 2 game hours; campfire (20 wood) built within about 1.5 game hours; stockpile zone made and hauled into; growing zone refused with "soil too poor to grow in: 25" on the desert map; campfire refused with "needs 20 wood and the map has 0 wood you can use".
- [ ] Perf: none.
- [ ] Review gate: yes.

## U7. Bills and work priorities

- [ ] Depends on: U6.
- [ ] Files: `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, new `Game/Bills.cs`, new `Game/WorkSettings.cs`, `Core/ColonyText.cs`.
- [ ] Change. A `bill` verb queues a recipe at a bench: cook a simple meal, butcher, make a bow, make arrows, make tribal wear. The colony section lists the recipes each bench offers, and a bad name returns that list. A `work` verb sets a work type to priority 1 through 4. At game start the mod turns on manual work priorities and self-tend in code. The old agent had to click for both.
- [ ] Result you see: a simple meal in stock, then a bow.
- [ ] Unit: recipe name matching tests.
- [x] Live: with raw food and a fire, a cook bill yields at least one simple meal within 2 in-game hours. Result: `bill cook simple meal at campfire` was refused with "needs raw food, and the map has none you can use", then with 20 spawned raw berries returned Done; the colonist cooked and ate a simple meal in under 1 game hour (food 22 to 82). The start-of-game settings ran once: "turned on manual work priorities and self-tend for Snorton". The model used `bill` and `work` on its own.
- [ ] Perf: none.
- [ ] Review gate: yes.

## U8. Memory and the plan note

- [ ] Depends on: U5.
- [ ] Files: `MindsComponent.cs`, `Mind.cs`, `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Core/Prompts.cs`.
- [ ] Change. A new `note` verb rewrites the colonist's own plan text, up to 600 characters, which comes back in every prompt. The last 5 decisions and the plan note are written into the save with `ExposeData` and return on load. Timers and streaks reset.
- [ ] Result you see: after a load, the first prompt carries the plan note and the earlier decisions.
- [x] Unit: a test of the text the note and the decision list build, and of the 600-character limit. 10 new tests, 130 pass, 0 warnings. The files also include new `Core/PlanNote.cs`, new `Game/SavedMind.cs`, `Core/RecentDecisions.cs`, `Core/JobEnding.cs`, `Core/ColonistAction.cs` and `Core/ActionText.cs`. A decision still running at save time loads with the outcome "not known, the game was saved and loaded while it ran", because vanilla saves the job but not the mod's watch on its end. The `note` tool is 61 tokens as compact JSON (o200k count). The note costs 4 tokens of heading plus its text, about 175 tokens at 600 characters, and nothing while it is empty.
- [x] Live: write a note, save, load, read the first prompt in the log. Result: wrote a note with the hotkey, saved, loaded; the first prompt carried the note and the 5 earlier decisions.
- [x] Perf: save file size grows by under 50 KB. Result: a 590-character note, 5 decisions and 60 seconds of play added 4.5 KB to the save (8,585,639 to 8,590,119 bytes).

## U9. Threat response and drafted play

- [ ] Depends on: U2 and U5.
- [ ] Files: `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Game/Hands.cs`, `Game/MindsComponent.cs`, `Core/Prompts.cs`.
- [ ] Change. New verbs `draft`, `undraft`, `attack <label>` and `take_shelter`. Without an Overseer, a drafted colonist stays its own agent. Two guards come out: `Hands` no longer refuses a drafted colonist, and the wake loop no longer skips one. One design fact changes how drafted play works. The vanilla tree checks drafted orders above our hook, at `Humanlike.xml` line 92, so our think node never runs for a drafted pawn. A drafted colonist therefore gets its jobs as ordered jobs, the route the mod used before the think node, and an undrafted colonist keeps the think node. The saves show raids on a lone colonist, including animals, and the old notes record melee fights with an emu and a donkey downing the colonist.
- [ ] Result you see: the colonist survives a raid, or the log explains each decision that led to its downing.
- [x] Unit: tool mapping tests, text parsing tests, and tests of the draft refusals and the melee-or-shoot choice from plain facts. 8 new tests, 128 pass, 0 warnings. The files also include new `Core/FightRules.cs` and `Game/Drafting.cs`, plus `Core/ActionText.cs`, `Core/ColonistAction.cs`, `Core/ColonistFacts.cs`, `Core/PerceptionText.cs` (a "You are drafted." line) and `Game/ColonistReader.cs`. `Prompts.cs` is unchanged. `attack` drafts the colonist first, because the game takes attack orders only from a drafted pawn. The game lets a colonist incapable of violence be drafted, so `draft` does not refuse one; `attack` does. The four new tools are 216 tokens as compact JSON (o200k count).
- [ ] Live: replay a save with a raid letter pending, such as `day7-43-raid-watch`, three times. Partly done: `draft`, `attack` (ordered job "melee attacking hare"), `take_shelter` (refused: no roofed room) and the wake of a drafted colonist all work live. The three raid-save replays are not run. Finding: an unarmed colonist that attacked a hare was downed by it.
- [ ] Perf: none.
- [ ] Review gate: yes.

## U10. Survival runs and tuning

- [ ] Depends on: U3, U5, U6, U7, U8 and U9.
- [ ] Files: whatever a failure points at, one fix per commit, each with a failing test first.
- [ ] Change: no new features. Run four arms for 5 in-game days each from `starting-save-3`: vanilla alone, personal actions only, the full colonist-agent, and the full colonist-agent with tools filtered by what can work now (each tool text also says what it needs and what it unlocks, for example `hunt` needs a bow in hands and arrows in inventory). Run the best arm for 15 days. If it dies, find the first wrong decision in `minds.jsonl`, write a failing test or a drill for it, and fix it.
- [x] Fix 1, `35969ca`: a refused haul names its real cause. In `baseline-b-1`, five of 35 refusals were the same order, to haul a dead hare. No stockpile takes a corpse, and the old text did not say so. The refusal now says one of three things: the item already lies in a stockpile, no stockpile takes it, or every stockpile that takes it is full. 3 new tests, 316 pass.
- [x] Arms, 5 in-game days each from `starting-save-3` at Superfast, run on 2026-12-04 with the driver's `--tools` option. There is one run per arm, so the table shows what happened in each run. It does not rank the arms.

| Arm | Run | Colonists alive, days 1 to 5 | Lowest food | Lowest mood | Calls | Prompt tokens, median | Refused calls |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Vanilla alone | `baseline-a-3j` | 3, 3, 3, 3, 3 | 45, 95, 12, 16, 22 | 63, 60, 54, 51, 56 | 0 | none | none |
| Personal actions only | `arm2-personal-1` | 3, 3, 3, 3, 3 | 23, 29, 19, 16, 18 | 63, 56, 56, 41, 51 | 97 | 2,937 | 9% |
| Full agent, all tools | `baseline-b-2` | 3, 3, 3, 3, 3 | 31, 18, 79, 22, 18 | 71, 68, 72, 42, 55 | 110 | 4,712 | 32% |
| Full agent, tools filtered by what can work now | `arm4-filtered-1` | 3, 3, 3, 3, 3 | 32, 22, 17, 43, 96 | 68, 65, 74, 59, 65 | 112 | 4,157 | 36% |

  The personal arm built nothing and stored nothing. Both full arms built a campfire, three sleeping spots and a butcher spot. The filtered arm also built a door and twelve walls. It used 460,000 prompt tokens, and all tools used 513,000. The filtered arm made no call to a tool it was not offered. In `baseline-b-2` the model used `allow` once and `say` once. Its low mood on day 4 came from a mental break after a hunt: Shad fled, cowered, then ate at 6% food.
- [x] Fix 2, `316751f`: the sight list ends the line of an item that lies in a stockpile with ", in storage". In `baseline-b-2`, ten refused calls hauled items that already lay in storage, and the list showed them like items on the ground. 3 new tests, 364 pass. Checked in `gate15-filtered-1`: no call hauled an item already in storage.
- [x] Fix 3, `ba6dd78`: an `eat` refusal names its cause. The checks run in this order: no food on the map you can reach, all of it forbidden, only unbutchered corpses, only raw food while the colonist is above the level where the game lets a human eat raw food, and otherwise the old text. That level is 12%, because the game accepts raw food only when the colonist is urgently hungry. The game also skips forbidden food and counts corpses only with severe malnutrition. 11 new tests.
- [x] Fix 4, `d46ef09`: a sight line ends with ", forbidden", and a forbidden thing never shares a line with an allowed one. Live on `starting-save-3-forbidden-items`: the lines carry the mark, and the model then called `allow Packaged survival meal` by itself, which returned Done. 3 new tests.
- [x] Fix 5, `1644c2e`: `designate hunt` searches 10 cells around the cell instead of 2, and its refusal says that animals move. `hunt` drops a kind in parentheses from a copied label, and when nothing is in sight it says how far the nearest wild animal is. Live on the day-6 save of `gate15-filtered-1`: "no wild Hare is in sight: the nearest is 42 cells away. Use designate hunt with its cell". Measured on that run's log: in about half of its 26 stale-cell refusals the animal was later within 10 cells of the copied cell, so this fix removes about half of them. 22 new tests.
- [x] Fix 6, `b7e7997`: a thought with no label no longer breaks the mind tick. In `gate15-filtered-2`, from day 14 on, `MindReader.Thoughts` threw a `NullReferenceException`, and `Player.log` holds more than 350 of them. It called `.ToString()` on a `Thought.LabelCap` that was null, and the throw stopped the mind tick for every colonist. The label now falls back to the thought definition's label, then to its name. 4 new tests, 407 pass. Which thought had no label is not known. Live on `run-gate15-filtered-2-day-14` with the rebuilt DLL: 4,130 ticks at Superfast produced no `NullReferenceException`, and 13 model calls were logged. The old build threw from day 14 to the end of the run. That makes the fix likely but does not prove it, because the save may no longer hold the thought.
- [x] Fix 7: a bill refused for a missing ingredient says why the map's stock is unusable. In `gate15-filtered-2`, `bill butcher` was refused 6 times with "needs corpses, and the map has none you can use" while the stock list showed animal corpses. Live on `run-gate15-filtered-2-day-6`: the three corpses on the map were forbidden. `allow Cougar corpse` and `allow Guinea pig corpse` cleared the mark, and the same bill then returned "Done: queued butcher creature". The model never saw the mark, because the stock list covers the whole map and shows no marks. The refusal now reads, for example, "butcher creature needs corpses (the map has 3, but all 3 are forbidden; use allow with their names)". It also counts stock in unexplored ground. A cook refusal on day 8 and four on days 1 and 2 were correct, because no raw food existed then. 5 new tests, 411 pass. Live: the text above came from the rebuilt game on that save. The unexplored-ground case is unit tested only, because the dev tools that spawn items were off.
- [ ] Result you see: a `days.jsonl` for each arm, and a short report of what killed or saved the colonist.
- [x] Unit: one test per fix. Fixes 1 to 7 have 51 tests, and 411 pass in all.
- [ ] Live: pass is at least one colonist alive on day 15 with at least 3 meals in stock, a shelter, and clothing. All three alive is the stretch goal. Result, first try (`gate15-filtered-1`, tools filtered by what can work now, 15 days, Superfast, 2026-12-04): one colonist is alive on day 15, and he is a newcomer who joined on day 13. Anna was downed with 37 wounds on day 4 and died on day 5. Shad starved between days 10 and 11, and Stanley between days 12 and 13. Meals in stock read 0 on day 15. So the run meets the letter of the gate and fails its other parts. Fix 2 worked in this run: no call hauled an item already in storage, against ten in `baseline-b-2`.
  The colony ran out of packaged meals on day 4 and never made food. The first wrong decisions all come from refusals that hid their cause or came from stale cells:
  - 26 refusals of `designate hunt`, "there is no wild animal within 2 cells". The cells came from the prompt, and at Superfast an animal moves far during one call.
  - 10 refusals of `eat` with "there is no food you can reach" while raw food or meals stood in the stockpile. The game skips raw food above 30%, skips forbidden food, and counts corpses only with severe malnutrition.
  - 8 refusals of `hunt` with "no wild X is in sight". The label was copied from a prompt line as "Rat (animal) at (110,123)", or the animal was out of sight.
  - 6 calls of `allow` on things the model guessed were forbidden. The sight list does not show the mark.
  Second try (`gate15-filtered-2`, same settings, fixes 1 to 5 loaded, 2026-12-04, scorecard in `~/colony-agents/runs/gate15-filtered-2/days.jsonl`): one colonist is alive on day 15, and he is Seba, a newcomer. Stanley is gone on day 7. His last calls say he was resting from bruises after a hostile merchant came, and his cause of death is not confirmed. Shad stood at food 0 on days 12 and 13 and is gone on day 14. Anna is gone on day 15. Her last call was a refused `flee`, "you are down and cannot act". Meals in stock read 0 on day 8 and stayed at 4 or fewer afterward, so the run meets the letter of the gate and fails the meals part again. The colonists placed `bill butcher` and `bill cook` through day 15. 6 butcher bills were refused for lack of a corpse and 4 cook bills for lack of raw food.
  The fixes worked on their own targets. 77 of 317 calls were refused (24%, against 32%). Refusals of `designate hunt` fell from 26 to 3, and refusals of `hunt` from 8 to 2. The most common refusal is now `eat` with "the only food you can reach is unbutchered corpses" (13), then `flee` while already fleeing (11). The outcome matches the first try: one colonist alive, no meals in stock.
- [ ] Perf: model calls per in-game day under the cap, and the token total per day recorded for the quota check. Result, `gate15-filtered-1`: 287 calls in 15 days, at most 66 on day 4 for three colonists, under the cap of 250 for each. 1,210,218 prompt tokens and 47,443 completion tokens for the run. Prompts were 3,263 to 4,841 tokens, median 4,254. 32% of the calls were refused. Second try, `gate15-filtered-2`: 314 calls in 15 days, at most 48 on day 6, under the cap. 1,376,213 prompt tokens and 47,729 completion tokens for the run. 24% of the calls were refused.

## U11. A persistent pawn: voice, journal, intention, reflection and wants

- [ ] Depends on: U10.
- [ ] Files: `Core/Prompts.cs`, `Core/PerceptionText.cs`, `Core/PlanNote.cs`, `Core/RecentDecisions.cs`, `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Game/Mind.cs`, `Game/SavedMind.cs`, `Game/MindsComponent.cs`, `Game/ColonistReader.cs`, and new `Core/Journal.cs` and `Core/Intention.cs`.
- [ ] Change. Five steps. Each is one commit and one new arm, run for 5 in-game days from `starting-save`. A step ships only if survival is not worse than the arm before it and calls and tokens stay under the cap.
  1. Voice. Moved to U12. The system prompt speaks to the colonist in the first person. Code writes an identity paragraph from the backstory and traits. Each call carries a required first-person `thought`. The last 3 thoughts return in the next prompt. About 150 tokens per call. Evidence for the need: of 41 thoughts logged in a 65-call sample, none starts with a first-person word.
  2. Journal. A saved list of events. A new event comes from a vanilla memory thought the colonist gains (its importance is the size of the mood offset), a wound, or a job that finished or failed, found by comparing facts between wakes. No Harmony patch. The prompt shows the last 8 events and the 3 most important. About 200 tokens per call.
  3. Intention. Dropped in the U12 review; the `plan` rider replaces it. `note` becomes a plan with a reason and a drop condition. The model must keep the plan or drop it with a reason. Three refusals in a row, a failed job, or a need crossing a threshold forces that choice. About 100 tokens per call.
  4. Reflection. Once per in-game day, when the colonist sleeps, one extra call reads the day's journal. It writes at most 5 lessons, each with its day and the evidence, and may rewrite the identity paragraph. It may use a larger model. One extra call per day. Before building it, feed the log of a dead run to one reflection call by hand and read the lessons.
  5. Wants. Dropped in the U12 review; the identity text and `plan` cover it. When food is above 50% and nothing threatens, the prompt asks what the colonist wants, so it can set goals of its own. About 80 tokens, only while safe.
- [ ] Not built, on purpose: embeddings or a vector store, a second emotion model, a GOAP planner, ACT-R activation scores, numeric values, and models of other pawns (revisit with two or more colonists).
- [ ] Result you see: a `days.jsonl` for each arm. After a load, the first prompt carries the identity paragraph, the intention, the journal and the lessons.
- [ ] Unit: tests of journal selection and order, the intention rules, the lesson cap, the text limits, and the save and load round trip.
- [ ] Live: for each step, a 5-day run. Plus the continuity probe (save and load mid-day, then read the first call) and a replay of a raid save.
- [ ] Perf: tokens per call and calls per in-game day under the cap. Save size growth.
- [ ] Review gate: yes.

How U11 is judged. Every figure comes from `minds.jsonl` and the scorecards unless it says otherwise.

- Survival, the gate: alive on day 15, and not worse than the previous arm.
- Continuity: after a mid-day save and load, the first call keeps the intention, in 100% of loads. Report the share of thoughts written in the first person.
- Autonomy: the share of calls that start something (`designate`, `build`, `zone`, `bill`, `note`) and do not answer hunger or a threat. Zero human input.
- Memory: the repeat-refusal rate, meaning the same refused action again within the next 10 calls. A seeded event two in-game days old still shows in what the colonist does.
- Adaptability: the calls between a raid or a food loss and the first correct response. At most 2 calls to recover from a refusal.
- Believability: Connor reads 20 sampled thoughts per arm, without knowing the arm. Reported, not a gate.
- Cost: tokens per in-game day, under the cap.

## U12. Fixes from the two code reviews

- [ ] Source: two independent reviews of `81f457a` against the goals above. Every count is theirs and was not rerun. Out of scope: call volume (the 10 real-second wake floor and the cap). The system prompt line "Staying alive and fed comes first" stays as the survival control, and U10 tests an arm without it.
- [ ] It takes over U11 step 1 (voice and identity). It drops U11 steps 3 and 5: the `plan` rider below replaces the intention step, and the identity text plus `plan` cover the wants step.
- [ ] Unit M, memory, voice and self. Files: `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Core/ToolCall.cs`, `Core/Prompts.cs`, `Core/RecentDecisions.cs`, `Core/PlanNote.cs`, `Core/ActionText.cs`, `Core/MindLogLine.cs`, `Game/Mind.cs`, `Game/SavedMind.cs`, `Game/MindsComponent.cs`, and new `Core/FailureMemory.cs` and `Core/IdentityText.cs`.
  1. Every tool takes a required `thought` (one first-person sentence), an optional `plan` (at most 600 characters) and an optional `about_me` (at most 400 characters). The `note` tool is removed and `plan` replaces it. All three are cleaned with `SafeText`, saved with the game, and written in full to `minds.jsonl`.
  2. The prompt order is: about you, your plan note, your last 5 thoughts, what did not work lately, your last decisions.
  3. The first `about_me` is written by code from the vanilla backstory description and the trait descriptions. After that the model owns it.
  4. A refused action is remembered for one in-game day with its count and reason, for example "eat x9: there is no food you can reach", saved with the game. Consecutive identical decisions collapse ("keep_going x3"). `keep_going` no longer takes a slot in the decision window, and the window grows from 5 to 8.
  5. The system prompt is rewritten in the first person.
  6. The thought shows as text over the pawn.
- [ ] Unit M tests: every tool schema requires `thought`; `note` is gone and `plan` writes the plan note; the riders are cleaned and capped; the failure memory counts, expires after a day, and survives a save and load; consecutive identical decisions collapse; `keep_going` takes no slot; the prompt section order; the identity seed text.
- [ ] Unit P, perception. Files: `Game/ColonistReader.cs`, `Game/BodyReader.cs`, `Game/MindReader.cs`, `Game/SightReader.cs`, `Game/ColonyReader.cs`, `Core/ColonyText.cs`, `Core/PerceptionText.cs`, `Core/ColonyFacts.cs`, and new `Core/OtherColonists.cs` and `Core/ColonyState.cs`.
  1. An "Other colonists" block: name, cell, current job, mood, food, health summary, drafted or downed, the 3 highest work priorities, and the first 120 characters of their plan note.
  2. A colonist in sight shows its job and visible wounds.
  3. A relative who is not on the map reads "not in the colony". An opinion shows its top reason.
  4. The mood line shows the vanilla mental break thresholds.
  5. Identical wounds group ("Bite (hare teeth) x15").
  6. Stone chunks leave the sight list and the stock list.
  7. A state file `~/colony-agents/state.json`, written every in-game hour whatever the switch says: tick, meals, medicine, silver, wood and steel counts. The run driver reads `foodStock` from it.
- [ ] Unit P tests: the other-colonists text and its caps, the grouped wounds, the chunk filter, the thresholds line, the relative text, and the state file text.
- [ ] Unit V, speech, verbs and waking. Waits for M. Files: `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Core/ColonistAction.cs`, `Core/ActionText.cs`, `Core/Prompts.cs`, `Game/Mind.cs`, `Game/MindsComponent.cs`, `Game/Hands.cs`, `Game/WorkSettings.cs`, and new `Core/Speech.cs`, `Core/WakeReasons.cs`, `Game/Speech.cs`, `Game/WakeWatcher.cs`.
  1. `say <to> <text>`: the text is capped at 200 characters and refused if the hearer is not a free colonist on the same map within 20 cells. It lands in the hearer's next prompt as "Heard from <name>: ..." (at most 3, oldest dropped), shows as text over the speaker, and wakes the hearer early.
  2. `equip <label>` for a weapon and `wear <label>` for apparel, each refused with a reason when the item is missing, unreachable or not allowed.
  3. Early wake: a health drop, a new hostile in sight, a colonist downed, a mental state, a heard word, or a mood thought of 10 or more either way wakes that colonist ahead of the pacing floor, but never while a call is in flight and never twice within 2 real seconds.
  4. Work priorities are seeded once per colonist from passions (major passion 1, minor passion 2, the rest unchanged), saved as a flag.
  5. Colonists on every map wake, not only the current map.
- [ ] Unit V tests: the speech rules and caps, the early wake reasons and the rate limit, the equip and wear refusal text, and the priority seed rule.
- [x] Live, for all three units, after baseline A ends: load `starting-save-3` with the new DLL and check that the first prompt of each colonist carries the new sections; `say` between two colonists reaches the hearer's next prompt; `equip` and `wear` start the job; the thought shows over a pawn; after a save and load the failure memory and `about_me` are intact. Result on `starting-save-3` with the DLL built on 2026-12-04 at 05:50: every check passed. The first prompt of Anna, Shad and Stanley holds `Other colonists:`, `About me:` seeded from the backstory and traits, and `I have not decided anything yet.` Later prompts hold `My plan note:`, `My last thoughts, oldest first:`, `My last decisions, oldest first:` and, after a refusal, `What did not work lately:`. Every logged call has a `thought`, and 12 of the first 14 have a `plan`. Stanley rewrote his `about_me` in his own words. `say`: a hand-triggered line from Anna reached Shad's next prompt as `Heard from Anna: ...`, and Shad woke 60 ticks after his last call. Shad answered with his own `say`, which reached Anna's next prompt. The text floats over the speaker. `equip`: `equip Lee-Enfield` returned Done, and the next prompt showed `Outcome: finished`. `wear`: refused with "you already wear the synthread T-shirt (normal)". With a parka spawned in dev mode, `wear parka` returned "Done: going to put on the cloth parka (normal) at (120,110)", the parka left the ground, and Anna's next prompt listed "wearing Cloth parka (normal 99%)". Dev mode was switched off again. Save and load: saved at tick 5736 and loaded. Each colonist's first prompt after the load kept the same `About me`, plan note, thoughts, failure lines and decisions. Work priorities are seeded from passions: Stanley has Art 1 for a major passion, and Hunting 2 and Construction 2 for minor passions. A cropped screenshot after Anna's call shows her thought as text above her head. `state.json` was written at tick 5000 with meals 47, medicine 33, silver 800, wood 35 and steel 0.
- [ ] Perf: prompt tokens per call. The three-colonist prompt stays under 4,000 tokens. Report the number. Result: 5,163 to 5,873 tokens per call, median 5,602, over 76 calls as the model provider counts them. By o200k count, the 19 tool definitions were 2,562 tokens, and the three riders `thought`, `plan` and `about_me`, repeated on every tool, were 1,178 of those. The colonist text was a median of 2,324: colony and map 770, in sight 625, other colonists 171, last decisions 161, last thoughts 98, relationships 82, about me 82. The system prompt was 163. Connor then approved the cuts with "yes to all". The riders lost their descriptions, the system prompt names them once, `about_me` moved to `keep_going`, things in sight with one label and count share a line, and six tool texts were tightened. Result with the cuts, measured live at the start of day 1: 4,109 to 4,498 tokens, median 4,322, over 9 calls. By o200k count, the tool definitions are now 1,720 with 20 tools, the riders 288 and the system prompt 240. The target is still missed, and a prompt grows during a run as its memory fills: in `baseline-b-1` the first calls were about 5,180 and the run's median 5,768.

## U13. Allow a forbidden item

- [x] Depends on: nothing. Connor approved the verb on 2026-12-04 with "yes to all".
- [x] Files: new `Game/Allowing.cs`, new `Core/AllowRules.cs`, `Core/ColonistAction.cs`, `Core/ActionText.cs`, `Core/ActionTools.cs`, `Core/ToolCallAction.cs`, `Game/Hands.cs`, `Game/MindsComponent.cs`.
- [x] Change. One new verb, `allow <label>`. It removes the forbidden mark from every item with that label on the colonist's map, and it starts no job. It refuses with the reason when no item has the label, or when none of them is forbidden.
- [x] Result you see: the red X leaves every item with that label.
- [x] Unit: parse and format, the tool mapping with and without a label, and the three texts. 5 new tests, 313 pass, 0 warnings.
- [x] Live: on `starting-save-3-forbidden-items`, `allow Unicorn` was refused with "no item named Unicorn on the map". `allow Packaged survival meal` returned "Done: allowed Packaged survival meal x10, so anyone may take it". The same call again was refused with "the Packaged survival meal on the map is not forbidden". `allow Steel` returned Done, and within 25 real seconds all three colonists hauled steel.
- [x] Perf: the `allow` tool costs 87 tokens by o200k count on every call.
- [ ] Review gate: yes. It changes what the model may do to the map, so it stays on `naked-brutality` until Connor reviews it.

## What stays unproven

- Whether the vanilla work AI feeds and houses a naked colonist from designations the model places. The old agent did it with hand-placed designations and many more tools.
- Whether `glm-5.3-flash` plans well enough from a 4,000-token prompt. The model name sits in `~/.colony-agents.conf`, so U10 can compare models.
- The real prompt size, the cost per in-game day, and the quota of the Coding Plan.
- How a job reports its end condition. U1 settles it from the decompiled code.
- Hunt, flee and haul in a live game. U2 settles it.
- Combat Extended: ammo, magazines and the weapon moving into the pack on save load, all recorded in the old notes. The hunt action handles none of them. U2 and U10 will show how much this hurts.
- The bridge has no tool to start a new game. `starting-save` is one fixed Naked Brutality colonist in a desert. It is replaced as the benchmark by `starting-save-3`: vanilla Crashlanded, three colonists (Anna, Shad, Stanley), temperate forest, Cassandra Classic, Community builder, Reload anytime, 12th of Aprimay 5500 at tick 265, saved paused. It was made through the UI: the bridge reads the new-game pages but not the world-map page, so the tile was chosen with `select_world_tile` (tile 7000) and Next was sent with `press_accept`. Every number recorded before this save (baseline A died day 4, 128 logged calls) was one colonist in a desert and does not carry over.
- Raid frequency and strength against one colonist.
- Everything about attacking other settlements.
- Whether the model can write a useful lesson. Median completion is 36 tokens and the logged thoughts are terse.
- Whether lessons help or harm. One bad run could teach a false rule that persists. Each lesson carries its day and evidence, and reflection may rewrite it.
- Whether U11 can be measured at all. A 5-day run takes about 83 real minutes and survival is a yes or no, so three runs cannot show a small effect. U11 leans on save replays of one in-game day (about 17 real minutes) and on reading the first wrong decision.
