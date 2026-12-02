package routines_test

import (
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

const orderTaken = `{"success":true,"message":"Tayz is walking to (120, 113).","pawn":"Tayz","action":"move","job":"Goto","drafted":true}`

func linesMention(result routines.Result, text string) bool {
	return strings.Contains(strings.Join(result.Lines, "\n"), text)
}

func TestActSendsTheOrderWithTheTargetCell(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/order": orderTaken})

	result := runRoutine(t, fake, "act", "Tayz", "move", "120", "113")

	if !result.OK {
		t.Fatalf("act failed: %q", result.Lines)
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, []string{"colony/order"}) {
		t.Errorf("tools %v", got)
	}
	want := map[string]any{"pawn": "Tayz", "action": "move", "targetX": float64(120), "targetZ": float64(113)}
	if got := callsTo(fake, "colony/order")[0].Arguments; !reflect.DeepEqual(got, want) {
		t.Errorf("order arguments %v", got)
	}
}

func TestActSendsTheTargetName(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/order": `{"success":true,"message":"Yoder is tending Tayz without medicine.","pawn":"Yoder","action":"tend","job":"TendPatient","drafted":false}`})

	result := runRoutine(t, fake, "act", "Yoder", "tend", "-target", "Tayz")

	if !result.OK {
		t.Fatalf("act failed: %q", result.Lines)
	}
	want := map[string]any{"pawn": "Yoder", "action": "tend", "targetName": "Tayz"}
	if got := callsTo(fake, "colony/order")[0].Arguments; !reflect.DeepEqual(got, want) {
		t.Errorf("order arguments %v", got)
	}
}

func TestActReturnsTheGamesRefusalAsAFailure(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/order": `{"success":false,"message":"Yoder has no path to Tayz.","pawn":"Yoder","action":"tend","job":"Wait","drafted":false}`})

	result := runRoutine(t, fake, "act", "Yoder", "tend", "-target", "Tayz")

	if result.OK {
		t.Errorf("refused order reported success: %q", result.Lines)
	}
	if !linesMention(result, "Yoder has no path to Tayz.") {
		t.Errorf("lines %q do not carry the game's message", result.Lines)
	}
}

func TestActWithBadArgumentsPrintsUsageAndCallsNothing(t *testing.T) {
	for _, args := range [][]string{
		{},
		{"Tayz"},
		{"Tayz", "move"},
		{"Tayz", "move", "120"},
		{"Tayz", "move", "east", "113"},
		{"Tayz", "move", "120", "113", "7"},
	} {
		fake := gabstest.New(t)

		result := runRoutine(t, fake, "act", args...)

		if result.OK || !linesMention(result, "usage: rw act") {
			t.Errorf("%v: want usage, got %q", args, result.Lines)
		}
		if calls := fake.GameCalls(); len(calls) != 0 {
			t.Errorf("%v: game calls %v", args, calls)
		}
	}
}

func TestRescueOrdersTheRescuerToCarryTheExactPatientThenWaits(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"colony/order":            `{"success":true,"message":"Tayz is carrying Smith to the bed at (130, 120).","pawn":"Tayz","action":"rescue","job":"Rescue","drafted":false}`,
		"rimbridge/run_script":    `{"success":true,"returned":true,"result":{"matched":true,"ticks":1800,"colonists":[{"name":"Smith","job":"LayDown","downed":true,"position":{"x":130,"z":120}}]}}`,
	})

	result := runRoutine(t, fake, "rescue", "smith", "-rescuer", "TAYZ")

	if !result.OK {
		t.Fatalf("rescue failed: %q", result.Lines)
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, []string{"rimworld/list_colonists", "colony/order", "rimbridge/run_script"}) {
		t.Errorf("tools %v", got)
	}
	want := map[string]any{"pawn": "TAYZ", "action": "rescue", "targetName": "Smith"}
	if got := callsTo(fake, "colony/order")[0].Arguments; !reflect.DeepEqual(got, want) {
		t.Errorf("order arguments %v", got)
	}
	script := decodedScript(t, callsTo(fake, "rimbridge/run_script")[0])
	for _, name := range namesInConditions(script) {
		if name != "Smith" {
			t.Errorf("wait condition matches name %v, want Smith", name)
		}
	}
}

func TestRescueThatTheGameRefusesDoesNotRunTime(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"colony/order":            `{"success":false,"message":"No free bed for Smith. Build a bed, or order tend to treat Smith where they lie.","pawn":"Tayz","action":"rescue","job":"Wander","drafted":false}`,
	})

	result := runRoutine(t, fake, "rescue", "Smith", "-rescuer", "Tayz", "-save", "after-rescue")

	if result.OK {
		t.Errorf("refused rescue reported success: %q", result.Lines)
	}
	if !linesMention(result, "No free bed for Smith.") {
		t.Errorf("lines %q do not carry the game's message", result.Lines)
	}
	if calls := callsTo(fake, "rimbridge/run_script"); len(calls) != 0 {
		t.Errorf("ran time after a refused rescue: %v", calls)
	}
	if calls := callsTo(fake, "rimworld/save_game"); len(calls) != 0 {
		t.Errorf("saved after a refused rescue: %v", calls)
	}
}

func TestRescueSavesAfterTheWaitOnlyWhenAsked(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"colony/order":            `{"success":true,"message":"carrying","pawn":"Tayz","action":"rescue","job":"Rescue","drafted":false}`,
		"rimbridge/run_script":    `{"success":true,"returned":true,"result":{"matched":true,"ticks":1800,"colonists":[]}}`,
	})

	result := runRoutine(t, fake, "rescue", "Smith", "-rescuer", "Tayz", "-save", "warpath-6")

	if !result.OK {
		t.Fatalf("rescue failed: %q", result.Lines)
	}
	tools := toolsCalled(fake)
	if tools[len(tools)-1] != "rimworld/save_game" {
		t.Errorf("last tool %v, want save_game after the wait", tools)
	}
	if got := callsTo(fake, "rimworld/save_game")[0].Arguments; !reflect.DeepEqual(got, map[string]any{"saveName": "warpath-6"}) {
		t.Errorf("save_game arguments %v", got)
	}
}

func TestRescueWithZeroWaitTicksDoesNotRunTime(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"colony/order":            `{"success":true,"message":"carrying","pawn":"Tayz","action":"rescue","job":"Rescue","drafted":false}`,
	})

	result := runRoutine(t, fake, "rescue", "Smith", "-rescuer", "Tayz", "-wait-ticks", "0")

	if !result.OK {
		t.Fatalf("rescue failed: %q", result.Lines)
	}
	if calls := callsTo(fake, "rimbridge/run_script"); len(calls) != 0 {
		t.Errorf("ran time with -wait-ticks 0: %v", calls)
	}
}

func TestRescueOfANameThatIsNotAColonistOrdersNothing(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"rimworld/list_colonists": tayzAndDownedSmith})

	result := runRoutine(t, fake, "rescue", "Bob", "-rescuer", "Tayz")

	if result.OK {
		t.Errorf("rescue of a stranger succeeded: %q", result.Lines)
	}
	if calls := callsTo(fake, "colony/order"); len(calls) != 0 {
		t.Errorf("ordered a rescue of a stranger: %v", calls)
	}
}

func TestRescueWithoutARescuerPrintsUsage(t *testing.T) {
	fake := gabstest.New(t)

	result := runRoutine(t, fake, "rescue", "Smith")

	if result.OK || !linesMention(result, "usage: rw rescue") {
		t.Errorf("want usage, got %q", result.Lines)
	}
	if calls := fake.GameCalls(); len(calls) != 0 {
		t.Errorf("game calls %v", calls)
	}
}
