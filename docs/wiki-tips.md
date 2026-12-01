# RimWorld numbers and rules for the agent

Source for every fact: the official RimWorld wiki, https://rimworldwiki.com, read on 2026-11-30. Wiki pages track the current game (1.5/1.6). Where a page says it was last checked on an older version, the line says so. Values marked "calculated" are my arithmetic on wiki numbers, not wiki text.

Written for: tundra map, 2 colonists, Blood and Dust difficulty, fall, about -20 C.

## Quick numbers

| Fact | Value | Link |
|---|---|---|
| Food one adult needs per day | 1.6 nutrition (about 32 raw items, or 2 simple meals, or 32 pemmican) | [Saturation](https://rimworldwiki.com/wiki/Saturation#Saturation_changes), [Food](https://rimworldwiki.com/wiki/Food) |
| One raw item (meat, berries, rice, corn, potato) | 0.05 nutrition | [Food](https://rimworldwiki.com/wiki/Food) |
| Simple meal | 0.9 nutrition, made from 0.5 nutrition of raw food, no cooking skill needed | [Simple meal](https://rimworldwiki.com/wiki/Simple_meal) |
| Time from full stomach to 0% saturation | 22.5 hours | [Saturation](https://rimworldwiki.com/wiki/Saturation#Saturation_changes) |
| Malnutrition growth at 0% saturation | 1.51% to 2.265% per hour (1.5.4062 and later); death at 100% | [Malnutrition](https://rimworldwiki.com/wiki/Malnutrition) |
| One berry bush harvest | 10 berries = 0.5 nutrition = 7.5 hours of food for one colonist (calculated) | [Berry bush](https://rimworldwiki.com/wiki/Berry_bush) |
| Hypothermia starts | 10 C below the pawn's minimum comfortable temperature | [Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia) |
| Unclothed human minimum comfortable temperature | 16 C, so hypothermia starts below 6 C | [Minimum Comfortable Temperature](https://rimworldwiki.com/wiki/Minimum_Comfortable_Temperature) |
| Unclothed human at -20 C | dead from hypothermia in about 14.3 hours (calculated) | [Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia) |
| Cloth parka (normal quality) | lowers minimum comfortable temperature by 36 C | [Parka](https://rimworldwiki.com/wiki/Parka) |
| Campfire | 20 wood to build, burns 10 wood/day, holds 20 wood, heats a closed room to at most 28 C | [Campfire](https://rimworldwiki.com/wiki/Campfire#Summary) |
| Heater | needs Construction 5, 50 steel + 1 component, 175 W, Electricity research (1600 points) | [Heater](https://rimworldwiki.com/wiki/Heater), [Research](https://rimworldwiki.com/wiki/Research#Electricity) |
| Wood-fired generator | needs Construction 4, 100 steel + 2 components, burns 22 wood/day, makes 1000 W | [Wood-fired generator](https://rimworldwiki.com/wiki/Wood-fired_generator#Summary) |
| Pine or birch tree | 27 wood at full growth; "Chop wood" only marks trees at 40% growth or more | [Pine tree](https://rimworldwiki.com/wiki/Pine_tree), [Chop wood](https://rimworldwiki.com/wiki/Chop_wood) |
| Deconstruct refund | 50% of build cost, odd numbers round up or down at random | [Deconstruct](https://rimworldwiki.com/wiki/Deconstruct) |
| Mental break thresholds (mood bar) | minor under 35%, major under 20%, extreme under 5% | [Mental break](https://rimworldwiki.com/wiki/Mental_break#Thresholds) |
| Mean days between breaks while under threshold | minor 4, major 0.8, extreme 0.5 | [Mental break](https://rimworldwiki.com/wiki/Mental_break#Severity) |
| Base mood on Blood and Dust | 27 (default is 32) | [Mood](https://rimworldwiki.com/wiki/Mood#Difficulty) |
| Go-juice addiction | 11.1 days without a dose to clear it; withdrawal costs -22 mood | [Go-juice](https://rimworldwiki.com/wiki/Go-juice#Withdrawal) |
| Raid threat scale on Blood and Dust | 1.55; smallest possible raid is 35 points | [Raid points](https://rimworldwiki.com/wiki/Raid_points#Difficulty) |
| First raid with Cassandra Classic | one raider on day 5, hour 15 | [Cassandra Classic](https://rimworldwiki.com/wiki/Cassandra_Classic) |

## 1. Food

### Nutrition and daily need

- Raw food gives 0.05 nutrition per unit. Prepared meals give 0.9 (simple, fine, nutrient paste) or 1.0. ([Food](https://rimworldwiki.com/wiki/Food#Summary))
- An adult human loses 1.6 nutrition per day and can hold 1.0. ([Saturation](https://rimworldwiki.com/wiki/Saturation#Saturation_changes), [Human](https://rimworldwiki.com/wiki/Human))
- Per day that is about 2 simple meals, 32 pemmican, or 32 raw units per colonist. ([Saturation](https://rimworldwiki.com/wiki/Saturation#Overeating))
- Two colonists need 3.2 nutrition per day, about 64 raw items or 4 simple meals (calculated).
- Pawns go to eat when saturation reaches about 30%. A simple meal eaten then wastes up to 0.2 nutrition. ([Saturation](https://rimworldwiki.com/wiki/Saturation#Overeating))
- Saturation stages for a human with no food: Fed to 25% takes 11.25 h, Hungry (25% to 12.5%) 3.75 h, Ravenously hungry (12.5% to 0%) 7.5 h. ([Saturation](https://rimworldwiki.com/wiki/Saturation#Saturation_changes))
- Mood: Hungry -6, Ravenously hungry -12. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- Drafted pawns stay where ordered and ignore their needs entirely. They do not eat. ([Drafting](https://rimworldwiki.com/wiki/Drafting#Summary))

### Items

- Simple meal: costs 0.5 nutrition of raw food (10 raw units), gives 0.9. That is 180% of the raw value. Rots in 4 days. A batch of 4 costs 2 nutrition. Cooking at a campfire doubles the work. ([Simple meal](https://rimworldwiki.com/wiki/Simple_meal))
- Pemmican: 0.05 nutrition per unit, 16 units from 10 raw units (160%), rots in 70 days, no minimum cooking skill. 18 pemmican fill as much as one simple meal. Needs half meat, half vegetable. Campfire cooking takes twice as long. ([Pemmican](https://rimworldwiki.com/wiki/Pemmican))
- Nutrient paste meal: 0.9 nutrition from 0.3 nutrition of raw food (6 units), no food poisoning, mood -4. Needs a dispenser and research. ([Food](https://rimworldwiki.com/wiki/Food#Food_preparation), [Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- Raw meat: 0.05 nutrition, rots in 2 days above 0 C. ([Raw food](https://rimworldwiki.com/wiki/Raw_food))
- Berries: 0.05 nutrition, rot in 14 days, 2% food poisoning, no raw-food mood penalty. ([Berries](https://rimworldwiki.com/wiki/Berries))
- Rice 40 days, corn 60 days, potatoes 30 days shelf life. ([Raw food](https://rimworldwiki.com/wiki/Raw_food))
- Eating raw food (meat, grains) gives mood -7. Eating without a table gives -3. Fine meal +5, lavish meal +12, and the two add. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- Food below 0 C never spoils. Between 0 and 10 C it spoils slower. A pawn can eat food at any point before it rots with no ill effect. Food left outdoors without a roof still loses hit points. ([Food](https://rimworldwiki.com/wiki/Food#Degradation), [Temperature](https://rimworldwiki.com/wiki/Temperature#Temperature_thresholds))
- Food that rots just vanishes. It does not poison anyone. ([Food](https://rimworldwiki.com/wiki/Food#Degradation))

### Malnutrition

- It starts when saturation hits 0%. Severity rises 1.51% to 2.265% per hour, fixed per pawn. At 100% the pawn dies. That is 44 to 66 hours after saturation hits 0%. ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition))
- Counting the 22.5 hours to reach 0%, the longest a human survives from a full stomach is about 67 to 89 hours (calculated). The Saturation page says 72.5 hours using a flat 2% per hour, which is the pre-1.5.4062 style figure. ([Saturation](https://rimworldwiki.com/wiki/Saturation#Malnutrition))
- Stages by severity, with the effect on mood and consciousness: ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition#Stages))

| Stage | Severity | Consciousness | Mood |
|---|---|---|---|
| Trivial | 0 to 0.19 | -5% | -20 |
| Minor | 0.2 to 0.39 | -10% | -26 |
| Moderate | 0.4 to 0.59 | -20% | -32 |
| Severe | 0.6 to 0.79 | -30% | -38 |
| Extreme | 0.8 to 0.99 | max 10% | -44 |

- Malnutrition raises social fight chance and hunger rate. A malnourished pawn's wounds do not heal. ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition))
- After eating, severity falls at the same rate it rose, and hunger stays raised (+50% to +60% food need) until it is gone. ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition#Stages), [Saturation](https://rimworldwiki.com/wiki/Saturation#Malnutrition))
- A malnourished pawn eats anything not forbidden to them, including raw food and corpses. ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition))

### Food poisoning

- Raw food: flat 1% to 4% chance, most are 2%. Eating a corpse directly: 5%. ([Ailments](https://rimworldwiki.com/wiki/Ailments#Food_poisoning))
- Cooked meals roll twice: once on kitchen cleanliness (0% at cleanliness -2 or better, up to 5% at -5), once on the cook's skill: ([Ailments](https://rimworldwiki.com/wiki/Ailments#Food_poisoning))

| Cooking skill | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 to 20 |
|---|---|---|---|---|---|---|---|---|---|---|
| Chance | 5% | 4% | 3% | 2% | 1.5% | 1% | 0.5% | 0.25% | 0.15% | 0.1% |

- If a batch is poisoned, every item in that batch is poisoned. Outdoor cooking uses a 2% default for the kitchen roll. ([Ailments](https://rimworldwiki.com/wiki/Ailments#Food_poisoning))
- Poisoning lasts 24 hours: 4 h mild (consciousness x60%), 16 h crippling (consciousness x50%, moving x50%, pain +40%, eating speed x30%), 4 h mild. Vomiting interrupts eating, so a poisoned pawn can slide into malnutrition. ([Ailments](https://rimworldwiki.com/wiki/Ailments#Food_poisoning))
- Nutrient paste never poisons. ([Food](https://rimworldwiki.com/wiki/Food#Raw_food))

### Berries and plants

- A mature berry bush gives 10 berries. After harvest its growth resets to 30%. Base grow time 6 days, about 11 days in normal soil because plants rest at night (the 30% reset means about 7.8 days to regrow, calculated). Needs 50% fertility. Cannot be planted by the player. ([Berry bush](https://rimworldwiki.com/wiki/Berry_bush))
- Tundra spawns berry bushes at commonality 0.07, which is rare. The biome has 20 to 0 growing days. ([Tundra](https://rimworldwiki.com/wiki/Tundra))
- Plants grow at full speed from 6 C to 42 C. Below 6 C growth speed falls in a straight line to zero at 0 C. Colonists will not sow when it is too cold. ([Plants](https://rimworldwiki.com/wiki/Plants#Growth_rate_factors))
- A mature berry bush that has gone leafless in the cold can still be harvested. ([Plants](https://rimworldwiki.com/wiki/Plants))
- Harvesting wild plants is done by the "Plant cut" work type. Domestic crops use "Grow". ([Work](https://rimworldwiki.com/wiki/Work#Plant_cut))

### Hunting

- Mark animals in the Wildlife tab. The hunter needs a ranged weapon and the Hunt work type on. Hunters only hunt inside their allowed area. ([Hunt](https://rimworldwiki.com/wiki/Hunt))
- Hit animals may turn manhunter against nearby humans. The chance is higher at close range (three times for close attacks). If one turns, others of its species within 25 tiles can join. ([Hunt](https://rimworldwiki.com/wiki/Hunt), [Animals](https://rimworldwiki.com/wiki/Animals#Aggression))
- The game shows a warning when you mark an animal that can take revenge. ([Hunt](https://rimworldwiki.com/wiki/Hunt))
- Revenge chance on harm, from each animal's wiki page. Several of these pages were last checked on 1.3, so treat them as the 1.5/1.6 values only if the in-game warning agrees.

| Animal | Revenge | Meat (units) | Link |
|---|---|---|---|
| Elk | 0% | 294 | [Elk](https://rimworldwiki.com/wiki/Elk) |
| Deer | 0% | 168 | [Deer](https://rimworldwiki.com/wiki/Deer) |
| Hare, snowhare | 0% | 31 | [Hare](https://rimworldwiki.com/wiki/Hare), [Snowhare](https://rimworldwiki.com/wiki/Snowhare) |
| Wild boar | 0% | 119 | [Wild boar](https://rimworldwiki.com/wiki/Wild_boar) |
| Caribou | 10% | 140 | [Caribou](https://rimworldwiki.com/wiki/Caribou) |
| Muffalo | 10% | 336 | [Muffalo](https://rimworldwiki.com/wiki/Muffalo) |
| Lynx, cougar | 50% | 84 (lynx) | [Lynx](https://rimworldwiki.com/wiki/Lynx), [Cougar](https://rimworldwiki.com/wiki/Cougar) |
| Grizzly bear, polar bear | 50% | 301 | [Grizzly bear](https://rimworldwiki.com/wiki/Grizzly_bear), [Polar bear](https://rimworldwiki.com/wiki/Polar_bear) |
| Megasloth | 50% | 560 | [Megasloth](https://rimworldwiki.com/wiki/Megasloth) |
| Timber wolf, arctic wolf | 100% | 119 | [Timber wolf](https://rimworldwiki.com/wiki/Timber_wolf), [Arctic wolf](https://rimworldwiki.com/wiki/Arctic_wolf) |
| Wolverine | 100% | 98 | [Wolverine](https://rimworldwiki.com/wiki/Wolverine) |
| Thrumbo | 100% | 560 | [Thrumbo](https://rimworldwiki.com/wiki/Thrumbo) |

- Tundra herds are elk, caribou, muffalo, hare, snowhare (all common, commonality 2). Predators are rare (0.07). ([Tundra](https://rimworldwiki.com/wiki/Tundra#Fauna))
- Elk: 0% revenge chance per its wiki page (checked on 1.3). It is a good first target. One elk is 294 meat units = 14.7 nutrition, about 9 colonist-days (calculated).
- Butchering needs a butcher spot or butcher table, done by the Cook work type. Meat rots in 2 days unless it is below 0 C. Rotten corpses cannot be butchered or eaten. A corpse rots after 2.5 days above 0 C. ([Work](https://rimworldwiki.com/wiki/Work#Cook), [Corpse](https://rimworldwiki.com/wiki/Corpse#Rotten_corpses))
- A damaged corpse gives 66% of the meat. Animals slaughtered by a colonist, or downed without injury and then executed, are not penalised. Shooting an animal damages it. ([Corpse](https://rimworldwiki.com/wiki/Corpse#Butchering_.26_shredding))

### Cannibalism

- Raw human meat: mood -20 (on top of -7 for raw food). Cooked into meals, including paste: -15. ([Human meat](https://rimworldwiki.com/wiki/Human_meat#Summary))
- Pawns with the Cannibal trait get +20 raw and +15 cooked instead. ([Human meat](https://rimworldwiki.com/wiki/Human_meat#Summary))
- Butchering a human: -6 mood for the whole colony (does not stack) and another -6 for the butcher (stacks). ([Human meat](https://rimworldwiki.com/wiki/Human_meat#Summary))
- Eating a corpse directly: mood -12 plus the cannibalism penalty for human corpses, and 5% food poisoning. ([Corpse](https://rimworldwiki.com/wiki/Corpse#Organic_corpses))
- Seeing a corpse within 5 tiles: -4, worse if rotten. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts), [Corpse](https://rimworldwiki.com/wiki/Corpse#Organic_corpses))
- Human meat given to carnivorous animals, raw or as kibble, is not cannibalism and they do not mind. ([Human meat](https://rimworldwiki.com/wiki/Human_meat#Analysis))

## 2. Cold

### Hypothermia

- It starts when the air is 10 C below the pawn's minimum comfortable temperature. Growth per 60 ticks is the larger of 0.00075 and (degrees below comfort - 10) x 0.0000645. At 100% severity the pawn dies. ([Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia))
- Hours to death at a given gap between comfort limit and air temperature (gap = comfort limit minus air): ([Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia))

| Gap | Hours to 100% |
|---|---|
| 10 to 20 | 32 |
| 25 | 24.8 |
| 36 | 14.3 |
| 50 | 9.3 |
| 100 | 4.1 |

- Stages: ([Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia))

| Severity | Stage | Effects |
|---|---|---|
| over 0.04 | Shivering | consciousness -5%, manipulation -8% |
| over 0.20 | Minor | consciousness -10%, manipulation -20%, moving -10% |
| over 0.35 | Serious | consciousness -20%, manipulation -50%, moving -30%, pain +15% |
| over 0.62 | Extreme | consciousness max 10%, pain +30% |
| 1.00 | Death | |

- Recovery out of the cold takes about 3.6 hours in total. ([Ailments](https://rimworldwiki.com/wiki/Ailments#Hypothermia))
- Mood from cold (air below comfort): Chilly -4, Cold -8, Numbing cold -12, Absolutely freezing -16. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts))

### Frostbite

- A pawn can take frostbite damage when hypothermia severity reaches 37% and the air is 0 C or colder. Higher severity raises the chance. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Creatures))
- Frostbite wounds have a 25% chance of infection if left untreated, and a frostbitten part can be lost ("Lost to frostbite"). Tend them. ([Injury](https://rimworldwiki.com/wiki/Injury), [Health Difficulties](https://rimworldwiki.com/wiki/Health_Difficulties))

### Clothing

- Each worn item lowers the minimum comfortable temperature by its cold insulation. Values add up across layers. Items never raise it. ([Minimum Comfortable Temperature](https://rimworldwiki.com/wiki/Minimum_Comfortable_Temperature#Factors))
- Quality multiplies insulation: awful x0.8, poor x0.9, normal x1, good x1.1, excellent x1.2, masterwork x1.5, legendary x1.8. ([Insulation - Cold](https://rimworldwiki.com/wiki/Insulation_-_Cold))
- Normal quality, in C of extra cold tolerance. Check the pawn's Gear tab for the real number. ([Parka](https://rimworldwiki.com/wiki/Parka), [Jacket](https://rimworldwiki.com/wiki/Jacket), [Duster](https://rimworldwiki.com/wiki/Duster), [Tribalwear](https://rimworldwiki.com/wiki/Tribalwear), [Tuque](https://rimworldwiki.com/wiki/Tuque), [Pants](https://rimworldwiki.com/wiki/Pants), [T-shirt](https://rimworldwiki.com/wiki/T-shirt))

| Item | Cloth | Plain leather | Muffalo wool |
|---|---|---|---|
| Parka | 36 | 32 | 56 |
| Jacket | 14.4 | 12.8 | 22.4 |
| Duster | 10.8 | 9.6 | 16.8 |
| Tribalwear | 9.9 | 8.8 | 15.4 |
| Tuque | 9 | n/a | 14 |
| Pants | 3.6 | 3.2 | 5.6 |
| T-shirt | 3.96 | 3.52 | 6.16 |

- Parka, jacket, duster, tuque, pants and T-shirt need the Complex clothing research (600 points) and a tailor bench. Parka costs 80 cloth or leather and 8000 work. Tribalwear costs 60 and 1800 work, needs no research, and can be made at a crafting spot. ([Parka](https://rimworldwiki.com/wiki/Parka), [Tribalwear](https://rimworldwiki.com/wiki/Tribalwear), [Research](https://rimworldwiki.com/wiki/Research#Complex_clothing))
- Worked example (calculated from the table and formula above): comfort limit 16 C minus gear.

| Outfit (cloth) | Comfort limit | Hypothermia starts below | Hours to death at -20 C |
|---|---|---|---|
| Nothing | 16 | 6 | 14.3 |
| T-shirt + pants | 8.4 | -1.6 | 20.2 |
| Tribalwear | 6.1 | -3.9 | 23.1 |
| Jacket | 1.6 | -8.4 | 32 |
| Parka only | -20 | -30 | none |
| Parka + pants + T-shirt + tuque | -36.6 | -46.6 | none |

- A normal cloth parka alone is enough to stop hypothermia at -20 C. An awful-quality cloth parka gives 28.8 (comfort -12.8): no hypothermia at -20 C, but the pawn is 7.2 C under comfort and gets the mood penalty (calculated).
- Sleeping in a room under 16 C gives "Slept in the cold" -4 whatever the pawn wears. The mood check ignores clothing. ([Heater](https://rimworldwiki.com/wiki/Heater#Analysis), [Temperature](https://rimworldwiki.com/wiki/Temperature#Creatures), [Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- Work benches run at 70% speed below 10 C. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Temperature_thresholds))

### Heat sources

- Campfire: 20 wood to build. It burns 10 wood per day (more when unroofed in rain or snow: 10 + 0.0006 x 60000 = 46 per day), holds 20 wood so runs 2 days full, heats at 21 heat per second to a ceiling of 28 C. It only warms an enclosed room, not the outdoors. Deconstructing it refunds no wood. A hauler must refuel it. ([Campfire](https://rimworldwiki.com/wiki/Campfire#Summary))
- Heater: 175 W while heating, about 17 W when idle. Target defaults to 21 C. 21 heat per second, same as a campfire. Needs a closed, mostly roofed room. Needs power. ([Heater](https://rimworldwiki.com/wiki/Heater#Summary))
- Heater tests on the wiki: with -17 C outside, one heater set to 20 C holds a room with a 9x9 outside size; set to 10 C it holds 11x11. ([Heater](https://rimworldwiki.com/wiki/Heater#Summary))
- Theory: one heater adds about 1800 K to one tile, so a 50-tile room gets about 36 K above the surroundings before heat loss. ([Heater](https://rimworldwiki.com/wiki/Heater#Summary))
- Fueled stove adds 4 heat/s, electric stove 3, smelter 9 heat/s, crematorium 12 heat/s while working. A wood-fired generator adds 6 heat/s. Steam geyser heats a roofed room for free. Colonists give off about 1.25 heat per body size. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Incidental_heat), [Wood-fired generator](https://rimworldwiki.com/wiki/Wood-fired_generator#Summary))
- Last resort with no wood and no heater: the wiki says molotovs or incendiary launchers fired at an empty spot, or burning spare corpses and rags, add heat. Fire spreads fast and can burn the base. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Fire_weapons))

### Room size and heat loss

- Smaller rooms warm faster. A square room loses heat slower than a long thin one of the same area. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Thermodynamics))
- A room with a quarter or more of its tiles unroofed matches the outdoor temperature. Outdoor areas always match the outside. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Roofs))
- Open doors and vents equalise temperature with the other side. Two layers of wall insulate fully; a third adds nothing. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Thermodynamics))
- Heat loss through walls depends on the number of "equalization squares" two tiles in from each wall, so a compact square room loses least. ([Temperature](https://rimworldwiki.com/wiki/Temperature#Walls))

## 3. Wood

### Trees

- Pine and birch: 27 wood at full growth, 20 days base growth (about 36.9 real days because trees only grow part of the day). Sowing needs Plants skill 6. ([Pine tree](https://rimworldwiki.com/wiki/Pine_tree), [Trees](https://rimworldwiki.com/wiki/Trees#Farming))
- "At 40% growth, it is possible to obtain 50% of their yield." The "Chop wood" order only marks trees that have reached 40% growth. A sapling below that is not marked, so it gives no wood. ([Trees](https://rimworldwiki.com/wiki/Trees#Harvest), [Chop wood](https://rimworldwiki.com/wiki/Chop_wood))
- 40% of 36.9 real days is about 14.8 days (calculated). At 40% a pine gives about 13 wood, at 100% 27.
- "Cut plants" can remove a young tree. The wiki does not say it gives wood, so do not use it to get wood. ([Chop wood](https://rimworldwiki.com/wiki/Chop_wood))
- Only pawns with the Plant cut work type chop wood. Chopping takes 800 work units per tree (13 seconds at normal speed). ([Chop wood](https://rimworldwiki.com/wiki/Chop_wood), [Pine tree](https://rimworldwiki.com/wiki/Pine_tree))
- Trees stop growing below 0 C and above 58 C. They cannot grow under a roof. ([Trees](https://rimworldwiki.com/wiki/Trees#Temperature))
- A cut tree leaves a stump that vanishes in a few days. ([Trees](https://rimworldwiki.com/wiki/Trees#Harvest))
- Wood on the ground barely deteriorates (0.25 HP per day), so leave it outside if you must. Fire is the real risk. ([Wood](https://rimworldwiki.com/wiki/Wood#Summary))
- Tundra trees: pine 0.08, birch 0.08, gray pine 0.08 commonality. Grass 3.6. ([Tundra](https://rimworldwiki.com/wiki/Tundra#Flora))

### Deconstruction

- Deconstructing a building returns 50% of its build cost. Odd counts round up or down by coin flip. A wall of 5 wood returns 2 or 3. Items land on the tile where the building stood. ([Deconstruct](https://rimworldwiki.com/wiki/Deconstruct))
- Some buildings return 100% and some return nothing. A campfire returns nothing. ([Deconstruct](https://rimworldwiki.com/wiki/Deconstruct), [Campfire](https://rimworldwiki.com/wiki/Campfire#Summary))
- Deconstruct is done by the Construct work type and runs after building jobs. Give a direct order for urgent ones. ([Deconstruct](https://rimworldwiki.com/wiki/Deconstruct), [Work](https://rimworldwiki.com/wiki/Work#Construct))
- Ruins found on the map can be deconstructed for free building materials. ([Deconstruct](https://rimworldwiki.com/wiki/Deconstruct))

### Wood-fired generator

- Burns 22 wood per day whether or not the power is used. Holds 75 wood, which runs 3.27 days. Makes 1000 W. When switched off it burns nothing. ([Wood-fired generator](https://rimworldwiki.com/wiki/Wood-fired_generator#Summary))
- Cost: 100 steel, 2 components, Construction skill 4, Electricity research. ([Wood-fired generator](https://rimworldwiki.com/wiki/Wood-fired_generator), [Skills](https://rimworldwiki.com/wiki/Skills#Construction))
- One heater on a generator costs about 3.85 wood per day (22 x 175 / 1000, calculated). A campfire burns 10 per day. Several heaters on one generator beat several campfires. ([Wood-fired generator](https://rimworldwiki.com/wiki/Wood-fired_generator#Wood_powered_appliances))
- Hauling work refuels it. A generator keeps burning during a solar flare. ([Work](https://rimworldwiki.com/wiki/Work#Haul), [Temperature](https://rimworldwiki.com/wiki/Temperature#Generators))

## 4. Mood and mental breaks

### Thresholds

- Mood is a bar from 0 to 100%. A normal pawn has break lines at 35% (minor), 20% (major) and 5% (extreme). Traits move them. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Thresholds), [Mood](https://rimworldwiki.com/wiki/Mood#Mechanics))
- Under a line, the mean time between breaks of that level is 4 days (minor), 0.8 days (major) and 0.5 days (extreme). ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Severity))
- Mood target = difficulty base mood + all thoughts. Base mood: Peaceful and Community builder 42, Adventure story 37, Strive to survive 32, Blood and dust 27, Losing is fun 22. ([Mood](https://rimworldwiki.com/wiki/Mood#Difficulty))
- Colony wealth sets an expectation bonus: wealth 0 to 15,000 gives +30, 15,000 to 31,000 gives +24, 31,000 to 81,000 gives +18, 81,000 to 182,000 gives +12. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts#Expectation_moodlets))
- Example (calculated): a new Blood and Dust colonist with no other thoughts sits at 27 + 30 = 57. Hungry -6 and Cold -8 take that to 43. Ravenously hungry -12 and Absolutely freezing -16 take it to 29, under the minor line.
- The bar moves toward the target at most +12 per hour up and -8 per hour down. While a pawn sleeps the bar stays put and break risk pauses. ([Mood](https://rimworldwiki.com/wiki/Mood#Mechanics))
- A pawn must be awake and able to move to have a break. ([Mood](https://rimworldwiki.com/wiki/Mood#Extreme_measures))

### Break types

Durations are the wiki's recovery windows in ticks (60,000 ticks = 1 day). ([Mental break](https://rimworldwiki.com/wiki/Mental_break))

| Level | Break | What it does | Lasts |
|---|---|---|---|
| Minor | Food binge | eats stored food ignoring food rules; only possible with more than 10 nutrition stockpiled | 0.4 to 0.75 d, ends at bedtime |
| Minor | Sad wander | wanders, no harm | 0.67 to 1 d |
| Minor | Hide in room | stays in own bedroom, skips needs | 0.67 to 1 d |
| Minor | Insulting spree | insults others, lowers their mood, may start a fight; needs 2 other colonists | 0.4 to 0.75 d |
| Major | Psychotic wandering (daze) | wanders aimlessly, can ignore food restrictions | 1.2 to 1.5 d (or a short version) |
| Major | Social drug binge | takes beer, joints, tea, ambrosia; only if you have them | 0.67 to 1 d |
| Major | Tantrum / targeted / bedroom | punches buildings; targeted one destroys a chosen building or stack | 0.1 to 1 d |
| Major | Sadistic rage | beats prisoners | |
| Major | Corpse obsession | digs a corpse out of a grave and drops it somewhere busy | 0.8 to 1.2 d |
| Extreme | Berserk | melee attacks any creature nearby | 0.67 to 1 d |
| Extreme | Hard drug binge | takes flake, yayo, go-juice, wake-up; overdose and addiction risk | 0.67 to 1 d |
| Extreme | Catatonic breakdown | pawn collapses, must be rescued | 1.7 to 5 d |
| Extreme | Murderous rage | attacks a colonist or prisoner until dead | 1.67 d |
| Extreme | Run wild | leaves to live as an animal; lasts until tamed | indefinite |
| Extreme | Give up and leave | leaves the map; never with 7 or fewer colonists | |
| Extreme | Jailbreaker, Slaughterer | frees a prisoner, kills tame animals | |

- Psychotic wandering: the pawn "wanders around aimlessly, eventually recovering on their own". It can ignore food restrictions, which with 2 colonists can starve the colony. Arrest is allowed if the pawn is in danger. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Psychotic_wandering_.28Daze.29))
- Corpse obsession: needs a filled grave or sarcophagus and a pawn with working hands. The break ends once the corpse is dropped. It can give "Observed corpse" mood debuffs to everyone who sees it, and a colony-wide "Colonist left unburied" -10 if the corpse was a colonist. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Corpse_obsession), [Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- With a population of 2: murderous rage and run wild are 10 times less likely. Both rise to normal at 7 colonists. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Murderous_rage))
- Catharsis: after a break ends on its own the pawn gets +40 mood for 3 days. Stopping the break by arrest or downing skips it (berserk is the exception). ([Thoughts](https://rimworldwiki.com/wiki/Thoughts#Catharsis), [Mental break](https://rimworldwiki.com/wiki/Mental_break#Aftermath))
- A broken pawn shows green in the colonist bar and you cannot control them. They may walk into restricted areas, eat restricted food and use forbidden doors. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#During))

### Ending a break

- Arrest the pawn (a drafted colonist does it). It can fail and make the pawn go berserk. Arrest turns them into a prisoner until released, and releasing gives "Was imprisoned" -6 for 12 days. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#During), [Drafting](https://rimworldwiki.com/wiki/Drafting#Capabilities))
- Berserk can only be stopped by downing the pawn. Fists or a blunt weapon are least likely to kill. Painstopper or go-juice make this fail. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#During))
- Murderous rage: an arrest attempt that fails turns it into berserk, which is safer for the victim. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Murderous_rage))
- Bedroom tantrum: unassign the bed (set it to prisoner or slave) and the pawn stops after one hit. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Bedroom_tantrum))

### Drafting and breaks

- Drafting does not prevent a break. A mental break ends the draft, and a pawn in a break cannot be drafted. ([Drafting](https://rimworldwiki.com/wiki/Drafting#Summary))
- Drafted pawns ignore needs. Their hunger, tiredness and pain keep dragging mood down, and the wiki warns that even a minor break can pull a drafted pawn out of position. ([Drafting](https://rimworldwiki.com/wiki/Drafting#Tips))
- A drafted pawn left alone with no threat and no orders is undrafted after 10,000 ticks (about 4 hours). ([Drafting](https://rimworldwiki.com/wiki/Drafting#Summary))
- Undrafted pawns must be drafted before they can arrest, tend with carried medicine, rescue, or douse fire. ([Drafting](https://rimworldwiki.com/wiki/Drafting#Capabilities))

### Fast mood fixes

- Send the pawn to bed. Break risk pauses while asleep. Works for some hours until rest is full. ([Mood](https://rimworldwiki.com/wiki/Mood#Extreme_measures))
- Fix the biggest penalties first: Hungry -6 or -12, malnutrition -20 or worse, cold -4 to -16, Naked -6, Tattered apparel -5, raw food -7, no table -3. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts), [Malnutrition](https://rimworldwiki.com/wiki/Malnutrition))
- Eat a fine meal (+5) or lavish meal (+12). Fine needs Cooking skill 6. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts), [Simple meal](https://rimworldwiki.com/wiki/Simple_meal))
- Social drugs: smokeleaf +13, psychite tea +12, beer +20 when drunk, ambrosia +5. Chance of a new addiction per dose: tea 2%, joint 2%, beer 1%, ambrosia 1%. Flake and yayo give +35 and are hard drugs. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts), [Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction))
- Bury or remove corpses in sight: "Observed corpse" -4, rotting -6. ([Thoughts](https://rimworldwiki.com/wiki/Thoughts))
- Go-juice gives +5 while high, but see the addiction section. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Go-juice_high))

## 5. Drugs and go-juice

- Go-juice high (per dose): mood +5, pain x10%, consciousness +20%, sight +35%, moving +50%. One dose adds 0.5 severity and the high falls 0.75 per day, so a dose lasts 16 hours by that formula (the Drugs page table says 16.7). Also +40% rest. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Go-juice_high))
- Each dose has a 2.6% chance of causing addiction, no safe interval. 0.5% chance of a major overdose per dose; the dose adds 0.18 to 0.35 overdose severity. Overdose over 0.5 gives vomiting and half consciousness; over 0.75 downs the pawn and kills in about 3 days. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Upon_injection), [Drugs](https://rimworldwiki.com/wiki/Drugs#Overdose))
- Wait at least 4.8 hours between the first and second dose to avoid a minor overdose (overdose severity falls 1 per day). ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Analysis), [Drugs](https://rimworldwiki.com/wiki/Drugs#Effects))
- Go-juice does not build tolerance in current versions. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Tolerance))
- The page says it was last checked on 1.3.3387. Its balance change was in 1.1. No later change is listed.

### Addiction

- A new addict starts at 50% addiction progress. Progress rises 4.5% per day with no dose and the addiction clears at 100%. That is 11.1 days. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Addiction), [Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction_progress))
- Each dose during addiction takes 20% off progress, so the clock restarts. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Addiction))
- The go-juice need drops 33.3% per day. A dose adds 90%. The pawn needs a dose about every 2.7 days (calculated) to avoid withdrawal. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction_need), [Go-juice](https://rimworldwiki.com/wiki/Go-juice#Addiction))
- By default addicted pawns take the drug themselves, even when the policy is "no drugs". Change this under the drug policy menu in the Assign tab. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction_need))

### Withdrawal (need at 0%)

- Mood -22. Pain x3. Consciousness -20%, moving -50%, sight -20%, blood pumping -20%, manipulation -10%. Sleep need +30%, hunger +50%. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Withdrawal))
- Forced break chances: hard drug binge once per 40 days on average, psychotic wandering once per 10 days. Over an 11.1-day withdrawal that is about 0.28 binges and 1.1 wanderings (calculated). ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Withdrawal))
- Hunger +50% matters most when food is short. Withdrawal makes a starving colony starve faster.

### How to cure it

- Keep the pawn off the drug until the addiction bar reaches 100%. Nothing else clears it. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction_progress))
- Arrest the addict and keep the cell free of drugs. Or send them on a caravan. Watch for berserk. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Fighting_addictions))
- Remove the drugs: sell, wall off, load in a transport pod, or burn them at a campfire. Pawns will go looking for them. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Fighting_addictions))
- Help mood during withdrawal with another social drug or anesthetic. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Fighting_addictions))
- Go-juice has the second shortest withdrawal after ambrosia. ([Go-juice](https://rimworldwiki.com/wiki/Go-juice#Analysis))
- Luciferium addiction cannot be cured. ([Drugs](https://rimworldwiki.com/wiki/Drugs#Addiction_progress))

## 6. Work

### Priorities

- Work tab has two modes. Standard: checked boxes are on, left columns run first. Manual priorities: 1 is highest, 4 is lowest, blank is off, ties go left to right. ([Work](https://rimworldwiki.com/wiki/Work#Manual_priorities))
- All work of priority 1 is done before any of priority 2. Hauling at 1 means a pawn hauls everything on the map first. ([Work](https://rimworldwiki.com/wiki/Work#Manual_priorities))
- A pawn only does work types they are assigned to. A direct order (right-click) also needs the work type enabled. ([Work](https://rimworldwiki.com/wiki/Work#Prioritizing_a_task), [Orders](https://rimworldwiki.com/wiki/Orders#Manual_ordering))
- Manual orders skip eating, sleep and recreation until done, which can end in a mental break from need deprivation. ([Orders](https://rimworldwiki.com/wiki/Orders#Manual_ordering))
- What each work type does that matters now: ([Work](https://rimworldwiki.com/wiki/Work#Work_types))
  - Haul: refuels campfires, generators and torches, hauls items, cooks at campfire bills, delivers resources to build sites.
  - Plant cut: chops wood, harvests wild plants such as berries.
  - Grow: sows and harvests crops.
  - Cook: butchers, cooks meals.
  - Hunt: needs a ranged weapon.
  - Construct: builds, repairs, deconstructs, builds roofs.
  - Doctor and Patient: Patient should not be disabled.
- Incapable of a work type means the pawn never does it, shown under Incapable of in the Bio tab. Skill 0 means very slow, not impossible. ([Work](https://rimworldwiki.com/wiki/Work#Incapable_of_work_types))

### Construction skill

- Speed is 50% at skill 0 plus 15% per level. Chance of a botched build starts at 75% success, rising about 3% per level to 100% at skill 8. A botch wastes materials and work. ([Skills](https://rimworldwiki.com/wiki/Skills#Construction))
- Minimum Construction skill: campfire none; spike trap 3; wood-fired generator, electric stove, hydroponics basin, drug lab 4; heater, cooler, nutrient paste dispenser, comms console, mini-turret 5; autodoor, chemfuel generator, poker table 6. ([Skills](https://rimworldwiki.com/wiki/Skills#Construction))
- Heater: 50 steel, 1 component, 1000 work, skill 5. ([Heater](https://rimworldwiki.com/wiki/Heater))
- If neither colonist has Construction 5, no heater can be built. Use campfires, clothing, or a generator (skill 4).
- Sowing trees needs Plants skill 6. ([Trees](https://rimworldwiki.com/wiki/Trees#Farming))

### Forbidden items

- Colonists will not touch items marked forbidden. Forbidden items show a small red X. Select the item and unforbid it. ([Learning helper](https://rimworldwiki.com/wiki/Learning_helper))
- Forbid and allow with the Allow order or the F key. ([Quickstart Guides](https://rimworldwiki.com/wiki/Quickstart_Guides))
- Unforbid items such as wood on the ground before expecting builders to use them. ([Quickstart Guides](https://rimworldwiki.com/wiki/Quickstart_Guides))
- Forbidding a door only tells colonists not to use it. It does not lock out enemies. ([Learning helper](https://rimworldwiki.com/wiki/Learning_helper))
- Forbidden food and drugs do not stop a pawn in a break. Food binges ignore food policy and forbidden marks. Berserk pawns use forbidden doors. ([Mental break](https://rimworldwiki.com/wiki/Mental_break#Food_binge), [Mental break](https://rimworldwiki.com/wiki/Mental_break#Berserk))
- A starving pawn eats anything not forbidden to them. Forbid raw stock you want to ration, and unforbid it when pawns near unconsciousness. ([Malnutrition](https://rimworldwiki.com/wiki/Malnutrition), [Saturation](https://rimworldwiki.com/wiki/Saturation#Conserving_food_via_malnutrition))

## 7. Early raids on Blood and Dust

### Points

- Raid points = (wealth points + pawn points) x threat scale x starting factor x adaption factor. Minimum 35, maximum 10,000. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Summary))
- Threat scale: Peaceful 0.10, Community builder 0.30, Adventure story 0.60, Strive to survive 1.00, Blood and dust 1.55, Losing is fun 2.20. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Difficulty), [AI Storytellers](https://rimworldwiki.com/wiki/AI_Storytellers#Difficulties))
- Wealth points are 0 up to 14,000 "storyteller wealth" (items + animals + half of building value), then rise to 2,400 at 400,000. About 62 points per 10,000 wealth in that range (calculated). ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Wealth_points))
- Pawn points: each healthy colonist is 15 points at wealth up to 10,000, 140 at 400,000. Prisoners and quest lodgers do not count. Downed pawns count less. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Pawn_points))
- Starting factor is 0.7 for the first 10 days and rises to 1.0 at day 40. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Starting_factor))
- Adaption factor starts at 0.8, with a 30-day grace period. It falls toward 0.4 if colonists die or go down, and rises after quiet days. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Adaption_factor))
- Example (calculated): 2 healthy colonists, wealth under 14,000, first 10 days: (0 + 30) x 1.55 x 0.7 x 0.8 = 26, so the raid is floored at 35 points. With wealth 40,000 the same colony gets (162 + 2 x 24.6) x 1.55 x 0.7 x 0.8 = about 183 points.
- The page was last checked on 1.3.3101. Treat the numbers as the 1.5/1.6 values unless the in-game debug "Write Storyteller" overlay disagrees. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Viewing_raid_points))
- Colonist deaths and downings lower the adaption factor, so later raids shrink after losses, down to 0.4 times base. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Adaption_factor))

### Timing

- Cassandra Classic: first sends a mad animal, then one raider on day 5 at hour 15. Major threats start on day 11, in 4.6-day "on" phases (1 or 2 threats) and 6-day "off" phases. ([Cassandra Classic](https://rimworldwiki.com/wiki/Cassandra_Classic))
- Phoebe Chillax: first major threat cycle begins day 13, with an 8-day on phase and an 8-day off phase. ([Phoebe Chillax](https://rimworldwiki.com/wiki/Phoebe_Chillax))
- Randy Random: no fixed schedule, major threat about every 7.14 days on average, raid size scaled 0.5x to 1.5x each time. ([Randy Random](https://rimworldwiki.com/wiki/Randy_Random), [Raid points](https://rimworldwiki.com/wiki/Raid_points#Other_factors))
- Each raider costs its combat power out of the point total; 1 point is about 1 combat power. Example from the wiki: 180 points can buy three raiders of 60 combat power each. ([Raid points](https://rimworldwiki.com/wiki/Raid_points#Summary))
- Toxic fallout and volcanic winter cannot start before day 60. ([Events](https://rimworldwiki.com/wiki/Events))

## What this file cannot tell you

- Elk and other animal revenge numbers come from per-animal pages that mostly say "verified" for 1.3. If the game warns on marking an animal, trust the warning over this file.
- The wiki disagrees with itself in a few places. Campfire maximum: 28 C on the Campfire page, 30 C on the Temperature page (this file uses 28). Idle heater power: 17 W on Heater, 18 W on Temperature (this file uses 17). Hungry threshold: 25% saturation on Saturation, 30% on Thoughts (pawns start eating at about 30%).
- The Raider page's raid formula text dates from Alpha 17 and is ignored here.
- Quickstart Guides says every item starts forbidden. That is not used above because the current game's behaviour was not checked.
