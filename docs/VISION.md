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

## Release roadmap

| Release | What we build | What proves it |
| --- | --- | --- |
| **1. Minds without the overseer** | Remove the overseer. Each mind handles the moments that matter to its colonist: eating, rest, danger, fights, gear, and talk. Add reliable wakes, a call budget that grows with the colony, failure handling, save and load, and a panel with each mind's latest decision. | A fresh save plays several in-game days with minds on. The log shows zero mod errors, every call stays inside the budget, and every action appears in the panel. |
| **2. Minds choose their work** | Each mind sets its colonist's work priorities and schedule from their skills, needs, and what the colony lacks. RimWorld picks the jobs inside those priorities. | The colonists keep the colony fed and housed through the opening days. The player changes no work priorities or schedules. |
| **3. Colonists plan the colony** | A colonist can place blueprints, zones, bills, and research. Colonists talk to share plans and to avoid two colonists starting the same project. The order handlers written for the overseer become colonist actions. | From a fresh start, the colonists build shelter, a farm, and a kitchen with no player input. |
| **4. Protect each other** | Colonists take cover, fight, retreat, rescue, and tend each other through raids, fires, and injuries, and they coordinate by talking. | Saved raid and fire scenarios end with the threat handled, the injured tended, and every colonist back at work. |
| **5. Finish the first winter** | The colonists plan and build shelter, heat, fuel, clothing, and food reserves for a full season. | A full seasonal cycle across fixed seeds, with no player input after setup. |

The first version worth showing a player is Release 1. A player should be able to watch a colonist decide something, read why, and turn the minds off with one switch.

## Decisions to confirm

These choices shape the roadmap. Each one is a default until the maintainer confirms it.

| Question | Default in these docs | Other options |
| --- | --- | --- |
| Who plans the colony's builds, zones, bills, and research? | The player until Release 3, then the colonists. | The player always plans. Colonists propose and the player approves. |
| How much of a colonist's day does their mind decide? | It grows in stages: moments first, then work priorities, then projects. | Moments only. The mind picks every next job. |
| When does the overseer code go? | Release 1 removes it. Until then the code stays and gets no new work. | Remove it before anything else. |

[Architecture](ARCHITECTURE.md) · [Current capabilities](CAPABILITIES.md)
