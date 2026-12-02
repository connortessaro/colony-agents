package routines

import (
	"context"
	"fmt"
	"sort"
	"strings"

	"rimworld-colony/internal/gabs"
)

// huntDesignatorID is the Architect > Orders > Hunt designator, discovered live via
// rimworld/list_architect_designators (category orders) on Aprimay 5502.
const huntDesignatorID = "architect-designator:orders:highlight-designator-tutortagnotset-4"

const defaultHuntRange = 60

const noHitPoints = -1

const humanDefName = "Human"

const filthDefNamePrefix = "Filth"

var animalsThatFightBack = map[string]bool{
	"Ostrich":      true,
	"Emu":          true,
	"Cassowary":    true,
	"Muffalo":      true,
	"Dromedary":    true,
	"Boar":         true,
	"Rhinoceros":   true,
	"Elephant":     true,
	"Megasloth":    true,
	"Thrumbo":      true,
	"Bear_Grizzly": true,
	"Bear_Polar":   true,
	"Wolf_Timber":  true,
	"Wolf_Arctic":  true,
	"Warg":         true,
	"Cougar":       true,
	"Panther":      true,
	"Lynx":         true,
	"Gorilla":      true,
}

type sightedAnimal struct {
	DefName string
	Cell    Position
}

func hunt(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "hunt [-range 60] [-include-fighters]"
	flags := newFlags("hunt")
	huntRange := flags.Int("range", defaultHuntRange, "")
	includeFighters := flags.Bool("include-fighters", false, "")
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

	animals, err := findAnimalCandidates(ctx, c, area)
	if err != nil {
		return failed(err)
	}

	designatedKinds := map[string]int{}
	skippedKinds := map[string]int{}
	for _, animal := range animals {
		if animalsThatFightBack[animal.DefName] && !*includeFighters {
			skippedKinds[animal.DefName]++
			continue
		}
		cell := Area{MinX: animal.Cell.X, MinZ: animal.Cell.Z, MaxX: animal.Cell.X, MaxZ: animal.Cell.Z}
		accepted, rejected, err := applyDesignator(ctx, c, huntDesignatorID, cell)
		if err != nil {
			return failed(err)
		}
		if !rejected && accepted > 0 {
			designatedKinds[animal.DefName]++
		}
	}

	designated := countKinds(designatedKinds)
	skipped := countKinds(skippedKinds)
	if designated == 0 && skipped == 0 {
		return success("hunt: no huntable animals in range (hunters will auto-target designated animals)")
	}
	line := fmt.Sprintf("hunt: designated %s", animalCount(designated))
	if designated > 0 {
		line += fmt.Sprintf(" (%s)", describeKinds(designatedKinds))
	}
	if skipped > 0 {
		line += fmt.Sprintf("; skipped %d that fight back (%s)", skipped, describeKinds(skippedKinds))
	}
	return success(line)
}

func findAnimalCandidates(ctx context.Context, c *gabs.Client, area Area) ([]sightedAnimal, error) {
	var animals []sightedAnimal
	err := scanAreaThings(ctx, c, area, func(thing sightedThing) {
		if thing.HitPoints != noHitPoints || thing.DefName == humanDefName || strings.HasPrefix(thing.DefName, filthDefNamePrefix) {
			return
		}
		animals = append(animals, sightedAnimal{DefName: thing.DefName, Cell: Position{X: thing.X, Z: thing.Z}})
	})
	return animals, err
}

func countKinds(kinds map[string]int) int {
	total := 0
	for _, count := range kinds {
		total += count
	}
	return total
}

func animalCount(count int) string {
	if count == 1 {
		return "1 animal"
	}
	return fmt.Sprintf("%d animals", count)
}

func describeKinds(kinds map[string]int) string {
	names := make([]string, 0, len(kinds))
	for name := range kinds {
		names = append(names, name)
	}
	sort.Strings(names)
	parts := make([]string, 0, len(names))
	for _, name := range names {
		parts = append(parts, fmt.Sprintf("%s x%d", name, kinds[name]))
	}
	return strings.Join(parts, ", ")
}
