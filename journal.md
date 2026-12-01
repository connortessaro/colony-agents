# Journal of Connor's instructions

Newest at the bottom. Each line is something Connor asked for, and what was done.

The rw-era entries (2026-11-30 to 15 Aprimay 5501) are in `archive/journal.md`.

- 15 Aprimay 5501: Connor asked to test RimBridgeServer (MIT, pardeike). Plan: install into Mods next to RimMolt and Guard after saving; needs game restart.
- Installed RimBridgeServer v2.7.0 (MIT) into the Mods folder and enabled it; backup ModsConfig.xml.bak-before-rimbridge. Save before-rimbridge.
- 15 Aprimay 5501: Connor said "use gabs". Installing GABS (MIT, pardeike) to drive RimBridgeServer: tools dir in the repo scratch, config ~/.gabs/config.json.
- 15 Aprimay 5501: GABS v1.1.3 installed at ~/.gabs/gabs, game entry rimworld (DirectPath). A direct launch without Steam reset ModsConfig.xml to core+Royalty; restored from ModsConfig.xml.bak-before-rimbridge. Added steam_appid.txt (294100) next to the game executable so a direct launch can reach Steam.
- 15 Aprimay 5501: GABS works: game started by GABS, bridge connected on a GABS-chosen port, 128 tools mirrored, load_game_ready and list_alerts answered. Comparison agent verdict on RimBridgeServer: build our own, borrow small MIT pieces (needs a NOTICE file). Game now runs under GABS (gabs server --http localhost:8765, log in scratchpad).
- 15 Aprimay 5501: Connor said "i think we should fully try gabs and rim bridge server". Running a structured trial through GABS; results go to docs/gabs-trial.md.
- Wrote docs/gabs-trial.md: GABS fine as launcher; RimBridgeServer 1.6 cannot read health or stop for threats. Keep building Agent Bridge.
- 15 Aprimay 5501: Connor said "i want to fully use gabs and rimbridgeserver". Direction: GABS as launcher and MCP front end, RimBridgeServer as the host, our missing tools (snapshot, guarded advance) added as a RimBridge companion mod through its SDK. Registering GABS in Claude Code (project scope).
- 1 Dec 2026 (real date): Connor said "i want u to play rimworld. use rimabridgeserver and gabs". Played through GABS from 1 Jugust to about 9 Jugust 5501. Food hit 0 twice; marking all ripe plants with the Harvest designator fixed it. Added growing zone 2 (128,96, 10 by 8). Marked 44 trees for wood (wood fell to 30). One raider (Jackal, Orange Rat Ogoma) came on 6 Jugust and left the map before contact; no injuries. Saves: gabs-play-1 to gabs-play-6, pre-raid-gabs-1. Research project still unset.
- 9 Jugust 5501: mad wild boar attacked Preston (club, 72%); Preston killed it, hp 80 at worst. Tayz (Cooking 8) joined and cooks simple meals. rw state still works under GABS.
- 2 Septober 5501: lone tribal raider 'Cheetah' (steel club) came; he attacked a boomrat and campfire first, bled to 43 percent and went down near the barracks. Captured him, set AttemptRecruit, Smith is the warden. Raid waits with rw wait --until hostile-within:45 then drafting all worked.
- 1 Dec 2026: removed RimMolt and RimMoltGuard at Connor's request; reference copies in reference/. Reloaded pre-rimmolt-removal under GABS only; all three colonists alive. Saves: pre-rimmolt-removal (old mods), no-rimmolt-1 (clean).
- 1 Dec 2026: removed rw (code, tests, fight scripts, Stop hook); AGENTS.md rewritten for GABS. Recover with git show 9aabab4:rimworld_agent/...
