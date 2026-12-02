package routines_test

import (
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/routines"
)

func TestParseBreakpointsReadsEveryKind(t *testing.T) {
	breakpoints, err := routines.ParseBreakpoints("pain>60, bleeding>100,mood<10,food<25,downed,letter,fire")
	if err != nil {
		t.Fatalf("parse: %v", err)
	}
	want := []routines.Breakpoint{
		{Kind: "pain", Threshold: 60},
		{Kind: "bleeding", Threshold: 100},
		{Kind: "mood", Threshold: 10},
		{Kind: "food", Threshold: 25},
		{Kind: "downed"},
		{Kind: "letter"},
		{Kind: "fire"},
	}
	if !reflect.DeepEqual(breakpoints, want) {
		t.Errorf("breakpoints\n got %v\nwant %v", breakpoints, want)
	}
}

func TestParseBreakpointsSkipsEmptyTokens(t *testing.T) {
	breakpoints, err := routines.ParseBreakpoints("pain>60,")
	if err != nil {
		t.Fatalf("parse: %v", err)
	}
	if !reflect.DeepEqual(breakpoints, []routines.Breakpoint{{Kind: "pain", Threshold: 60}}) {
		t.Errorf("breakpoints %v", breakpoints)
	}
}

func TestParseBreakpointsRejectsWrongDirection(t *testing.T) {
	for _, flagValue := range []string{"mood>50", "food>25", "pain<60", "bleeding<100"} {
		_, err := routines.ParseBreakpoints(flagValue)
		if err == nil {
			t.Errorf("%s: accepted, want a usage error", flagValue)
			continue
		}
		text := err.Error()
		if !strings.Contains(text, flagValue) || !strings.Contains(text, "write ") {
			t.Errorf("%s: error %q does not name the token and the right form", flagValue, text)
		}
	}
	_, err := routines.ParseBreakpoints("mood>50")
	if err == nil || !strings.Contains(err.Error(), "write mood<50") {
		t.Errorf("mood>50 error %v, want the right form with the caller's threshold", err)
	}
}

func TestParseBreakpointsRejectsUnknownKind(t *testing.T) {
	_, err := routines.ParseBreakpoints("boredom<5")
	if err == nil || !strings.Contains(err.Error(), "unknown kind") {
		t.Errorf("unknown kind error %v", err)
	}
	_, err = routines.ParseBreakpoints("pain")
	if err == nil || !strings.Contains(err.Error(), "needs a threshold") || !strings.Contains(err.Error(), "pain>VALUE") {
		t.Errorf("threshold-less numeric error %v", err)
	}
	_, err = routines.ParseBreakpoints("downed>5")
	if err == nil || !strings.Contains(err.Error(), "takes no threshold") {
		t.Errorf("thresholded state kind error %v", err)
	}
	_, err = routines.ParseBreakpoints("pain>x")
	if err == nil || !strings.Contains(err.Error(), "needs a number") {
		t.Errorf("non-numeric threshold error %v", err)
	}
}

func TestDefaultBreakpointsAreDownedLetterFire(t *testing.T) {
	want := []routines.Breakpoint{{Kind: "downed"}, {Kind: "letter"}, {Kind: "fire"}}
	if got := routines.DefaultBreakpoints(); !reflect.DeepEqual(got, want) {
		t.Errorf("default breakpoints %v, want %v", got, want)
	}
}

func TestBreakpointStringRoundTripsTheFlagForm(t *testing.T) {
	for _, flagValue := range []string{"pain>60", "mood<10", "bleeding>134.5", "food<25", "downed", "letter", "fire"} {
		breakpoints, err := routines.ParseBreakpoints(flagValue)
		if err != nil {
			t.Fatalf("%s: parse: %v", flagValue, err)
		}
		if got := breakpoints[0].String(); got != flagValue {
			t.Errorf("String() = %q, want %q", got, flagValue)
		}
	}
}
