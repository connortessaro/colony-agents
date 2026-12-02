package routines

import (
	"context"
	"fmt"

	"rimworld-colony/internal/gabs"
)

// huntDesignatorID is the Architect > Orders > Hunt designator, discovered live via
// rimworld/list_architect_designators (category orders) on Aprimay 5502.
const huntDesignatorID = "architect-designator:orders:highlight-designator-tutortagnotset-4"

const defaultHuntRange = 60

func hunt(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "hunt [-range 60]"
	flags := newFlags("hunt")
	huntRange := flags.Int("range", defaultHuntRange, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	if *huntRange < 1 {
		return usage(help, fmt.Errorf("-range must be at least 1"))
	}

	colonists, err := listColonists(ctx, c)
	if err != nil {
		return failed(err)
	}
	if len(colonists) == 0 {
		return failed(fmt.Errorf("no colonists to anchor the hunt search"))
	}
	area, found := areaAround(colonists, *huntRange)
	if !found {
		return failed(fmt.Errorf("no colonist positions to anchor the hunt search"))
	}
	area, err = clampToMap(ctx, c, area)
	if err != nil {
		return failed(err)
	}

	designated := 0
	for blockZ := area.MinZ; blockZ <= area.MaxZ; blockZ += cellsInfoBlockSide {
		for blockX := area.MinX; blockX <= area.MaxX; blockX += cellsInfoBlockSide {
			block := Area{
				MinX: blockX,
				MinZ: blockZ,
				MaxX: min(blockX+cellsInfoBlockSide-1, area.MaxX),
				MaxZ: min(blockZ+cellsInfoBlockSide-1, area.MaxZ),
			}
			count, rejected, err := applyDesignator(ctx, c, huntDesignatorID, block)
			if err != nil {
				return failed(err)
			}
			if !rejected {
				designated += count
			}
		}
	}
	if designated == 0 {
		return success("hunt: no huntable animals in range (hunters will auto-target designated animals)")
	}
	return success(fmt.Sprintf("hunt: designated %d animal cells (work priority Hunting does the rest)", designated))
}
