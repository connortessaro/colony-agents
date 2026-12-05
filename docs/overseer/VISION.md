# Overseer vision

Hand a RimWorld colony to the overseer and let it play. It starts with the same colonists, terrain, supplies, and problems you would face. It chooses what to build, how to feed the colony, and when to change course. RimWorld still runs the simulation and the colonists still do their usual work.

This is what you might see when you return to a colony in winter.

```text
Overseer                                      Playing  [Take control]

Keep the colony fed                           Food for about 2 days
Cold stopped the rice from growing. I marked two reachable berry
patches for harvest and set the stove to keep 12 meals in stock.

What’s next
• Check food after the harvest, or sooner if supplies drop.
• Finish the freezer. The cooler is built and still needs power.

[Show on map]  [Objectives]  [Activity]
```

## What you do in the game

- **Start.** Choose **Play** to hand over colony decisions. Choose **Observe** to see proposed decisions while you play. Set up the model once and check the connection in settings.
- **Watch.** See the current priority in a small status strip. Open the overseer panel for detail. Select **Show on map** to find a project, resource, or threat in the normal RimWorld view.
- **Steer.** Set a broad objective, such as preparing for winter or working toward an ending. The overseer chooses the steps and revisits them when the colony changes.
- **Check progress.** The activity log shows what changed, why, and what the game confirms. A cooler can be built, waiting for power, or cooling the room. Each state means something different to the player.
- **Take control.** Stop new overseer orders immediately. Existing blueprints, bills, and assignments stay available in the game. When you hand control back, the overseer reads the colony again.
- **Return.** After a reload or a service interruption, see what resumed and what is still blocked. A blocking dialog, missing material, or failed connection should have a clear reason and location when one applies.

## Release roadmap

| Release | What we build | What proves it |
| --- | --- | --- |
| **1. Hand over the colony** | Play, Observe, Take control, a small status panel, and recent activity. Separate the overseer from pawn AI. Save its mode and resume objectives. Handle known blocking dialogs, overseer-owned pauses, late replies, and temporary API failures. Add an observer-only benchmark. | Play, observe, take over, and hand back control in a fresh save. Reload during an order and recover from an interrupted request. The runner issues zero gameplay commands after setup. |
| **2. Survive the opening** | Usable food and harvest forecasts, reachable supplies, local map inspection, crop choice, shelter sites, work and storage decisions, and a bounded inspect, act, and verify loop. | Recover from a failed first harvest in a controlled save. Then aim for 15 unattended days across several fixed seeds. |
| **3. Protect the colony** | Emergency deadlines and escalation, selected defenders, reachable cover, retreat, rescue and tending, fire response, and alerts with map links. Build on the current combat and care orders. | Respond to raids, fire, and injury while routine planning is in flight. Verify the outcome of each response and the return to normal work. |
| **4. Finish the first winter** | Plan shelter, electricity, fuel, heating, cooling, clothing, and food reserves. Show visible progress and blockers for projects with multiple steps. | Survive a full seasonal cycle across fixed seeds. Record food, losses, temperature emergencies, stalls, and interventions. |
| **5. Grow a working colony** | Manage competing building, production, and research projects. Improve care, wardening, animal management, and local trade as live scenarios expose gaps. | Run for two in-game years with a working production economy and research progress. Interrupt a project, reload, and verify that the overseer resumes the right step. |
| **6. Play beyond the home map** | Inspect and answer quests, manage faction relations and world trade, send and resupply caravans, and manage multiple maps. Add a world view with routes, cargo, and expected returns. | Complete a quest and bring a caravan home while the settlement continues to run. |
| **7. Complete a playthrough** | Support one complete vanilla ending. Add a campaign history and a choice to keep playing an open-ended colony. Expand scenario and DLC coverage after the first ending works. | Reach the chosen ending without human gameplay intervention. Measure longer runs for stalls and failures that short scenarios miss. |

The first version worth putting in front of a player is Release 1. They should be able to watch one decision happen in the game, understand it, and take over with one action. The first major gameplay milestone is an unattended first winter.

[Architecture](ARCHITECTURE.md) · [Current capabilities](CAPABILITIES.md)
