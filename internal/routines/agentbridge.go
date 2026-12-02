package routines

import (
	"bytes"
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"strings"

	"rimworld-colony/internal/agentbridge"
)

type AgentBridgeRoutine func(ctx context.Context, bridge *agentbridge.Client, args []string) Result

func AgentBridgeRegistry() map[string]AgentBridgeRoutine {
	return map[string]AgentBridgeRoutine{
		"ab": callAgentBridgeTool,
	}
}

func agentBridgeFailure(err error) Result {
	var refusal *agentbridge.RefusalError
	if !errors.As(err, &refusal) {
		return failed(err)
	}
	lines := []string{fmt.Sprintf("refused: %s: %s", refusal.Code, refusal.Message)}
	if refusal.Hint != "" {
		lines = append(lines, "hint: "+refusal.Hint)
	}
	return Result{Lines: lines}
}

func callAgentBridgeTool(ctx context.Context, bridge *agentbridge.Client, args []string) Result {
	const help = "ab <tool> ['{json arguments}'] | rw ab -list"
	flags := newFlags("ab")
	list := flags.Bool("list", false, "")
	positional, err := parseArgs(flags, args)
	if err != nil {
		return usage(help, err)
	}
	if *list && len(positional) == 0 {
		return listAgentBridgeTools(ctx, bridge)
	}
	if *list || len(positional) == 0 || len(positional) > 2 {
		return usage(help, nil)
	}

	var arguments map[string]any
	if len(positional) == 2 {
		if err := json.Unmarshal([]byte(positional[1]), &arguments); err != nil {
			return usage(help, fmt.Errorf("the arguments must be one JSON object: %w", err))
		}
	}
	reply, err := bridge.Call(ctx, positional[0], arguments)
	if err != nil {
		return agentBridgeFailure(err)
	}
	var pretty bytes.Buffer
	if err := json.Indent(&pretty, reply, "", "  "); err != nil {
		return failed(fmt.Errorf("%s reply is not JSON: %w", positional[0], err))
	}
	return success(pretty.String())
}

func listAgentBridgeTools(ctx context.Context, bridge *agentbridge.Client) Result {
	tools, err := bridge.ListTools(ctx)
	if err != nil {
		return agentBridgeFailure(err)
	}
	widestName := 0
	for _, tool := range tools {
		widestName = max(widestName, len(tool.Name))
	}
	var lines []string
	for _, tool := range tools {
		firstSentence, _, _ := strings.Cut(tool.Description, ". ")
		lines = append(lines, fmt.Sprintf("%-*s  %s", widestName, tool.Name, strings.TrimSuffix(firstSentence, ".")))
	}
	return success(lines...)
}
