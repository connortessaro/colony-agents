# RimWorld agent playbook (learned the hard way, verified in-game)

## Always do first

1. `python3 briefing.py` — full state before any decision. No exceptions.
2. `python3 watch.py` — crisis list. Fix in list order: starvation > hypothermia > mood-0 > hostiles > unbuilt blueprints.
3. `python3 sweep_forbidden.py` — everything landing in the colony (starting supplies, kills, trade goods) starts FORBIDDEN. Forbidden items are invisible to hauling, bills, and eating. A starving colony next to forbidden food is the classic death.
4. `python3 food_report.py` — runway math: meals×0.9 nutrition / (colonists × 1.6/day). Under 5 days = emergency.
5. Update `journal.md` when you learn something. Update `plan.md` when the strategy changes.

## Game mechanics that bit us

- **Forbidden items**: inspect_thing actions showing "Allow" = item currently forbidden. Unforbid via `do_thing_action {"id":X,"label":"Allow"}` (Designator_Unforbid by id often fails on corpses).
- **Haul → table**: butcher/machining bills need the corpse/item accessible; forbidden corpses stall the whole chain invisibly. If a bill "should" fire and doesn't: sweep_forbidden first, check dump zone, then bill suspension.
- **Unset work priority = disabled** in manual mode. Every colonist needs every work type set explicitly (0-4). Silent gaps cause "idle" pawns and dead colonists.
- **Ties are not ordered**: two work types at the same priority alternate by distance — don't put Critical jobs in ties.
- **Pawns stop working at night** (~22:00-06:00) for joy/sleep. "Idle" overnight is normal; schedule emergencies with set_schedule.
- **Builders deliver their own materials.** A blueprint with "Contained resources: 0/N" means the builder hasn't picked it up — check builder's Construction priority, not haulers.
- **get_resources reads the stockpile zone only.** Materials delivered to blueprint sites and loose items are invisible to it. Use get_resource_readout for map totals and summary lists count STACKS, not units.
- **list_things truncates at ~300 results without `confirm:true`; `summary:true` counts stacks not units.**
- **Trade requires the negotiator ADJACENT to the trader**; sick/resting negotiators wander off mid-deal. Verify `list_trade` active right before `trade_action accept`.
- **Manhunter animals chew doors and smash furniture** (they killed our heater and a wall). After any raid: build_check for holes, re-seal rooms, sweep_forbidden for dropped gear.
- **Rooms without a working heater in tundra kill in days** (hypothermia → frostbite → lost parts). Verify power gain AND fuel AND the heater actually exists as a building (not a blueprint).
- **Fueled buildings need fuel hauled in** (wood-fired generator 75 wood, fueled stove/campfire/smithy). "producingCount 0" = no fuel; force with order_pawn "Prioritize refueling".
- **Crops die below 0C.** Tundra: hunt + pemmican, not freezers.
- **Trade caravans sell almost nothing useful**; shaman/outlander stock is thin. Buy neurotrainer pills, penoxycyline, medicine, steel on sight.
- **MCP quirks**: responses may arrive SSE-framed (rw.py handles it); get_status `time` key absent at main menu; `time` KeyError means no colony loaded.

## Combat

- Order shooting with `order_pawn {"command":"Fire at X"}` — plain "attack" picks MELEE for armed shooters.
- Draft everyone on threat; Kimmy (Social) never fights — she's the warden/recruiter.
- Manhunter/hare kills: after downed, execute with melee order for the meat, then sweep_forbidden (kills are often auto-forbidden).

## Notifications

- Letters are a to-do list: dismiss with `read_letter {"id":X,"dismiss":true}` the moment the thing is handled. Stale letters hide live ones.
- Read unknown-event letters before dismissing — "Cargo pods" letters mean free supplies somewhere in the fog.
- Keep threat letters (berserk, manhunter) until the threat is gone.

## Current crisis protocol (starvation spiral)

1. sweep_forbidden.
2. Corpses → dump stockpile → butcher bill (forever) → stove cook bill (target ~2 days food).
3. Stove needs wood fuel — check food_report fuel lines.
4. If wildlife = none and corpses = none: buy food from any caravan; if none: everyone eats raw anything edible; draft-order hauls.
5. Re-sow crops only when outdoor temp > 6C (tundra: summer only).

## War doctrine (Connor's goal: erase all 98 settlements)

- Recruit every captured raider (Kimmy warden). Prisoner needs: bed marked for prisoners, food, warden chats.
- Smithy weapon bills: gladius/mace/bow now; machining table unlocks guns after Machining research.
- Caravan raids nearest-first: Biarga Hill (29 tiles) → Banzo → hostile Ashope. Carry pemmican, tents of medicine, everyone armed.
- Winter attacks favored: enemy raiders arrive frozen and starving.
