package main

import (
	"context"
	"fmt"
	"io"
	"maps"
	"os"
	"os/signal"
	"slices"
	"strings"

	"rimworld-colony/internal/agentbridge"
	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/routines"
)

func main() {
	os.Exit(run(os.Args[1:], os.Stdout, os.Stderr))
}

func run(args []string, out io.Writer, errorOut io.Writer) int {
	gabsRoutines := routines.Registry()
	agentBridgeRoutines := routines.AgentBridgeRegistry()
	commandNames := slices.Collect(maps.Keys(gabsRoutines))
	commandNames = slices.AppendSeq(commandNames, maps.Keys(agentBridgeRoutines))
	slices.Sort(commandNames)
	commandList := strings.Join(commandNames, ", ")
	if len(args) == 0 {
		fmt.Fprintln(errorOut, "usage: rw <command> [args]; commands: "+commandList)
		return 2
	}
	agentBridgeRoutine, usesAgentBridge := agentBridgeRoutines[args[0]]
	gabsRoutine, usesGABS := gabsRoutines[args[0]]
	if !usesAgentBridge && !usesGABS {
		fmt.Fprintf(errorOut, "unknown command %q; commands: %s\n", args[0], commandList)
		return 2
	}

	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt)
	defer stop()
	var result routines.Result
	if usesAgentBridge {
		result = agentBridgeRoutine(ctx, agentbridge.New(agentbridge.URLFromEnvironment()), args[1:])
	} else {
		client, err := gabs.Connect(ctx, gabs.DefaultURL)
		if err != nil {
			fmt.Fprintf(errorOut, "cannot reach GABS at %s: %v\n", gabs.DefaultURL, err)
			return 1
		}
		result = gabsRoutine(ctx, client, args[1:])
	}

	if !result.OK {
		printLines(errorOut, result.Lines)
		return 1
	}
	printLines(out, result.Lines)
	return 0
}

func printLines(destination io.Writer, lines []string) {
	for _, line := range lines {
		fmt.Fprintln(destination, line)
	}
}
