package routines

import (
	"flag"
	"fmt"
	"io"
	"strconv"
	"strings"
)

func newFlags(command string) *flag.FlagSet {
	flags := flag.NewFlagSet(command, flag.ContinueOnError)
	flags.SetOutput(io.Discard)
	return flags
}

func parseArgs(flags *flag.FlagSet, args []string) ([]string, error) {
	var positional []string
	for {
		if err := flags.Parse(args); err != nil {
			return nil, err
		}
		remaining := flags.Args()
		if len(remaining) == 0 {
			return positional, nil
		}
		positional = append(positional, remaining[0])
		args = remaining[1:]
	}
}

var speedNames = []string{"Normal", "Fast", "Superfast", "Ultrafast"}

func SpeedName(speed string) (string, error) {
	if number, err := strconv.Atoi(speed); err == nil && number >= 1 && number <= len(speedNames) {
		return speedNames[number-1], nil
	}
	for _, name := range speedNames {
		if strings.EqualFold(name, speed) {
			return name, nil
		}
	}
	return "", fmt.Errorf("speed %q: use 1-4 or %s", speed, strings.Join(speedNames, ", "))
}

func parseCell(xText, zText string) (int, int, error) {
	x, err := strconv.Atoi(xText)
	if err != nil {
		return 0, 0, fmt.Errorf("x %q is not a whole number", xText)
	}
	z, err := strconv.Atoi(zText)
	if err != nil {
		return 0, 0, fmt.Errorf("z %q is not a whole number", zText)
	}
	return x, z, nil
}
