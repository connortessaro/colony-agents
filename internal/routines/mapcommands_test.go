package routines_test

import (
	"encoding/json"
	"fmt"
	"strings"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

type fakeMap struct {
	pawns string
	route string
}

func (fake fakeMap) reply(call gabstest.GameCall) gabstest.Reply {
	if call.Tool == "colony/find_path" {
		return gabstest.Reply{Text: fake.route}
	}
	if call.Tool != "colony/map_grid" {
		return gabstest.Reply{Text: `{"success":true}`}
	}
	clamp := func(name string) int {
		return min(max(int(call.Arguments[name].(float64)), 0), fakeMapSize-1)
	}
	area := routines.Area{MinX: clamp("minX"), MinZ: clamp("minZ"), MaxX: clamp("maxX"), MaxZ: clamp("maxZ")}
	rows, _ := json.Marshal(openGround(area).Rows)
	return gabstest.Reply{Text: fmt.Sprintf(`{"success":true,"mapWidth":%d,"mapHeight":%d,"minX":%d,"minZ":%d,"maxX":%d,"maxZ":%d,"rows":%s,"pawns":%s}`,
		fakeMapSize, fakeMapSize, area.MinX, area.MinZ, area.MaxX, area.MaxZ, rows, fake.pawns)}
}

func requestedArea(call gabstest.GameCall) routines.Area {
	number := func(name string) int { return int(call.Arguments[name].(float64)) }
	return routines.Area{MinX: number("minX"), MinZ: number("minZ"), MaxX: number("maxX"), MaxZ: number("maxZ")}
}

const twoColonists = `[{"name":"Tayz","kind":"colonist","x":100,"z":100},{"name":"Smith","kind":"colonist","x":110,"z":120}]`

func TestMapAroundACenterAsksOnlyForThatSquare(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{pawns: twoColonists}.reply

	result := runRoutine(t, fake, "map", "-x", "50", "-z", "60", "-r", "3")

	if !result.OK {
		t.Fatalf("map failed: %q", result.Lines)
	}
	calls := callsTo(fake, "colony/map_grid")
	if len(calls) != 1 {
		t.Fatalf("map_grid calls: %d, want 1", len(calls))
	}
	if got := requestedArea(calls[0]); got != (routines.Area{MinX: 47, MinZ: 57, MaxX: 53, MaxZ: 63}) {
		t.Errorf("asked for %+v", got)
	}
}

func TestMapWithoutACenterCentersOnTheColonists(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{pawns: twoColonists}.reply

	result := runRoutine(t, fake, "map", "-r", "10")

	if !result.OK {
		t.Fatalf("map failed: %q", result.Lines)
	}
	calls := callsTo(fake, "colony/map_grid")
	last := requestedArea(calls[len(calls)-1])
	if last != (routines.Area{MinX: 95, MinZ: 100, MaxX: 115, MaxZ: 120}) {
		t.Errorf("asked for %+v, want a radius-10 square around 105,110", last)
	}
}

func TestWholeMapFitsInto125Columns(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{pawns: twoColonists}.reply

	result := runRoutine(t, fake, "map", "-whole")

	if !result.OK {
		t.Fatalf("map failed: %q", result.Lines)
	}
	mapRow := result.Lines[1]
	gutter := len("249 ")
	if width := len(mapRow) - gutter; width > 125 {
		t.Errorf("a row of the 250-cell map is %d characters wide", width)
	}
}

func TestPathFramesTheRouteWithFiveCellsOfPadding(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{
		pawns: twoColonists,
		route: `{"success":true,"found":true,"cost":140,"cells":[[10,10],[15,12],[20,15]]}`,
	}.reply

	result := runRoutine(t, fake, "path", "10", "10", "20", "15", "-mode", "walls")

	if !result.OK {
		t.Fatalf("path failed: %q", result.Lines)
	}
	pathCalls := callsTo(fake, "colony/find_path")
	if len(pathCalls) != 1 || pathCalls[0].Arguments["mode"] != "walls" || pathCalls[0].Arguments["toZ"] != float64(15) {
		t.Errorf("find_path calls: %v", pathCalls)
	}
	gridCalls := callsTo(fake, "colony/map_grid")
	if got := requestedArea(gridCalls[0]); got != (routines.Area{MinX: 5, MinZ: 5, MaxX: 25, MaxZ: 20}) {
		t.Errorf("asked for %+v, want the route plus 5 cells", got)
	}
}

func TestPathWithoutModeWalksLikeAnOrdinaryRaider(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{
		pawns: twoColonists,
		route: `{"success":true,"found":true,"cost":20,"cells":[[1,1],[2,2]]}`,
	}.reply

	runRoutine(t, fake, "path", "1", "1", "2", "2")

	pathCalls := callsTo(fake, "colony/find_path")
	if len(pathCalls) != 1 || pathCalls[0].Arguments["mode"] != "normal" {
		t.Errorf("find_path calls: %v, want mode normal", pathCalls)
	}
}

func TestPathReportsTheGameFailure(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = fakeMap{route: `{"success":false,"message":"Unknown mode 'fly'. Valid modes: doors, walls, normal."}`}.reply

	result := runRoutine(t, fake, "path", "1", "1", "2", "2", "-mode", "fly")

	if result.OK || !strings.Contains(strings.Join(result.Lines, "\n"), "doors, walls, normal") {
		t.Errorf("result %v %q, want a failure that lists the valid modes", result.OK, result.Lines)
	}
}
