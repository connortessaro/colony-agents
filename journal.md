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
- "i think we should improve upon rimmolt because it needs to pause for issues like that" (13 Aprimay 5501). Starting a companion mod (C#) that adds a guarded wait; will not install it until Connor agrees to restart the game.
- "i think we should build our own mcp and mod to connect an ai agent to play rimworld." (13 Aprimay 5501). Starting a design spec first (docs/own-mcp-design.md); no build until Connor reviews it.
- "lets stop playing the game. save and quit to main menu" (14 Aprimay 5501). Created STOP, saving and quitting to the main menu.
- "lets focus on improving and building our own mcp. i think the issue that i have noticed is that u have difficulty seeing the current game state" (14 Aprimay 5501). Added section D to docs/issues.md; the design spec leads with a one-call snapshot with a picture.
- Connor quit the game (14 Aprimay 5501). Game server is down; the three background agents make no game calls, so they are not affected.
- Merged RimMoltGuard mod source into main. Not installed; waits for Connor go-ahead.
- Installed RimMoltGuard into the game Mods folder and enabled it in ModsConfig.xml (backup ModsConfig.xml.bak-before-rimmoltguard). Connor said "ok go ahead". Not yet loaded in the game.
- 15 Aprimay 5501 (game time 1 Jugust): game launched, RimMolt Guard is listed in Options > Mod options (Connor sent the screenshot), so the mod loaded. A guard stop has not fired yet. I left the Options window open and the game stood still for several waits; lesson: close dialogs after use and check ticksWaited.
- 15 Aprimay 5501: Connor approved all 11 recommended answers in docs/own-mcp-design.md section 12 (8 = use the official MCP docs). Deleting decomp copies, building phase 1 of Agent Bridge in a worktree.

- Fixed the worktree gitdir: .git pointed to the old rimworld-agent path; now points at rimworld-colony. git works inside the worktree again.
- Agent Bridge phase 1 built and offline-tested. mods/AgentBridge/Source/AgentBridge.Game is the mod: static startup starts the HTTP listener on 127.0.0.1:8788 and a frame pump; a TickWatcher game component feeds the Core stop rules every tick and pauses on a stop; readers read clock, colonists, hostiles, dialogs, fires, beds, food into the Core records; the self-check lists 11 RimWorld members and disables tools whose members are missing. Both DLLs build into mods/AgentBridge/1.6/Assemblies. 90 Core tests pass; the whole solution builds Release against the live game DLLs. No game calls were made.
- Wrote docs/agentbridge-smoke-test.md: the eight steps Connor runs with a game restart, after the playing agent stops. Install stays gated on Connor's go-ahead.
- Missing for phase 1 completion: the smoke test itself (needs the game), and Tool-request work in the other repo (workbench bill capability) stays with the playing agent.

- Smoke test run against the live game (Connor told me to install, so the restart gate is used). Install: colony saved as pre-agentbridge-smoke, Saves + ModsConfig backed up, mod symlinked into RimWorldMac.app/Mods, agentbridge enabled after harmony. First start failed: LoadFolders.xml pointed at the Assemblies dir itself, so the game said "did not load any content" — fixed to load the 1.6 folder. About.xml rewritten with real ModMetaData fields after XML errors.
- Live results: Player.log has "[AgentBridge] listening on http://127.0.0.1:8788/mcp"; ping answers; server_info self-check 11/11 after fixing the member name (GenHostility.HostileTo, not IsHostileTo); snapshot matches the debug colony (fixed SummaryHealthPercent: 1.6 gives a fraction, not a percent); advance 2h stopped hours_done at 2.00 and left the game paused by agent; a gunshot during an advance stopped it with colonist_injured and named the injury; a spawned pirate stopped a hostile_count_up advance 6 to 7 with the new raider's id, cells to the nearest colonist, and move speed; the schema refused maxRealSeconds 110 with out_of_range and nothingChanged; a killed client did not block the next advance; pause on a paused game answers changed false.
- Partial: the dialog force-pause refusal was not shown live — the debug colony has no research bench and the trade caravan gave no trader, so no force-pausing window could be opened on demand. Covered by Core tests.
- The game is left paused on the smoke-test save. The Erourlia colony is safe in pre-agentbridge-smoke (plus backups in Saves-backup-2026-12-02).

- Phase 2 built and live-verified (game restart to load the DLLs). New tools: events (the EventStore ring with since/kinds/pawnId/limit and a missed count), map_view (rows with walls, doors with inside/outside from the region rooms, door-adjacent traps, colonists, hostiles, animals, fires, beds), pawn (injuries, blood loss, skills, work priorities), compare_pawns (speed gap, contact seconds, labelled estimate), find_things (kind/def/faction/forbidden/limit). Live checks on the smoke-test colony: map rows matched pawn positions (Barbara, Teddy, Coyote, a donkey), pawn returned Barbara's full skills and work priorities, compare_pawns called Barbara faster by 0.37 c/s, and the event log recorded game_loaded, advance_started, advance_stopped (hostile_count_up), and new_hostile (Peppie) in order. 107 Core tests pass. No game calls besides read-only checks on our own server and the RimMolt save/load of the smoke-test save.

- Phase 3 built and live-verified. Tools: draft (changed/unchanged/refused with reasons), set_pawn (work/selfTend/hostilityResponse/allowedArea, validate-before-mutate, read back from the game), forbid, saves (folder resolved for macOS: GenFilePaths.SaveDataFolderPath disagrees with the real saves folder), save with deferred verification (exists, >10 KB, written after call; overwrite refusal is instant not_now), load (live-verified via Agent Bridge itself), answer_dialog (close). The checker subagent (phase-3 review) found two HIGH bugs — dropped save refusals (60 s game_busy hang) and load losing a running advance's answer — plus mediums; all fixed and committed (fb7ff38, 6684ec3). Live: save verified 13.5 MB written 0 s ago, overwrite refusal 0.19 s, forbid/allow round-trip honest, load through Agent Bridge with the post-load clock (pausedBy loading).
- Deferred from phase 3: order/move with the trap-crossing check (needs the float-menu machinery and a pending-path hook), answer_dialog choice beyond close, combat events from BattleLog. These are the next build units, then phase 4 (rw switchover + problem list).

- Dec 2 late session: pawn and snapshot replies now carry an `inventory` list (equipment, apparel, vanilla inventory, and a reflection sweep over comps so Combat Extended packs show; deduped by thing id, pawns excluded, one level into held weapons). Live-verified: Mena's bow reads out of CompInventory/inventory where the old `weapon` field (vanilla equipment only) showed null. Reliability fixes after the pump went deaf twice live: the drain moved from a DontDestroyOnLoad GameObject (died across load transitions) to a Harmony postfix on Verse.Root.Update; App Nap is disabled from inside the process (beginActivity, runInBackground on) because macOS suspended the loop whenever the terminal fully covered the window; the TickWatcher now self-registers per frame (the one-shot startup registration ran before any game existed); save and load refuse while LongEventHandler.AnyEventNowOrWaiting — a load taken during boot deadlocked the main thread at HugsLib init. Proven end to end: kill/start, settle, load naked-6-camp, pawn inventory, three hunt designations, and a 3-game-hour advance answered and self-paused while the terminal stayed fullscreen over the game. Known gap: CE magazine ammo is a count inside CompAmmoUser, not Things, so loaded arrows show only in the weapon label "(Arrows)". 209 Core tests pass.

- Dec 3 session: fixed the deaf-pump class of failures for good. The frame drain now patches Verse.Root.Update (Harmony, loud throw at startup on failure) replacing the GameObject pump that died across load transitions; App Nap is disabled from inside the process (NSProcessInfo.beginActivity, runInBackground on) because macOS suspends a fully occluded window; TickWatcher self-registers per frame (the startup one-shot ran before any game existed); save/load refuse while LongEventHandler.AnyEventNowOrWaiting after a boot-time load call deadlocked the main thread. The advance real-time limit now also fires from the frame path, so a mid-run auto-pause can no longer hang the run forever. Tool surface grew: hunt designation by animal id (the cell gate rejected all wild animals under this mod combo), pack-weapon equip by direct swap (Equip jobs error on unspawned targets), CompAmmoUser magazine read into held-item replies, and the inventory sweep now walks the whole IThingHolder tree. Live-proven end to end: boot, load arrowless-2, equip the pack bow, mark the hare by id, draft-approach-fire with a stone arrow from carried ammo, kill, eat the raw corpse. Two game bugs found by playing and fixed: the occlusion suspension and the boot-time load deadlock. 209 Core tests pass.
