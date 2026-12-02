package routines_test

import (
	"encoding/json"
	"fmt"
	"strconv"
	"strings"
	"testing"

	"rimworld-colony/internal/routines"
)

func openGround(area routines.Area) routines.MapGrid {
	var rows []string
	for z := area.MaxZ; z >= area.MinZ; z-- {
		rows = append(rows, strings.Repeat(".", area.MaxX-area.MinX+1))
	}
	return routines.MapGrid{MapWidth: 250, MapHeight: 250, Area: area, Rows: rows}
}

func withSymbol(grid routines.MapGrid, x, z int, symbol byte) routines.MapGrid {
	row := []byte(grid.Rows[grid.Area.MaxZ-z])
	row[x-grid.Area.MinX] = symbol
	grid.Rows[grid.Area.MaxZ-z] = string(row)
	return grid
}

func symbolAt(canvas routines.Canvas, x, z int) rune {
	area := canvas.View.Area
	return canvas.Cells[area.MaxZ-z][x-area.MinX]
}

func pawn(name string, kind routines.PawnKind, x, z int, path ...routines.Position) routines.MapPawn {
	return routines.MapPawn{Name: name, Kind: kind, At: routines.Position{X: x, Z: z}, Path: path}
}

func TestDecodeMapGridReadsPawnsWithTheirRoute(t *testing.T) {
	raw := json.RawMessage(`{"success":true,"mapWidth":250,"mapHeight":250,"minX":10,"minZ":20,"maxX":12,"maxZ":21,
		"rows":["#+.","..T"],
		"pawns":[{"name":"Kel","kind":"hostile","x":12,"z":20,"downed":false,"drafted":false,"mentalState":null,
			"job":"Attacking Smith","lordJob":"LordJob_AssaultColony","lordToil":"LordToil_AssaultColony",
			"destination":{"x":30,"z":40},"path":[[13,21],[14,22],[30,40]]}]}`)

	grid, err := routines.DecodeMapGrid(raw)
	if err != nil {
		t.Fatal(err)
	}
	if grid.Area != (routines.Area{MinX: 10, MinZ: 20, MaxX: 12, MaxZ: 21}) {
		t.Errorf("area %+v", grid.Area)
	}
	kel := grid.Pawns[0]
	if kel.Kind != routines.KindHostile || kel.At != (routines.Position{X: 12, Z: 20}) {
		t.Errorf("pawn %+v", kel)
	}
	if kel.Destination == nil || *kel.Destination != (routines.Position{X: 30, Z: 40}) {
		t.Errorf("destination %v, want 30,40", kel.Destination)
	}
	want := []routines.Position{{X: 13, Z: 21}, {X: 14, Z: 22}, {X: 30, Z: 40}}
	if fmt.Sprint(kel.Path) != fmt.Sprint(want) {
		t.Errorf("path %v, want %v in walking order", kel.Path, want)
	}
	if kel.LordJob != "AssaultColony" || kel.LordToil != "AssaultColony" {
		t.Errorf("lord %q/%q, want the class names without their LordJob_/LordToil_ prefix", kel.LordJob, kel.LordToil)
	}
}

func TestDecodeMapGridRejectsRowsThatDoNotMatchTheArea(t *testing.T) {
	raw := json.RawMessage(`{"success":true,"minX":0,"minZ":0,"maxX":2,"maxZ":1,"rows":["...",".."],"pawns":[]}`)
	if _, err := routines.DecodeMapGrid(raw); err == nil {
		t.Error("a row shorter than the area decoded without error")
	}
}

func TestEachPawnLandsOnItsCellWithItsSymbol(t *testing.T) {
	grid := openGround(routines.Area{MinX: 10, MinZ: 20, MaxX: 19, MaxZ: 27})
	grid.Pawns = []routines.MapPawn{
		pawn("Tayz", routines.KindColonist, 12, 25),
		pawn("Kel", routines.KindHostile, 18, 27),
		pawn("Smith", routines.KindColonist, 15, 21),
		pawn("Ona", routines.KindPrisoner, 10, 20),
		pawn("elk", routines.KindAnimal, 19, 20),
		pawn("Rix", routines.KindHostile, 11, 26),
	}

	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 1}, nil)

	if canvas.Cells[27-25][12-10] != '1' || canvas.Cells[27-21][15-10] != '2' {
		t.Errorf("colonists are not 1 and 2 at their cells")
	}
	if canvas.Cells[0][8] != 'a' || canvas.Cells[27-26][1] != 'b' {
		t.Errorf("hostiles are not a and b at their cells")
	}
	if canvas.Cells[7][0] != 'P' || canvas.Cells[7][9] != '&' {
		t.Errorf("prisoner at %q, animal at %q", canvas.Cells[7][0], canvas.Cells[7][9])
	}
}

func TestRoutesShowForHostilesAndColonistsButNotForAnimals(t *testing.T) {
	grid := openGround(routines.Area{MinX: 10, MinZ: 20, MaxX: 19, MaxZ: 27})
	grid.Pawns = []routines.MapPawn{
		pawn("Kel", routines.KindHostile, 18, 27, routines.Position{X: 13, Z: 23}),
		pawn("Tayz", routines.KindColonist, 12, 25, routines.Position{X: 16, Z: 24}),
		pawn("elk", routines.KindAnimal, 19, 20, routines.Position{X: 11, Z: 22}),
	}

	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 1}, nil)

	if got := symbolAt(canvas, 13, 23); got != '*' {
		t.Errorf("hostile route cell shows %q, want *", got)
	}
	if got := symbolAt(canvas, 16, 24); got != ':' {
		t.Errorf("colonist route cell shows %q, want :", got)
	}
	if got := symbolAt(canvas, 11, 22); got != '.' {
		t.Errorf("animal route cell shows %q, want plain ground", got)
	}
}

func TestRequestedRouteShowsUnderPawns(t *testing.T) {
	grid := openGround(routines.Area{MinX: 10, MinZ: 20, MaxX: 19, MaxZ: 27})
	grid.Pawns = []routines.MapPawn{pawn("Tayz", routines.KindColonist, 12, 21)}
	route := []routines.Position{{X: 11, Z: 21}, {X: 12, Z: 21}, {X: 13, Z: 21}}

	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 1}, route)

	if symbolAt(canvas, 11, 21) != 'o' || symbolAt(canvas, 13, 21) != 'o' {
		t.Errorf("route cells do not show o")
	}
	if got := symbolAt(canvas, 12, 21); got != '1' {
		t.Errorf("colonist on the route shows %q, want 1", got)
	}
}

func TestScaleTwoKeepsTheMostImportantSymbolInEachBlock(t *testing.T) {
	grid := openGround(routines.Area{MinX: 0, MinZ: 0, MaxX: 3, MaxZ: 3})
	grid = withSymbol(grid, 1, 0, '#')
	grid = withSymbol(grid, 2, 2, '#')
	grid.Pawns = []routines.MapPawn{pawn("Tayz", routines.KindColonist, 3, 3)}

	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 2}, nil)

	if len(canvas.Cells) != 2 || len(canvas.Cells[0]) != 2 {
		t.Fatalf("canvas %dx%d, want 2x2", len(canvas.Cells[0]), len(canvas.Cells))
	}
	if canvas.Cells[1][0] != '#' {
		t.Errorf("lower-left block shows %q, want the wall over ground", canvas.Cells[1][0])
	}
	if canvas.Cells[0][1] != '1' {
		t.Errorf("upper-right block shows %q, want the colonist over the wall", canvas.Cells[0][1])
	}
	if canvas.Cells[0][0] != '.' || canvas.Cells[1][1] != '.' {
		t.Errorf("open blocks show %q and %q", canvas.Cells[0][0], canvas.Cells[1][1])
	}
}

func TestAxisLabelsGiveExactCoordinates(t *testing.T) {
	grid := openGround(routines.Area{MinX: 95, MinZ: 40, MaxX: 121, MaxZ: 44})
	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 1}, nil)

	lines := routines.LabelCanvas(canvas)

	gutter := len(lines[1]) - len(canvas.Cells[0])
	for row := range canvas.Cells {
		if label := strings.TrimSpace(lines[1+row][:gutter]); label != strconv.Itoa(44-row) {
			t.Errorf("row %d labelled %q, want z %d", row, label, 44-row)
		}
	}
	for _, x := range []int{100, 110} {
		col := gutter + x - 95
		if got := lines[0][col : col+3]; got != strconv.Itoa(x) {
			t.Errorf("label above x %d reads %q", x, got)
		}
	}
	for start, label := range columnLabels(lines[0]) {
		if x, _ := strconv.Atoi(label); x != 95+start-gutter {
			t.Errorf("label %q sits above x %d", label, 95+start-gutter)
		}
	}
}

func columnLabels(header string) map[int]string {
	labels := map[int]string{}
	start := -1
	for index := 0; index <= len(header); index++ {
		isDigit := index < len(header) && header[index] >= '0' && header[index] <= '9'
		if isDigit && start < 0 {
			start = index
		}
		if !isDigit && start >= 0 {
			labels[start] = header[start:index]
			start = -1
		}
	}
	return labels
}

func TestScaledAxisLabelsGiveEachBlocksLowerLeftCell(t *testing.T) {
	grid := openGround(routines.Area{MinX: 0, MinZ: 0, MaxX: 39, MaxZ: 9})
	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 2}, nil)

	lines := routines.LabelCanvas(canvas)

	gutter := len(lines[1]) - len(canvas.Cells[0])
	if top := strings.TrimSpace(lines[1][:gutter]); top != "8" {
		t.Errorf("top row labelled %q, want 8 (block z 8-9)", top)
	}
	if bottom := strings.TrimSpace(lines[len(lines)-1][:gutter]); bottom != "0" {
		t.Errorf("bottom row labelled %q, want 0", bottom)
	}
	if got := lines[0][gutter+10 : gutter+12]; got != "20" {
		t.Errorf("label above column 10 reads %q, want x 20", got)
	}
}

func TestLegendListsAHostileOutsideTheView(t *testing.T) {
	grid := openGround(routines.Area{MinX: 10, MinZ: 20, MaxX: 19, MaxZ: 27})
	grid.Pawns = []routines.MapPawn{
		pawn("Tayz", routines.KindColonist, 12, 25),
		pawn("Kel", routines.KindHostile, 200, 210),
	}
	canvas := routines.RenderMap(grid, routines.MapView{Area: grid.Area, Scale: 1}, nil)

	legend := routines.MapLegend(grid, canvas)

	for _, row := range canvas.Cells {
		if strings.ContainsRune(string(row), 'a') {
			t.Errorf("hostile outside the view was drawn: %q", string(row))
		}
	}
	listed := false
	for _, line := range legend {
		if strings.Contains(line, "Kel") && strings.Contains(line, "200,210") {
			listed = true
		}
	}
	if !listed {
		t.Errorf("legend does not list Kel with its cell: %q", legend)
	}
}
