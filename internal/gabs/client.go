package gabs

import (
	"bufio"
	"bytes"
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/http"
	"strings"
	"time"
)

const DefaultURL = "http://localhost:8765/mcp"

const GameID = "rimworld"

type Client struct {
	url        string
	httpClient *http.Client
	sessionID  string
	nextID     int
}

type Attention struct {
	ID       string `json:"attentionId"`
	Severity string `json:"severity"`
	Summary  string `json:"summary"`
}

type BlockedError struct {
	Attention Attention
	Cause     error
}

func (e *BlockedError) Error() string {
	return fmt.Sprintf("game calls blocked by %s attention item %s: %s", e.Attention.Severity, e.Attention.ID, e.Attention.Summary)
}

func (e *BlockedError) Unwrap() error { return e.Cause }

type ToolMissingError struct {
	Tool string
}

func (e *ToolMissingError) Error() string {
	return fmt.Sprintf("tool %s is not loaded in the game", e.Tool)
}

type GameCallError struct {
	Tool string
	Text string
}

func (e *GameCallError) Error() string {
	return fmt.Sprintf("%s failed: %s", e.Tool, e.Text)
}

type rpcResponse struct {
	ID     *int            `json:"id"`
	Result json.RawMessage `json:"result"`
	Error  *struct {
		Code    int    `json:"code"`
		Message string `json:"message"`
	} `json:"error"`
}

type toolReply struct {
	Content []struct {
		Type string `json:"type"`
		Text string `json:"text"`
	} `json:"content"`
	StructuredContent json.RawMessage `json:"structuredContent"`
	IsError           bool            `json:"isError"`
}

func (r toolReply) text() string {
	var parts []string
	for _, part := range r.Content {
		parts = append(parts, part.Text)
	}
	return strings.Join(parts, "")
}

func (r toolReply) payload() json.RawMessage {
	if len(r.StructuredContent) > 0 && string(r.StructuredContent) != "null" {
		return r.StructuredContent
	}
	return json.RawMessage(r.text())
}

func Connect(ctx context.Context, url string) (*Client, error) {
	client := &Client{url: url, httpClient: &http.Client{}, nextID: 1}
	initializeParams := map[string]any{
		"protocolVersion": "2025-06-18",
		"capabilities":    map[string]any{},
		"clientInfo":      map[string]any{"name": "rw", "version": "0.1"},
	}
	if _, err := client.request(ctx, "initialize", initializeParams, 15*time.Second); err != nil {
		return nil, err
	}
	if err := client.notify(ctx, "notifications/initialized"); err != nil {
		return nil, err
	}
	return client, nil
}

func (c *Client) CallGame(ctx context.Context, tool string, arguments map[string]any, timeoutSeconds int) (json.RawMessage, error) {
	reply, err := c.callMCPTool(ctx, "games_call_tool", map[string]any{
		"gameId":    GameID,
		"tool":      tool,
		"arguments": arguments,
		"timeout":   timeoutSeconds,
	}, timeoutSeconds)
	if err != nil {
		return nil, err
	}
	if !reply.IsError {
		return json.RawMessage(reply.text()), nil
	}
	text := reply.text()
	if strings.Contains(text, "Tool '"+tool+"' not found") {
		return nil, &ToolMissingError{Tool: tool}
	}
	return nil, c.WithOpenAttention(ctx, &GameCallError{Tool: tool, Text: text})
}

func (c *Client) WithOpenAttention(ctx context.Context, cause error) error {
	attention, err := c.CurrentAttention(ctx)
	if err != nil || attention == nil {
		return cause
	}
	return &BlockedError{Attention: *attention, Cause: cause}
}

func (c *Client) CurrentAttention(ctx context.Context) (*Attention, error) {
	reply, err := c.callMCPTool(ctx, "games_get_attention", map[string]any{"gameId": GameID}, 10)
	if err != nil {
		return nil, err
	}
	if reply.IsError {
		return nil, fmt.Errorf("games_get_attention failed: %s", reply.text())
	}
	var state struct {
		Attention *Attention `json:"attention"`
	}
	if err := json.Unmarshal(reply.payload(), &state); err != nil {
		return nil, fmt.Errorf("games_get_attention reply: %w", err)
	}
	return state.Attention, nil
}

func (c *Client) AckAttention(ctx context.Context, attentionID string) error {
	reply, err := c.callMCPTool(ctx, "games_ack_attention", map[string]any{"gameId": GameID, "attentionId": attentionID}, 10)
	if err != nil {
		return err
	}
	if reply.IsError {
		return fmt.Errorf("games_ack_attention failed: %s", reply.text())
	}
	return nil
}

func (c *Client) callMCPTool(ctx context.Context, name string, arguments map[string]any, timeoutSeconds int) (toolReply, error) {
	result, err := c.request(ctx, "tools/call", map[string]any{"name": name, "arguments": arguments}, time.Duration(timeoutSeconds+15)*time.Second)
	if err != nil {
		return toolReply{}, err
	}
	var reply toolReply
	if err := json.Unmarshal(result, &reply); err != nil {
		return toolReply{}, fmt.Errorf("%s reply: %w", name, err)
	}
	return reply, nil
}

func (c *Client) request(ctx context.Context, method string, params any, timeout time.Duration) (json.RawMessage, error) {
	id := c.nextID
	c.nextID++
	body, err := c.post(ctx, map[string]any{"jsonrpc": "2.0", "id": id, "method": method, "params": params}, timeout)
	if err != nil {
		return nil, err
	}
	response, err := findResponse(body, id)
	if err != nil {
		return nil, fmt.Errorf("%s: %w", method, err)
	}
	if response.Error != nil {
		return nil, fmt.Errorf("%s: error %d: %s", method, response.Error.Code, response.Error.Message)
	}
	return response.Result, nil
}

func (c *Client) notify(ctx context.Context, method string) error {
	_, err := c.post(ctx, map[string]any{"jsonrpc": "2.0", "method": method}, 15*time.Second)
	return err
}

func (c *Client) post(ctx context.Context, message map[string]any, timeout time.Duration) ([]byte, error) {
	ctx, cancel := context.WithTimeout(ctx, timeout)
	defer cancel()
	encoded, err := json.Marshal(message)
	if err != nil {
		return nil, err
	}
	request, err := http.NewRequestWithContext(ctx, http.MethodPost, c.url, bytes.NewReader(encoded))
	if err != nil {
		return nil, err
	}
	request.Header.Set("Content-Type", "application/json")
	request.Header.Set("Accept", "application/json, text/event-stream")
	if c.sessionID != "" {
		request.Header.Set("Mcp-Session-Id", c.sessionID)
	}
	response, err := c.httpClient.Do(request)
	if err != nil {
		return nil, err
	}
	defer response.Body.Close()
	if sessionID := response.Header.Get("Mcp-Session-Id"); sessionID != "" {
		c.sessionID = sessionID
	}
	body, err := io.ReadAll(response.Body)
	if err != nil {
		return nil, err
	}
	if response.StatusCode >= 300 {
		return nil, fmt.Errorf("GABS answered HTTP %d: %s", response.StatusCode, strings.TrimSpace(string(body)))
	}
	return body, nil
}

func findResponse(body []byte, id int) (rpcResponse, error) {
	trimmed := bytes.TrimSpace(body)
	if bytes.HasPrefix(trimmed, []byte("{")) {
		var response rpcResponse
		err := json.Unmarshal(trimmed, &response)
		return response, err
	}
	scanner := bufio.NewScanner(bytes.NewReader(body))
	scanner.Buffer(make([]byte, 0, 64*1024), 64*1024*1024)
	for scanner.Scan() {
		line, isData := strings.CutPrefix(scanner.Text(), "data:")
		if !isData {
			continue
		}
		var response rpcResponse
		if json.Unmarshal([]byte(strings.TrimSpace(line)), &response) != nil {
			continue
		}
		if response.ID != nil && *response.ID == id {
			return response, nil
		}
	}
	if err := scanner.Err(); err != nil {
		return rpcResponse{}, err
	}
	return rpcResponse{}, errors.New("no reply with a matching id in the event stream")
}
