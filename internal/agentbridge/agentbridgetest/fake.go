package agentbridgetest

import (
	"encoding/json"
	"maps"
	"net/http"
	"net/http/httptest"
	"slices"
	"sync"
	"testing"

	"rimworld-colony/internal/agentbridge"
)

type Request struct {
	Method    string
	Tool      string
	Arguments map[string]any
}

type Refusal struct {
	Code    string
	Message string
	Hint    string
}

type Reply struct {
	Body    map[string]any
	Refusal *Refusal
}

type Fake struct {
	URL   string
	Tools []agentbridge.Tool
	Tool  func(request Request) Reply

	server   *httptest.Server
	mu       sync.Mutex
	requests []Request
}

func New(t *testing.T) *Fake {
	fake := &Fake{
		Tools: []agentbridge.Tool{
			{Name: "server_info", Title: "Server info", Description: "Shows the mod version. Never changes the game."},
			{Name: "snapshot", Title: "Snapshot", Description: "Returns the colony in one call. Never changes the game."},
		},
		Tool: func(Request) Reply { return Reply{Body: map[string]any{}} },
	}
	fake.server = httptest.NewServer(http.HandlerFunc(fake.serve))
	t.Cleanup(fake.server.Close)
	fake.URL = fake.server.URL + "/mcp"
	return fake
}

func (f *Fake) Stop() {
	f.server.Close()
}

func (f *Fake) Requests() []Request {
	f.mu.Lock()
	defer f.mu.Unlock()
	return slices.Clone(f.requests)
}

type rpcRequest struct {
	ID     int    `json:"id"`
	Method string `json:"method"`
	Params struct {
		Name      string         `json:"name"`
		Arguments map[string]any `json:"arguments"`
	} `json:"params"`
}

func (f *Fake) serve(w http.ResponseWriter, r *http.Request) {
	var rpc rpcRequest
	if err := json.NewDecoder(r.Body).Decode(&rpc); err != nil {
		http.Error(w, err.Error(), http.StatusBadRequest)
		return
	}
	request := Request{Method: rpc.Method, Tool: rpc.Params.Name, Arguments: rpc.Params.Arguments}
	f.mu.Lock()
	f.requests = append(f.requests, request)
	f.mu.Unlock()

	switch {
	case rpc.Method == "tools/list":
		write(w, rpc.ID, "result", map[string]any{"tools": f.Tools})
	case rpc.Method != "tools/call":
		write(w, rpc.ID, "error", map[string]any{"code": -32601, "message": "Method not found: " + rpc.Method})
	case !f.knows(rpc.Params.Name):
		write(w, rpc.ID, "error", map[string]any{"code": -32602, "message": "Unknown tool: " + rpc.Params.Name})
	default:
		write(w, rpc.ID, "result", toolResult(f.Tool(request)))
	}
}

func (f *Fake) knows(tool string) bool {
	return slices.ContainsFunc(f.Tools, func(known agentbridge.Tool) bool { return known.Name == tool })
}

func toolResult(reply Reply) map[string]any {
	structured := map[string]any{"ok": reply.Refusal == nil, "clock": map[string]any{"tick": 1000, "paused": true}}
	if reply.Refusal != nil {
		structured["error"] = map[string]any{
			"code":           reply.Refusal.Code,
			"message":        reply.Refusal.Message,
			"hint":           reply.Refusal.Hint,
			"nothingChanged": true,
		}
	} else {
		maps.Copy(structured, reply.Body)
	}
	text, _ := json.Marshal(structured)
	return map[string]any{
		"content":           []any{map[string]any{"type": "text", "text": string(text)}},
		"structuredContent": structured,
		"isError":           reply.Refusal != nil,
	}
}

func write(w http.ResponseWriter, id int, field string, value any) {
	response, _ := json.Marshal(map[string]any{"jsonrpc": "2.0", "id": id, field: value})
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.Write(response)
}
