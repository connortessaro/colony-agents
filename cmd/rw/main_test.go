package main

import (
	"bytes"
	"encoding/json"
	"strings"
	"testing"

	"rimworld-colony/internal/agentbridge"
	"rimworld-colony/internal/agentbridge/agentbridgetest"
)

func TestUsageAndUnknownCommandsGoToStandardError(t *testing.T) {
	for _, args := range [][]string{nil, {"dance"}} {
		var standardOut, standardError bytes.Buffer

		code := run(args, &standardOut, &standardError)

		if code != 2 || standardOut.Len() != 0 || standardError.Len() == 0 {
			t.Errorf("%v: exit %d, stdout %q, stderr %q", args, code, standardOut.String(), standardError.String())
		}
	}
}

func TestAgentBridgeCommandsNeedOnlyAgentBridge(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Body: map[string]any{"colony": "Shaula"}}
	}
	t.Setenv(agentbridge.URLEnvironmentVariable, fake.URL)
	var standardOut, standardError bytes.Buffer

	code := run([]string{"ab", "snapshot"}, &standardOut, &standardError)

	var reply struct {
		Colony string `json:"colony"`
	}
	if err := json.Unmarshal(standardOut.Bytes(), &reply); code != 0 || err != nil || reply.Colony != "Shaula" {
		t.Errorf("exit %d, stdout %q, stderr %q", code, standardOut.String(), standardError.String())
	}
}

func TestRefusedAgentBridgeCallExitsNonZeroWithTheReasonOnStandardError(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Refusal: &agentbridgetest.Refusal{Code: "unknown_argument", Message: "snapshot does not take `bogus`."}}
	}
	t.Setenv(agentbridge.URLEnvironmentVariable, fake.URL)
	var standardOut, standardError bytes.Buffer

	code := run([]string{"ab", "snapshot", `{"bogus":1}`}, &standardOut, &standardError)

	if code != 1 || standardOut.Len() != 0 || !strings.Contains(standardError.String(), "unknown_argument") {
		t.Errorf("exit %d, stdout %q, stderr %q", code, standardOut.String(), standardError.String())
	}
}
