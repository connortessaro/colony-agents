# Agent Bridge smoke test (phase 1)

Connor runs this. It needs a save made for the test, named `smoke-test`. Each step has a pass rule. Nothing here runs while another agent is driving the game.

1. Start RimWorld with Agent Bridge enabled. Pass: `Player.log` has the `[AgentBridge] loaded` line, and its self-check lists no failures.
2. `curl -s -X POST http://127.0.0.1:8788/mcp -H 'Content-Type: application/json' -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"server_info","arguments":{}}}'` Pass: the version matches the log.
3. Load `smoke-test`, then call `snapshot`. Pass: the colonist names and positions match the game screen, and `clock.paused` says who paused.
4. Call `advance {"hours": 2}` with nothing on the map. Pass: it stops with `hours_done`, and the game is paused.
5. Open the dev menu and spawn one manhunter muffalo while a raider is on the map. Call `advance {"hours": 2}`. Pass: it stops with `hostile_count_up` within 1 game minute and names the muffalo.
6. Open a letter that force-pauses, then call `advance {"hours": 2}`. Pass: the start is refused with `not_now` and the facts name the dialog.
7. Call `advance {"hours": 2}` and press Control-C on the curl at once. Call `advance {"hours": 0.1}` again. Pass: the second advance runs.
8. Call `pause`. Pass: `changed` is false while the game is already paused.

A failure at any step goes into `docs/issues.md` section D or A, with the reply that proves it.
