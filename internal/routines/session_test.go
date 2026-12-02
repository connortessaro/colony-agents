package routines_test

import (
	"os"
	"path/filepath"
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

const sessionFileWithAllPawns = `{"updatedAt":"2026-12-02T07:00:00Z","day":3,"saveReady":true,"pawns":[
	{"id":"1001","name":"Tayz","x":110,"z":100,"downed":false,"job":"Goto"},
	{"id":"1002","name":"Smith","x":120,"z":113,"downed":true,"job":"Wait_Downed"},
	{"id":"1003","name":"Preston","x":118,"z":110,"downed":false,"job":"Wander"}]}`

const colonistsWithIDs = `{"success":true,"colonists":[
	{"id":"2001","name":"Tayz","job":"Goto","downed":false,"position":{"x":110,"z":100}},
	{"id":"2002","name":"Smith","job":"Wait_Downed","downed":true,"position":{"x":120,"z":113}}]}`

const moveReply = `{"success":true,"result":{"executed":"move","pawn":"Tayz","x":120,"z":113}}`

func writeSessionFile(t *testing.T, content string) string {
	t.Helper()
	path := sessionFileForTest(t)
	if err := os.WriteFile(path, []byte(content), 0o644); err != nil {
		t.Fatalf("write session file: %v", err)
	}
	return path
}

func TestWriteSessionFileReplacesTheFileInOneRename(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "colony-state.json")
	want := routines.SessionState{Day: 3, SaveReady: true, Pawns: []routines.SessionPawn{
		{ID: "2001", Name: "Tayz", X: 110, Z: 100, Downed: false, Job: "Goto"},
	}}

	if err := routines.WriteSessionFile(path, want); err != nil {
		t.Fatalf("write: %v", err)
	}

	entries, err := os.ReadDir(dir)
	if err != nil {
		t.Fatalf("read dir: %v", err)
	}
	var names []string
	for _, entry := range entries {
		names = append(names, entry.Name())
	}
	if !reflect.DeepEqual(names, []string{"colony-state.json"}) {
		t.Errorf("dir holds %v, want only colony-state.json so a crash never leaves a half-written file", names)
	}

	got, ok := routines.ReadSessionFile(path)
	if !ok {
		t.Fatalf("session file %s is not readable", path)
	}
	if !got.UpdatedAt.After(want.UpdatedAt) {
		t.Errorf("updatedAt %v was not stamped on write", got.UpdatedAt)
	}
	got.UpdatedAt = want.UpdatedAt
	if !reflect.DeepEqual(got, want) {
		t.Errorf("session file = %+v, want %+v", got, want)
	}
}

func TestReadSessionFileSaysMissingOrBrokenFile(t *testing.T) {
	if _, ok := routines.ReadSessionFile(filepath.Join(t.TempDir(), "absent.json")); ok {
		t.Error("missing file reported as readable")
	}
	broken := filepath.Join(t.TempDir(), "broken.json")
	os.WriteFile(broken, []byte("{not json"), 0o644)
	if _, ok := routines.ReadSessionFile(broken); ok {
		t.Error("broken file reported as readable")
	}
}

func TestStatusWritesTheSessionFileWithStableHandles(t *testing.T) {
	path := sessionFileForTest(t)
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimbridge/run_lua_file":  `{"success":true,"result":{"bursts":0,"people":"","alerts":"","letters":"","foodDefNames":"","foodLabels":""}}`,
		"rimworld/list_colonists": colonistsWithIDs,
		"rimworld/list_alerts":    `{"alerts":[]}`,
	})

	if result := runRoutine(t, fake, "status"); !result.OK {
		t.Fatalf("status failed: %q", result.Lines)
	}

	state, ok := routines.ReadSessionFile(path)
	if !ok {
		t.Fatalf("status did not write %s", path)
	}
	if state.UpdatedAt.IsZero() {
		t.Error("updatedAt is zero")
	}
	want := []routines.SessionPawn{
		{ID: "2001", Name: "Tayz", X: 110, Z: 100, Downed: false, Job: "Goto"},
		{ID: "2002", Name: "Smith", X: 120, Z: 113, Downed: true, Job: "Wait_Downed"},
	}
	if !reflect.DeepEqual(state.Pawns, want) {
		t.Errorf("pawns = %+v, want %+v", state.Pawns, want)
	}
}

func TestOrderResolvesThePawnFromTheSessionFile(t *testing.T) {
	writeSessionFile(t, sessionFileWithAllPawns)
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimbridge/run_lua_file": moveReply,
		"rimbridge/run_script":   arrived,
	})

	result := runRoutine(t, fake, "order", "tayz", "120", "113", "-wait-ticks", "3000")

	if !result.OK {
		t.Fatalf("order failed: %q", result.Lines)
	}
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/list_colonists" {
			t.Errorf("order hit live list_colonists although the session file knows Tayz: %v", toolsCalled(fake))
		}
	}
	wantTools := []string{"rimbridge/run_lua_file", "rimbridge/run_script"}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, wantTools) {
		t.Errorf("tools %v", got)
	}
}

func TestOrderRefusesADownedPawnFromTheSessionFileWithoutCallingTheGame(t *testing.T) {
	writeSessionFile(t, sessionFileWithAllPawns)
	fake := gabstest.New(t)

	result := runRoutine(t, fake, "order", "Smith", "120", "113")

	if result.OK || !strings.Contains(result.Lines[len(result.Lines)-1], "downed and cannot walk") {
		t.Errorf("order of downed Smith: %q %v", result.Lines, result.OK)
	}
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("order called the game: %v", calls)
	}
}

func TestOrderFallsBackToLiveLookupWhenTheNameIsAbsentFromTheSessionFile(t *testing.T) {
	writeSessionFile(t, `{"updatedAt":"2026-12-02T07:00:00Z","day":3,"saveReady":true,"pawns":[
		{"id":"1003","name":"Preston","x":118,"z":110,"downed":false,"job":"Wander"}]}`)
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": colonistsWithIDs,
		"rimbridge/run_lua_file":  moveReply,
		"rimbridge/run_script":    arrived,
	})

	result := runRoutine(t, fake, "order", "Tayz", "120", "113")

	if !result.OK {
		t.Fatalf("order failed: %q", result.Lines)
	}
	if !contains(toolsCalled(fake), "rimworld/list_colonists") {
		t.Errorf("order never did the live fallback: %v", toolsCalled(fake))
	}
}

func TestOrderFallsBackToLiveLookupWhenTheFileIsMissing(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": colonistsWithIDs,
		"rimbridge/run_lua_file":  moveReply,
		"rimbridge/run_script":    arrived,
	})

	result := runRoutine(t, fake, "order", "Tayz", "120", "113")

	if !result.OK {
		t.Fatalf("order failed: %q", result.Lines)
	}
	if !contains(toolsCalled(fake), "rimworld/list_colonists") {
		t.Errorf("order never did the live fallback: %v", toolsCalled(fake))
	}
}

func TestRescueResolvesBothPawnsFromTheSessionFile(t *testing.T) {
	writeSessionFile(t, sessionFileWithAllPawns)
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimbridge/run_lua_file": `{"success":true,"returned":true,"result":{"executed":"Rescue Smith"}}`,
		"rimbridge/run_script":   `{"success":true,"returned":true,"result":{"matched":true,"ticks":1800,"colonists":[{"id":"1002","name":"Smith","job":"LayDown","downed":true,"position":{"x":130,"z":120}}]}}`,
	})

	result := runRoutine(t, fake, "rescue", "smith", "-rescuer", "TAYZ")

	if !result.OK {
		t.Fatalf("rescue failed: %q", result.Lines)
	}
	for _, call := range fake.GameCalls() {
		if call.Tool == "rimworld/list_colonists" {
			t.Errorf("rescue hit live list_colonists although the session file knows both pawns: %v", toolsCalled(fake))
		}
	}
	parameters := callsTo(fake, "rimbridge/run_lua_file")[0].Arguments["parameters"]
	want := map[string]any{"patient": "Smith", "rescuer": "Tayz", "x": float64(120), "z": float64(113)}
	if !reflect.DeepEqual(parameters, want) {
		t.Errorf("rescue parameters %v", parameters)
	}
}

func contains(list []string, want string) bool {
	for _, item := range list {
		if item == want {
			return true
		}
	}
	return false
}
