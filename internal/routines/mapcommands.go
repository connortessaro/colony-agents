package routines

import (
	"context"
	"errors"
	"fmt"

	"rimworld-colony/internal/gabs"
)

const (
	widestMapLine = 125
	pathFramePad  = 5
	farMapEdge    = 9999
)

func showMap(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "map [-x X -z Z] [-r 30] [-scale 1] [-whole]"
	flags := newFlags("map")
	centerX := flags.Int("x", -1, "")
	centerZ := flags.Int("z", -1, "")
	radius := flags.Int("r", 30, "")
	scale := flags.Int("scale", 1, "")
	whole := flags.Bool("whole", false, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	if (*centerX < 0) != (*centerZ < 0) {
		return usage(help, errors.New("give both -x and -z, or neither"))
	}
	if *scale < 1 || *radius < 0 {
		return usage(help, errors.New("-scale must be 1 or more and -r 0 or more"))
	}

	var request Area
	switch {
	case *whole:
		request = Area{MaxX: farMapEdge, MaxZ: farMapEdge}
	case *centerX >= 0:
		request = squareAround(Position{X: *centerX, Z: *centerZ}, *radius)
	default:
		probe, err := fetchMapGrid(ctx, c, Area{})
		if err != nil {
			return colonyFailure(err)
		}
		request = squareAround(ColonyCenter(probe), *radius)
	}

	grid, err := fetchMapGrid(ctx, c, request)
	if err != nil {
		return colonyFailure(err)
	}
	if *whole {
		*scale = max(*scale, scaleToFit(grid.Area))
	}
	canvas := RenderMap(grid, MapView{Area: grid.Area, Scale: *scale}, nil)
	return success(append(LabelCanvas(canvas), MapLegend(grid, canvas)...)...)
}

func showPath(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "path <fromX> <fromZ> <toX> <toZ> [-mode normal|doors|walls]"
	flags := newFlags("path")
	mode := flags.String("mode", "normal", "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 4 {
		return usage(help, err)
	}
	fromX, fromZ, err := parseCell(positional[0], positional[1])
	if err != nil {
		return usage(help, err)
	}
	toX, toZ, err := parseCell(positional[2], positional[3])
	if err != nil {
		return usage(help, err)
	}

	raw, err := callColonyTool(ctx, c, "colony/find_path", map[string]any{
		"fromX": fromX, "fromZ": fromZ, "toX": toX, "toZ": toZ, "mode": *mode,
	})
	if err != nil {
		return colonyFailure(err)
	}
	route, err := DecodeFoundPath(raw)
	if err != nil {
		return failed(err)
	}

	ends := []Position{{X: fromX, Z: fromZ}, {X: toX, Z: toZ}}
	grid, err := fetchMapGrid(ctx, c, frameAround(append(ends, route.Cells...), pathFramePad))
	if err != nil {
		return colonyFailure(err)
	}
	canvas := RenderMap(grid, MapView{Area: grid.Area, Scale: scaleToFit(grid.Area)}, route.Cells)

	summary := fmt.Sprintf("no route from %d,%d to %d,%d (mode %s)", fromX, fromZ, toX, toZ, *mode)
	if route.Found {
		summary = fmt.Sprintf("route found: cost %d, %d cells (mode %s)", route.Cost, len(route.Cells), *mode)
	}
	lines := append([]string{summary}, LabelCanvas(canvas)...)
	return success(append(lines, MapLegend(grid, canvas)...)...)
}

func fetchMapGrid(ctx context.Context, c *gabs.Client, area Area) (MapGrid, error) {
	raw, err := callColonyTool(ctx, c, "colony/map_grid", map[string]any{
		"minX": area.MinX, "minZ": area.MinZ, "maxX": area.MaxX, "maxZ": area.MaxZ,
	})
	if err != nil {
		return MapGrid{}, err
	}
	return DecodeMapGrid(raw)
}

func ColonyCenter(grid MapGrid) Position {
	var sumX, sumZ, count int
	for _, pawn := range grid.Pawns {
		if pawn.Kind == KindColonist {
			sumX += pawn.At.X
			sumZ += pawn.At.Z
			count++
		}
	}
	if count == 0 {
		return Position{X: grid.MapWidth / 2, Z: grid.MapHeight / 2}
	}
	return Position{X: sumX / count, Z: sumZ / count}
}

func squareAround(center Position, radius int) Area {
	return Area{MinX: center.X - radius, MinZ: center.Z - radius, MaxX: center.X + radius, MaxZ: center.Z + radius}
}

func frameAround(cells []Position, padding int) Area {
	frame := Area{MinX: cells[0].X, MinZ: cells[0].Z, MaxX: cells[0].X, MaxZ: cells[0].Z}
	for _, cell := range cells {
		frame.MinX = min(frame.MinX, cell.X)
		frame.MinZ = min(frame.MinZ, cell.Z)
		frame.MaxX = max(frame.MaxX, cell.X)
		frame.MaxZ = max(frame.MaxZ, cell.Z)
	}
	return Area{MinX: frame.MinX - padding, MinZ: frame.MinZ - padding, MaxX: frame.MaxX + padding, MaxZ: frame.MaxZ + padding}
}

func scaleToFit(area Area) int {
	width := area.MaxX - area.MinX + 1
	return max(1, (width+widestMapLine-1)/widestMapLine)
}
