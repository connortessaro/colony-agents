package routines_test

import (
	"context"
	"encoding/json"
	"fmt"
	"math"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs"
	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

func TestHealthShowsPainAndBleedingAsPercents(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{
		"colony/pawn_status": `{"success":true,"pawns":[{"name":"Smith","downed":true,"job":"LayDown","bleedRatePerDay":45,"hoursUntilBleedOut":6.25,"pain":35,"moodPercent":31}]}`,
	})

	result := runRoutine(t, fake, "health", "Smith")

	text := strings.Join(result.Lines, "\n")
	if !strings.Contains(text, "pain=35%") || !strings.Contains(text, "45%/day") {
		t.Errorf("pain and bleeding are not shown as the whole percents the game sent: %q", result.Lines)
	}
}

const fakeMapSize = 250

type fakeColony struct {
	colonists string
	alerts    string
	fires     map[routines.Position]bool
}

func (colony fakeColony) reply(call gabstest.GameCall) gabstest.Reply {
	switch call.Tool {
	case "rimworld/list_colonists":
		return gabstest.Reply{Text: colony.colonists}
	case "rimworld/list_alerts":
		return gabstest.Reply{Text: colony.alerts}
	case "rimworld/get_cells_info":
		return gabstest.Reply{Text: colony.cellsInfo(call.Arguments)}
	}
	return gabstest.Reply{Text: `{"success":true}`}
}

func (colony fakeColony) cellsInfo(arguments map[string]any) string {
	number := func(name string, fallback int) int {
		if value, found := arguments[name].(float64); found {
			return int(value)
		}
		return fallback
	}
	x, z, width, height, offset := number("x", 0), number("z", 0), number("width", 1), number("height", 1), number("offset", 0)
	if x < 0 || z < 0 || x+width > fakeMapSize || z+height > fakeMapSize {
		return fmt.Sprintf(`{"success":false,"message":"Cell (%d, %d) is out of bounds for the current map."}`, x, z)
	}
	const pageSize = 100
	var cells []map[string]any
	for index := offset; index < width*height && index < offset+pageSize; index++ {
		cell := routines.Position{X: x + index%width, Z: z + index/width}
		things := []map[string]any{{"defName": "Plant_Grass"}}
		if colony.fires[cell] {
			things = append(things, map[string]any{"defName": "Fire"})
		}
		cells = append(cells, map[string]any{"x": cell.X, "z": cell.Z, "things": things})
	}
	page := map[string]any{"offset": offset, "returned": len(cells), "total": width * height}
	if offset+pageSize < width*height {
		page["nextOffset"] = offset + pageSize
	}
	reply, _ := json.Marshal(map[string]any{"success": true, "cells": cells, "page": page})
	return string(reply)
}

func burningColony() fakeColony {
	return fakeColony{
		colonists: `{"success":true,"colonists":[{"name":"Tayz","position":{"x":120,"z":113}},{"name":"Preston","position":{"x":240,"z":245}}]}`,
		alerts:    `{"alerts":[{"priority":"Critical","label":"Fire!","targets":[{"position":{"x":131,"z":111}}]}]}`,
		fires: map[routines.Position]bool{
			{X: 131, Z: 111}: true, {X: 132, Z: 111}: true, {X: 133, Z: 111}: true,
			{X: 100, Z: 140}: true, {X: 122, Z: 113}: true,
		},
	}
}

func TestFindFiresCountsEveryBurningCellAndTheNearestColonist(t *testing.T) {
	fake := gabstest.New(t)
	colony := burningColony()
	fake.GameTool = colony.reply
	client, err := gabs.Connect(context.Background(), fake.URL)
	if err != nil {
		t.Fatal(err)
	}
	var colonists []routines.Colonist
	var alerts struct{ Alerts []routines.Alert }
	json.Unmarshal([]byte(`[{"name":"Tayz","position":{"x":120,"z":113}},{"name":"Preston","position":{"x":240,"z":245}}]`), &colonists)
	json.Unmarshal([]byte(colony.alerts), &alerts)

	fires, err := routines.FindFires(context.Background(), client, colonists, alerts.Alerts)

	if err != nil {
		t.Fatalf("FindFires: %v", err)
	}
	if fires.Cells != 5 || fires.NearestColonist != "Tayz" || math.Abs(fires.NearestDistance-2) > 0.01 {
		t.Errorf("fires %+v, want 5 cells with Tayz 2 cells away", fires)
	}
}

func fireLines(lines []string) []string {
	var fire []string
	for _, line := range lines {
		if strings.HasPrefix(line, "fire:") {
			fire = append(fire, line)
		}
	}
	return fire
}

func TestTickAndStatusPrintOneFireLineOnlyWhenSomethingBurns(t *testing.T) {
	for _, command := range []string{"tick", "status"} {
		burning := burningColony()
		quiet := burningColony()
		quiet.fires = nil
		for _, testCase := range []struct {
			colony    fakeColony
			wantLines int
		}{{burning, 1}, {quiet, 0}} {
			fake := gabstest.New(t)
			colony := testCase.colony
			fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
				switch call.Tool {
				case "rimworld/play_until_letter":
					return gabstest.Reply{Text: `{"success":true,"advancedTicks":2400,"completionReason":"timeout"}`}
				case "rimbridge/run_lua_file":
					return gabstest.Reply{Text: `{"success":true,"result":{"people":"","alerts":"","letters":"","food":""}}`}
				}
				return colony.reply(call)
			}

			result := runRoutine(t, fake, command)

			if !result.OK {
				t.Fatalf("%s failed: %q", command, result.Lines)
			}
			if got := fireLines(result.Lines); len(got) != testCase.wantLines {
				t.Errorf("%s with %d fires: fire lines %q", command, len(colony.fires), got)
			}
		}
	}
}

func TestStatusSkipsTheFireScanWhenNoFireAlertExists(t *testing.T) {
	// without a fire alert the only cell reads are the food scan, and no fire
	// line is printed
	scansNoAlert := 0
	fakeNoAlert := gabstest.New(t)
	fakeNoAlert.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		if call.Tool == "rimworld/get_cells_info" {
			scansNoAlert++
		}
		if call.Tool == "rimbridge/run_lua_file" {
			return gabstest.Reply{Text: `{"success":true,"result":{"people":"","alerts":"","letters":"","food":""}}`}
		}
		return burningColony().reply(call)
	}
	colonyNoAlert := burningColony()
	colonyNoAlert.alerts = `{"alerts":[{"priority":"High","label":"Low food"}]}`
	fakeNoAlert.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		if call.Tool == "rimworld/get_cells_info" {
			scansNoAlert++
		}
		if call.Tool == "rimbridge/run_lua_file" {
			return gabstest.Reply{Text: `{"success":true,"result":{"people":"","alerts":"","letters":"","food":""}}`}
		}
		return colonyNoAlert.reply(call)
	}

	result := runRoutine(t, fakeNoAlert, "status")

	if !result.OK {
		t.Fatalf("status failed: %q", result.Lines)
	}
	if scansNoAlert == 0 {
		t.Fatalf("no cell reads at all; the food scan never ran")
	}
	if got := fireLines(result.Lines); len(got) != 0 {
		t.Errorf("fire lines without a fire alert: %q", got)
	}

	// the same colony with a fire alert adds the fire scan on top
	scansAlert := 0
	fakeAlert := gabstest.New(t)
	fakeAlert.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		if call.Tool == "rimworld/get_cells_info" {
			scansAlert++
		}
		if call.Tool == "rimbridge/run_lua_file" {
			return gabstest.Reply{Text: `{"success":true,"result":{"people":"","alerts":"","letters":"","food":""}}`}
		}
		return burningColony().reply(call)
	}

	resultAlert := runRoutine(t, fakeAlert, "status")

	if got := fireLines(resultAlert.Lines); len(got) == 0 {
		t.Errorf("no fire line with an active fire alert: %q", resultAlert.Lines)
	}
	if scansAlert <= scansNoAlert {
		t.Errorf("fire alert ran %d cell reads, want more than the %d food-only reads", scansAlert, scansNoAlert)
	}
}

func TestStatusScansForFireWhenTheFireAlertExists(t *testing.T) {
	colony := burningColony()
	scans := 0
	fake := gabstest.New(t)
	fake.GameTool = func(call gabstest.GameCall) gabstest.Reply {
		if call.Tool == "rimworld/get_cells_info" {
			scans++
		}
		if call.Tool == "rimbridge/run_lua_file" {
			return gabstest.Reply{Text: `{"success":true,"result":{"people":"","alerts":"","letters":"","food":""}}`}
		}
		return colony.reply(call)
	}

	result := runRoutine(t, fake, "status")

	if !result.OK {
		t.Fatalf("status failed: %q", result.Lines)
	}
	if scans == 0 {
		t.Errorf("no fire scan despite an active fire alert")
	}
}
