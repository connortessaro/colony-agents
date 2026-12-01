# Trial of GABS and RimBridgeServer, 15 Aprimay 5501

Connor asked: "i think we should fully try gabs and rim bridge server".

Setup that ran: GABS v1.1.3 started RimWorld 1.6.4871 (Mac, Mono). RimBridgeServer v2.7.0 (its 1.6 build, 128 tools) loaded next to RimMolt, Harmony and RimMolt Guard. I called the tools through GABS's MCP server (`games_call_tool`) from a small Python client.

## What worked

| Check | Result |
| --- | --- |
| Start the game from GABS | Worked. GABS passed the port and token; the bridge connected. |
| Load a save | `load_game_ready` loaded `before-gabs` and checked the save's mods against the active ones. |
| Read the colony | `list_colonists` gives name, position, job, drafted, downed. |
| Draft | `set_draft` works and reports the new state. |
| Move a drafted pawn | `right_click_cell` made Smith walk (job `Goto`). |
| Run time | `play_for` ran 3000 ms and moved 147 ticks, then paused. About 49 ticks per real second at Normal speed. |
| Save | `save_game` wrote `gabs-trial.rws` and returned path, size and `exists`. |
| Alerts | `list_alerts` returns the game's alert list. |

## What did not work, or was weak

| Check | Result |
| --- | --- |
| Health, mood, needs, bleeding | Not available as data. `list_colonists` and the selection read give only position and job. Opening the Health tab returned window sizes, not wounds. The tools that read pawn details (`get_pawn_details`, `list_pawns`, `get_map_summary`) are missing from the 1.6 build. |
| Stop for a threat | None. `play_for` stops on real milliseconds and `play_until_letter` on a letter. Nothing stops for a hostile, an injury, a downed colonist or a fire. |
| `step_game_ticks 2500` | Timed out after 985 of 2500 ticks. |
| A bad pawn id | The reply says `success: false` but `isError: false`. It also opens a blocking "attention" item, and every later call is refused until it is acknowledged with `games_ack_attention`. This stops an agent from running on after an error, which is good, but each mistake costs two extra calls. |
| Saving over an old name | Succeeds with no warning. |
| Orders | A drafted pawn can be moved by `right_click_cell`. An undrafted pawn needs `open_context_menu` and `execute_context_menu_option`. I did not test an attack order or a job that is already running. |
| Time limit | GABS gives game calls 30 seconds unless `timeoutMs` is passed. `play_for` of 40 seconds is likely to time out. Not tested. |

## Setup problems we hit

- A direct launch of RimWorld without Steam made the game rewrite `ModsConfig.xml` to the base game only. Fixed by restoring the file and adding `steam_appid.txt` (294100) next to the game executable.
- GABS cannot attach to a game it did not start, because it takes the port and token from the environment it passes to the game.

## Score against our eight needs

| Need | Result |
| --- | --- |
| One-call snapshot with derived facts | No |
| Advance time with stop reasons | No (letters only) |
| Refusals marked as errors, unknown arguments refused | No (a blocking attention item instead) |
| Orders that do not restart a job | Not shown |
| Durable event log | No |
| Ascii map with pawns | No |
| Dialog answering | Half (state is readable; answering takes several UI calls) |
| Saves checked on disk | Half (path and size returned; overwrite not refused) |

## Verdict

GABS works well as a launcher and as an MCP front end. RimBridgeServer on 1.6 is a UI-automation tool, and it cannot read the facts our agent needs (health, bleeding, hostiles). It does not stop for the threats that cost us colonists.

Keep building Agent Bridge. Use GABS only if we want it to start and stop the game. Borrow the main-thread queue and the pause logic from RimBridgeServer (MIT), with a NOTICE file.
