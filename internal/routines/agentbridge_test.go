package routines_test

import (
	"context"
	"encoding/json"
	"strings"
	"testing"

	"rimworld-colony/internal/agentbridge"
	"rimworld-colony/internal/agentbridge/agentbridgetest"
	"rimworld-colony/internal/routines"
)

func runAgentBridgeRoutine(t *testing.T, fake *agentbridgetest.Fake, command string, args ...string) routines.Result {
	t.Helper()
	return routines.AgentBridgeRegistry()[command](context.Background(), agentbridge.New(fake.URL), args)
}

func TestAbPrintsTheStructuredReplyAsJSON(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Body: map[string]any{"colony": "Shaula"}}
	}

	result := runAgentBridgeRoutine(t, fake, "ab", "snapshot")

	var reply struct {
		Colony string `json:"colony"`
	}
	if err := json.Unmarshal([]byte(strings.Join(result.Lines, "\n")), &reply); !result.OK || err != nil || reply.Colony != "Shaula" {
		t.Errorf("OK %v, lines %q, err %v", result.OK, result.Lines, err)
	}
}

func TestAbSendsTheJSONArgumentsToTheTool(t *testing.T) {
	fake := agentbridgetest.New(t)

	runAgentBridgeRoutine(t, fake, "ab", "snapshot", `{"sections":["colonists"]}`)

	requests := fake.Requests()
	if len(requests) != 1 || requests[0].Tool != "snapshot" {
		t.Fatalf("requests %+v", requests)
	}
	if sections, _ := requests[0].Arguments["sections"].([]any); len(sections) != 1 || sections[0] != "colonists" {
		t.Errorf("arguments %v", requests[0].Arguments)
	}
}

func TestAbRefusalFailsAndShowsTheRefusalCode(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Refusal: &agentbridgetest.Refusal{Code: "unknown_argument", Message: "snapshot does not take `bogus`."}}
	}

	result := runAgentBridgeRoutine(t, fake, "ab", "snapshot", `{"bogus":1}`)

	if result.OK || len(result.Lines) == 0 || !strings.Contains(result.Lines[0], "unknown_argument") {
		t.Errorf("OK %v, lines %q", result.OK, result.Lines)
	}
}

func TestAbRejectsArgumentsThatAreNotAJSONObjectWithoutCallingTheGame(t *testing.T) {
	fake := agentbridgetest.New(t)

	for _, arguments := range []string{`{"bogus":`, `[1,2]`} {
		result := runAgentBridgeRoutine(t, fake, "ab", "snapshot", arguments)

		if result.OK {
			t.Errorf("%s: OK, want a usage failure", arguments)
		}
	}
	if requests := fake.Requests(); len(requests) != 0 {
		t.Errorf("requests %+v, want none", requests)
	}
}

func TestAbListPrintsOneLinePerToolStartingWithItsName(t *testing.T) {
	fake := agentbridgetest.New(t)

	result := runAgentBridgeRoutine(t, fake, "ab", "-list")

	if !result.OK || len(result.Lines) != len(fake.Tools) {
		t.Fatalf("OK %v, lines %q", result.OK, result.Lines)
	}
	for index, tool := range fake.Tools {
		if fields := strings.Fields(result.Lines[index]); len(fields) < 2 || fields[0] != tool.Name {
			t.Errorf("line %q, want %s and its description", result.Lines[index], tool.Name)
		}
	}
}
