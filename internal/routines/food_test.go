package routines_test

import (
	"strings"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
	"rimworld-colony/internal/routines"
)

func TestStackCountReadsLabelStacks(t *testing.T) {
	cases := []struct {
		label string
		want  int
	}{
		{"Muffalo meat x33", 33},
		{"Rice x1", 1},
		{"Simple meal", 1},
		{"meat x0", 1},
		{"meat xjunk", 1},
	}
	for _, testCase := range cases {
		if got := routines.StackCount(testCase.label); got != testCase.want {
			t.Errorf("StackCount(%q) = %d, want %d", testCase.label, got, testCase.want)
		}
	}
}

func TestIsFoodDefMatchesMealsAndRawFood(t *testing.T) {
	foodDefs := []string{"MealSimple", "Meat_Muffalo", "RawRice", "RawBerries"}
	for _, defName := range foodDefs {
		if !routines.IsFoodDef(defName) {
			t.Errorf("IsFoodDef(%q) = false, want true", defName)
		}
	}
	nonFood := []string{"Wall", "ChunkDirt", "Plant_Rice", "Corpse_Hare"}
	for _, defName := range nonFood {
		if routines.IsFoodDef(defName) {
			t.Errorf("IsFoodDef(%q) = true, want false", defName)
		}
	}
}

func TestNutritionForMealsIsNearFullAndRawFoodSmall(t *testing.T) {
	if got := routines.NutritionFor("MealSimple"); got < 0.8 || got > 1.0 {
		t.Errorf("NutritionFor(MealSimple) = %.2f, want about 0.9", got)
	}
	if got := routines.NutritionFor("Meat_Muffalo"); got > 0.2 {
		t.Errorf("NutritionFor(Meat_Muffalo) = %.2f, want a raw-scale value", got)
	}
}

func TestFormatFoodReportsDaysAndItems(t *testing.T) {
	sighting := routines.FoodSighting{
		Items: []routines.FoodItem{
			{Label: "Simple meal x4", Count: 4, Nutrition: 0.9},
			{Label: "Muffalo meat x33", Count: 33, Nutrition: 0.05},
		},
		TotalFood:     4*0.9 + 33*0.05,
		ColonistCount: 2,
		Days:          (4*0.9 + 33*0.05) / (routines.ColonistDailyFood * 2),
	}
	lines := routines.FormatFood(sighting)
	joined := strings.Join(lines, "\n")
	if !strings.Contains(joined, "days") {
		t.Errorf("FormatFood missing days estimate: %q", joined)
	}
	if !strings.Contains(joined, "Simple meal x4") || !strings.Contains(joined, "Muffalo meat x33") {
		t.Errorf("FormatFood missing item lines: %q", joined)
	}
}

func TestAlertStopReasonStopsOnCriticalAndKeepsGoingOnMinor(t *testing.T) {
	critical := []routines.Alert{
		{Priority: "Critical", Label: "Fire!"},
		{Priority: "High", Label: "Low food"},
	}
	if got := routines.AlertStopReason(critical); got == "" {
		t.Errorf("AlertStopReason(critical) = \"\", want a stop reason")
	}
	minor := []routines.Alert{{Priority: "Medium", Label: "Need research project"}}
	if got := routines.AlertStopReason(minor); got != "" {
		t.Errorf("AlertStopReason(minor) = %q, want \"\"", got)
	}
	breakRisk := []routines.Alert{{Priority: "Critical", Label: "Extreme break risk"}}
	if got := routines.AlertStopReason(breakRisk); got != "" {
		t.Errorf("AlertStopReason(break risk) = %q, want \"\" (breaks are handled, not panicked on)", got)
	}
}

func callCovers(call gabstest.GameCall, x, z int) bool {
	number := func(name string) int {
		if value, ok := call.Arguments[name].(float64); ok {
			return int(value)
		}
		return 0
	}
	minX, minZ, width, height := number("x"), number("z"), number("width"), number("height")
	return x >= minX && x < minX+width && z >= minZ && z < minZ+height
}
