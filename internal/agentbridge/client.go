package agentbridge

import (
	"bytes"
	"context"
	"encoding/json"
	"fmt"
	"io"
	"net/http"
	"os"
	"strings"
	"time"
)

const DefaultURL = "http://127.0.0.1:8788/mcp"

const URLEnvironmentVariable = "RW_AGENTBRIDGE_URL"

const DefaultCallTimeout = 140 * time.Second

type Client struct {
	url        string
	httpClient *http.Client
}

type Tool struct {
	Name        string `json:"name"`
	Title       string `json:"title"`
	Description string `json:"description"`
}

type RefusalError struct {
	Tool    string
	Code    string
	Message string
	Hint    string
}

func (e *RefusalError) Error() string {
	return fmt.Sprintf("%s refused (%s): %s", e.Tool, e.Code, e.Message)
}

type UnreachableError struct {
	URL   string
	Cause error
}

func (e *UnreachableError) Error() string {
	return fmt.Sprintf("Agent Bridge is not reachable at %s (%v); the game must be running with the Agent Bridge mod loaded", e.URL, e.Cause)
}

func (e *UnreachableError) Unwrap() error { return e.Cause }

type rpcResponse struct {
	Result json.RawMessage `json:"result"`
	Error  *struct {
		Code    int    `json:"code"`
		Message string `json:"message"`
	} `json:"error"`
}

type toolReply struct {
	Content []struct {
		Text string `json:"text"`
	} `json:"content"`
	StructuredContent json.RawMessage `json:"structuredContent"`
	IsError           bool            `json:"isError"`
}

type refusalBody struct {
	Error struct {
		Code    string `json:"code"`
		Message string `json:"message"`
		Hint    string `json:"hint"`
	} `json:"error"`
}

func URLFromEnvironment() string {
	if url := os.Getenv(URLEnvironmentVariable); url != "" {
		return url
	}
	return DefaultURL
}

func New(url string) *Client {
	return &Client{url: url, httpClient: &http.Client{}}
}

func (c *Client) Call(ctx context.Context, tool string, arguments map[string]any) (json.RawMessage, error) {
	if arguments == nil {
		arguments = map[string]any{}
	}
	result, err := c.request(ctx, "tools/call", map[string]any{"name": tool, "arguments": arguments})
	if err != nil {
		return nil, err
	}
	var reply toolReply
	if err := json.Unmarshal(result, &reply); err != nil {
		return nil, fmt.Errorf("%s reply: %w", tool, err)
	}
	if !reply.IsError {
		return reply.StructuredContent, nil
	}
	var refusal refusalBody
	if err := json.Unmarshal(reply.StructuredContent, &refusal); err != nil || refusal.Error.Code == "" {
		return nil, &RefusalError{Tool: tool, Message: replyText(reply)}
	}
	return nil, &RefusalError{Tool: tool, Code: refusal.Error.Code, Message: refusal.Error.Message, Hint: refusal.Error.Hint}
}

func (c *Client) ListTools(ctx context.Context) ([]Tool, error) {
	result, err := c.request(ctx, "tools/list", map[string]any{})
	if err != nil {
		return nil, err
	}
	var list struct {
		Tools []Tool `json:"tools"`
	}
	if err := json.Unmarshal(result, &list); err != nil {
		return nil, fmt.Errorf("tools/list reply: %w", err)
	}
	return list.Tools, nil
}

func replyText(reply toolReply) string {
	var parts []string
	for _, part := range reply.Content {
		parts = append(parts, part.Text)
	}
	return strings.Join(parts, "")
}

func (c *Client) request(ctx context.Context, method string, params map[string]any) (json.RawMessage, error) {
	ctx, cancel := context.WithTimeout(ctx, DefaultCallTimeout)
	defer cancel()
	encoded, err := json.Marshal(map[string]any{"jsonrpc": "2.0", "id": 1, "method": method, "params": params})
	if err != nil {
		return nil, err
	}
	request, err := http.NewRequestWithContext(ctx, http.MethodPost, c.url, bytes.NewReader(encoded))
	if err != nil {
		return nil, err
	}
	request.Header.Set("Content-Type", "application/json")
	request.Header.Set("Accept", "application/json, text/event-stream")
	response, err := c.httpClient.Do(request)
	if err != nil && ctx.Err() != nil {
		return nil, fmt.Errorf("%s: no answer from Agent Bridge at %s in time: %w", method, c.url, ctx.Err())
	}
	if err != nil {
		return nil, &UnreachableError{URL: c.url, Cause: err}
	}
	defer response.Body.Close()
	body, err := io.ReadAll(response.Body)
	if err != nil {
		return nil, err
	}
	if response.StatusCode >= 300 {
		return nil, fmt.Errorf("Agent Bridge answered HTTP %d: %s", response.StatusCode, strings.TrimSpace(string(body)))
	}
	var answer rpcResponse
	if err := json.Unmarshal(body, &answer); err != nil {
		return nil, fmt.Errorf("%s reply: %w", method, err)
	}
	if answer.Error != nil {
		return nil, fmt.Errorf("%s: error %d: %s", method, answer.Error.Code, answer.Error.Message)
	}
	return answer.Result, nil
}
