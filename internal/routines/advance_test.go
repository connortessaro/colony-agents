package routines_test

import (
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

func traceDirForTest(t *testing.T) string {
	t.Helper()
	dir := t.TempDir()
	routines.TracesDir = dir
	t.Cleanup(func() { routines.TracesDir = "traces" })
	return dir
}

func traceFileForTest(t *testing.T, traceDir string) string {
	t.Helper()
	matches, err := filepath.Glob(filepath.Join(traceDir, "*.jsonl"))
	if err != nil || len(matches) != 1 {
		t.Fatalf("trace files %v (err %v), want exactly one", matches, err)
	}
	return matches[0]
}

func pawnJSON(name string, pain float64, downed bool) string {
	return fmt.Sprintf(`{"name":%q,"pain":%g,"moodPercent":70,"bleedRatePerDay":0,"needs":{"Food":80},"downed":%t}`, name, pain, downed)
}

func pawnStatusReply(pawns ...string) string {
	return `{"success":true,"pawns":[` + strings.Join(pawns, ",") + `]}`
}

func callCount(fake *gabstest.Fake, tool string) int {
	count := 0
	for _, call := range fake.GameCalls() {
		if call.Tool == tool {
			count++
		}
	}
	return count
}

func advancePainFake(t *testing.T, painsPerStatusCall map[int]float64) (*gabstest.Fake, *int) {
	t.Helper()
	fake := gabstest.New(t)
	plays := 0
	statusCalls := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000 + int64(plays)*440)}
		case "colony/pawn_status":
			statusCalls++
			pain := 40.0
			if cross, found := painsPerStatusCall[statusCalls]; found {
				pain = cross
			}
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Yoder", pain, false))}
		case "rimworld/list_letters":
			return gabstest.Reply{Text: `{"letters":[]}`}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(1000000+int64(plays)*440, 440)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}
	return fake, &plays
}

func TestAdvanceBreaksWhenPainCrossesMidRun(t *testing.T) {
	traceDir := traceDirForTest(t)
	fake, plays := advancePainFake(t, map[int]float64{4: 63})

	result := runRoutine(t, fake, "advance", "-hours", "1", "-break", "pain>60")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "broke: pain>60 on Yoder (pain 63) at tick 1001320" {
		t.Errorf("broke line %q", result.Lines[0])
	}
	if !strings.HasPrefix(result.Lines[1], "trace: "+traceDir) {
		t.Errorf("trace line %q, want the trace path under %s", result.Lines[1], traceDir)
	}
	if *plays != 3 {
		t.Errorf("played %d chunks, want the pain exit on the 3rd chunk", *plays)
	}
	for tool, want := range map[string]int{
		"rimworld/play_until_letter": 3,
		"colony/pawn_status":         4,
		"rimworld/list_alerts":       4,
		"rimworld/list_letters":      4,
	} {
		if got := callCount(fake, tool); got != want {
			t.Errorf("%s called %d times, want %d (preflight plus one per chunk)", tool, got, want)
		}
	}
}

func TestAdvanceFiresOnInitialStateBeforePlaying(t *testing.T) {
	traceDirForTest(t)
	fake, plays := advancePainFake(t, map[int]float64{1: 63})

	result := runRoutine(t, fake, "advance", "-hours", "1", "-break", "pain>60")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "broke: pain>60 on Yoder (pain 63) at tick 1000000 (initial)" {
		t.Errorf("broke line %q", result.Lines[0])
	}
	if *plays != 0 {
		t.Errorf("played %d chunks, want none for an initial-state break", *plays)
	}
	if got := callCount(fake, "colony/pawn_status"); got != 1 {
		t.Errorf("pawn_status called %d times, want the preflight read only", got)
	}
}

func TestAdvanceDefaultsStopOnFireAlerts(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_alerts":  `{"alerts":[{"priority":"Critical","label":"Fire!"}],"currentGameTick":1000000}`,
		"colony/pawn_status":    pawnStatusReply(pawnJSON("Yoder", 10, false)),
		"rimworld/list_letters": `{"letters":[]}`,
	})

	result := runRoutine(t, fake, "advance", "-hours", "1")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "broke: fire (Fire!) at tick 1000000 (initial)" {
		t.Errorf("broke line %q", result.Lines[0])
	}
	if calls := fake.GameCalls(); len(calls) != 3 {
		t.Errorf("calls %v, want only the three preflight reads with the default breakpoints", toolsCalled(fake))
	}
}

func TestAdvanceRejectsBadBreakpointsBeforeAnyCall(t *testing.T) {
	traceDir := traceDirForTest(t)
	fake := gabstest.New(t)

	result := runRoutine(t, fake, "advance", "-hours", "1", "-break", "mood>50")

	if result.OK {
		t.Fatalf("accepted mood>50: %q", result.Lines)
	}
	if !strings.Contains(result.Lines[0], `breakpoint "mood>50"`) || !strings.Contains(result.Lines[0], "mood<") {
		t.Errorf("error line %q, want the wrong token and the right form", result.Lines[0])
	}
	if last := result.Lines[len(result.Lines)-1]; !strings.HasPrefix(last, "usage: rw advance") {
		t.Errorf("last line %q, want the usage line", last)
	}
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("called the game on a parse rejection: %v", calls)
	}
	if matches, _ := filepath.Glob(filepath.Join(traceDir, "*.jsonl")); len(matches) != 0 {
		t.Errorf("wrote trace files %v for a rejected parse", matches)
	}
}

func TestAdvanceExitsOnANewLetter(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000 + int64(plays)*440)}
		case "colony/pawn_status":
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Yoder", 10, false))}
		case "rimworld/list_letters":
			if plays == 0 {
				return gabstest.Reply{Text: `{"letters":[]}`}
			}
			return gabstest.Reply{Text: `{"letters":[{"id":"Letter_2","label":"Quest offer","canDismissWithRightClick":true}]}`}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(1000000+int64(plays)*440, 440)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance", "-hours", "1")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "letter: Quest offer" {
		t.Errorf("letter line %q", result.Lines[0])
	}
	if plays != 1 {
		t.Errorf("played %d chunks, want the letter exit on the 1st chunk", plays)
	}
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/dismiss_letter" {
			t.Error("advance dismissed a letter instead of stopping")
		}
	}
}

func TestAdvanceExitsWhenThePlayStopsOnALetter(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000)}
		case "colony/pawn_status":
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Yoder", 10, false))}
		case "rimworld/list_letters":
			return gabstest.Reply{Text: `{"letters":[]}`}
		case "rimworld/play_until_letter":
			return gabstest.Reply{Text: `{"success":true,"advancedTicks":440,"completionReason":"letter","letter":{"id":"Letter_9","label":"Raid: pirates"},"currentGameTick":1000440}`}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance", "-hours", "1")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "letter: Raid: pirates" {
		t.Errorf("letter line %q", result.Lines[0])
	}
	if got := callCount(fake, "colony/pawn_status"); got != 1 {
		t.Errorf("pawn_status called %d times, want no facts read after the letter stop", got)
	}
}

func TestAdvanceFiresWhenAPawnIsDowned(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	plays := 0
	statusCalls := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000 + int64(plays)*440)}
		case "colony/pawn_status":
			statusCalls++
			if statusCalls >= 3 {
				return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Tayz", 10, false), pawnJSON("Smith", 10, true))}
			}
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Tayz", 10, false))}
		case "rimworld/list_letters":
			return gabstest.Reply{Text: `{"letters":[]}`}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(1000000+int64(plays)*440, 440)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "broke: downed on Smith at tick 1000880" {
		t.Errorf("broke line %q", result.Lines[0])
	}
	if plays != 2 {
		t.Errorf("played %d chunks, want the downed exit on the 2nd chunk", plays)
	}
}

func TestAdvanceRunsUntilDawn(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(190000 + int64(plays)*440)}
		case "colony/pawn_status":
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Yoder", 10, false))}
		case "rimworld/list_letters":
			return gabstest.Reply{Text: `{"letters":[]}`}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(190000+int64(plays)*440, 440)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance", "-until", "dawn")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	if result.Lines[0] != "advanced 2.1h to 06:06 (day 3)" {
		t.Errorf("done line %q, want the chunked past-dawn time on day 3", result.Lines[0])
	}
	if plays != 12 {
		t.Errorf("played %d chunks, want 12 chunks to cross the 5000 ticks to dawn", plays)
	}
}

func TestAdvanceStopsAtTheWallClockCap(t *testing.T) {
	traceDir := traceDirForTest(t)
	fake := gabstest.New(t)

	result := runRoutine(t, fake, "advance", "-max-real-min", "0")

	assertLines(t, result, false, "cap after 0.0 min")
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("called the game after the cap: %v", calls)
	}
	if matches, _ := filepath.Glob(filepath.Join(traceDir, "*.jsonl")); len(matches) != 0 {
		t.Errorf("wrote trace files %v for a capped-at-start run", matches)
	}
}

func TestAdvanceParksAfterThreeStalledChunks(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	plays := 0
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000)}
		case "colony/pawn_status":
			return gabstest.Reply{Text: pawnStatusReply(pawnJSON("Yoder", 10, false))}
		case "rimworld/list_letters":
			return gabstest.Reply{Text: `{"letters":[]}`}
		case "rimworld/play_until_letter":
			plays++
			return gabstest.Reply{Text: chunkAt(1000000, 0)}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance")

	if result.OK {
		t.Fatalf("parked run reported OK: %q", result.Lines)
	}
	if result.Lines[0] != "parked (likely dialog)" || result.Lines[1] != "run get_ui_state; a dialog is likely open" {
		t.Errorf("parked lines %q", result.Lines[:2])
	}
	if plays != 3 {
		t.Errorf("played %d chunks, want the park exit after 3 stalled chunks", plays)
	}
}

func TestAdvanceBlocksOnFailureAndNeverAcks(t *testing.T) {
	traceDirForTest(t)
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		switch call.Tool {
		case "rimworld/list_alerts":
			return gabstest.Reply{Text: alertsAt(1000000)}
		case "rimworld/play_until_letter":
			fake.Attention = &gabs.Attention{ID: "att-9", Severity: "error", Summary: "play_until_letter wedged the bridge"}
			return gabstest.Reply{Text: "GABP error: bridge timed out", IsError: true}
		}
		return gabstest.Reply{Text: `{"success":true}`}
	}

	result := runRoutine(t, fake, "advance")

	if result.OK {
		t.Fatalf("blocked run reported OK: %q", result.Lines)
	}
	if result.Lines[0] != "blocked: play_until_letter wedged the bridge" {
		t.Errorf("blocked line %q", result.Lines[0])
	}
	if plays := callCount(fake, "rimworld/play_until_letter"); plays != 1 {
		t.Errorf("played %d chunks, want the first failure to stop the loop", plays)
	}
	if acked := fake.Acked(); len(acked) != 0 {
		t.Errorf("acked %v, want no acks from the advance loop", acked)
	}
}

func TestAdvanceWritesAReplayableTrace(t *testing.T) {
	traceDir := traceDirForTest(t)
	fake, _ := advancePainFake(t, map[int]float64{4: 63})

	result := runRoutine(t, fake, "advance", "-hours", "1", "-break", "pain>60")

	if !result.OK {
		t.Fatalf("advance failed: %q", result.Lines)
	}
	data, err := os.ReadFile(traceFileForTest(t, traceDir))
	if err != nil {
		t.Fatalf("read trace: %v", err)
	}
	text := strings.TrimSpace(string(data))
	rawLines := strings.Split(text, "\n")
	wantKinds := []string{"start", "facts", "chunk", "facts", "chunk", "facts", "chunk", "facts", "fired", "end"}
	var events []map[string]any
	for index, line := range rawLines {
		var event map[string]any
		if err := json.Unmarshal([]byte(line), &event); err != nil {
			t.Fatalf("trace line %d is not JSON: %v (%q)", index+1, err, line)
		}
		if _, found := event["t"]; !found {
			t.Errorf("trace line %d has no timestamp: %q", index+1, line)
		}
		events = append(events, event)
	}
	var kinds []string
	for _, event := range events {
		kinds = append(kinds, event["kind"].(string))
	}
	if !reflect.DeepEqual(kinds, wantKinds) {
		t.Fatalf("trace kinds\n got %v\nwant %v", kinds, wantKinds)
	}
	start := events[0]
	if !reflect.DeepEqual(start["breakpoints"], []any{"pain>60"}) {
		t.Errorf("start breakpoints %v", start["breakpoints"])
	}
	if start["hours"] != float64(1) || start["chunkMs"] != float64(8000) {
		t.Errorf("start flags %v", start)
	}
	fired := events[len(events)-2]
	if fired["breakpoint"] != "pain>60" || fired["pawn"] != "Yoder" || fired["value"] != float64(63) || fired["tick"] != float64(1001320) {
		t.Errorf("fired line %v", fired)
	}
	end := events[len(events)-1]
	if end["reason"] != "breakpoint" || end["exit"] != float64(0) {
		t.Errorf("end line %v", end)
	}
}
