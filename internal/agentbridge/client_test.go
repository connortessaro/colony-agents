package agentbridge_test

import (
	"context"
	"encoding/json"
	"errors"
	"testing"
	"time"

	"rimworld-colony/internal/agentbridge"
	"rimworld-colony/internal/agentbridge/agentbridgetest"
)

func TestCallSendsTheToolAndArgumentsAndReturnsTheStructuredReply(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Body: map[string]any{"colonists": []any{map[string]any{"name": "Tayz"}}}}
	}
	client := agentbridge.New(fake.URL)

	reply, err := client.Call(context.Background(), "snapshot", map[string]any{"sections": []any{"colonists"}})
	if err != nil {
		t.Fatal(err)
	}

	var snapshot struct {
		OK        bool `json:"ok"`
		Colonists []struct {
			Name string `json:"name"`
		} `json:"colonists"`
	}
	if err := json.Unmarshal(reply, &snapshot); err != nil {
		t.Fatalf("reply %s: %v", reply, err)
	}
	if !snapshot.OK || len(snapshot.Colonists) != 1 || snapshot.Colonists[0].Name != "Tayz" {
		t.Errorf("reply %s", reply)
	}
	requests := fake.Requests()
	if len(requests) != 1 || requests[0].Method != "tools/call" || requests[0].Tool != "snapshot" {
		t.Fatalf("requests %+v", requests)
	}
	if sections, _ := requests[0].Arguments["sections"].([]any); len(sections) != 1 || sections[0] != "colonists" {
		t.Errorf("arguments %v", requests[0].Arguments)
	}
}

func TestCallWithoutArgumentsSendsAnEmptyObject(t *testing.T) {
	fake := agentbridgetest.New(t)
	client := agentbridge.New(fake.URL)

	if _, err := client.Call(context.Background(), "server_info", nil); err != nil {
		t.Fatal(err)
	}

	if requests := fake.Requests(); len(requests) != 1 || requests[0].Arguments == nil {
		t.Errorf("requests %+v, want arguments {}", requests)
	}
}

func TestRefusedCallIsARefusalErrorWithTheCode(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		return agentbridgetest.Reply{Refusal: &agentbridgetest.Refusal{
			Code:    "unknown_argument",
			Message: "snapshot does not take `bogus`.",
			Hint:    "Known arguments: `sections`.",
		}}
	}
	client := agentbridge.New(fake.URL)

	_, err := client.Call(context.Background(), "snapshot", map[string]any{"bogus": 1})

	var refusal *agentbridge.RefusalError
	if !errors.As(err, &refusal) {
		t.Fatalf("want RefusalError, got %v", err)
	}
	if refusal.Code != "unknown_argument" || refusal.Tool != "snapshot" || refusal.Hint != "Known arguments: `sections`." {
		t.Errorf("refusal %+v", refusal)
	}
}

func TestUnknownToolIsAnErrorButNotARefusal(t *testing.T) {
	fake := agentbridgetest.New(t)
	client := agentbridge.New(fake.URL)

	_, err := client.Call(context.Background(), "fly", nil)

	var refusal *agentbridge.RefusalError
	if err == nil || errors.As(err, &refusal) {
		t.Errorf("want a protocol error, got %v", err)
	}
}

func TestServerThatIsDownGivesTheNotReachableError(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Stop()
	client := agentbridge.New(fake.URL)

	_, err := client.Call(context.Background(), "snapshot", nil)

	var unreachable *agentbridge.UnreachableError
	if !errors.As(err, &unreachable) || unreachable.URL != fake.URL {
		t.Errorf("want UnreachableError for %s, got %v", fake.URL, err)
	}
}

func TestTheCallerDeadlineEndsASlowCall(t *testing.T) {
	fake := agentbridgetest.New(t)
	fake.Tool = func(agentbridgetest.Request) agentbridgetest.Reply {
		time.Sleep(500 * time.Millisecond)
		return agentbridgetest.Reply{}
	}
	client := agentbridge.New(fake.URL)
	ctx, cancel := context.WithTimeout(context.Background(), 50*time.Millisecond)
	defer cancel()

	started := time.Now()
	_, err := client.Call(ctx, "snapshot", nil)

	var unreachable *agentbridge.UnreachableError
	if !errors.Is(err, context.DeadlineExceeded) || errors.As(err, &unreachable) {
		t.Errorf("want a deadline error, got %v", err)
	}
	if waited := time.Since(started); waited > 400*time.Millisecond {
		t.Errorf("call took %v after a 50ms deadline", waited)
	}
}

func TestListToolsReturnsNamesAndDescriptions(t *testing.T) {
	fake := agentbridgetest.New(t)
	client := agentbridge.New(fake.URL)

	tools, err := client.ListTools(context.Background())
	if err != nil {
		t.Fatal(err)
	}

	if len(tools) != 2 || tools[1].Name != "snapshot" || tools[1].Description == "" {
		t.Errorf("tools %+v", tools)
	}
	if requests := fake.Requests(); len(requests) != 1 || requests[0].Method != "tools/list" {
		t.Errorf("requests %+v", requests)
	}
}

func TestURLComesFromTheEnvironmentWhenSet(t *testing.T) {
	t.Setenv(agentbridge.URLEnvironmentVariable, "")
	if got := agentbridge.URLFromEnvironment(); got != agentbridge.DefaultURL {
		t.Errorf("unset: %s", got)
	}
	t.Setenv(agentbridge.URLEnvironmentVariable, "http://127.0.0.1:9999/mcp")
	if got := agentbridge.URLFromEnvironment(); got != "http://127.0.0.1:9999/mcp" {
		t.Errorf("set: %s", got)
	}
}
