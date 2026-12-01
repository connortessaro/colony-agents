# RimWorld ship-run journal

**GOAL CHANGED (day 6, by Connor): wipe out every village on the map.** 99 settlements, 98 attackable. Ship plan on hold; research pivots to Smithing → Machining. Army doctrine: recruit raid prisoners, arm everyone, caravan raids on nearest settlements first (Biarga Hill 29 tiles, then Banzo, then hostile Ashope). Visitors/traders may be killed after trading — goodwill no longer matters.

## Colony state (updated 1 Jugust 5500, ~15h)

- Save: "New Arrivals", Randy Random, **Blood and Dust (hard)**, Commitment mode — set by hand at start. No save-scumming.
- Map: 250x250 **tundra**. Winters to -9C. Short growing season. Rock (marble) north around x~97,z~76; landing site ~x128,z122.
- Colonists:
  - Kimmy (Human294): Medicine 10, Social 9. **Cannot haul or mine.** Doctor/cook.
  - Mila (Human297): Cooking 11, Plants 10, Animals 10. Hunter/cook/animal handler.
  - Gin (Human300): Plants 9, Intellectual 6. Research/grow/mine/build.
- Supplies at landing: ~17 steel, 11 survival meals, 2 medicine, 1 component, 5 wood, revolver, bolt-action rifle, longsword, knife, axe, flak vest/pants/helmet. Plenty of stone chunks (slate/limestone/marble).
- Zones: stockpile "Main" 124-138 x 114-128; growing "Field" 140-152 x 114-126.
- 3 sleeping spots at (127,129,131)x131. Research bench blueprint at (135-137, 130-131), wood.
- Hunt orders on 3 elk + 1 hare. 124 cells of trees marked for cutting.
- Research: Batteries (400) in progress; needs the bench.

## Ship path (the plan)

Research chain: Batteries → Microelectronics Basics → Microelectronics → Multi-analyzer
(needs hi-tech research bench + multi-analyzer) → Advanced fabrication → Ship pieces
(Ship_ComputerCore / Ship_Reactor / Ship_CryptosleepCasket / Ship_Engine + fuel).
Big costs: lots of steel, components, plasteel, uranium. Reactor warmup = 15 days of raids.
Interim needs: wind/solar power + batteries, cooler? (tundra: heater!), tailoring for winter clothes, walls.

## Decisions so far and why

1. Hunt now, farm later — tundra growing season is tiny; elk exist today.
2. Sleeping spots before real beds — cost zero, stop the mood penalty.
3. Work priorities matched to best stat; validated each call (silent failures happened before).
4. Research ordered toward the ship chain only. Batteries first rung.

## Mistakes to not repeat

- WorkType defNames: `Firefighter`, `PlantCutting` (NOT Firefight / PlantCut). `Hauling` fails for Kimmy (incapable) — expected.
- `manage_area` needs `op` (create/paint/...), not `action`. Growing areas: use op create with kind growing? (worked with plain create + minX/maxX; confirm kind= Growing zone vs allowed area.)
- MCP responses can arrive SSE-framed; rw.py handles both.
- get_resource_readout shows 0 while no stockpile exists; items on the ground are still usable.
- list_things filter is `defName`/`category`, NOT free-text `filter`.

## Day 1 lessons

- ALL items start forbidden after landing. Colonists starved next to 11 meals. Fix: Designator_Unforbid per thing id (area mode didn't take). Sweep forbidden items regularly.
- Tundra rect around base had almost NO trees — my 124-cell cut order cut 124 berry bushes, zero wood. Check what's actually in a rect (get_map legend / list_things category=plant defName=Plant_Tree*) before designating.
- Kimmy has trait Depressive (-12 permanent) + a painful neck scar (-10, permanent, pain 19%). Her mood floor is ~30 at best. She is the break-risk canary; watch her first. Fixes that work: table for meals, real bed, light, joy.
- list_things over ~6000 chars needs confirm:true; rw.py now outputs full JSON.
- Food runway was 2.3 days (emergency). Meals now unforbidden. Elk still unshot: Mila's hunt designations active but she slept all night.

## Day 3-4 lessons

- Pause before every analysis block (Connor's rule): pause → read/act → unpause only to let time run. Analysis burns real game time otherwise.
- Builders deliver their own construction materials; a builder with Construction 2+ never gets around to it. Builders need Construction 1-2 top, and hauling of materials to blueprints follows the builder's Construction work.
- Pawns stop constructing at night (joy/sleep) — "idle" at 22h-6h is normal, don't panic.
- get_resources only counts stockpiled items; compare against inspect on blueprints ("Contained resources: 0/80") to see delivery gaps.
- Research pace ~50 pts/day with 2 researchers at skill ~6 on a simple bench. Ship chain ≈ 25-30k pts. THE critical path. Fix: hi-tech bench → multi-analyzer (+35%), then fabrication. No research detours, ever.
- Moods recovered (15→64 for Kimmy) after: table (ate-without-table gone), real beds, torches, venting the tantrum. Mood work pays instantly.

## War log (day 6+)

- Goal: exterminate all 98 attackable settlements. Doctrine: recruits from captured raiders, weapons from own smithy, caravan raids nearest-first (Biarga Hill 29t / 3.7d, Banzo 32t, Ashope hostile 38t).
- First trade done: bought 67 pemmican + steel club for ~130 silver net. Traders sell almost nothing; this world's shops are thin.
- Butcher pipeline works: TableButcher (from Connor's modlist) + bill = elk meat + lightleather. Vanilla stove lost its butcher recipe to mods.
- Barracks with walls + heater + door going up around the 3 beds (124-132 × 129-134, door at 128,134). Kimmy mood fixes: bed owner assigned, horseshoe pin + Game-of-Ur board built.
- Kimmy = warden 1 (prisoner recruiting), Social 9. Mila armed (bolt rifle), hunts. Gin researches.
- Research order switched: Smithing (weapons) → Machining → then bench chain. Smithing 700 pts crawls at ~2%/day.
- Lesson: trade only opens when the negotiator is ADJACENT to the trader (walk first, then order_pawn 'Trade with…'). Sick/resting negotiators wander off mid-deal — "active" can be stale; verify with list_trade right before trade_action accept.
- Manhunting hare (Anthusa quest): drafted everyone, used order_pawn "Fire at hare" (command "attack" picks MELEE for shooters — specify "Fire at X"). Kimmy took bites (health 70→81 healing). Quest still failed — shuttle left while we fought. Anthusa departed. Broken Empire -5 goodwill.
- Day 10 rebalance: Gin is research-only (Smithing 2, everything else 3-4). Research was ~70 pts/day because Gin split time; watching whether focus doubles it.
- Weapons issued: Mila rifle + flak set, Kimmy revolver, Gin longsword. Barracks done (walls/door/heater) + wood generator. Steel club bought = first recruit's weapon.
- 2 Rocaro caravans visited; they sell almost nothing (herbal meds, wood, clubs). Sold nothing yet — negotiator too sick. Next traders: sell plainleather x102 (~120 silver), buy neurotrainer/penoxycyline on sight.

## Postmortem — Kimmy and Borun died (Septober 3, 5500)

Connor is right: the colony died of my mismanagement, not bad luck.

1. Food runway hit 2.3 days on day 1 and I let it run to zero. Raw corpse eating was available the whole time ("Consume X" float menu on adjacent corpses).
2. Caravan was in camp with silver in the bank — I bought 125 silver of pemmican instead of every edible thing they had.
3. I stripped Borun naked in freezing weather and never re-dressed him.
4. I spent the entire crisis debugging the butcher bill and building awareness scripts. Debugging while colonists starve is malpractice; food first, tools later.
5. Priority triage mistake: when everything collapsed at once, I micro-managed work priorities instead of force-feeding the one chain that mattered (corpse -> table -> mouth).

### The butcher bug — actual finding

The old butcher table (117,118) never generated a butcher job despite: bill active, corpses unforbidden, pawn adjacent, interaction cell free. Rebuilt a fresh table next to the dump zone and ordered Mila to build it. If the new table butchers where the old one didn't, the old table is bugged (modded install); delete it.

### Survival rules going forward

- Food crisis protocol: raw eating via "Consume" float menu on adjacent corpses, TODAY, before anything clever.
- When a caravan is in camp and food runway < 5 days: buy all food, no debate.
- Never strip anyone in cold weather.
- One pawn down = build their bed/warmth before their mood breaks (breaks cascade: Kimmy -> tantrum -> berserk Gin).
- Screenshot after every structural change, not just when confused.

### THE HEATER MYSTERY — SOLVED (Septober 4)

"Cannot construct heater (building): Construction skill too low" — Connor's hover tooltip revealed it. The heater requires Construction skill above Szilard's level 4. RimMolt's inspect/frame data NEVER surfaces the rejection reason; the priority writes looked fine; the job silently never gets offered to under-skilled pawns. Days of debugging because the failure lives only in a UI tooltip.

Fixes now in place:
- Wood plank floors designated (88 tiles) = construction XP practice for Szilard.
- Screenshot rule: any structure that won't build gets screenshotted (hover tooltips) BEFORE theorizing. Connor's screenshots solved what my JSON couldn't.
- Priority READS on RimMolt return garbage (0 for values that are working) — trust observed jobs, never the read-back.
- Draft confirmed as break-suppressor: drafted pawns cannot start mental breaks. Draft-walk moody pawns anywhere; undraft only for the seconds that matter (eat/tend).
- Raw corpse eating confirmed as the survival food chain (Mila lived on it; it works via adjacent "Consume" float menu).

### Deaths — final accounting

- Kimmy (Human294): starved + extreme hypothermia + frostbite + mood-0 cascade while I debugged. Died Septober ~1.
- Borinwang (Human45488): paralyzed bodyguard from cargo pod; starved/froze in the open. Died Septober 3.
- Mila (Human297): Gin's berserk longsword stab, bled out unconscious — blood loss severe 0.54 while Gin slept off his rage 14 cells away. Died Septober 3. The draft-suppression trick would have prevented his berserk entirely.
- Prancer (yorkshire terrier): went manhandler, downed Gin, died of wounds at (105,178). Corpse = food now.

### Survivors (Septober 4)

- Gin (Human300): hp 60, mood 20, malnutrition extreme, recovering in the barracks. Construction 2 (too low for heater too).
- Szilard McDaniel (Human45697): wanderer join, mood 62, Construction 4 + Minor passion, Shooting 10, Mining 11, Optimist, Go-juice addiction 21% (needs the drug eventually). Currently flooring the base for construction XP; heater goes up the moment skill passes the floor.

### Survivors (Septober 5)

- Gin (Human300): hp 60, mood 20, malnutrition moderate (improving), recovering in barracks. Construction 2.
- Szilard McDaniel (Human45697): **the Man in Black** — sent by the event when we dropped below minimum population (Connor corrected me; I'd filed him as a random wanderer). Ex-convict gladiator: Shooting 10, Melee 3, Construction 4, Mining 11, Optimist trait, Go-juice addiction 24% (needs the drug or takes withdrawal mood/work penalties — buy go-juice from traders on sight).

### Recovery progress

- Heater root cause: Construction skill floor (Szilard 4 < required). Fix in progress: 64-tile wood floor XP farm; campfire placed in barracks as interim heat (blueprint at 125,131, needs building).
- Weapons: gladius being crafted at the smithy (bill finally ran).
- Butcher bug: UNRESOLVED but bypassed (raw eating). Four tables, permissive filters, zero jobs — parked until a fresh corpse sits next to a table and someone with Cooking 1 is idle.
- Gin beat Mila unconscious with the longsword during his berserk; she bled out. Draft-suppression (drafted pawns can't start breaks) is now standard for mood<15 pawns.

## Open questions / next

- Grow zone: tundra soil may reject it — verify plants actually get sown.
- Build order next: table+stools (ate-without-table debuff), walls+heater before winter, real beds from cut wood, stove. Ship research chain updated from rw-skills/endgame-ship: MicroelectronicsBasics → MultiAnalyzer (hi-tech bench!) → Fabrication → AdvancedFabrication → ShipBasics → ship pieces. ~1540 steel/700 plasteel/294 uranium/74 gold/9 comp/39 adv comp/AI persona core for minimal ship.
- Food math: 11 meals, 3 mouths. Elk yield ~120 meals total. Hunt more after.
- Winter clothes before fall ends.
- Watch for Randy: hard raids can come any day now.

## rw era (2026-11-30 to 15 Aprimay 5501)

## 2026-11-30

- The old agent played RimWorld badly: it saw wrong state and decided badly. Fix it. Done: replaced the five scripts with the `rw` command (state, call, order, wait, tools) and a ranked problem list.
- Build it for Pi and Claude Code, and run `git init`. Done: AGENTS.md, CLAUDE.md, repo on `main`.
- Take over the live game. Done: stopped Pi, played the tundra colony. It died of hunger and cold in Septober 5500.
- Add a subagent that reads the RimWorld wiki and writes tips with links. Done: `docs/wiki-tips.md`.
- Improve the harness before playing. Done: `rw order`, mood, burial, wood and food sections, stale-wait fix.
- Make the harness play autonomously. Done: a Stop hook keeps a Claude Code session playing until the file `STOP` exists.
- Start a new game while the work goes on. Done: Cassandra Classic, Community builder, Reload anytime, temperate forest, Lost in Space. Colonist Smith Shaffer.
- Suggest a `/goal`. Done: goal set to "play rimworld".
- Add an endgame goal: eliminate every other settlement. Done: in `notes.md`, after the colony is safe.
- Set a loop for yourself. Done: `/loop` in dynamic mode.
- Self-tend is allowed. Done: `set_medical_care` with `selfTend: true`.
- Fight back in melee. Done: `set_hostility_response` Attack. A bow user bashes in melee at point blank.
- Right-click and self-tend. Done: `rw order Human997 Human997 "Prioritize tending"`.
- Journal everything Connor asks for. Done: this file.
- Right-click and self-tend yourself. Done twice. Reloaded `smith-armed-day3` after Smith bled out; second run he tended at once and lost no blood.
- Journal every instruction. Done: each instruction above is logged here as it arrives.
- Why not melee back? A bow cannot shoot at point blank, so he bashes. Done: ambush with bow first, then a club (`notes.md`).
- Asked how to handle the raids against a lone colonist. Connor chose "Build up first". Result: three ambushes on 3 Jugust all lost; research and hunting could not finish in 25 game hours. Game restored to `smith-day25-rice-405`, paused, waiting on Connor.
- Connor did not answer the raid question, and the stop hook said keep playing. Played on with "build up first". Fixed the ambush step size, won the second raid on a retry, saved `smith-won-raid2-day26`.
- Connor said I am still terrible at the game and wants me to improve. Done: wrote the opening checklist in `notes.md` and set recruiting raiders as the plan.
- Day 44 raid (1 Septober, about 16h) beat Smith three times in a row; one raider took no damage. Restored `smith-day43`, paused, loop stopped. Recommended Peaceful or a new colony with more colonists.
- Stop hook said keep playing. Tried fleeing instead of fighting the day-44 raid: the raider ran Smith down. Restored `smith-day43` again and paused.

- "ok obviously what are the solutions to these problems" and "are u learning anything" (1 Septober 5500, during the day-44 raid).
- "whats his speed and the speed of the raider" (1 Septober 5500).
- "build a better kiting script, use traps, put the club closer to the character" (1 Septober 5500).
- "what does the mcp show u?" (1 Septober 5500).
- "do u think creating an ascii version of the current rimworld state would help? or maybe enable streaming for the mcp" (1 Septober 5500).
- Result: Smith won the day-44 raid with two spike traps at the barracks door (save smith-day44-won).
- "smith wasnt at full health tho" (1 Septober 5500).
- "how do u  not know whether u r right or wrong we should improve the mcp" (1 Septober 5500).
- "while u play the game have subagents use pstack to make a plan on improving the mcp" (1 Septober 5500). Started a pstack poteto-agent: plan goes to docs/mcp-improvement-plan.md.
- Result: won the day-44 raid with scripts/door_defense.py plus two traps (save smith-day44-won-v2). The first win (smith-day44-won) was a bad save: Smith bled out.
- Bill set: make tribalwear at CraftingSpot45982 (126,114), Smith Crafting priority 1.
- MCP plan finished: docs/mcp-improvement-plan.md (pstack agent). Found get_area render ascii and that refused calls come back with isError false.
- Smith now wears the dead raider shirt (tainted, poor 34%). Tribalwear needs 60 fabric or leather; the colony has 53.
- "autonomously make the mcp better" (3 Septober 5500). Building PR-1 to PR-3 from docs/mcp-improvement-plan.md with a pstack agent in a worktree.
- Placed 4 graves at x 101..107 z 97 (free, work 14) to bury 4 human corpses; rotting corpses gave -12 mood.
- Merged MCP PR-1 to PR-3 into main (6e04cb3): refused calls fail, rw save, rw map, rw fight. 79 tests pass, pyright clean.
- Set Smith schedule: Joy hours 17 to 21 (recreation-deprived -10 was pushing mood to 14).
- Smith wears plainleather tribalwear (normal 98%). Mood 50 on 8 Septober.
- Built table (119,111) and chair (120,111) in the barracks; wood chopped from nearby trees via Designator_PlantsHarvestWood.
- Placed 3 steel spike traps at (119,108), (123,108), (121,106) beside the door traps for the next raid.
- 10 Septober: dismissed a Research finished dialog that froze time for ~30 loops. Built steel dining chair. Hand tailoring bench in progress at (142,114). Research now Pemmican.
- 13 Septober: designated 12 trees near base for wood (261 logs). Campfire refuelled.
- 14 Septober: campfire inside barracks, room 26C.
- 14 Septober: food runway 4 days, winter stops crops. Designated 2 muffalo (10 percent fight back) for meat and leather. Pemmican research done.
- 1 Decembary: Smith downed himself: muffalo hunt then spike trap at own door. Reloaded smith-dec1, cancelled muffalo hunts, Hunting priority 4.
- 1 Decembary: reloaded twice after muffalo hunt and own-trap wounds. Smith ran to the lab, safe at hp 95, meals 9.
- 8 Decembary: wood 508 after designating 15 trees; food 4.6 days; hunting a deer and a gazelle (they flee, no fight back).
- Built a prison room and prisoner bed for recruiting a downed raider.
- 2 Aprimay 5501: Smith sprang his own door trap again (hp 52). Removed door-line traps; only (119,108) and (123,108) remain. Saved dec trip.
- 1 Aprimay: made door B (west) and forbade the trapped north door so Smith stops springing his own traps. Reloaded dec16 save.
- "what is this stop hook its supser annoying" (1 Aprimay 5501). Explained scripts/keep_playing.py; offered touch STOP, remove hook, or a quieter version.
- "im never gonna try to stop it. the way i would would me asking u to end ur autonomous game playing lol" (3 Aprimay 5501). Rule: when Connor asks in chat to stop, run touch STOP myself.
- "how can we improve the mcp? would it be also writing low level stuff as well?" (6 Aprimay 5501). Answered: items 4 to 8 of the plan; server-side needs a C# companion mod. Started harness-level items 4 and 6 in a worktree.
- 6 Aprimay 5501: accepted Preston, a muffalo shaman with Melee 11, as a second colonist.
- Ingrid (Human157724): Research 1, Art 2, fighter Melee 11, cannot Haul or Clean. Smith keeps Hunting, Cooking, Cutting, Construction.
- "improve the code quality and design it in such a way where it is extensible and maintainable" (10 Aprimay 5501). Plan: a read-only design review now, then a refactor agent after the mcp-pr4-6 branch merges (both edit cli.py).
- "also why do u click over and over again between two things" (10 Aprimay 5501). Cause: my fight scripts re-issued Fire at / Melee attack / go orders every 0.02 game hours, which restarts the aim and shot. Fix: order only when the pawn is not already doing it.
- 12 Aprimay 5501: raider Boris kidnapped Ingrid while she was downed in bed; reloaded ingrid-saved. Plan: craft knife and club, arm Ingrid, fight at the door together.
- 12 Aprimay 5501: field traps downed raider Wolle (hp 31). Captured him into the prison cell, set mode AttemptRecruit, Smith Warden priority 1.
- "a muffalo just got mad and the rimmolt did not pause. potential issue with rimmolt" (12 Aprimay 5501).
- "i think we should improve upon rimmolt because it needs to pause for issues like that" (13 Aprimay 5501). Starting a companion mod (C#) that adds a guarded wait; will not install it until Connor agrees to restart the game.
- "i think we should build our own mcp and mod to connect an ai agent to play rimworld." (13 Aprimay 5501). Starting a design spec first (docs/own-mcp-design.md); no build until Connor reviews it.
- "lets stop playing the game. save and quit to main menu" (14 Aprimay 5501). Created STOP, saving and quitting to the main menu.
- "lets focus on improving and building our own mcp. i think the issue that i have noticed is that u have difficulty seeing the current game state" (14 Aprimay 5501). Added section D to docs/issues.md; the design spec leads with a one-call snapshot with a picture.
- Connor quit the game (14 Aprimay 5501). Game server is down; the three background agents make no game calls, so they are not affected.
- Merged RimMoltGuard mod source into main. Not installed; waits for Connor go-ahead.
- Installed RimMoltGuard into the game Mods folder and enabled it in ModsConfig.xml (backup ModsConfig.xml.bak-before-rimmoltguard). Connor said "ok go ahead". Not yet loaded in the game.
- 15 Aprimay 5501 (game time 1 Jugust): game launched, RimMolt Guard is listed in Options > Mod options (Connor sent the screenshot), so the mod loaded. A guard stop has not fired yet. I left the Options window open and the game stood still for several waits; lesson: close dialogs after use and check ticksWaited.
- 15 Aprimay 5501: Connor approved all 11 recommended answers in docs/own-mcp-design.md section 12 (8 = use the official MCP docs). Deleting decomp copies, building phase 1 of Agent Bridge in a worktree.
- Merged refactor-1 into main (7481307): 172 tests pass, pyright clean. Updated notes.md script commands.
