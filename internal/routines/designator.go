package routines

import (
	"context"
	"encoding/json"
	"fmt"

	"rimworld-colony/internal/gabs"
)

// applyDesignator applies an Architect designator to a cell rectangle and returns
// how many cells the game accepted. A rect over fogged or otherwise unmarkable
// ground comes back rejected=false cells rather than an error — animals are not
// visible there anyway, so hunt skips those blocks.
func applyDesignator(ctx context.Context, c *gabs.Client, designatorID string, block Area) (accepted int, rejected bool, err error) {
	raw, err := c.CallGame(ctx, "rimworld/apply_architect_designator", map[string]any{
		"designatorId": designatorID,
		"x":            block.MinX,
		"z":            block.MinZ,
		"width":        block.MaxX - block.MinX + 1,
		"height":       block.MaxZ - block.MinZ + 1,
	}, 20)
	if err != nil {
		return 0, false, err
	}
	var reply struct {
		Success           bool `json:"success"`
		AcceptedCellCount int  `json:"acceptedCellCount"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return 0, false, fmt.Errorf("apply_architect_designator reply: %w", err)
	}
	if !reply.Success {
		return 0, true, nil
	}
	return reply.AcceptedCellCount, false, nil
}
