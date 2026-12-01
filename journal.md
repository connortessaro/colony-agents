# Journal of Connor's instructions

Newest at the bottom. Each line is something Connor asked for, and what was done.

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
