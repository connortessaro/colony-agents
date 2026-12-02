# Issues found while playing

Source: `journal.md`, `notes.md` and the two plans. Status as of 14 Aprimay 5501.

Each row names the problem, one piece of proof, and what is done or next. "Done" means merged into `main` and tested. "Open" means nothing fixes it yet.

## A. The game server (RimMolt)

| # | Problem | Proof | Status |
| --- | --- | --- | --- |
| A1 | A wait does not stop for a second threat. It stops only when hostiles go from 0 to more than 0, so a muffalo that went manhunter did not stop it. | 12 Aprimay: Connor saw the muffalo go mad while the game ran. Server code: `WaitController.Tick`. | Workaround done (`rw wait --until hostile-within:N`). Server fix in progress (`RimMoltGuard` mod, not installed). |
| A2 | A refused call looks like a success (`isError: false`). | The `pre-raid-auto` save failed and nobody noticed. | Done in `rw` (`GameRefused`, `rw save`). |
| A3 | The server ignores arguments it does not know. | `draft {"id": ...}` drafted everybody. | Done in `rw` (arguments are checked before the call). |
| A4 | A dialog freezes the game and says nothing. | 10 Septober: about 30 loops with no game time. 6 Aprimay: the join and naming dialogs. | Done in `rw wait` (prints the dialog and the fix). |
| A5 | The log tab keeps only the 30 newest lines, so combat lines vanish. | `rw log` found no fight in the log a day after it. | Open. Needs the event log in our own mod. |
| A6 | No way to see why a pawn picked a job, and no true "hold". | Smith walked up to a raider while undrafted. | Partly done (`rw why`, `rw hold`). The real answer is server-side. |
| A7 | Stale trade data returned for an old deal. | `list_trade` before the dialog opened. | Open. Check before a trade. |

## B. Our harness and scripts

| # | Problem | Proof | Status |
| --- | --- | --- | --- |
| B1 | Fight scripts re-sent an order every 0.02 game hours, which restarts the aim and swing. | 10 Aprimay: Smith flipped between two jobs and hit almost nothing. | Done in the three scripts. The shared module comes with the refactor. |
| B2 | A failed call became `{}` and a script read that as "target gone". | `kite.py` printed "raider out" while the muffalo still lived. | In progress (refactor step 9, with a test first). |
| B3 | My loops filtered hostiles to ids that start with "Human", so a mad animal never counted. | 12 Aprimay muffalo. | Done (`--until hostile-within`, rule in `notes.md`). |
| B4 | Claims without checking. | "Smith is faster" was wrong because he was hurt. "A trap killed the raider" was never checked. | Done in part (`rw fight`, `rw log`). The habit is the rule: read the log first. |
| B5 | `state.py` has 1343 lines and five jobs. `cli.py` needs three edits per command. | `docs/refactor-plan.md`. | In progress (branch `refactor-1`, 4 of 11 steps). |
| B6 | Waiting 0 ticks was not noticed. | Time stood still while loops printed old data. | Done (`rw wait` checks ticks; rule in `notes.md`). |

## C. Playing the game

| # | Problem | Proof | Status |
| --- | --- | --- | --- |
| C1 | Colonists spring their own traps when the traps sit on a path they must walk (door cells). | 1 Decembary and 2 Aprimay: 6 stab wounds, spine crack. | Open as a design question. Traps now go in open ground and only the raid trap goes on the door line. |
| C2 | A raider breaks a wall and goes around the trap door. | 3 Aprimay: Wolle came through the east wall. | Open. Needs a trap ring and walls with fewer weak points. |
| C3 | A downed colonist cannot self-tend, so one bad fight means death. | Smith bled out twice. Ingrid reached blood loss 0.99. | Mitigated: now two colonists. Open: a medicine stock and a second doctor. |
| C4 | A downed colonist is kidnapped. | Boris carried Ingrid off on 12 Aprimay. | Open. Keep the downed in a room that is hard to reach, and kill raiders before they get there. |
| C5 | Hunting chases animals across the whole map, and a hunted muffalo fights back. | 14 Septober to 1 Decembary. | Open. Rules: hunt only deer and gazelle, never muffalo, bring a club. |
| C6 | Winter stops crops, so food runs out in about 4 days. | Food runway 2.9 to 4 days several times. | Open. Needs a hydroponics or a heated greenhouse plan. |
| C7 | Wood hits 0 because unbuilt traps hold it. | 6 Aprimay: 485 wood needed. | Rule: queue only what you can pay for. Open as a check in `rw state`. |
| C8 | Arsonist raiders burn walls and crops. | 3 Aprimay fire at the barracks. | Open. Needs a way to put fires out (a second hauler, water). |
| C9 | A raider with equal stats beats a lone colonist in melee. | Three losses on day 44. | Mitigated: bow plus traps, and a second fighter (Ingrid, Melee 11). |
| C10 | Mood drops from pain, a dirty barracks and recreation. | Mood 7 on 2 Decembary. | Mostly done (joy hours, clothes, burial). Open: the barracks is still "Dull". |

## D. Seeing the game state (the main problem, named by Connor on 14 Aprimay)

Each row is a time I acted on a wrong or missing picture of the game.

| # | What I could not see | What it cost | What would show it |
| --- | --- | --- | --- |
| D1 | Which side of a door is inside, and where walls and traps are. | Traps on the wrong side of the door (1 Septober). | A map with walls, doors, traps, pawns and the "inside" side. (`rw map` is a start.) |
| D2 | Who is faster, and by how much, right now. | "Smith outruns the raider" while Smith was hurt. | Move speed with its cause (injury, light), per pawn, in the snapshot. |
| D3 | How long until a bleeding pawn dies. | Smith and Ingrid nearly died while I waited. | Hours to death, for every colonist, on every wait reply. |
| D4 | That a wall had been broken and a new path opened. | Raiders went around the trap door twice. | Map diff since the last look: walls lost, doors opened. |
| D5 | That time had not moved (a dialog was open). | About 30 loops with no game time. | Every reply carries the game time and "paused because". |
| D6 | That a new hostile appeared while one already existed. | Mad muffalo (12 Aprimay). | A threat list with each hostile and its mental state, in every reply. |
| D7 | What my order did. | Orders that restarted a job every 0.02 hours. | A reply that names the pawn's job before and after the order. |
| D8 | Whether a fight was going well. | Fights lost at 100 to 35 before I stopped them. | Fight estimate (damage per second, health, speed) refreshed every step. |
| D9 | The combat log after a day. | "A trap killed him" was never checked. | An event log that does not forget. |

All nine are the first things the own-mcp design puts into its first version: one snapshot call, a map with pawns, facts with their source, and `advance` with stop conditions. See `docs/own-mcp-design.md` (in progress).

## What to do first

1. **Section D and A1**: build our own MCP, starting with the snapshot and the guarded `advance`. This fixes the problem Connor named: I cannot see the game state well enough.
2. **B2 and B5**: finish the refactor so the fight scripts share one tested module.
3. **C1 and C2**: one test colony layout for traps that does not hurt us. Try it in a safe save first.
4. **C3 and C4**: medicine, a second doctor, and a safe room for the downed.
5. **C5 and C6**: a food plan for winter.
