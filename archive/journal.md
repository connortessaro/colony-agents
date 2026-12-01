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
