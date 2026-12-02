package routines

import (
	"context"
	"encoding/json"
	"fmt"
	"math"
	"strings"

	"rimworld-colony/internal/gabs"
)

type FireSighting struct {
	Cells           int
	NearestColonist string
	NearestDistance float64
}

type Area struct {
	MinX, MinZ, MaxX, MaxZ int
}

const (
	fireSearchPadding  = 20
	cellsInfoBlockSide = 32
)

type cellsInfoReply struct {
	Success bool   `json:"success"`
	Message string `json:"message"`
	Cells   []struct {
		X      int `json:"x"`
		Z      int `json:"z"`
		Things []struct {
			DefName   string `json:"defName"`
			Label     string `json:"label"`
			HitPoints int    `json:"hitPoints"`
		} `json:"things"`
	} `json:"cells"`
	Page struct {
		NextOffset *int `json:"nextOffset"`
	} `json:"page"`
}

func FindFires(ctx context.Context, c *gabs.Client, colonists []Colonist, alerts []Alert) (FireSighting, error) {
	area, found := areaAroundColony(colonists, alerts, fireSearchPadding)
	if !found {
		return FireSighting{}, nil
	}
	area, err := clampToMap(ctx, c, area)
	if err != nil {
		return FireSighting{}, err
	}

	var fireCells []Position
	for blockZ := area.MinZ; blockZ <= area.MaxZ; blockZ += cellsInfoBlockSide {
		for blockX := area.MinX; blockX <= area.MaxX; blockX += cellsInfoBlockSide {
			block := Area{
				MinX: blockX,
				MinZ: blockZ,
				MaxX: min(blockX+cellsInfoBlockSide-1, area.MaxX),
				MaxZ: min(blockZ+cellsInfoBlockSide-1, area.MaxZ),
			}
			cells, err := fireCellsIn(ctx, c, block)
			if err != nil {
				return FireSighting{}, err
			}
			fireCells = append(fireCells, cells...)
		}
	}

	sighting := FireSighting{Cells: len(fireCells)}
	for _, fire := range fireCells {
		for _, colonist := range colonists {
			distance := math.Hypot(float64(fire.X-colonist.Position.X), float64(fire.Z-colonist.Position.Z))
			if sighting.NearestColonist == "" || distance < sighting.NearestDistance {
				sighting.NearestColonist = colonist.Name
				sighting.NearestDistance = distance
			}
		}
	}
	return sighting, nil
}

func areaAroundColony(colonists []Colonist, alerts []Alert, padding int) (Area, bool) {
	var points []Position
	for _, colonist := range colonists {
		points = append(points, colonist.Position)
	}
	for _, alert := range alerts {
		for _, target := range alert.Targets {
			if target.Position != nil {
				points = append(points, *target.Position)
			}
		}
	}
	if len(points) == 0 {
		return Area{}, false
	}
	area := Area{MinX: points[0].X, MinZ: points[0].Z, MaxX: points[0].X, MaxZ: points[0].Z}
	for _, point := range points {
		area.MinX = min(area.MinX, point.X)
		area.MinZ = min(area.MinZ, point.Z)
		area.MaxX = max(area.MaxX, point.X)
		area.MaxZ = max(area.MaxZ, point.Z)
	}
	return Area{
		MinX: max(0, area.MinX-padding),
		MinZ: max(0, area.MinZ-padding),
		MaxX: area.MaxX + padding,
		MaxZ: area.MaxZ + padding,
	}, true
}

func clampToMap(ctx context.Context, c *gabs.Client, area Area) (Area, error) {
	lastX, err := lastCellOnMap(ctx, c, area.MinX, area.MaxX, func(x int) Position { return Position{X: x, Z: area.MinZ} })
	if err != nil {
		return Area{}, err
	}
	lastZ, err := lastCellOnMap(ctx, c, area.MinZ, area.MaxZ, func(z int) Position { return Position{X: area.MinX, Z: z} })
	if err != nil {
		return Area{}, err
	}
	area.MaxX = lastX
	area.MaxZ = lastZ
	return area, nil
}

func lastCellOnMap(ctx context.Context, c *gabs.Client, knownOnMap, wanted int, cellAt func(int) Position) (int, error) {
	onMap, err := cellIsOnMap(ctx, c, cellAt(wanted))
	if err != nil || onMap {
		return wanted, err
	}
	low, high := knownOnMap, wanted
	for high-low > 1 {
		middle := (low + high) / 2
		onMap, err := cellIsOnMap(ctx, c, cellAt(middle))
		if err != nil {
			return 0, err
		}
		if onMap {
			low = middle
		} else {
			high = middle
		}
	}
	return low, nil
}

func cellIsOnMap(ctx context.Context, c *gabs.Client, cell Position) (bool, error) {
	raw, err := c.CallGame(ctx, "rimworld/get_cells_info", map[string]any{"x": cell.X, "z": cell.Z, "width": 1, "height": 1}, 15)
	if err != nil {
		return false, err
	}
	var reply cellsInfoReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return false, fmt.Errorf("get_cells_info reply: %w", err)
	}
	return reply.Success, nil
}

func fireCellsIn(ctx context.Context, c *gabs.Client, block Area) ([]Position, error) {
	var fireCells []Position
	offset := 0
	for {
		raw, err := c.CallGame(ctx, "rimworld/get_cells_info", map[string]any{
			"x":      block.MinX,
			"z":      block.MinZ,
			"width":  block.MaxX - block.MinX + 1,
			"height": block.MaxZ - block.MinZ + 1,
			"offset": offset,
		}, 15)
		if err != nil {
			return nil, err
		}
		var reply cellsInfoReply
		if err := json.Unmarshal(raw, &reply); err != nil {
			return nil, fmt.Errorf("get_cells_info reply: %w", err)
		}
		if !reply.Success {
			return nil, fmt.Errorf("get_cells_info at (%d,%d): %s", block.MinX, block.MinZ, reply.Message)
		}
		for _, cell := range reply.Cells {
			for _, thing := range cell.Things {
				if thing.DefName == "Fire" {
					fireCells = append(fireCells, Position{X: cell.X, Z: cell.Z})
					break
				}
			}
		}
		if reply.Page.NextOffset == nil {
			return fireCells, nil
		}
		offset = *reply.Page.NextOffset
	}
}

func hasFireAlert(alerts []Alert) bool {
	for _, alert := range alerts {
		if strings.Contains(strings.ToLower(alert.Label), "fire") {
			return true
		}
	}
	return false
}
