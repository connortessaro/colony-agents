package routines

import (
	"encoding/json"
	"fmt"
	"maps"
	"slices"
	"strings"
)

func FormatColonist(colonist Colonist) string {
	line := fmt.Sprintf("%s (%d,%d) job=%s", colonist.Name, colonist.Position.X, colonist.Position.Z, colonist.Job)
	if colonist.Drafted {
		line += " drafted"
	}
	if colonist.Downed {
		line += " downed"
	}
	return line
}

func FormatFires(fires FireSighting) string {
	line := fmt.Sprintf("fire: %d cells", fires.Cells)
	if fires.NearestColonist != "" {
		line += fmt.Sprintf(", nearest colonist %s %.0f cells", fires.NearestColonist, fires.NearestDistance)
	}
	return line
}

func FormatAlert(alert Alert) string {
	return fmt.Sprintf("alert %s: %s", alert.Priority, alert.Label)
}

func FormatAudit(audit AuditSummary) []string {
	return []string{
		"people: " + listOrNone(audit.People),
		"alerts: " + listOrNone(audit.Alerts),
		"letters: " + listOrNone(audit.Letters),
		"food: " + listOrNone(FoodSummary(audit.FoodDefNames, audit.FoodLabels, defaultFoodDefs)),
	}
}

func listOrNone(summary string) string {
	trimmed := strings.TrimRight(strings.TrimSpace(summary), "; ")
	if trimmed == "" {
		return "none"
	}
	return trimmed
}

func FormatPawnHealth(pawn PawnHealth) []string {
	header := pawn.Name + ":"
	if pawn.Downed {
		header += " downed"
	}
	if pawn.InBed {
		header += " in-bed"
	}
	header += fmt.Sprintf(" job=%s mood=%.0f%% pain=%.0f%%", pawn.Job, pawn.MoodPercent, pawn.PainPercent)
	lines := []string{header}

	if pawn.BleedPercentPerDay > 0 {
		bleeding := fmt.Sprintf("  bleeding %.0f%%/day", pawn.BleedPercentPerDay)
		if pawn.HoursUntilBleedOut != nil && *pawn.HoursUntilBleedOut >= 0 {
			bleeding += fmt.Sprintf(", bleeds out in %.1f h", *pawn.HoursUntilBleedOut)
		}
		lines = append(lines, bleeding)
	}
	if len(pawn.Needs) > 0 {
		var needs []string
		for _, label := range slices.Sorted(maps.Keys(pawn.Needs)) {
			needs = append(needs, fmt.Sprintf("%s %.0f%%", label, pawn.Needs[label]))
		}
		lines = append(lines, "  needs: "+strings.Join(needs, ", "))
	}
	if len(pawn.Hediffs) > 0 {
		var hediffs []string
		for _, hediff := range pawn.Hediffs {
			hediffs = append(hediffs, formatHediff(hediff))
		}
		lines = append(lines, "  hediffs: "+strings.Join(hediffs, "; "))
	}
	if len(pawn.IncapableWork) > 0 {
		lines = append(lines, "  incapable: "+strings.Join(pawn.IncapableWork, ", "))
	}
	if len(pawn.WorkPriorities) > 0 {
		var priorities []string
		for _, workType := range slices.Sorted(maps.Keys(pawn.WorkPriorities)) {
			priorities = append(priorities, fmt.Sprintf("%s=%d", workType, pawn.WorkPriorities[workType]))
		}
		lines = append(lines, "  work: "+strings.Join(priorities, " "))
	}
	return lines
}

func formatHediff(hediff Hediff) string {
	text := hediff.Label
	if hediff.Part != "" {
		text += " (" + hediff.Part + ")"
	}
	text += fmt.Sprintf(" %.2f", hediff.Severity)
	if hediff.Bleeding {
		text += " bleeding"
	}
	if hediff.Tended {
		text += " tended"
	} else {
		text += " untended"
	}
	return text
}

func FormatReadBack(raw json.RawMessage) []string {
	var fields map[string]any
	if json.Unmarshal(raw, &fields) != nil {
		return []string{strings.TrimSpace(string(raw))}
	}
	var lines []string
	if message, ok := fields["message"].(string); ok && message != "" {
		lines = append(lines, message)
	}
	for _, key := range slices.Sorted(maps.Keys(fields)) {
		switch key {
		case "message", "success", "operation", "state":
			continue
		}
		value, _ := json.Marshal(fields[key])
		lines = append(lines, key+"="+string(value))
	}
	return lines
}
