package routines

import (
	"fmt"
	"maps"
	"slices"
	"strconv"
	"strings"
)

type Breakpoint struct {
	Kind      string
	Threshold float64
}

type breakpointKind struct {
	threshold bool
	direction string
}

var breakpointKinds = map[string]breakpointKind{
	"pain":     {threshold: true, direction: ">"},
	"bleeding": {threshold: true, direction: ">"},
	"mood":     {threshold: true, direction: "<"},
	"food":     {threshold: true, direction: "<"},
	"downed":   {},
	"letter":   {},
	"fire":     {},
}

func ParseBreakpoints(flagValue string) ([]Breakpoint, error) {
	var breakpoints []Breakpoint
	for _, token := range strings.Split(flagValue, ",") {
		token = strings.TrimSpace(token)
		if token == "" {
			continue
		}
		breakpoint, err := parseBreakpoint(token)
		if err != nil {
			return nil, err
		}
		breakpoints = append(breakpoints, breakpoint)
	}
	return breakpoints, nil
}

func parseBreakpoint(token string) (Breakpoint, error) {
	operator := strings.IndexAny(token, "<>")
	if operator < 0 {
		kind, known := breakpointKinds[token]
		if !known {
			return Breakpoint{}, unknownKindError(token)
		}
		if kind.threshold {
			return Breakpoint{}, fmt.Errorf("breakpoint %q: %s needs a threshold; write %s%sVALUE", token, token, token, kind.direction)
		}
		return Breakpoint{Kind: token}, nil
	}
	name := token[:operator]
	kind, known := breakpointKinds[name]
	if !known {
		return Breakpoint{}, unknownKindError(token)
	}
	if !kind.threshold {
		return Breakpoint{}, fmt.Errorf("breakpoint %q: %s takes no threshold; write %s", token, name, name)
	}
	thresholdText := strings.TrimSpace(token[operator+1:])
	if token[operator:operator+1] != kind.direction {
		shown := thresholdText
		if shown == "" {
			shown = "VALUE"
		}
		return Breakpoint{}, fmt.Errorf("breakpoint %q: %s fires when the value goes %s the threshold; write %s%s%s", token, name, directionText(kind.direction), name, kind.direction, shown)
	}
	threshold, err := strconv.ParseFloat(thresholdText, 64)
	if err != nil {
		return Breakpoint{}, fmt.Errorf("breakpoint %q: %s needs a number after %s", token, name, kind.direction)
	}
	return Breakpoint{Kind: name, Threshold: threshold}, nil
}

func unknownKindError(token string) error {
	return fmt.Errorf("breakpoint %q: unknown kind; kinds: %s", token, strings.Join(slices.Sorted(maps.Keys(breakpointKinds)), ", "))
}

func directionText(direction string) string {
	if direction == "<" {
		return "below"
	}
	return "above"
}

func DefaultBreakpoints() []Breakpoint {
	return []Breakpoint{{Kind: "downed"}, {Kind: "letter"}, {Kind: "fire"}}
}

func (b Breakpoint) String() string {
	kind, known := breakpointKinds[b.Kind]
	if !known {
		return b.Kind
	}
	if kind.threshold {
		return b.Kind + kind.direction + strconv.FormatFloat(b.Threshold, 'f', -1, 64)
	}
	return b.Kind
}
