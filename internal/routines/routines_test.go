package routines_test

import (
	"context"
	"os"
	"path/filepath"
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

func runRoutine(t *testing.T, fake *gabstest.Fake, command string, args ...string) routines.Result {
	t.Helper()
	sessionFileForTest(t)
	client, err := gabs.Connect(context.Background(), fake.URL)
	if err != nil {
		t.Fatalf("connect: %v", err)
	}
	return routines.Registry()[command](context.Background(), client, args)
}

var sessionFileDirs = map[*testing.T]string{}

func sessionFileForTest(t *testing.T) string {
	t.Helper()
	dir, seen := sessionFileDirs[t]
	if !seen {
		var err error
		dir, err = os.MkdirTemp("", "rw-session-*")
		if err != nil {
			t.Fatalf("temp dir: %v", err)
		}
		sessionFileDirs[t] = dir
		t.Cleanup(func() {
			os.RemoveAll(dir)
			delete(sessionFileDirs, t)
		})
	}
	path := filepath.Join(dir, "colony-state.json")
	routines.SessionFilePath = path
	return path
}

func replyFor(replies map[string]string) func(gabstest.GameCall) gabstest.Reply {
	return func(call gabstest.GameCall) gabstest.Reply {
		if text, ok := replies[call.Tool]; ok {
			return gabstest.Reply{Text: text}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}
}

func toolsCalled(fake *gabstest.Fake) []string {
	var tools []string
	for _, call := range fake.GameCalls() {
		tools = append(tools, call.Tool)
	}
	return tools
}

func assertLines(t *testing.T, result routines.Result, wantOK bool, want ...string) {
	t.Helper()
	if result.OK != wantOK {
		t.Errorf("OK = %v, want %v (lines %q)", result.OK, wantOK, result.Lines)
	}
	if !reflect.DeepEqual(result.Lines, want) {
		t.Errorf("lines\n got %q\nwant %q", result.Lines, want)
	}
}

func TestStatusPrintsOneLinePerAuditPart(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimbridge/run_lua_file":
			return gabstest.Reply{Text: `{"success":true,"result":{"bursts":0,"people":"Tayz(Goto downed:false) ","alerts":"High:Low food; Medium:Need research project; ","letters":""}}`}
		case "rimworld/list_colonists":
			return gabstest.Reply{Text: healthy}
		case "rimworld/get_cells_info":
			// the food scan runs in 32-cell blocks; only the block covering
			// Tayz's cell (110,100) carries the meal, every other cell is empty
			if callCovers(call, 110, 100) {
				return gabstest.Reply{Text: `{"success":true,"cells":[{"x":110,"z":100,"things":[{"defName":"MealSimple","label":"Simple meal x5"}]}],"page":{"total":1}}`}
			}
			return gabstest.Reply{Text: `{"success":true,"cells":[],"page":{"total":0}}`}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "status")

	assertLines(t, result, true,
		"people: Tayz(Goto downed:false)",
		"alerts: High:Low food; Medium:Need research project",
		"letters: none",
		"food: 2.8 days (4.5 nutrition for 1 pawns at 1.6/day)",
		"  Simple meal x5 (0.90 each)",
	)
	call := fake.GameCalls()[0]
	if !strings.HasSuffix(call.Arguments["scriptPath"].(string), "/daily_audit.lua") {
		t.Errorf("script path %v", call.Arguments["scriptPath"])
	}
	if call.Arguments["parameters"].(map[string]any)["bursts"] != float64(0) {
		t.Errorf("parameters %v", call.Arguments["parameters"])
	}
}

func TestTickPlaysAtTheRequestedSpeedThenListsAlerts(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/play_until_letter": `{"success":true,"advancedTicks":2400,"completionReason":"letter","letter":{"id":"Letter_9","label":"Raid: Pirates"}}`,
		"rimworld/list_alerts":       `{"alerts":[{"priority":"Critical","label":"Fire!"}]}`,
	})

	result := runRoutine(t, fake, "tick", "-ms", "3000", "-speed", "2")

	assertLines(t, result, true, "advanced 2400 ticks (letter)", "new letter: Raid: Pirates", "alert Critical: Fire!")
	played := fake.GameCalls()[0].Arguments
	if played["speed"] != "Fast" || played["timeoutMs"] != float64(3000) {
		t.Errorf("play_until_letter arguments %v", played)
	}
}

func TestHealthSaysWhenColonyToolsAreMissing(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		return gabstest.Reply{Text: "GABP error -31002: Tool '" + call.Tool + "' not found.", IsError: true}
	}

	result := runRoutine(t, fake, "health")

	assertLines(t, result, false, "colony tools not loaded yet: restart the game to load colony/pawn_status")
}

func TestWorkPrintsTheReadBack(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"colony/set_work_priority": `{"success":true,"message":"Tayz Doctor set to 1","priority":1,"operation":{"x":1}}`,
	})

	result := runRoutine(t, fake, "work", "Tayz", "Doctor", "1")

	assertLines(t, result, true, "Tayz Doctor set to 1", "priority=1")
	if arguments := fake.GameCalls()[0].Arguments; arguments["priority"] != float64(1) || arguments["workType"] != "Doctor" {
		t.Errorf("arguments %v", arguments)
	}
}

func TestLettersDismissesOnlyDismissibleOnes(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_letters": `{"letters":[{"id":"Letter_1","label":"Raid","canDismissWithRightClick":true},{"id":"Letter_2","label":"Quest offer","canDismissWithRightClick":false}]}`,
	})

	result := runRoutine(t, fake, "letters")

	assertLines(t, result, true, "dismissed 1 of 2 letters", "dismissed: Raid", "kept: Quest offer")
	dismissal := fake.GameCalls()[1]
	if dismissal.Tool != "rimworld/dismiss_letter" || dismissal.Arguments["letterId"] != "Letter_1" {
		t.Errorf("dismissal %+v", dismissal)
	}
}

func TestBlockedCallTellsTheAgentToAck(t *testing.T) {
	fake := gabstest.New(t)
	fake.Attention = &gabs.Attention{ID: "att-4", Severity: "error", Summary: "get_map_target_info failed"}

	result := runRoutine(t, fake, "letters")

	assertLines(t, result, false,
		"blocked by error attention item att-4: get_map_target_info failed",
		"after reading it, run: rw ack",
	)
}

func TestAckAcknowledgesTheOpenItem(t *testing.T) {
	fake := gabstest.New(t)
	fake.Attention = &gabs.Attention{ID: "att-4", Severity: "error", Summary: "get_map_target_info failed"}

	result := runRoutine(t, fake, "ack")

	assertLines(t, result, true, "acked error attention item att-4: get_map_target_info failed")
	if acked := fake.Acked(); !reflect.DeepEqual(acked, []string{"att-4"}) {
		t.Errorf("acked %v", acked)
	}
	assertLines(t, runRoutine(t, fake, "ack"), true, "no open attention item")
}

func TestBadArgumentsPrintUsageWithoutCallingTheGame(t *testing.T) {
	cases := [][]string{
		{"order", "Tayz", "120"},
		{"order", "Tayz", "x", "113"},
		{"tick", "-speed", "9"},
		{"tick", "-bogus"},
		{"work", "Tayz", "Doctor", "high"},
		{"research"},
		{"rescue"},
		{"rescue", "Smith"},
		{"draft"},
	}
	for _, args := range cases {
		fake := gabstest.New(t)
		sessionFileForTest(t)
		result := runRoutine(t, fake, args[0], args[1:]...)
		if result.OK || !strings.HasPrefix(result.Lines[len(result.Lines)-1], "usage: rw "+args[0]) {
			t.Errorf("%v: %v %q", args, result.OK, result.Lines)
		}
		if calls := fake.GameCalls(); len(calls) != 0 {
			t.Errorf("%v called the game: %v", args, calls)
		}
	}
}

func TestSpeedAcceptsNumbersAndNames(t *testing.T) {
	for input, want := range map[string]string{"1": "Normal", "4": "Ultrafast", "superfast": "Superfast"} {
		if got, err := routines.SpeedName(input); err != nil || got != want {
			t.Errorf("%s: got %q, %v", input, got, err)
		}
	}
	if _, err := routines.SpeedName("5"); err == nil {
		t.Error("speed 5 accepted")
	}
}
