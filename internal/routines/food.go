package routines

import (
	"context"
	"encoding/json"
	"fmt"
	"strconv"
	"strings"

	"rimworld-colony/internal/gabs"
)

type FoodItem struct {
	Label     string
	Count     int
	Nutrition float64
}

type FoodSighting struct {
	Items         []FoodItem
	TotalFood     float64
	ColonistCount int
	Days          float64
}

const (
	defaultFoodPadding = 30
	colonistDailyFood  = 1.6
)

var mealNutrition = map[string]float64{
	"MealSimple":        0.9,
	"MealFine":          1.0,
	"MealLavish":        1.1,
	"MealSurvivalPack":  0.9,
	"MealNutrientPaste": 0.9,
	"Pemmican":          0.9,
	"Kibble":            0.05,
}

const rawFoodNutrition = 0.05

func isFoodDef(defName string) bool {
	if _, ok := mealNutrition[defName]; ok {
		return true
	}
	return strings.HasPrefix(defName, "Raw") || strings.HasPrefix(defName, "Meat_") || strings.HasPrefix(defName, "Berries")
}

func nutritionFor(defName string) float64 {
	if nutrition, ok := mealNutrition[defName]; ok {
		return nutrition
	}
	return rawFoodNutrition
}

func stackCount(label string) int {
	position := strings.LastIndex(label, " x")
	if position < 0 {
		return 1
	}
	count, err := strconv.Atoi(strings.TrimSpace(label[position+2:]))
	if err != nil || count < 1 {
		return 1
	}
	return count
}

func semicolonList(list string) []string {
	var items []string
	for _, item := range strings.Split(list, ";") {
		if item = strings.TrimSpace(item); item != "" {
			items = append(items, item)
		}
	}
	return items
}

func FoodReport(ctx context.Context, c *gabs.Client, colonists []Colonist) (FoodSighting, error) {
	return foodReport(ctx, c, colonists, defaultFoodPadding)
}

func foodReportLines(ctx context.Context, c *gabs.Client, colonists []Colonist) ([]string, error) {
	sighting, err := foodReport(ctx, c, colonists, defaultFoodPadding)
	if err != nil {
		return nil, err
	}
	return FormatFood(sighting), nil
}

func foodReport(ctx context.Context, c *gabs.Client, colonists []Colonist, padding int) (FoodSighting, error) {
	area, found := areaAround(colonists, padding)
	if !found {
		return FoodSighting{}, nil
	}
	area, err := clampToMap(ctx, c, area)
	if err != nil {
		return FoodSighting{}, err
	}

	byLabel := map[string]*FoodItem{}
	var order []string
	err = scanAreaThings(ctx, c, area, func(thing sightedThing) {
		if !isFoodDef(thing.DefName) {
			return
		}
		label := thing.Label
		if existing, ok := byLabel[label]; ok {
			existing.Count += stackCount(label)
			return
		}
		item := &FoodItem{Label: label, Count: stackCount(label), Nutrition: nutritionFor(thing.DefName)}
		byLabel[label] = item
		order = append(order, label)
	})
	if err != nil {
		return FoodSighting{}, err
	}

	sighting := FoodSighting{ColonistCount: len(colonists)}
	for _, label := range order {
		item := byLabel[label]
		sighting.Items = append(sighting.Items, *item)
		sighting.TotalFood += float64(item.Count) * item.Nutrition
	}
	if sighting.ColonistCount > 0 {
		sighting.Days = sighting.TotalFood / (colonistDailyFood * float64(sighting.ColonistCount))
	}
	return sighting, nil
}

func FormatFood(sighting FoodSighting) []string {
	if len(sighting.Items) == 0 {
		return []string{"food: none"}
	}
	header := fmt.Sprintf("food: %.1f days (%.1f nutrition for %d pawns at %.1f/day)",
		sighting.Days, sighting.TotalFood, sighting.ColonistCount, colonistDailyFood)
	lines := []string{header}
	for _, item := range sighting.Items {
		lines = append(lines, fmt.Sprintf("  %s (%.2f each)", item.Label, item.Nutrition))
	}
	return lines
}

func food(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "food [-range 30]"
	flags := newFlags("food")
	foodRange := flags.Int("range", defaultFoodPadding, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	if *foodRange < 1 {
		return usage(help, fmt.Errorf("-range must be at least 1"))
	}
	colonists, err := listColonists(ctx, c)
	if err != nil {
		return failed(err)
	}
	if len(colonists) == 0 {
		return failed(fmt.Errorf("no colonists to anchor the food search"))
	}
	sighting, err := foodReport(ctx, c, colonists, *foodRange)
	if err != nil {
		return failed(err)
	}
	return success(FormatFood(sighting)...)
}

func areaAround(colonists []Colonist, padding int) (Area, bool) {
	return areaAroundColony(colonists, nil, padding)
}

type sightedThing struct {
	X, Z      int
	DefName   string
	Label     string
	HitPoints int
}

type thingVisitor func(thing sightedThing)

func scanAreaThings(ctx context.Context, c *gabs.Client, area Area, visit thingVisitor) error {
	for blockZ := area.MinZ; blockZ <= area.MaxZ; blockZ += cellsInfoBlockSide {
		for blockX := area.MinX; blockX <= area.MaxX; blockX += cellsInfoBlockSide {
			block := Area{
				MinX: blockX,
				MinZ: blockZ,
				MaxX: min(blockX+cellsInfoBlockSide-1, area.MaxX),
				MaxZ: min(blockZ+cellsInfoBlockSide-1, area.MaxZ),
			}
			if err := scanBlockThings(ctx, c, block, visit); err != nil {
				return err
			}
		}
	}
	return nil
}

func scanBlockThings(ctx context.Context, c *gabs.Client, block Area, visit thingVisitor) error {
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
			return err
		}
		var reply cellsInfoReply
		if err := json.Unmarshal(raw, &reply); err != nil {
			return fmt.Errorf("get_cells_info reply: %w", err)
		}
		if !reply.Success {
			return fmt.Errorf("get_cells_info at (%d,%d): %s", block.MinX, block.MinZ, reply.Message)
		}
		for _, cell := range reply.Cells {
			for _, thing := range cell.Things {
				visit(sightedThing{X: cell.X, Z: cell.Z, DefName: thing.DefName, Label: thing.Label, HitPoints: thing.HitPoints})
			}
		}
		if reply.Page.NextOffset == nil {
			return nil
		}
		offset = *reply.Page.NextOffset
	}
}

// StackCount, IsFoodDef, NutritionFor, ColonistDailyFood and AlertStopReason are
// exported for tests; the behavior matches the unexported helpers above.
func StackCount(label string) int { return stackCount(label) }

func IsFoodDef(defName string) bool { return isFoodDef(defName) }

func NutritionFor(defName string) float64 { return nutritionFor(defName) }

func AlertStopReason(alerts []Alert) string { return alertStopReason(alerts) }

const ColonistDailyFood = colonistDailyFood
