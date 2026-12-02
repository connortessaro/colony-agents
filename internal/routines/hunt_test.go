package routines_test

import (
	"encoding/json"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

type fakeAnimal struct {
	defName     string
	hitPoints   int
	notAnAnimal bool
	cell        routines.Position
}

type huntWorld struct {
	animals            []fakeAnimal
	designatedCells    []routines.Position
	designatorRequests []map[string]any
}

func (world *huntWorld) reply(call gabstest.GameCall) gabstest.Reply {
	switch call.Tool {
	case "rimworld/list_colonists":
		return gabstest.Reply{Text: healthy}
	case "rimworld/get_cells_info":
		return gabstest.Reply{Text: world.cellsInfo(call)}
	case "rimworld/apply_architect_designator":
		world.designatorRequests = append(world.designatorRequests, call.Arguments)
		cell := routines.Position{
			X: int(call.Arguments["x"].(float64)),
			Z: int(call.Arguments["z"].(float64)),
		}
		if !world.gameAcceptsHuntAt(cell) {
			return gabstest.Reply{Text: `{"success":true,"acceptedCellCount":0}`}
		}
		world.designatedCells = append(world.designatedCells, cell)
		return gabstest.Reply{Text: `{"success":true,"acceptedCellCount":1}`}
	}
	return gabstest.Reply{Text: `{"success":true}`}
}

func (world *huntWorld) gameAcceptsHuntAt(cell routines.Position) bool {
	for _, animal := range world.animals {
		if animal.cell == cell && !animal.notAnAnimal {
			return true
		}
	}
	return false
}

func (world *huntWorld) cellsInfo(call gabstest.GameCall) string {
	var cells []map[string]any
	for _, animal := range world.animals {
		if !callCovers(call, animal.cell.X, animal.cell.Z) {
			continue
		}
		things := []map[string]any{
			{"defName": "Plant_Grass", "hitPoints": 85, "label": "grass", "rotation": "north"},
			{"defName": animal.defName, "hitPoints": animal.hitPoints, "label": animal.defName, "rotation": "north"},
		}
		cells = append(cells, map[string]any{"x": animal.cell.X, "z": animal.cell.Z, "things": things})
	}
	reply, _ := json.Marshal(map[string]any{
		"success": true,
		"cells":   cells,
		"page":    map[string]any{"total": len(cells)},
	})
	return string(reply)
}

func animalAt(defName string, x, z int) fakeAnimal {
	return fakeAnimal{defName: defName, hitPoints: -1, cell: routines.Position{X: x, Z: z}}
}

func huntWithAnimals(t *testing.T, animals []fakeAnimal, args ...string) (routines.Result, *huntWorld) {
	t.Helper()
	fake := gabstest.New(t)
	world := &huntWorld{animals: animals}
	fake.GameTool = world.reply
	allArgs := append([]string{"-range", "10"}, args...)
	return runRoutine(t, fake, "hunt", allArgs...), world
}

func TestHuntSkipsAnimalsThatFightBackByDefault(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{
		animalAt("Iguana", 105, 98),
		animalAt("Iguana", 112, 104),
		animalAt("Ostrich", 108, 101),
	})

	assertLines(t, result, true, "hunt: designated 2 animals (Iguana x2); skipped 1 that fight back (Ostrich x1)")
	want := []routines.Position{{X: 105, Z: 98}, {X: 112, Z: 104}}
	if len(world.designatedCells) != len(want) {
		t.Fatalf("designated cells %v, want %v", world.designatedCells, want)
	}
	for _, cell := range want {
		found := false
		for _, designated := range world.designatedCells {
			found = found || designated == cell
		}
		if !found {
			t.Errorf("cell %v was not designated; designated %v", cell, world.designatedCells)
		}
	}
}

func TestHuntDesignatesOneCellPerAnimalNotWholeRectangles(t *testing.T) {
	_, world := huntWithAnimals(t, []fakeAnimal{animalAt("Hare", 105, 98)})

	if len(world.designatorRequests) != 1 {
		t.Fatalf("designator calls %d, want 1", len(world.designatorRequests))
	}
	request := world.designatorRequests[0]
	if request["width"] != float64(1) || request["height"] != float64(1) {
		t.Errorf("designator rectangle %vx%v, want 1x1", request["width"], request["height"])
	}
}

func TestHuntIncludeFightersDesignatesThemToo(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{
		animalAt("Iguana", 105, 98),
		animalAt("Ostrich", 108, 101),
	}, "-include-fighters")

	assertLines(t, result, true, "hunt: designated 2 animals (Iguana x1, Ostrich x1)")
	if len(world.designatedCells) != 2 {
		t.Errorf("designated cells %v, want both animals", world.designatedCells)
	}
}

func TestHuntWithOnlyFightersDesignatesNothingAndSaysWhatItSkipped(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{animalAt("Ostrich", 108, 101)})

	assertLines(t, result, true, "hunt: designated 0 animals; skipped 1 that fight back (Ostrich x1)")
	if len(world.designatedCells) != 0 {
		t.Errorf("designated %v, want none", world.designatedCells)
	}
}

func TestHuntIgnoresPeopleAndThingsWithHitPoints(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{
		animalAt("Human", 107, 100),
		{defName: "Corpse_Ostrich", hitPoints: 100, cell: routines.Position{X: 108, Z: 101}},
	})

	assertLines(t, result, true, "hunt: no huntable animals in range (hunters will auto-target designated animals)")
	if len(world.designatorRequests) != 0 {
		t.Errorf("designator was called for %v, want no calls", world.designatorRequests)
	}
}

func TestHuntIgnoresFilthOnTheGround(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{animalAt("Filth_RubbleRock", 107, 100)})

	assertLines(t, result, true, "hunt: no huntable animals in range (hunters will auto-target designated animals)")
	if len(world.designatorRequests) != 0 {
		t.Errorf("designator was called for %v, want no calls", world.designatorRequests)
	}
}

func TestHuntDoesNotCountCellsTheGameRejects(t *testing.T) {
	result, world := huntWithAnimals(t, []fakeAnimal{
		{defName: "SteamGeyserLike", hitPoints: -1, notAnAnimal: true, cell: routines.Position{X: 107, Z: 100}},
		animalAt("Iguana", 105, 98),
	})

	assertLines(t, result, true, "hunt: designated 1 animal (Iguana x1)")
	if len(world.designatorRequests) != 2 {
		t.Errorf("designator calls %d, want 2 (one per candidate cell)", len(world.designatorRequests))
	}
}

func TestHuntWithNoAnimalsKeepsTheNoHuntableMessage(t *testing.T) {
	result, _ := huntWithAnimals(t, nil)

	assertLines(t, result, true, "hunt: no huntable animals in range (hunters will auto-target designated animals)")
}
