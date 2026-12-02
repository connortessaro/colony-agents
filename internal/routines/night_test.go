package routines_test

import (
	"fmt"
	"path/filepath"
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/gabs/gabstest"
)

const healthy = `{"success":true,"colonists":[{"name":"Tayz","job":"Goto","downed":false,"position":{"x":110,"z":100}}]}`

const downedSmith = `{"success":true,"colonists":[
	{"name":"Tayz","job":"Goto","downed":false,"position":{"x":110,"z":100}},
	{"name":"Smith","job":"Wait_Downed","downed":true,"position":{"x":120,"z":113}}]}`

const auditReply = `{"success":true,"result":{"bursts":0,"people":"Tayz(Goto downed:false) ","alerts":"","letters":"","foodDefNames":"","foodLabels":""}}`

func alertsAt(tick int64) string {
	return fmt.Sprintf(`{"alerts":[],"currentGameTick":%d}`, tick)
}

func triageReply(dismissed int, labels ...string) string {
	blocking := ""
	ids := ""
	for i, label := range labels {
		blocking += label + "; "
		ids += fmt.Sprintf("Letter_%d; ", i+1)
	}
	return fmt.Sprintf(`{"success":true,"result":{"dismissed":%d,"blockingLabels":%q,"blockingIds":%q}}`, dismissed, blocking, ids)
}

func chunkAt(tick int64, advanced int) string {
	return fmt.Sprintf(`{"success":true,"advancedTicks":%d,"completionReason":"timeout","currentGameTick":%d}`, advanced, tick)
}

func scriptName(call gabstest.GameCall) string {
	path, _ := call.Arguments["scriptPath"].(string)
	return filepath.Base(path)
}

func isTriage(call gabstest.GameCall) bool {
	return strings.HasSuffix(scriptName(call), "letter_triage.lua")
}

func callsToScript(fake *gabstest.Fake, script string) []gabstest.GameCall {
	var calls []gabstest.GameCall
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimbridge/run_lua_file" && strings.HasSuffix(scriptName(call), script) {
			calls = append(calls, call)
		}
	}
	return calls
}

func triageParameters(t *testing.T, fake *gabstest.Fake) []any {
	t.Helper()
	calls := callsToScript(fake, "letter_triage.lua")
	if len(calls) == 0 {
		t.Fatal("no letter_triage.lua call")
	}
	parameters, _ := calls[0].Arguments["parameters"].(map[string]any)
	labels, _ := parameters["junkLabels"].([]any)
	return labels
}

func TestNightDismissesJunkLettersAndRunsToDawn(t *testing.T) {
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(130000)}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				return gabstest.Reply{Text: triageReply(1)}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			plays++
			if plays == 1 {
				return gabstest.Reply{Text: `{"success":true,"advancedTicks":4000,"completionReason":"letter","letter":{"id":"Letter_3","label":"Ancient danger"},"currentGameTick":134000}`}
			}
			return gabstest.Reply{Text: chunkAt(135500, 4000)}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night", "-save")

	assertLines(t, result, true,
		"woke: dawn (day 2)",
		"letters: dismissed 1, blocking: none",
		"saved auto-day-2",
		"people: Tayz(Goto downed:false)",
		"alerts: none",
		"letters: none",
		"food: none",
	)
	if plays != 2 {
		t.Errorf("played %d chunks, want 2", plays)
	}
	if got := len(callsToScript(fake, "letter_triage.lua")); got != 3 {
		t.Errorf("triage ran %d times, want one call at preflight plus one per wake", got)
	}
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/dismiss_letter" {
			t.Error("night dismissed a letter directly instead of through the triage script")
		}
	}
	wantTools := []string{
		"rimworld/list_alerts",
		"rimbridge/run_lua_file",
		"rimworld/play_until_letter",
		"rimbridge/run_lua_file",
		"rimworld/list_colonists",
		"rimworld/play_until_letter",
		"rimbridge/run_lua_file",
		"rimworld/list_colonists",
		"rimworld/save_game",
		"rimbridge/run_lua_file",
		"rimworld/list_alerts",
		"rimworld/list_colonists",
		"rimworld/get_cells_info",
		"rimworld/get_cells_info",
		"rimworld/get_cells_info",
		"rimworld/get_cells_info",
		"rimworld/get_cells_info",
		"rimworld/get_cells_info",
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, wantTools) {
		t.Errorf("tools\n got %v\nwant %v", got, wantTools)
	}
	if got := triageParameters(t, fake); !reflect.DeepEqual(got, []any{"Ancient danger"}) {
		t.Errorf("junk labels %v, want the default only", got)
	}
	save := callsTo(fake, "rimworld/save_game")
	if len(save) != 1 || save[0].Arguments["saveName"] != "auto-day-2" {
		t.Errorf("save calls %v, want one save named auto-day-2", save)
	}
}

func TestNightExitsOnANonJunkLetterBeforePlaying(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(130000)}
		case "rimbridge/run_lua_file":
			return gabstest.Reply{Text: triageReply(2, "Quest offer")}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night", "-junk", "Manhunter pack")

	assertLines(t, result, true,
		"woke: choice letter: Quest offer",
		"letters: dismissed 2, blocking: Quest offer",
		"ids: Letter_1",
	)
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/play_until_letter" || call.Tool == "rimworld/dismiss_letter" {
			t.Errorf("ran time or dismissed directly while a decision letter is open: %v", call.Tool)
		}
	}
	if got := triageParameters(t, fake); !reflect.DeepEqual(got, []any{"Ancient danger", "Manhunter pack"}) {
		t.Errorf("junk labels %v, want the default extended by -junk", got)
	}
}

func TestNightWrapsFromEveningToNextDawn(t *testing.T) {
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(230000)}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				return gabstest.Reply{Text: triageReply(0)}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(230000+int64(plays)*9000, 9000)}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	if !result.OK {
		t.Fatalf("night failed: %q", result.Lines)
	}
	if result.Lines[0] != "woke: dawn (day 4)" {
		t.Errorf("woke line %q, want dawn on day 4 after wrapping past midnight", result.Lines[0])
	}
	if plays != 3 {
		t.Errorf("played %d chunks, want 3", plays)
	}
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/save_game" {
			t.Error("saved without -save")
		}
	}
}

func TestNightExitsImmediatelyWhenAlreadyDawn(t *testing.T) {
	for _, tick := range []int64{135000, 135400} {
		fake := gabstest.New(t)
		fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
			switch call.Tool {
			case "rimworld/list_alerts":
				return gabstest.Reply{Text: alertsAt(tick)}
			case "rimbridge/run_lua_file":
				if isTriage(call) {
					return gabstest.Reply{Text: triageReply(0)}
				}
				return gabstest.Reply{Text: auditReply}
			case "rimworld/save_game":
				return gabstest.Reply{Text: `{"success":true}`}
			}
			return gabstest.Reply{Text: `{"success":true}`}
		}

		result := runRoutine(t, fake, "night", "-save")

		assertLines(t, result, true,
			fmt.Sprintf("woke: dawn (day %d)", tick/60000),
			"letters: dismissed 0, blocking: none",
			fmt.Sprintf("saved auto-day-%d", tick/60000),
			"people: Tayz(Goto downed:false)",
			"alerts: none",
			"letters: none",
			"food: none",
		)
		for _, call := range fake.GameCalls() {
			if call.Tool == "rimworld/play_until_letter" {
				t.Errorf("tick %d: played after dawn: %v", tick, call.Arguments)
			}
		}
	}
}

func TestNightParksAfterThreeStalledChunks(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(130000)}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				return gabstest.Reply{Text: triageReply(0)}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			return gabstest.Reply{Text: `{"success":true,"advancedTicks":0,"completionReason":"timeout","currentGameTick":130000}`}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, false,
		"woke: parked (likely dialog)",
		"run get_ui_state; a dialog is likely open",
		"letters: dismissed 0, blocking: none",
	)
	if plays := len(callsTo(fake, "rimworld/play_until_letter")); plays != 3 {
		t.Errorf("played %d chunks, want the park exit after 3 stalled chunks and no more", plays)
	}
}

func TestNightBlocksWhenAttentionIsOpenAtStart(t *testing.T) {
	fake := gabstest.New(t)
	fake.Attention = &gabs.Attention{ID: "att-4", Severity: "error", Summary: "get_ui_state failed"}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, false,
		"woke: blocked: get_ui_state failed",
		"letters: dismissed 0, blocking: none",
	)
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("called the game despite the open attention item: %v", calls)
	}
	if acked := fake.Acked(); len(acked) != 0 {
		t.Errorf("acked %v, want no acks from the night loop", acked)
	}
}

func TestNightBlocksWhenACallFailsAndAttentionOpens(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/play_until_letter":
			fake.Attention = &gabs.Attention{ID: "att-9", Severity: "error", Summary: "play_until_letter wedged the bridge"}
			return gabstest.Reply{Text: "GABP error: bridge timed out", IsError: true}
		case "rimbridge/run_lua_file":
			return gabstest.Reply{Text: triageReply(0)}
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(130000)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, false,
		"woke: blocked: play_until_letter wedged the bridge",
		"letters: dismissed 0, blocking: none",
	)
	if plays := len(callsTo(fake, "rimworld/play_until_letter")); plays != 1 {
		t.Errorf("played %d chunks, want the first failure to stop the loop", plays)
	}
	if acked := fake.Acked(); len(acked) != 0 {
		t.Errorf("acked %v, want no acks from the night loop", acked)
	}
}

func TestNightExitsDownedOnTheSixthChunk(t *testing.T) {
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(140000)}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				return gabstest.Reply{Text: triageReply(0)}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(140000+int64(plays)*5000, 5000)}
		case "rimworld/list_colonists":
			if plays >= 6 {
				return gabstest.Reply{Text: downedSmith}
			}
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, false,
		"woke: downed: Smith (120,113)",
		"letters: dismissed 0, blocking: none",
	)
	if plays != 6 {
		t.Errorf("played %d chunks, want the downed exit on the 6th wake", plays)
	}
}

func TestNightStopsAtTheWallClockCap(t *testing.T) {
	fake := gabstest.New(t)

	result := runRoutine(t, fake, "night", "-max-real-min", "0")

	assertLines(t, result, false,
		"woke: cap after 0.0 min",
		"letters: dismissed 0, blocking: none",
	)
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("called the game after the cap: %v", calls)
	}
}

func TestNightPlaysAtNormalSpeedByDefault(t *testing.T) {
	fake := gabstest.New(t)
	wakes := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(130000)}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				wakes++
				if wakes == 1 {
					return gabstest.Reply{Text: triageReply(0)}
				}
				return gabstest.Reply{Text: triageReply(0, "Raid: pirates")}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			return gabstest.Reply{Text: chunkAt(134000, 4000)}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, true,
		"woke: choice letter: Raid: pirates",
		"letters: dismissed 0, blocking: Raid: pirates",
		"ids: Letter_1",
	)
	played := callsTo(fake, "rimworld/play_until_letter")
	if len(played) != 1 {
		t.Fatalf("play calls %v", played)
	}
	if played[0].Arguments["speed"] != "Normal" || played[0].Arguments["timeoutMs"] != float64(8000) {
		t.Errorf("play arguments %v, want the parsed Normal-speed default", played[0].Arguments)
	}
}

func TestNightReadsTheTickFromListAlertsWhenTheChunkReplyHasNone(t *testing.T) {
	fake := gabstest.New(t)
	ticks := []int64{130000, 134000, 135500}
	reads := 0
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			if reads < len(ticks) {
				text := alertsAt(ticks[reads])
				reads++
				return gabstest.Reply{Text: text}
			}
			return gabstest.Reply{Text: `{"alerts":[]}`}
		case "rimbridge/run_lua_file":
			if isTriage(call) {
				return gabstest.Reply{Text: triageReply(0)}
			}
			return gabstest.Reply{Text: auditReply}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: `{"success":true,"advancedTicks":4000,"completionReason":"timeout"}`}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "night")

	assertLines(t, result, true,
		"woke: dawn (day 2)",
		"letters: dismissed 0, blocking: none",
		"people: Tayz(Goto downed:false)",
		"alerts: none",
		"letters: none",
		"food: none",
	)
	if plays != 2 {
		t.Errorf("played %d chunks, want the dawn exit on the 2nd wake", plays)
	}
	if reads < 3 {
		t.Errorf("read list_alerts %d times, want the preflight read plus one fallback per chunk", reads)
	}
}
