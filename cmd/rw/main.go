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

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/routines"
)

func main() {
	os.Exit(run(os.Args[1:], os.Stdout, os.Stderr))
}

func run(args []string, out io.Writer, errorOut io.Writer) int {
	registry := routines.Registry()
	commandList := strings.Join(slices.Sorted(maps.Keys(registry)), ", ")
	if len(args) == 0 {
		fmt.Fprintln(errorOut, "usage: rw <command> [args]; commands: "+commandList)
		return 2
	}
	routine, known := registry[args[0]]
	if !known {
		fmt.Fprintf(errorOut, "unknown command %q; commands: %s\n", args[0], commandList)
		return 2
	}

	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt)
	defer stop()
	client, err := gabs.Connect(ctx, gabs.DefaultURL)
	if err != nil {
		fmt.Fprintf(errorOut, "cannot reach GABS at %s: %v\n", gabs.DefaultURL, err)
		return 1
	}

	result := routine(ctx, client, args[1:])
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
