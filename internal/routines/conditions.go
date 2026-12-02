package routines

type Condition = map[string]any

func PawnAt(name string, x, z int) Condition {
	return anyColonist(allOf(
		nameIs(name),
		Condition{"path": "position.x", "equals": x},
		Condition{"path": "position.z", "equals": z},
	))
}

func PawnInBed(name string) Condition {
	return anyColonist(allOf(
		nameIs(name),
		Condition{"path": "job", "equals": "LayDown"},
	))
}

func anyColonist(itemCondition Condition) Condition {
	return Condition{"path": "vars.colonists", "anyItem": itemCondition}
}

func nameIs(name string) Condition {
	return Condition{"path": "name", "equals": name}
}

func allOf(conditions ...Condition) Condition {
	return Condition{"all": conditions}
}

type WaitLimit struct {
	GameTicks   int
	RealSeconds int
}

const (
	playPassMs    = 500
	playPassSpeed = "Superfast"
)

func (limit WaitLimit) maxPasses() int {
	return max(1, limit.RealSeconds*1000/playPassMs)
}

func (limit WaitLimit) scriptDurationMs() int {
	return limit.maxPasses()*(playPassMs+500) + 10000
}

func PlayUntilScript(condition Condition, limit WaitLimit) map[string]any {
	lookAtColonists := func(id string) []any {
		return []any{
			map[string]any{"id": id, "call": "rimworld/list_colonists"},
			map[string]any{"type": "set", "name": "colonists", "value": map[string]any{"$ref": id, "path": "result.colonists"}},
			map[string]any{"type": "if", "condition": condition, "body": []any{
				map[string]any{"type": "set", "name": "matched", "value": true},
			}},
		}
	}
	addTo := func(name string, amount any) map[string]any {
		return map[string]any{"type": "set", "name": name, "value": map[string]any{"$add": []any{map[string]any{"$var": name}, amount}}}
	}

	playOnePass := []any{
		addTo("passes", 1),
		map[string]any{"id": "play", "call": "rimworld/play_for", "arguments": map[string]any{"durationMs": playPassMs, "speed": playPassSpeed}},
		addTo("ticks", map[string]any{"$ref": "play", "path": "result.advancedTicks"}),
	}
	keepPlaying := map[string]any{
		"type":          "while",
		"maxIterations": limit.maxPasses() + 1,
		"condition": allOf(
			Condition{"path": "vars.matched", "equals": false},
			Condition{"path": "vars.passes", "lessThan": limit.maxPasses()},
			Condition{"path": "vars.ticks", "lessThan": limit.GameTicks},
		),
		"body": append(playOnePass, lookAtColonists("look")...),
	}

	steps := []any{
		map[string]any{"type": "let", "name": "matched", "value": false},
		map[string]any{"type": "let", "name": "passes", "value": 0},
		map[string]any{"type": "let", "name": "ticks", "value": 0},
		map[string]any{"type": "let", "name": "colonists", "value": []any{}},
	}
	steps = append(steps, lookAtColonists("look-first")...)
	steps = append(steps,
		keepPlaying,
		map[string]any{"type": "return", "value": map[string]any{
			"matched":   map[string]any{"$var": "matched"},
			"ticks":     map[string]any{"$var": "ticks"},
			"colonists": map[string]any{"$var": "colonists"},
		}},
	)
	return map[string]any{
		"name":            "play-until",
		"continueOnError": false,
		"maxDurationMs":   limit.scriptDurationMs(),
		"steps":           steps,
	}
}
