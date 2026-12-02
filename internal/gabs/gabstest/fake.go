package gabstest

import (
	"encoding/json"
	"fmt"
	"net/http"
	"net/http/httptest"
	"sync"
	"testing"

	"rimworld-colony/internal/gabs"
)

const SessionID = "fake-session-7"

type Reply struct {
	Text    string
	IsError bool
}

type GameCall struct {
	Tool      string
	Arguments map[string]any
}

type Fake struct {
	URL         string
	EventStream bool
	Attention   *gabs.Attention
	GameTool    func(call GameCall) Reply

	mu              sync.Mutex
	gameCalls       []GameCall
	acked           []string
	missingSessions int
}

func New(t *testing.T) *Fake {
	fake := &Fake{GameTool: func(GameCall) Reply { return Reply{Text: `{"success":true}`} }}
	server := httptest.NewServer(http.HandlerFunc(fake.serve))
	t.Cleanup(server.Close)
	fake.URL = server.URL
	return fake
}

func (f *Fake) GameCalls() []GameCall {
	f.mu.Lock()
	defer f.mu.Unlock()
	return append([]GameCall(nil), f.gameCalls...)
}

func (f *Fake) Acked() []string {
	f.mu.Lock()
	defer f.mu.Unlock()
	return append([]string(nil), f.acked...)
}

func (f *Fake) RequestsWithoutSession() int {
	f.mu.Lock()
	defer f.mu.Unlock()
	return f.missingSessions
}

type rpcRequest struct {
	ID     *int   `json:"id"`
	Method string `json:"method"`
	Params struct {
		Name      string         `json:"name"`
		Arguments map[string]any `json:"arguments"`
	} `json:"params"`
}

func (f *Fake) serve(w http.ResponseWriter, r *http.Request) {
	var request rpcRequest
	if err := json.NewDecoder(r.Body).Decode(&request); err != nil {
		http.Error(w, err.Error(), http.StatusBadRequest)
		return
	}
	if request.Method == "initialize" {
		w.Header().Set("Mcp-Session-Id", SessionID)
		f.write(w, *request.ID, map[string]any{"protocolVersion": "2025-06-18"})
		return
	}
	if r.Header.Get("Mcp-Session-Id") != SessionID {
		f.mu.Lock()
		f.missingSessions++
		f.mu.Unlock()
	}
	if request.ID == nil {
		w.WriteHeader(http.StatusNoContent)
		return
	}
	f.write(w, *request.ID, f.callTool(request.Params.Name, request.Params.Arguments))
}

func (f *Fake) callTool(name string, arguments map[string]any) map[string]any {
	f.mu.Lock()
	defer f.mu.Unlock()
	switch name {
	case "games_get_attention":
		return toolResult(Reply{Text: "attention"}, map[string]any{"attention": f.Attention, "blocking": f.Attention != nil})
	case "games_ack_attention":
		f.acked = append(f.acked, fmt.Sprint(arguments["attentionId"]))
		f.Attention = nil
		return toolResult(Reply{Text: "acknowledged"}, nil)
	case "games_call_tool":
		gameArguments, _ := arguments["arguments"].(map[string]any)
		call := GameCall{Tool: fmt.Sprint(arguments["tool"]), Arguments: gameArguments}
		f.gameCalls = append(f.gameCalls, call)
		if f.Attention != nil {
			return toolResult(Reply{Text: "blocked by attention", IsError: true}, nil)
		}
		return toolResult(f.GameTool(call), nil)
	}
	return toolResult(Reply{Text: "unknown MCP tool " + name, IsError: true}, nil)
}

func toolResult(reply Reply, structured any) map[string]any {
	result := map[string]any{
		"content": []any{map[string]any{"type": "text", "text": reply.Text}},
		"isError": reply.IsError,
	}
	if structured != nil {
		result["structuredContent"] = structured
	}
	return result
}

func (f *Fake) write(w http.ResponseWriter, id int, result any) {
	response, _ := json.Marshal(map[string]any{"jsonrpc": "2.0", "id": id, "result": result})
	if !f.EventStream {
		w.Header().Set("Content-Type", "application/json")
		w.Write(response)
		return
	}
	w.Header().Set("Content-Type", "text/event-stream")
	fmt.Fprintf(w, "event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\n")
	fmt.Fprintf(w, "event: message\ndata: {\"jsonrpc\":\"2.0\",\"id\":%d,\"result\":{\"stale\":true}}\n\n", id+1000)
	fmt.Fprintf(w, "event: message\ndata: %s\n\n", response)
}
