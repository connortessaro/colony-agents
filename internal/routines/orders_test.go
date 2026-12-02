package routines_test

import (
	"encoding/json"
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

const tayzAndDownedSmith = `{"success":true,"colonists":[
	{"name":"Tayz","job":"Goto","downed":false,"position":{"x":110,"z":100}},
	{"name":"Smith","job":"Wait_Downed","downed":true,"position":{"x":120,"z":113}},
	{"name":"Preston","job":"Wander","downed":false,"position":{"x":118,"z":110}}]}`

const arrived = `{"success":true,"returned":true,"result":{"matched":true,"ticks":900,"colonists":[{"name":"Tayz","job":"Wait_Combat","drafted":true,"position":{"x":120,"z":113}}]}}`

func callsTo(fake *gabstest.Fake, tool string) []gabstest.GameCall {
	var calls []gabstest.GameCall
	for _, call := range fake.GameCalls() {
		if call.Tool == tool {
			calls = append(calls, call)
		}
	}
	return calls
}

func decodedScript(t *testing.T, call gabstest.GameCall) map[string]any {
	t.Helper()
	var script map[string]any
	if err := json.Unmarshal([]byte(call.Arguments["scriptJson"].(string)), &script); err != nil {
		t.Fatalf("scriptJson: %v", err)
	}
	return script
}

func everyObjectIn(value any) []map[string]any {
	var objects []map[string]any
	switch typed := value.(type) {
	case map[string]any:
		objects = append(objects, typed)
		for _, child := range typed {
			objects = append(objects, everyObjectIn(child)...)
		}
	case []any:
		for _, child := range typed {
			objects = append(objects, everyObjectIn(child)...)
		}
	}
	return objects
}

func callStepsIn(script map[string]any, tool string) []map[string]any {
	var steps []map[string]any
	for _, object := range everyObjectIn(script) {
		if object["call"] == tool {
			steps = append(steps, object)
		}
	}
	return steps
}

func namesInConditions(script map[string]any) []any {
	var names []any
	for _, object := range everyObjectIn(script) {
		if object["path"] == "name" {
			names = append(names, object["equals"])
		}
	}
	return names
}

func TestWaitScriptHasNoStepThatFailsWhileWaiting(t *testing.T) {
	raw, _ := json.Marshal(routines.PlayUntilScript(routines.PawnAt("Tayz", 120, 113), routines.WaitLimit{GameTicks: 2500, RealSeconds: 20}))
	var script map[string]any
	json.Unmarshal(raw, &script)

	for _, object := range everyObjectIn(script) {
		if _, found := object["continueUntil"]; found {
			t.Errorf("step polls with continueUntil, which fails each pass before the condition holds: %v", object)
		}
	}
	if script["continueOnError"] != false {
		t.Errorf("continueOnError = %v, want false so a real failure stops the wait", script["continueOnError"])
	}
	plays := callStepsIn(script, "rimworld/play_for")
	if len(plays) != 1 {
		t.Fatalf("play_for steps: %v", plays)
	}
	if speed := plays[0]["arguments"].(map[string]any)["speed"]; speed != "Superfast" && speed != "Ultrafast" {
		t.Errorf("play_for speed %v, want faster than Normal", speed)
	}
}

func TestWaitScriptStopsAtTheTickBudgetOrTheRealTimeCap(t *testing.T) {
	raw, _ := json.Marshal(routines.PlayUntilScript(routines.PawnAt("Tayz", 120, 113), routines.WaitLimit{GameTicks: 2500, RealSeconds: 20}))
	var script map[string]any
	json.Unmarshal(raw, &script)

	var loop map[string]any
	for _, object := range everyObjectIn(script) {
		if object["type"] == "while" {
			loop = object
		}
	}
	limits := map[string]any{}
	for _, part := range loop["condition"].(map[string]any)["all"].([]any) {
		condition := part.(map[string]any)
		if bound, found := condition["lessThan"]; found {
			limits[condition["path"].(string)] = bound
		}
	}
	if limits["vars.ticks"] != float64(2500) {
		t.Errorf("tick budget %v, want 2500", limits["vars.ticks"])
	}
	passes, _ := limits["vars.passes"].(float64)
	if passes < 1 || loop["maxIterations"].(float64) <= passes {
		t.Errorf("pass cap %v with maxIterations %v: the loop must end on its condition, not by failing at maxIterations", passes, loop["maxIterations"])
	}
}

func TestOrderSendsOneMoveCallForTheExactColonistThenWaits(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"rimbridge/run_lua_file":  `{"success":true,"result":{"executed":"move","pawn":"Tayz","x":120,"z":113}}`,
		"rimbridge/run_script":    arrived,
	})

	result := runRoutine(t, fake, "order", "tayz", "120", "113", "-wait-ticks", "3000")

	if !result.OK {
		t.Fatalf("order failed: %q", result.Lines)
	}
	wantTools := []string{"rimworld/list_colonists", "rimbridge/run_lua_file", "rimbridge/run_script"}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, wantTools) {
		t.Errorf("tools %v", got)
	}
	move := callsTo(fake, "rimbridge/run_lua_file")
	if len(move) != 1 {
		t.Fatalf("move calls %v", move)
	}
	if path := move[0].Arguments["scriptPath"].(string); !strings.HasSuffix(path, "/move_pawn.lua") {
		t.Errorf("script path %v", path)
	}
	parameters := move[0].Arguments["parameters"]
	want := map[string]any{"pawnName": "Tayz", "x": float64(120), "z": float64(113)}
	if !reflect.DeepEqual(parameters, want) {
		t.Errorf("move parameters %v", parameters)
	}
	script := decodedScript(t, callsTo(fake, "rimbridge/run_script")[0])
	for _, name := range namesInConditions(script) {
		if name != "Tayz" {
			t.Errorf("wait condition matches name %v, want the exact colonist name Tayz", name)
		}
	}
}

func TestOrderRefusesANameThatIsNotAColonist(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"rimworld/list_colonists": tayzAndDownedSmith})

	result := runRoutine(t, fake, "order", "Bob", "120", "113")

	if result.OK {
		t.Errorf("order of a stranger succeeded: %q", result.Lines)
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, []string{"rimworld/list_colonists"}) {
		t.Errorf("tools %v", got)
	}
}

func TestOrderFailsWhenThePawnNeverArrives(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"rimworld/list_colonists": tayzAndDownedSmith,
		"rimbridge/run_script":    `{"success":true,"returned":true,"result":{"matched":false,"ticks":2500,"colonists":[{"name":"Tayz","job":"Goto","position":{"x":110,"z":100}}]}}`,
	})

	result := runRoutine(t, fake, "order", "Tayz", "120", "113")

	if result.OK {
		t.Errorf("order reported success: %q", result.Lines)
	}
}

func TestDraftSetsTheDraftStateOfTheExactColonist(t *testing.T) {
	for _, testCase := range []struct {
		args        []string
		wantDrafted bool
	}{
		{[]string{"preston"}, true},
		{[]string{"preston", "-off"}, false},
	} {
		fake := gabstest.New(t)
		fake.GameTool = replyFor(map[string]string{
			"rimworld/list_colonists": tayzAndDownedSmith,
			"rimworld/set_draft":      `{"success":true,"drafted":` + map[bool]string{true: "true", false: "false"}[testCase.wantDrafted] + `,"pawn":"Preston"}`,
		})

		result := runRoutine(t, fake, "draft", testCase.args...)

		if !result.OK {
			t.Errorf("%v failed: %q", testCase.args, result.Lines)
		}
		want := map[string]any{"pawnName": "Preston", "drafted": testCase.wantDrafted}
		if got := callsTo(fake, "rimworld/set_draft")[0].Arguments; !reflect.DeepEqual(got, want) {
			t.Errorf("%v: set_draft arguments %v", testCase.args, got)
		}
	}
}
