# Colony notes

These are the facts and lessons that still hold. The old journal, playbook and plan are in `archive/`.

## The game

- Colony "Southern Paunberium" on the map "Thiworth", a 250 by 250 tundra map.
- Storyteller Randy Random, difficulty Blood and Dust, Commitment mode. There are no reloads.
- Winter on this map goes down to -38C.
- Goal, set by Connor on day 6: destroy every settlement on the world map. The ship plan is on hold. Survive the winter first.

## Colonists

- Gin "Tsao" Tsao Mao (`Human300`): Plants 9, Intellectual 9, Melee 7. Pessimist. Construction 2.
- Szilard McDaniel (`Human45697`): Mining 11, Shooting 10, Construction 4. Optimist. He has a go-juice addiction, so buy go-juice from traders when you can.
- Kimmy, Mila and Borinwang died in Septober of hunger, cold and a berserk break. Mila's corpse is still unburied.

## Base

- The barracks is room 93, at cell 125,130, with one wooden door.
- A heater frame stands at 131,133. The heater needs a builder with Construction above 4, and nobody has that yet.
- The wood-fired generator at 134,133 burns wood.

## Lessons

- Items that land in the colony from drop pods, kills or trades can start forbidden. `rw state` lists them with an allow command.
- `inspect_thing` shows the "Allow" toggle on allowed items too. `active: false` means the item is forbidden. Use the `forbidden` field of `list_unmanaged_items` instead.
- A drafted colonist cannot start a mental break. Draft a colonist who is close to a break, and undraft them to eat or sleep.
- A colonist can eat a raw corpse. Run `order_pawn` with the corpse as `targetId` and pick the "Consume" option.
- `order_pawn` with the command "attack" makes shooters use melee. Use the "Fire at" option.
- A trade opens only when the negotiator stands next to the trader. Check `list_trade` right before `trade_action accept`.
- The game hides why a pawn will not build something. Only the tooltip says it, so take a screenshot.
- Work priority reads return wrong values. Trust the jobs you see colonists doing.
- Colonists sleep and relax from about 22h to 6h. Idle colonists at night are normal.
- Crops die below 0C. On this map, food comes from hunting and traders.
- Keep clothes on colonists in cold weather.
- Work type names are `Firefighter` and `PlantCutting`. `manage_area` takes `op`, not `action`.
