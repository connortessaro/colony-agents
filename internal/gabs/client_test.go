package gabs_test

import (
	"context"
	"errors"
	"testing"

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/gabs/gabstest"
)

func connect(t *testing.T, fake *gabstest.Fake) *gabs.Client {
	t.Helper()
	client, err := gabs.Connect(context.Background(), fake.URL)
	if err != nil {
		t.Fatalf("connect: %v", err)
	}
	return client
}

func TestCallGameReadsPlainJSONAndEventStreamReplies(t *testing.T) {
	for _, eventStream := range []bool{false, true} {
		fake := gabstest.New(t)
		fake.EventStream = eventStream
		fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
			return gabstest.Reply{Text: `{"colonists":[{"name":"Tayz"}]}`}
		}
		client := connect(t, fake)

		reply, err := client.CallGame(context.Background(), "rimworld/list_colonists", map[string]any{}, 5)
		if err != nil {
			t.Fatalf("eventStream=%v: %v", eventStream, err)
		}
		if string(reply) != `{"colonists":[{"name":"Tayz"}]}` {
			t.Errorf("eventStream=%v: reply %s", eventStream, reply)
		}
	}
}

func TestCallsAfterInitializeCarryTheSessionID(t *testing.T) {
	fake := gabstest.New(t)
	client := connect(t, fake)

	client.CallGame(context.Background(), "rimworld/list_alerts", map[string]any{}, 5)
	client.CallGame(context.Background(), "rimworld/list_letters", map[string]any{}, 5)

	if missing := fake.RequestsWithoutSession(); missing != 0 {
		t.Errorf("%d requests after initialize had no session id", missing)
	}
	if calls := fake.GameCalls(); len(calls) != 2 || calls[1].Tool != "rimworld/list_letters" {
		t.Errorf("game calls: %+v", calls)
	}
}

func TestMissingGameToolIsReportedAsToolMissing(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		return gabstest.Reply{Text: "GABP tool call failed: GABP error -31002: Tool '" + call.Tool + "' not found.", IsError: true}
	}
	client := connect(t, fake)

	_, err := client.CallGame(context.Background(), "colony/pawn_status", map[string]any{}, 5)

	var missing *gabs.ToolMissingError
	if !errors.As(err, &missing) || missing.Tool != "colony/pawn_status" {
		t.Fatalf("want ToolMissingError, got %v", err)
	}
}

func TestFailedCallWithOpenAttentionIsReportedAsBlocked(t *testing.T) {
	fake := gabstest.New(t)
	fake.Attention = &gabs.Attention{ID: "att-3", Severity: "error", Summary: "Lua step failed"}
	client := connect(t, fake)

	_, err := client.CallGame(context.Background(), "rimworld/list_alerts", map[string]any{}, 5)

	var blocked *gabs.BlockedError
	if !errors.As(err, &blocked) {
		t.Fatalf("want BlockedError, got %v", err)
	}
	if blocked.Attention != *fake.Attention {
		t.Errorf("attention %+v", blocked.Attention)
	}
}

func TestFailedCallWithoutAttentionIsAGameCallError(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = func(gabstest.GameCall) gabstest.Reply {
		return gabstest.Reply{Text: "pawn not found", IsError: true}
	}
	client := connect(t, fake)

	_, err := client.CallGame(context.Background(), "rimworld/select_pawn", map[string]any{"pawnName": "Nobody"}, 5)

	var callError *gabs.GameCallError
	if !errors.As(err, &callError) || callError.Text != "pawn not found" {
		t.Fatalf("want GameCallError, got %v", err)
	}
}

func TestAckClearsTheOpenAttention(t *testing.T) {
	fake := gabstest.New(t)
	fake.Attention = &gabs.Attention{ID: "att-9", Severity: "warning", Summary: "x"}
	client := connect(t, fake)

	attention, err := client.CurrentAttention(context.Background())
	if err != nil || attention == nil || attention.ID != "att-9" {
		t.Fatalf("attention %+v, err %v", attention, err)
	}
	if err := client.AckAttention(context.Background(), attention.ID); err != nil {
		t.Fatal(err)
	}
	after, err := client.CurrentAttention(context.Background())
	if err != nil || after != nil {
		t.Errorf("after ack: %+v, err %v", after, err)
	}
}
