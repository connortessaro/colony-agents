# Colony notes — Erourlia Nation

## End goal (Connor's order)
Eliminate ALL other settlements on the planet. War footing from day one.

## Goal ladder (smaller goals, in order)
1. Turn difficulty up (done in-menu, note the level in Lessons)
2. Winter survival, Dec 8 → Mar 15 5501: all 4 colonists (Preston, Shepard, Smith, Tayz) alive, ≥3 days food always, Preston+Smith healed
3. Food stockpile 20+ meals before spring
4. Recruit: refugee quest → 5+ colonists
5. Defenses: chokepoint, spike traps, walls; everyone armed
6. Research toward long-range tools; keep science running every project
7. Form a war caravan, destroy the nearest hostile settlement
8. Repeat 7 until no settlements remain (verify in World view)

## State at goal start (Dec 1 save, game date Dec 8 5501, winter, 1°C)
- 4 colonists. Preston (Shaman) wounded, needs tend, lying in bed. Smith (Computer) injured, intense pain -15, sleeping. Shepard (Hunter). Tayz (Grunt).
- Alerts: no medicine in storage, low food (10 full bars ≈ 2 days), Preston needs treatment, Smith tattered apparel, no research project.
- Letters mention: manhunter pack chased Shepard earlier, dromedaries joined, refugee quest available.

## Status log
- Dec 2 (naked-4 → naked-6-camp, nomad move): Mena left the desert home tile by caravan (bridge `caravan` tool: form → moveTo 84379 → camp). She is now camping on temperate-forest tile 84379 (Alcor world, 2.8 units from the old tile): dense passive wildlife (alpacas, hares, turkeys — rw hunt designated 15 with zero fighters), trees for wood, a river. Hunt → butcher spot → campfire → cook simple meals all running. Food 0.6 days and rising, mood 58% (was 15%). The old desert camp (crafting spot, butcher spot, sleeping spot) is abandoned on tile 66638. A "Raid: Dagora Treaty" letter sits unanswered; no hostiles on the camp map so far. A "Cargo pods" letter arrived — unread.
- Dec 11 (warpath-8, fire disaster): Smith AND Preston are dead (Death letters). Shepard dead earlier. Tayz is the LAST colonist: burn wounds everywhere + guinea pig manhunter scratches, downed, bleeds out in ~7h, mood 0%, food 8%. The food stockpile burned. 132-cell fire beaten down to 0 by Tayz alone (Fightfighter priority 1, undrafted → BeatFire works). A manhunter guinea pig attacked him while firefighting; drafted him and right-clicked the pig (auto-take order), pig gone after. Saved warpath-9. No one left to tend Tayz — colony is effectively lost unless debug help or Connor decides otherwise.
- Dec 1 (game day Dec 8-10): difficulty raised to Blood and dust. 4 muffalos designated via Hunt gizmo; Shepard (brawler!) given Smith's short bow, hunted one → manhunter revenge → Shepard downed, muffalo shot down by Smith. Shepard rescued, bedded, tended (no medicine - low quality). Preston tended earlier. Sold eggs/furs/leathers/pants to bulk trader: 10 → 267 silver (medicine fund).
- Muffalo corpse hauled + butchered automatically: 75 muffalo meat at (133,111). Cooking bills running.
- Dec 10: BLIGHT hit all 3 growing zones (rice + potatoes). Cut-designated ~135 plants across Zone_1 (128-137,104-109), Zone_4 (128-137,91-98), Zone_5 (~124-131,84-91). Zones will re-sow.
- Shepard: bruises + rib crack, NO bleeding, heals with bed rest. Smith stuck tending him (harmless). Research UI: project cards select but won't start via bridge clicks — unresolved, Medium alert.
- Save: warpath-4
- Dec 10 evening: moods degrading — minor break risk x3 (Smith, Preston, Shepard). Marriage (Smith+Tayz) coming = big mood boost. Cook muffalo meat overnight (Tayz on DoBill).

## Daily routine (dusk-to-dawn)
0. Dismiss stale letters (rimworld_rimworld_dismiss_letter per letterId) so the screen-edge stack stays clean — Connor hates the pile
1. Run night with queue calls (~4 game-hrs each, Normal speed; letters auto-pause on major threats)
2. Dawn: run scripts/daily_audit.lua (bursts=0) — returns people/jobs, alerts, recent letters
3. Direct get_cells_info call over stockpile zone (130,111)-(139,118) for food count (can move into daily_audit.lua; big scans work inside Lua)
4. Spot-check mood on screenshots if break-risk alert is on
5. Write day plan into this file; save as day-N

## tomorrow (Dec 11-12) status
- Colony saved as warpath-11 (Dec 11 evening): Tayz tended by Man-in-Black Yoder, no longer bleeding, burns healing, pain 46%. Yoder colonist #2 (Doctor 1, Cooking 1, Hunting 2, Hauling/Basic 2 set). Yoder+Tayz lovers (mood boost). Yoder had a sad wander break (ugly environment) - resolves alone.
- Base heavily fire-damaged: stockpile zone mostly ash, wall/bench/trap blueprints queued. Muffalo meat x33 in zone, meals scarce. Spike trap blueprints exist.
- Dec 12 (warpath-11..13): Tayz bled out and died ~Dec 12 dawn — manhunter hares bit her (left eye/shoulder/legs), then a BERSERK break (mood 17%) sent her rampaging along the map edge; collapsed at (94,249) with no one to tend her. Yoder walked to rescue but arrived too late (menu read "Tayz, Grunt (dead)"). ONLY COLONIST LEFT: Yoder (doctor/cook, mood ok). Colony is one bad event from over.
- KEY LESSON (Tayz's death, Dec 12): downed + bleeding pawn = act NOW. March the doctor over (draft, select_pawn, right-click march), and while he stands next to her, right-click ON her and execute "Rescue <name>" from the menu BEFORE undrafting. Undrafting first sends him home and wastes the rescue. Auto-rescue cannot be relied on with a single doctor. Do not run time forward while a colonist is downed and bleeding — every burst burns the bleed-out clock.
-KEY LESSON: set_draft does NOT select the pawn. select_pawn before right-click orders, or the click reports "No pawns are currently selected".
- Dec 12 later (warpath-14): Bought 4 glitterworld medicine ($288 of 290 silver) from an exotic goods trader (Kaeron Amalgamation). Trade flow that works: draft+select Yoder, march to trader, open_context_menu on targetPawnId, execute_context_menu_option {optionIndex:1}, play ~5 s for Dialog_Trade, get_ui_layout pages to find the row's text_field targetId, set_text_field {targetId, text:N}, click Accept button, pause_game right after (Accept closes+unpauses). "<" buttons in the layout are the sell side; type into the qty text_field to buy.
- Aprimay 5502 (warpath-16/17): Food crisis solved. No stove/table survived the fire; no animals left alive (manhunter packs wiped wildlife). Fix: butcher spot placed at (119,121) from Architect>Production, Yoder chopped wood (Chop wood designator) and built a steel butcher table at (131,114)-(132,114); the table had a working butcher bill — hare corpse butchered, raw hare meat eaten (policy Anything). Berry bushes at (123,27) and (163,57) designated Harvest; potato zone (128-137,100-103) regrowing. Grave being built for Tayz (burying = catharsis mood). Selecting a butcher SPOT via click_cell doesn't work (clicks pass through); tables select fine.
- Hunt designator exists: architect-designator:orders:highlight-designator-tutortagnotset-4 — rectangle over an animal designates it for hunting without the Wildlife tab.
- Aprimay 5502, GAME OVER (after warpath-18): Yoder starved — malnutrition 0.45 → died while resting; food supply never recovered (no animals alive, berries too slow, potatoes not yet mature, cooking bills unset on the new stove). Final save with everyone alive but starving: warpath-18. Earlier good saves: warpath-17 (Yoder fed, food 81, stove+butcher table up). If Connor wants a retry, reload warpath-17 and: keep 2+ food items on hand at all times, add a simple-meals bill to the stove immediately, harvest berries on cooldown, hunt with the Hunt designator before wildlife runs out.
- Root cause of colony loss: the fire killed 3 of 4 colonists (Smith died in it, Preston died of burns, Tayz died of untreated hare wounds + berserk); the last colonist then starved during the rebuild. Lesson: food first — a colony with zero food items and zero workbenches is already dead even if nobody has died yet.
1. Verify meals cooked overnight (target: 20+)
2. Retry research project start (bug: cards select but won't start)
3. Shepard: back to hunting the 3 marked muffalos once walking well
4. Defense: add spike traps at north chokepoint before next raid
5. Mood: tattered apparel — craft/loot replacements when possible

## Lessons (how to drive the game)
- run_lua_file: script fixtures on disk + params object (params.bursts etc). Params arrays work: `for i, d in ipairs(params.foodDefs)` and `params.foodDefs[1]` both read correctly (tested Dec 1).
- get_cells_info leaves out the `things` field on empty cells (thingCount 0). Looping over `c.things` fails with "did not resolve its foreach collection to an enumerable value". Check `c.thingCount > 0` first, or sum `c.thingCount`. Big scans inside Lua are fine: a 32x32 scan (1024 cells) was read whole by a later step.
- Simple research bench at (139,112)/(139,113).
- close_window takes `windowType`, not a window id.
- Hunt designation: select wild animal → "Hunt" gizmo (works via execute_gizmo). Wildlife-tab checkboxes are NOT exposed by the bridge.
- drag_cell (fromX/fromZ/toX/toZ) box-selects animals → one Hunt click for the herd.
- Right-click float menus only open if the target cell is ON CAMERA. jump_camera_to_cell twice (first jump reports stale position) before cell clicks.
- clear_selection can flip the game to WORLD VIEW; every map click silently fails there (no menus!). press_key escape returns to the map. Symptom: right-clicks report "no menu" + windows list shows Planet.WorldInspectPane.
- Single-option float menus auto-take: the attack click reports "no menu" but the order lands (job becomes AttackStatic). Verify via select_pawn.
- Drafted pawn right-click on enemy cell → menu has Melee attack / Go here / Fire at. Fire at needs the target in weapon range (short bow ≈ 23 cells).
- Hunter needs a ranged weapon equipped or no hunt job. Smith had the only bow → unequip via Gear tab down-arrow button.
- Raider loot (steel club) sits forbidden on the ground; unforbid via selection gizmo before use.
- Caravan traders: open_context_menu on the trader pawn → "Trade with X" → Dialog_Trade force-pauses. Sell rows: ">>" sells whole stack (ours, right-side buttons). Accept closes + unpauses → pause_game immediately.
- "changed:false / UI state did not change" on a click usually means it did apply (buffer/qty changed without layout change).
- Bulk goods traders carry NO medicine — sell junk (eggs, furs, leather) to build silver for the next (medicine) caravan.
- Manhunter animals MAY keep attacking DOWNED pawns (Dec 10 muffalo #2 did — fresh blood on downed Smith). Never leave a downed pawn near one; kill or bait it off first.
- Connor wants Normal speed, not Ultrafast. Normal ≈ 55 ticks/sec (0.9 game-sec/s).
- press_key escape can OPEN the ESC menu (Save/Load) which eats every click; check get_ui_state and press escape again to close it.
- Drafted right-click on a cell holding an item opens a float menu (Equip/Go here) instead of moving — click an adjacent empty cell for a plain move, or execute the menu's option.
- Wounded colonists in bed can be immobile: their drafted move/equip menu options come back disabled ("cannot walk"). Shepard + Smith were, after muffalo hits. Only healthy pawns can fetch/bait.
- Lua routines live in scripts/: colony_status.lua, daily_audit.lua, rescue_pawn.lua, bait_cycle.lua. Run each with run_lua_file and a `parameters` object. bait_cycle, rescue_pawn and daily_audit set their defaults near the top; colony_status takes an optional `thingId`.
- get_cells_info things carry no stack count field. The amount is only in the label, for example "Muffalo meat x75".
- The right-click option to rescue a downed pawn reads exactly "Rescue <name>", for example "Rescue Smith" (game text `Rescue {1_labelShort}`). (untested)
- A failed game call inside a Lua script (for example get_map_target_info with a missing thingId) stops the script and opens a blocking attention item. Ack it at once: another agent may be blocked by it.

## State note (smoke test, after the last entry)
- The game was restarted with Agent Bridge enabled (its server answers on 127.0.0.1:8788) and is paused on the smoke-test debug save. The Erourlia colony is saved in `pre-agentbridge-smoke` (10.3 MB); reload that with `ignoreModCompatibility:true` to keep playing. RimMolt is still active on 8787. Smoke results live in the bridge worktree journal.

## Lessons (Dec 2 session)
- `rw tick` runs the old GABS `rimworld/play_until_letter` at ultrafast, and its timeout stop leaves time RUNNING unattended (no pause on that path). The Agent Bridge `advance` is the safe driver: both its stop paths call `Pausing.PauseTheSpeed` (TickWatcher.cs), so every stop pauses. Use `rw ab advance` for time; pause by hand if `rw tick` is ever used.
- A lone colonist eating raw meat gets food poisoning (major) — Mena: pain 40%, mood collapse, a full night lost. Cook before eating, or accept raw only when starving.
- Campfires hold limited fuel and burn out; the stockpile wood does not move to the fire on its own, and a burnt-out fire's bills stop running. Watch the fuel; rebuild or refuel from the Architect menu. (untested as a mechanic — observed: fire lit at 50%, cooking never ran, wood pile untouched)
- `rw hunt` now skips animals that fight back unless `-include-fighters` (branch 478546a, live-verified: "designated 2 animals (Iguana x2); skipped 1 that fight back (Ostrich x1)"). A naked colonist with a short bow cannot win an ostrich chase — it outruns her (5.76 vs 4.32 cells/s) and needs ~12+ arrow hits.
- The Alcor-0 landing (this planet's arid-shrubland tiles) is all sand at 10% fertility: every growing-zone placement is refused, so no crops, ever. Verified by live designator refusals across 10 rectangles.

## Tool requests (Dec 2)

## Tool requests (Dec 2)

- SOLVED: `main_tabs` (bridge) lists and clicks the bottom bar. SOLVED: `world_tile` reads the planet, ranks a biome by distance, and neighborsOf lists a tile's ring. SOLVED: `caravan` forms/walks/reads caravans and `{"enter": true}` camps the arrived caravan on its tile (runs the vanilla camp delegate: GetOrGenerateMap + CaravanEnterMapUtility.Enter; SetupCamp alone only builds the gizmo and does nothing).
- NOTE: `advance` refuses while no colonist is on a map (caravan travel) — run travel time with short `rw tick` bursts and pause by hand after each, until the camp enter lands.
- Bridge cannot select workbenches: click_cell / drag_cell select pawns, animals and corpses but never buildings (butcher table, stove). Without selection there is no Bills tab and no gizmos, so a campfire cannot be refuelled by bridge (fire went out, cooking died). Still want a `building_select` capability (select by cell, expose gizmos).
- New-game flow: GABS and Agent Bridge cannot pick a world tile or press Select random site, Next and Start on the starting-site pages (raw GUI calls, so get_ui_layout lists no targets and click_ui_target has nothing to click). Scenario, storyteller, difficulty and Generate work through get_ui_layout. Need a tool that selects a tile by biome and presses Next through landing.

## Lessons (Dec 11 session)
- `rimworld/set_draft` and `get_map_target_info` take `pawnName`/`pawnId` (not `pawn`). `get_map_target_info` cannot find a downed-and-unselected pawn by name sometimes — verify death via `colony_pawn_status` colonist list instead.
- Undraft a drafted, firefighting pawn to get BeatFire: set Firefighter priority 1 first (`colony_set_work_priority`), then `set_draft {drafted:false}` — job flips to BeatFire immediately.
- One `play_for` at speed 2 for 5 s ≈ 850 ticks. Beating a 132-cell fire took Tayz ~4 game hours.
- A Man in Black event fires when only 1 colonist remains — but his Doctor priority starts at 0. Set it to 1 (`colony_set_work_priority`) or he hunts instead of tending. He then Rescue→Tend→rescues the downed pawn with no medicine (tend quality low but stops bleeding).
- `play_until_letter` can wedge the whole GABP bridge: every later call times out even after the operation would have finished. Recovery: `games_kill`, `games_start`, `load_game_ready`. Use `play_for` 5-8 s bursts instead.
- rw status/health depend on daily_audit.lua which now exceeds maxExecutedStatements=10000 on this map state — rw status is broken until the lua script is trimmed; use direct bridge calls (pawn_status, get_cells_info) meanwhile.

## Lessons (Dec 2 late session)
- The bridge only answered while RimWorld's window was visible on screen: macOS suspends a fully occluded app and the game loop stops with it (0.2% CPU, every call refuses with game_busy). Fixed in the mod (App Nap activity assert + runInBackground + Root.Update drain) — an advance now runs 3 game hours and answers with the terminal fullscreen over the game. If calls refuse in bursts again, raise the window (`open -a` or GABS `games_show`) and watch the CPU.
- Never call `load` while the game is booting: the frame drain takes the call mid-boot and LoadGame deadlocks the main thread (frozen at "[HugsLib] initializing DefensivePositions", boot never ends). Load and save now refuse while `LongEventHandler.AnyEventNowOrWaiting`. Wait for the boot log to settle before loading. (guard refusal itself untested live)
- The bridge `weapon` field reads vanilla equipment only. Combat Extended keeps Mena's bow in her inventory packs, so weapon showed null while she was armed — trust the new `inventory` list (label, where, count, def).
- CE magazine ammo is a count inside CompAmmoUser, not Things: loaded arrows appear only as "(Arrows)" in the weapon label, not as arrow stacks in `inventory`.
- `screencapture -x` captures only the frontmost space (the fullscreen terminal); when the game is hidden you see nothing of it. Raise the game first, then capture.

## Lessons (Dec 2-3 session, CE hunting)
- Combat Extended stows the hunter's weapon in her pack on caravan/camp moves; the bridge `weapon` field then reads null but the new `inventory` list shows it (`short bow (good) (Arrows)`). The hunt workgiver needs the weapon in the vanilla equipment slot — CE's `Harmony_WorkGiver_HunterHunt` reads `equipment.Primary`. `order equip` with x/z now swaps pack weapons directly (a job targeting the unspawned pack item errors instantly and its pooled Job has def=null — reading it was the NRE).
- `designate hunt` by cell was rejecting every wild animal ("Must designate huntable animals", bare vanilla false) — hunting by thing id works: `designate {"designator":"hunt","target":"Hare53679"}` adds the designation directly and verifies it (verified: "already marked" on a second call). The cell-based rejection cause is still unidentified (untested).
- CE magazine ammo is a count inside the weapon's `CompAmmoUser` (`CurMagCount` int, `CurrentAmmo` AmmoDef), not Things — the bridge reads both by member name into the held-item reply (`loadedAmmo`, `ammoCount`). Verified live: "short bow (good) (Arrows) | loaded: arrow (stone) | arrows: 0".
- CE hunters will not hunt with an empty magazine even when spare arrows are carried (HasHuntingWeapon postfix: CanBeFiredNow || HasAmmo). Drafting does NOT auto-reload; the auto-reload happens inside the attack verb once the weapon is equipped. Crafted arrow items carry in the pack and reload on first shot.
- A sleeping starving pawn stays asleep when NO edible thing exists on the map (vanilla wake-to-eat needs food to eat). CommonSense was disabled for the session (ModsConfig.xml line removed, backup at ModsConfig.xml.bak-before-commonsense-off) but the sleep-through continued, so it is vanilla behavior. A wake trick that works: draft → move order onto the target spot → undraft.
- Hunted animal corpses drop FORBIDDEN; unforbid with `forbid {"ids":["Corpse_..."],"forbidden":false}` before hauling works. A starving pawn will eat the raw corpse on the spot ("consuming hare (dead)") — food poisoning risk.
- The game loop throttles to ~13 ticks/s when the window is fully covered even with App Nap disabled (activity assert + runInBackground); a 40s advance covers ~2 game hours then. Fully uncovered it runs ~10x faster.
- One more trap: any bridge-placed state (bills, designations, priorities) lives only in the current game session until saved — every restart+load wipes it. Set up, then save before restarting.
