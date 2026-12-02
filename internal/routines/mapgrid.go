package routines

import (
	"encoding/json"
	"fmt"
	"math"
	"slices"
	"strconv"
	"strings"
)

type PawnKind string

const (
	KindColonist PawnKind = "colonist"
	KindHostile  PawnKind = "hostile"
	KindPrisoner PawnKind = "prisoner"
	KindAnimal   PawnKind = "animal"
	KindNeutral  PawnKind = "neutral"
)

var kindsInLegendOrder = []PawnKind{KindColonist, KindHostile, KindPrisoner, KindAnimal, KindNeutral}

var pawnSymbolsByKind = map[PawnKind]string{
	KindColonist: "123456789",
	KindHostile:  "abcdefghijklmnopqrstuvwxyz",
	KindPrisoner: "P",
	KindAnimal:   "&",
	KindNeutral:  "&",
}

type MapPawn struct {
	Name        string
	Kind        PawnKind
	At          Position
	Downed      bool
	Drafted     bool
	MentalState string
	Job         string
	LordJob     string
	LordToil    string
	Destination *Position
	Path        []Position
}

type MapGrid struct {
	MapWidth  int
	MapHeight int
	Area      Area
	Rows      []string
	Pawns     []MapPawn
}

type FoundPath struct {
	Found bool
	Cost  int
	Cells []Position
}

type MapView struct {
	Area  Area
	Scale int
}

type Canvas struct {
	View  MapView
	Cells [][]rune
}

var mapSymbols = []struct {
	Symbol  rune
	Meaning string
}{
	{'!', "fire"},
	{'+', "door"},
	{'#', "wall or building, blocks movement"},
	{'%', "natural rock, blocks movement"},
	{'x', "trap"},
	{'~', "deep water or other ground nobody can walk on"},
	{'*', "route a hostile is walking"},
	{'o', "requested route"},
	{':', "route a colonist is walking"},
	{'T', "tree"},
	{'=', "furniture, sandbags or other building you can walk past"},
	{',', "slow ground: shallow water, mud, rubble"},
	{'.', "open ground"},
	{' ', "unexplored"},
}

const (
	hostilePathSymbol  = '*'
	colonistPathSymbol = ':'
	routeSymbol        = 'o'
	columnLabelSpacing = 10
)

func DecodeMapGrid(raw json.RawMessage) (MapGrid, error) {
	var reply struct {
		gameOutcome
		MapWidth  int      `json:"mapWidth"`
		MapHeight int      `json:"mapHeight"`
		MinX      int      `json:"minX"`
		MinZ      int      `json:"minZ"`
		MaxX      int      `json:"maxX"`
		MaxZ      int      `json:"maxZ"`
		Rows      []string `json:"rows"`
		Pawns     []struct {
			Name        string    `json:"name"`
			Kind        string    `json:"kind"`
			X           int       `json:"x"`
			Z           int       `json:"z"`
			Downed      bool      `json:"downed"`
			Drafted     bool      `json:"drafted"`
			MentalState string    `json:"mentalState"`
			Job         string    `json:"job"`
			LordJob     string    `json:"lordJob"`
			LordToil    string    `json:"lordToil"`
			Destination *Position `json:"destination"`
			Path        [][2]int  `json:"path"`
		} `json:"pawns"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return MapGrid{}, fmt.Errorf("map_grid reply: %w", err)
	}
	if !reply.Success {
		return MapGrid{}, fmt.Errorf("map_grid: %s", reply.Message)
	}
	area := Area{MinX: reply.MinX, MinZ: reply.MinZ, MaxX: reply.MaxX, MaxZ: reply.MaxZ}
	width := area.MaxX - area.MinX + 1
	if len(reply.Rows) != area.MaxZ-area.MinZ+1 {
		return MapGrid{}, fmt.Errorf("map_grid: %d rows for z %d..%d", len(reply.Rows), area.MinZ, area.MaxZ)
	}
	for index, row := range reply.Rows {
		if len(row) != width {
			return MapGrid{}, fmt.Errorf("map_grid: row %d has %d characters, want %d", index, len(row), width)
		}
	}

	grid := MapGrid{MapWidth: reply.MapWidth, MapHeight: reply.MapHeight, Area: area, Rows: reply.Rows}
	for _, pawn := range reply.Pawns {
		kind := PawnKind(pawn.Kind)
		if _, known := pawnSymbolsByKind[kind]; !known {
			return MapGrid{}, fmt.Errorf("map_grid: pawn %s has unknown kind %q", pawn.Name, pawn.Kind)
		}
		var path []Position
		for _, cell := range pawn.Path {
			path = append(path, Position{X: cell[0], Z: cell[1]})
		}
		grid.Pawns = append(grid.Pawns, MapPawn{
			Name:        pawn.Name,
			Kind:        kind,
			At:          Position{X: pawn.X, Z: pawn.Z},
			Downed:      pawn.Downed,
			Drafted:     pawn.Drafted,
			MentalState: pawn.MentalState,
			Job:         pawn.Job,
			LordJob:     strings.TrimPrefix(pawn.LordJob, "LordJob_"),
			LordToil:    strings.TrimPrefix(pawn.LordToil, "LordToil_"),
			Destination: pawn.Destination,
			Path:        path,
		})
	}
	return grid, nil
}

func DecodeFoundPath(raw json.RawMessage) (FoundPath, error) {
	var reply struct {
		gameOutcome
		Found bool     `json:"found"`
		Cost  int      `json:"cost"`
		Cells [][2]int `json:"cells"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return FoundPath{}, fmt.Errorf("find_path reply: %w", err)
	}
	if !reply.Success {
		return FoundPath{}, fmt.Errorf("find_path: %s", reply.Message)
	}
	found := FoundPath{Found: reply.Found, Cost: reply.Cost}
	for _, cell := range reply.Cells {
		found.Cells = append(found.Cells, Position{X: cell[0], Z: cell[1]})
	}
	return found, nil
}

func PawnSymbols(pawns []MapPawn) []rune {
	usedByKind := map[PawnKind]int{}
	symbols := make([]rune, len(pawns))
	for index, pawn := range pawns {
		sequence := []rune(pawnSymbolsByKind[pawn.Kind])
		symbols[index] = sequence[min(usedByKind[pawn.Kind], len(sequence)-1)]
		usedByKind[pawn.Kind]++
	}
	return symbols
}

func RenderMap(grid MapGrid, view MapView, route []Position) Canvas {
	view.Scale = max(view.Scale, 1)
	area := view.Area
	cells := make([][]rune, area.MaxZ-area.MinZ+1)
	for row := range cells {
		cells[row] = make([]rune, area.MaxX-area.MinX+1)
		for col := range cells[row] {
			cells[row][col] = grid.symbolAt(Position{X: area.MinX + col, Z: area.MaxZ - row})
		}
	}
	draw := func(cell Position, symbol rune) {
		if contains(area, cell) {
			cells[area.MaxZ-cell.Z][cell.X-area.MinX] = symbol
		}
	}

	for _, pawn := range grid.Pawns {
		if pawn.Kind == KindHostile {
			for _, cell := range pawn.Path {
				draw(cell, hostilePathSymbol)
			}
		}
	}
	for _, pawn := range grid.Pawns {
		if pawn.Kind == KindColonist {
			for _, cell := range pawn.Path {
				draw(cell, colonistPathSymbol)
			}
		}
	}
	for _, cell := range route {
		draw(cell, routeSymbol)
	}
	symbols := PawnSymbols(grid.Pawns)
	for kindIndex := len(kindsInLegendOrder) - 1; kindIndex >= 0; kindIndex-- {
		for index, pawn := range grid.Pawns {
			if pawn.Kind == kindsInLegendOrder[kindIndex] {
				draw(pawn.At, symbols[index])
			}
		}
	}

	return Canvas{View: view, Cells: downsample(cells, view.Scale)}
}

func (grid MapGrid) symbolAt(cell Position) rune {
	if !contains(grid.Area, cell) {
		return ' '
	}
	return rune(grid.Rows[grid.Area.MaxZ-cell.Z][cell.X-grid.Area.MinX])
}

func contains(area Area, cell Position) bool {
	return cell.X >= area.MinX && cell.X <= area.MaxX && cell.Z >= area.MinZ && cell.Z <= area.MaxZ
}

func downsample(cells [][]rune, scale int) [][]rune {
	if scale == 1 {
		return cells
	}
	height, width := len(cells), len(cells[0])
	blockRows := (height + scale - 1) / scale
	blockCols := (width + scale - 1) / scale
	blocks := make([][]rune, blockRows)
	for row := range blocks {
		blocks[row] = []rune(strings.Repeat(" ", blockCols))
	}
	for row := range cells {
		blockRow := blockRows - 1 - (height-1-row)/scale
		for col, symbol := range cells[row] {
			blockCol := col / scale
			if importance(symbol) > importance(blocks[blockRow][blockCol]) {
				blocks[blockRow][blockCol] = symbol
			}
		}
	}
	return blocks
}

func importance(symbol rune) int {
	for index, entry := range mapSymbols {
		if entry.Symbol == symbol {
			return len(mapSymbols) - index
		}
	}
	return len(mapSymbols) + 1
}

func (canvas Canvas) CellXOfColumn(col int) int {
	return canvas.View.Area.MinX + col*canvas.View.Scale
}

func (canvas Canvas) CellZOfRow(row int) int {
	return canvas.View.Area.MinZ + (len(canvas.Cells)-1-row)*canvas.View.Scale
}

func LabelCanvas(canvas Canvas) []string {
	rows, cols := len(canvas.Cells), len(canvas.Cells[0])
	gutter := max(len(strconv.Itoa(canvas.CellZOfRow(0))), len(strconv.Itoa(canvas.CellZOfRow(rows-1))))
	header := []rune(strings.Repeat(" ", gutter+1+cols))
	for col := firstLabelledColumn(canvas); col < cols; col += columnLabelSpacing {
		label := strconv.Itoa(canvas.CellXOfColumn(col))
		if col+len(label) <= cols {
			copy(header[gutter+1+col:], []rune(label))
		}
	}
	lines := []string{strings.TrimRight(string(header), " ")}
	for row, cells := range canvas.Cells {
		lines = append(lines, fmt.Sprintf("%*d %s", gutter, canvas.CellZOfRow(row), string(cells)))
	}
	return lines
}

func firstLabelledColumn(canvas Canvas) int {
	roundStep := columnLabelSpacing * canvas.View.Scale
	for col := 0; col < min(columnLabelSpacing, len(canvas.Cells[0])); col++ {
		if canvas.CellXOfColumn(col)%roundStep == 0 {
			return col
		}
	}
	return 0
}

func MapLegend(grid MapGrid, canvas Canvas) []string {
	symbols := PawnSymbols(grid.Pawns)
	var lines []string
	for _, kind := range kindsInLegendOrder {
		for index, pawn := range grid.Pawns {
			if pawn.Kind != kind {
				continue
			}
			inView := contains(canvas.View.Area, pawn.At)
			if inView || pawn.Kind == KindHostile {
				lines = append(lines, pawnLegendLine(symbols[index], pawn, inView))
			}
		}
	}

	present := map[rune]bool{}
	for _, row := range canvas.Cells {
		for _, symbol := range row {
			present[symbol] = true
		}
	}
	for _, entry := range mapSymbols {
		if present[entry.Symbol] {
			lines = append(lines, fmt.Sprintf("%q  %s", entry.Symbol, entry.Meaning))
		}
	}
	return append(lines, hostileSummary(grid.Pawns))
}

func pawnLegendLine(symbol rune, pawn MapPawn, inView bool) string {
	fields := []string{string(symbol), pawn.Name, string(pawn.Kind)}
	if pawn.Downed {
		fields = append(fields, "DOWNED")
	}
	if pawn.Drafted {
		fields = append(fields, "drafted")
	}
	if pawn.MentalState != "" {
		fields = append(fields, pawn.MentalState)
	}
	fields = append(fields, fmt.Sprintf("at %d,%d", pawn.At.X, pawn.At.Z))
	if pawn.Destination != nil {
		fields = append(fields, fmt.Sprintf("-> %d,%d (%d cells)", pawn.Destination.X, pawn.Destination.Z, len(pawn.Path)))
	}
	if pawn.LordJob != "" {
		fields = append(fields, pawn.LordJob+"/"+pawn.LordToil)
	}
	if pawn.Job != "" {
		fields = append(fields, "job: "+pawn.Job)
	}
	if !inView {
		fields = append(fields, "(off map view)")
	}
	return strings.Join(fields, "  ")
}

func hostileSummary(pawns []MapPawn) string {
	hostiles := slices.DeleteFunc(slices.Clone(pawns), func(pawn MapPawn) bool { return pawn.Kind != KindHostile })
	colonists := slices.DeleteFunc(slices.Clone(pawns), func(pawn MapPawn) bool { return pawn.Kind != KindColonist })
	if len(hostiles) == 0 {
		return "hostiles: none"
	}
	nearest := math.Inf(1)
	var nearestHostile, nearestColonist string
	for _, hostile := range hostiles {
		for _, colonist := range colonists {
			distance := math.Hypot(float64(hostile.At.X-colonist.At.X), float64(hostile.At.Z-colonist.At.Z))
			if distance < nearest {
				nearest, nearestHostile, nearestColonist = distance, hostile.Name, colonist.Name
			}
		}
	}
	if nearestHostile == "" {
		return fmt.Sprintf("hostiles: %d", len(hostiles))
	}
	return fmt.Sprintf("hostiles: %d, nearest: %s is %.0f cells from %s", len(hostiles), nearestHostile, nearest, nearestColonist)
}
