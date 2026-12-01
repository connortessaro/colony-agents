# Colony notes

These are the facts and lessons that still hold. The old journal, playbook and plan are in `archive/`.

## The game

- Colony "New Arrivals", a 250 by 250 temperate forest map. Started on 6 Aprimay 5500 with the Lost in Space scenario: one naked colonist and no supplies.
- Storyteller Cassandra Classic, difficulty Community builder, Reload anytime. The old tundra colony died in Septober.
- Wood is plentiful (oak and poplar). Berry bushes are ripe in spring but one bush gives only 0.5 nutrition, so plant rice.
- Goals, in order: keep every colonist fed, warm and above 20 mood. Survive 30 days with nobody dead. Grow the colony with recruits. Then the endgame goal.
- Endgame goal, set by Connor: eliminate every other settlement on the world map. Do not start it before the colony has food for 15 days, a research bench, armed and armoured colonists, and a way to heal them. Plan caravan raids nearest settlement first (`list_world_objects`).

## Colonists

- Smith Shaffer (`Human997`): Intellectual 9, Mining 6, Plants 5. Trait Undergrounder: unhappy outdoors.

## Base

- Wooden room at cells 118-124 by 109-115, door at 121,109, bed at 120,113, campfire at 122,113 inside.
- Stockpile zone 1 around 127-135 by 114-120. Growing zone 1 at 128-137 by 104-109, sown with rice.

## Lessons

- Items that land in the colony from drop pods, kills or trades can start forbidden. `rw state` lists them with an allow command.
- `inspect_thing` shows the "Allow" toggle on allowed items too. `active: false` means the item is forbidden. Use the `forbidden` field of `list_unmanaged_items` instead.
- The wiki says drafting does not stop a mental break. The old tundra colony tried it and Gin still broke.
- A colonist can eat a raw corpse. Run `order_pawn` with the corpse as `targetId` and pick the "Consume" option.
- `order_pawn` with the command "attack" makes shooters use melee. Use the "Fire at" option.
- A trade opens only when the negotiator stands next to the trader. Check `list_trade` right before `trade_action accept`.
- The game hides why a pawn will not build something. Only the tooltip says it, so take a screenshot.
- Work priority reads return wrong values. Trust the jobs you see colonists doing.
- Colonists sleep and relax from about 22h to 6h. Idle colonists at night are normal.
- Crops die below 0C. On this map, food comes from hunting and traders.
- Keep clothes on colonists in cold weather.
- Work type names are `Firefighter` and `PlantCutting`. `manage_area` takes `op`, not `action`.
- A new colonist starts with self-tend off. `order_pawn` on yourself says "Self-tend disabled". Turn it on with `rw call set_medical_care '{"id": "ID", "selfTend": true}'` on day 1. Untended bites bleed a lone colonist to death.
- Armed before the first animal shows up: make a short bow at a crafting spot on day 1. A manhunting squirrel or guinea pig around day 3 can kill an unarmed colonist.
- With Reload anytime, `load_game` an autosave when a mistake would kill the colony. Save first under a new name with `save_game`.
- After any fight, run `rw order ID ID "Prioritize tending"` at once. Wait and Smith bled to unconscious twice. A bow cannot shoot at point blank, so the pawn bashes in melee. Start shooting at 20+ cells, or use `Melee attack` when the animal is adjacent.
- First raid (one pirate, steel knife) came on day 11 at about 15h. Unarmoured Smith lost a straight club fight and was carried off. What won: stand next to a club on the ground, shoot the bow from 35 cells, then `rw order ... Equip` the club when the pirate is 3 cells away and `Melee attack` after. Save before each raid.
- `load_game` refuses with `unsavedProgress` unless you pass `"confirm": true`.
- A `Hunting` job can chase one deer across the whole map. Set Hunting to 4 when a raid is due.
- `Prioritize tending` on yourself can keep a lone colonist from eating for hours. After it, check Food in `rw state` and order `Consume` on stored berries before it reaches 0.
- Undergrounder: "Very long outdoors" is -7. Keep cutting and hunting jobs low when mood is under 30.
- A corpse can only be hauled if a stockpile accepts it: `set_stockpile_filter` with `allow` set to the corpse special filter. Then add a `ButcherCorpseFlesh` bill on the butcher spot and order `Prioritize butchering`.
- Rice grows at about 55% speed here and takes about 10 days. Keep a meat or berry reserve for the gap.
- Raw venison rotted from 81 to 0 within about a day in 30C. Butcher only what you eat soon, and keep corpses in a separate dumping stockpile (`Designator_ZoneAddStockpile_Dumping`), not the main one: "Observed rotting corpse" is -6.
- Food policy matters: a colonist on a policy that excludes raw food will not eat stored venison. `set_food_policy` to `Raw` when there is no cook.
- Do not mark wild boars, megasloths or other animals the tool says can fight back for hunting. Pick deer or alpaca. Check `chance it fights back` in `rw state` first.
- Raid ambush that works about 1 time in 3 with a naked lone colonist: `uv run python scripts/ambush.py PAWN CLUB STEPS` after drafting him beside the club. It steps 0.015 game hours near contact, because 0.1 hours lets a pirate cross the whole bow range. Save before the raid and reload on a loss.
- Eat before the raid and again right after the fight, before `Prioritize tending`. Tending blocked eating and Smith went down at food 0.
- The research bench costs 25 steel plus 75 wood. Mine steel first (`Designator_Mine` on `MineableSteel`).
- The campfire cooks simple meals: `add_bill` with recipe `CookMealSimpleBulk` on the campfire id. Cooked meals remove the -7 "Ate raw food" thought. Keep the food policy on `Lavish`: `Simple` blocks raw food, so when meals run out the colonist starves next to rice.

## Opening checklist for any new colony

Run this in order on day 1 to 3. Each item came from a loss.

1. `set_medical_care` with `selfTend: true`, and `set_hostility_response` to Attack for fighters.
2. A crafting spot, then a short bow and a club. Armed before day 3.
3. Food: harvest ripe berries, sow rice, set food policy so stored food is allowed, cook meals on the campfire.
4. Leather for tribalwear: 60 leather. Hunt deer or alpaca only, never boars.
5. A research bench: 25 steel and 75 wood. Mine steel first.
6. A save under a new name before every raid and every fight.
7. Recruit: when a raider is downed, arrest and recruit them instead of killing them. One colonist cannot hold raids that grow every week.
8. After a fight: tend wounds first if food is above 20, then eat.
- A slaver caravan sells colonists for about 1800 to 1950 silver. Save silver and sellable goods for it: it is the fastest second colonist.
- `list_trade` can return a stale deal from an earlier game before the trade window opens. Check `list_windows` for `Dialog_Trade` first.
- Research only happens at priority 1 for a lone colonist; at 2 other work always wins. Smith (Intellectual 9) makes about 17% of Smithing (700) per day.
- Unroofed stockpiles ruin food: 255 rice "deteriorated away in storage". Keep food in a roofed room. There's a food-only stockpile inside the laboratory at 139-143 by 113-114, priority Important.
- A higher-priority indoor stockpile is not enough: haulers still drop food in the outdoor pile. Disallow `Foods` on the outdoor stockpile (zone 0).
- "Research finished" and other letters open a `Dialog_NodeTree` that force-pauses the game, and `rw wait` returns `forcePaused` with 0 ticks. Dismiss it with `window_action {"option": "0"}`.
- By day 44 raids beat a lone colonist with a bow and club every time. A lone-colonist start needs a second colonist, armour or turrets before about day 40.
- `watch_and_fight` saved `pre-raid-auto` once and later saves silently failed, so a retry loaded an 11-day-old save. Check `load_game {}` timestamps before retrying.

- Before you call a raid unwinnable, list the raiders and read their gear with `get_pawn` tab gear. The day-44 raid on 1 Septober was one tribal with a poor knife on the replay that started from 9h.
- Do not stop to wait for Connor. The Stop hook blocks the turn end, and after 9 blocks Claude Code ends the turn anyway with nothing done. Pick the safest option, save first, and keep playing.
- Move speed (`get_info_card {"id":PAWN,"stat":"MoveSpeed"}`): healthy human 4.60 cells/s. Smith with a hurt leg 3.82. Raider Wasp (Slowpoke) 4.31. A healthy Smith is only 0.29 cells/s faster, so kiting cannot work: a shot costs more time than the gap gains. The kite test on 1 Septober failed, and the melee test with a club failed (Smith melee 5, shooting 3).
- Spike traps win the lone-colonist raid. Cost 45 wood each, Construction skill 3. A door is a chokepoint: put one trap outside it and one inside, 2 cells apart (traps cannot touch). Find the door side with `list_things` building near the door: the wall row holds the door cell. On 1 Septober the raider died on the outside trap while chasing Smith (Smith was hurt, hp 51, so slower than the raider at 4.31 cells/s. The raider caught up and cut him from 51 to 43 on the way, but it kept chasing into the trap. Running to a trapped door works even when the runner is slower, because the chaser keeps coming. It does not prove that running outpaces a raider).
- Run from the fight to the trapped door with `order_pawn` while drafted. Never leave Smith undrafted with Construction/Plants jobs while a hostile is on the map: he walked up to the raider and started a melee. Draft him first.
- Run `uv run rw map X Z [RADIUS]` before you place traps or walls. It prints a text map with pawns on it, and it says which side of each door is inside. It reads `get_area` with `render: "ascii"`, which draws walls, doors and buildings but no pawns. Without `render`, `get_area` returns a flat JSON list.
- Smith's self-tend is too slow when he has about 10 knife cuts (Medicine skill 1, intense pain): one tend per 1 to 1.5 game hours, and he went down from blood loss (severity about 0.5) 5 hours after the fight. Do not take a melee fight with a lone colonist. Win with traps only: build the door traps, draft Smith, keep him inside the room at (121,111), and never send him out.
- The day-44 raid was won on the second go with `uv run python scripts/door_defense.py PAWN DOOR_X DOOR_Z SAFE_X SAFE_Z STEPS`: Smith stands in the barracks door and shoots, then steps inside when the raider is 7 cells away. Two spike traps at (121,108) and (121,110) cut the raider from 100 to 25 and downed him. Smith ended at 64 hp with a few cuts. The raider was an arsonist: he burned crops and walls for about 90 game minutes before attacking, and the first run failed because a burned wall let him in from the south.
- `uv run rw map X Z RADIUS` draws walls, doors, traps, beds and pawns, and says which side of each door is inside. Run it before you place anything near a door.
- Graves cost nothing (work 14). `build {"def":"Grave","x":..,"z":..}`, then `rw order SMITH CORPSE_ID "Prioritize burying"` for each corpse. A forbidden corpse needs `do_thing_action {"label":"Allow"}` first. Rotting corpses cost -12 mood; the corpse stockpile sat on Smith's berry path.
- Hunting with Smith: he chases the nearest designated animal across the whole map (turkey, alpaca) and burns about 20 game hours. Designate one close animal, not far ones.
- Fire in the lab/barracks burned plainleather: leather count dropped, tribalwear needs 60 of one leather type.
- Recreation-deprived is -10 mood. Give Joy hours in set_schedule (17 to 21 worked as a start) and keep a horseshoes pin or other joy source. Raw food gives -7 'Ate raw food'; cook when wood allows.
- Campfire119696 can cook CookMealSimple (bill targetCount 10). Raw food costs -7 mood; cooked meals avoid it. Set Cooking priority 1.
- A 'Research finished' Dialog_NodeTree force-pauses the game: time stood still for about 30 loops while I thought it ran. Check 'A dialog is open' at the top of rw state, and make rw wait refuse to print a new hour when the clock did not move.
- HandTailoringBench122821 at (142,114) makes Parka and Pants (bills added 11 Septober). Needs leather or cloth.
- A campfire built inside the barracks at (123,113) heated it from -8C to 28C. Keep it fuelled (wood). It is the only warm bed room.
- Hunting a muffalo (10 percent fight back) still attacked Smith: Smith 100 to 42 hp. `rw fight` showed Smith faster by 0.42 cells/s and the muffalo bleeding 5.6 per day, so running home made it collapse from blood loss. Bleeding raiders and animals can be outrun, not outfought. Bring the club: `list_things MeleeWeapon_Club` before a hunt.
- Smith triggered his own spike trap (121,110) when I ordered him to (121,111) through the door: 6 stab wounds, hp 33. Colonists DO spring their own traps when ordered to walk onto them. Send orders that path around trap cells, or standing cells off the door line.
- Running away works when the gap is large: at 18 cells ahead Smith ran to the lab (141,113) at 2.58 vs muffalo 2.16 and the muffalo lost him. Animals cannot open doors. Do not shoot a hunted animal that is close.
- Plan to grow past one colonist: next raid, keep the raider downed (traps do this) and arrest him into a prison bed, then recruit. Build a 2x2 prison room with a bed first. Quests all expired on 11 Decembary; check get_quest for new offers.
- Prison room built at x128-132 z116-120, door (130,116), bed Bed138229 set For prisoners. Arrest downed raiders with rw order SMITH RAIDER 'Arrest'.
- A colonist DOES trigger his own spike trap on the door line: second time on 2 Aprimay 5501 (spine crack, 6 stabs, hp 52). Never put traps on cells a colonist walks (door, bed path). Place traps only off the path, at least 2 cells from the door line, and deconstruct on-path traps.
- Barracks has two doors: north Door38163 (121,109) FORBIDDEN for colonists and trapped (121,110),(121,108); west Door145661 (118,112) is Smith's door. Raiders ignore forbidden doors. Hostility response Ignore keeps Smith from charging out. Re-toggle with do_thing_action label Allow.
- `uv run python scripts/kite.py PAWN RAIDER RUN_X RUN_Z STEPS --weapon-range 23`: approach to bow range, shoot at 16 to 23 cells, run to RUN_X,RUN_Z when the raider is within 11. 'Fire at' fails with 'Out of range' beyond the weapon range. Read the real range from the bow's info card first.
- A join-the-colony dialog (Dialog_NodeTreeWithFactionInfo) appears as a wanderer; Accept is option 0. It force-pauses the game. Accepted Preston (muffalo shaman, Melee 11) on 6 Aprimay 5501.
- Do not re-issue Fire at, Melee attack or move orders every step: each order restarts the pawn's job, so aim and swing timers reset and the pawn flips between two jobs. Check the pawn's current job first and order only when it changed.
- Recruiting: downed raider -> rw order SMITH RAIDER 'Capture' -> prison bed; manage_prisoner mode AttemptRecruit; Warden priority 1. Resistance 15 for Wolle. A recruited prisoner becomes a colonist.
- Server wait stops on a new threat only when hostiles go from 0 to more than 0. A manhunter animal while any hostile exists does not stop it. Always wait with rw wait HOURS --until hostile-within:N, and never filter hostiles to ids starting with Human.
- Close every window you open (Options, Menu). An open Dialog_Options force-pauses the game: waits return forcePaused with 0 ticks. After a dialog, call wait_for_event and check ticksWaited above 0.
- GABS (MIT, ~/.gabs/gabs, config ~/.gabs/config.json, game id rimworld, DirectPath launch). Start the HTTP server with `~/.gabs/gabs server --http localhost:8765`, then MCP tools games_start, games_connect, games_call_tool {tool, arguments}. A direct launch needs steam_appid.txt (294100) in RimWorldMac.app/Contents/MacOS, or Steam is not found and ModsConfig.xml is reset to core only. Restore from ModsConfig.xml.bak-before-rimbridge.
- RimBridgeServer 1.6 payload is a frozen v2.3.0 build (128 tools, no list_pawns, no get_pawn_details). It has no threat stop, no snapshot, play_for runs real milliseconds. GABS gives games_call_tool a 30 second limit unless timeoutMs is passed.
- GABS play (1 Aug 5501): game_call_tool argument names differ from rimmolt. `select_pawn` takes `pawnId` or `pawnName` (not `pawn`). `open_inspect_tab` takes `inspectTabId` (a label like "Health" works). `open_main_tab` takes `mainTabId`. `screenshot_cell_rect` takes `x, z, width, height, paddingCells`. Unknown arguments are only a warning in the reply, and the call then fails, which opens a blocking attention item: run `games_get_attention`, then `games_ack_attention` with its `attentionId`, then retry.
- GABS play: `play_for` and `play_until_letter` with speed Ultrafast run about 24000 ticks (about 10 game hours) per 8 real seconds. Fast runs only about 150 ticks per second. Always pass `timeout` 45 to `games_call_tool`. A letter stop is the only threat stop, so keep each run to 8 seconds and read `list_alerts` after it.
- GABS play: `apply_architect_designator` with the Harvest designator (`architect-designator:orders:highlight-designator-tutortagnotset-3`) over a big rectangle (x 85 z 85 width 75 height 55) marks every ripe plant, rice and berries. Rejected cells fill the reply; only `acceptedCellCount` matters. This ended the food gap on 4 Jugust.
- GABS play: Health tab and Needs tab are readable only by screenshot (`take_screenshot`, then Read the png). Close the tab window with `close_window` afterwards. A zoom of 60 (`set_camera_zoom {"rootSize":60}`) shows the whole base.
- GABS play: a raid forces normal speed, so `play_for` advances only about 19 ticks per 300 ms. Pass `forceRequestedSpeed: true`; 150 ms then advances 600 ticks. A raider that leaves the map makes `get_map_target_info` fail with "Could not find current-map pawn id", which opens an attention item.
- With the game under GABS, `uv run rw state`, `rw wait`, `rw fight` and `rw order` still work, because RimMolt and RimMoltGuard are loaded next to RimBridgeServer. Use rw for facts (food runway, fight numbers, hostiles) and GABS for UI clicks (dialogs via `get_ui_layout` then `click_ui_target`). A game-log error such as "Cannot get AdjustedCostList for TrapSpike with null Stuff" opens a GABS attention item: ack it before the next GABS call.
- Check `uv run rw tools | grep -i X` before a multi-click GABS UI route: `rw call set_research '{"project":"Machining"}'` did in one call what the Research tab took about 10 GABS calls and a 1393-element layout dump. A spike trap blueprint with no steel logs 'Cannot get AdjustedCostList for TrapSpike with null Stuff' on every tick and trips a GABS attention item on each call; cancel it with `do_thing_action {id, label: Cancel}`.
- Cooking bills vanish: on 11 Jugust 5501 both campfires had no bills while rice sat raw (255). Check `rw call list_bills` on each campfire after reloads; re-add with `add_bill {id, recipe: CookMealSimple, repeatMode: targetCount, targetCount: 12}`.
- 14 Jugust 5501: Machining finished, dialog force-paused; waits returned the same hour 6 times in a loop. My wait loop must break when the printed hour does not change.
- Research order so far: Machining, Gunsmithing, Greatbow done by 3 Septober 5501; Flak armor cannot start (missing prerequisite); Plate armor now. `rw call get_research {list: unfinished, tab: Main}` shows canStartNow per project.
- 8 Septober 5501 winter plan: outdoors 3C, crops die below 0C. Hydroponics researched. Steam geyser at (149-150,114-115) for a geothermal generator. Steel is the blocker: only about 15 in storage. Steel ore at (132-136,187-189), 77 cells north, marked for mining with Designator_Mine. Hydroponics basin blueprint placed at (146,108). Needs: walls, roof, heater, conduits, steel for generator + basins.
- 9 Septober 5501 hydroponics room: walls x144-152 z106-112, door (148,106), wood-fired generator (145,110), basins H (146-149,108-109), V (150,151 x 108-111), conduits (147-149,110), heater (148,111), roof designated. Basin = 1x4 strips; footprints shift by rotation, so read 'footprint' in the build reply. Sow by making a growing zone over built basins.
- Hydroponics is not affordable here (10 Septober 5501): each basin frame needs 100 steel plus 1 industrial component, the wood-fired generator needs components too, and we have no components (they need a Fabrication bench or trade). Read a frame with `inspect_thing` (materials, need vs delivered) before queuing a build chain. Cancelled the basin, generator and heater plans; the empty walled room at x144-152 z106-112 stays. Winter food has to come from harvest stock, hunting and trade.
- 13 Septober 5501: the Cheetah prisoner died (escape attempts into spike traps near the prison cell, twice; resistance was 13). Corpse_Human215694 is forbidden. Do not put spike traps within reach of a prisoner cell door while recruiting. Lost: one recruit and -5 'Innocent prisoner died' mood for all.
- 13 Septober 5501: two raccoons came; Preston (club) and Tayz (awful knife) killed them, Tayz went to 74 percent and Smith tended. Re-sending 'Melee attack' every 0.1 hours restarted jobs again: send it once, then only wait. Smith's mood is low (43-48): hauling corpses, hunting outdoors (Undergrounder), no prisoner.
- Campfires burn 20 wood in about 1.9 days and nobody refuels them on their own once colonists are busy: on 15 Septober 5501 all three were at 0 and the barracks was -7C (Slept in the cold -4, Chilly -4). Check the 'fuel:' lines in rw state every cycle and order 'Prioritize refueling campfire' under 8 wood.
- 1 Dec 2026: Connor asked to remove RimMolt and RimMoltGuard completely. Done: both taken out of `ModsConfig.xml` (backup `ModsConfig.xml.bak-before-rimmolt-removal`), the Guard copy deleted from the game's `Mods/`, `mods/RimMoltGuard` moved to `reference/RimMoltGuard`, RimMolt (Steam Workshop 3796006886) copied to `reference/RimMolt` (git-ignored, third-party). Active mods now: Core, Royalty, Cinematic Camera (left in; it was a RimMolt dependency), Harmony, RimBridgeServer. Loading an old save logs 14 'Could not find class RimMolt...' errors, which trip a GABS attention item (ack it once); save again after the load so the new save is clean (`no-rimmolt-1`). `rw` is dead (connection refused to :8787). The stop hook still asks for `rw` commands and now cannot be satisfied.
- GABS trade (1 Dec 5501): colonist selected, `open_context_menu {targetPawnId: trader}`, then `execute_context_menu_option {optionIndex: 1}` ("Trade with ..."), then `play_for` about 2 s until the colonist arrives and `Dialog_Trade` opens (`get_ui_state` shows it). `get_ui_layout {surfaceId: "window:N:RimWorld.Dialog_Trade"}` lists the controls: each buyable row has a text field and `<`/`<<` buttons; `set_text_field` types into whichever field has keyboard focus, not the one you name, so set one row by text and the others with the `<` button (+1 each). A screenshot shows the silver total (negative = we pay). `Accept` closes the window and UNPAUSES the game: call `pause_game {pause: true}` right after. Bought 61 pemmican ($1.93 each) and 4 herbal medicine ($14) from Red Buffalo for 173 silver. `pause_game` takes `pause`, not `paused`.
- 1 Dec 2026: Connor said 'remove rw'. Removed: rimworld_agent/, tests/, scripts/ (fight scripts, record_game, keep_playing Stop hook), GLOSSARY.md, the rw entry in pyproject, the rw permissions and the Stop hook in .claude/settings.json. All still in git history (HEAD 9aabab4 and earlier). AGENTS.md and the play-rimworld skill now describe the GABS loop. Lines in this file that mention rw describe the old workflow and stay as history.
