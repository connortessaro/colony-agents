package routines_test

import (
	"reflect"
	"strings"
	"testing"

	"rimworld-colony/internal/routines"
)

var foodDefs = []string{"MealSimple", "MealFine", "MealLavish", "MealSurvivalPack", "MealNutrientPaste", "Pemmican", "RawRice", "RawPotatoes", "Meat_Muffalo"}

func TestFoodSummaryListsMatchedLabelsOnceInFirstSeenOrder(t *testing.T) {
	defNames := "Wall; MealSimple; RawRice; Meat_Muffalo; RawRice; MealSimple; Meat_Muffalo; "
	labels := "Wall; Simple meal; Rice; Muffalo meat x33; Rice; Simple meal; Muffalo meat x1; "

	got := routines.FoodSummary(defNames, labels, foodDefs)
	want := "Simple meal; Rice; Muffalo meat x33; Muffalo meat x1"
	if got != want {
		t.Errorf("FoodSummary = %q, want %q", got, want)
	}
}

func TestFoodSummaryDenseScanKeepsOnlyFoodAndStaysShort(t *testing.T) {
	var defNames, labels strings.Builder
	for i := range 300 {
		if i%2 == 0 {
			defNames.WriteString("RawRice; ")
			labels.WriteString("Rice; ")
		} else {
			defNames.WriteString("ChunkDirt; ")
			labels.WriteString("dirt chunk; ")
		}
	}

	got := routines.FoodSummary(defNames.String(), labels.String(), foodDefs)

	if got != "Rice" {
		t.Errorf("dense scan summary = %q", got)
	}
	if strings.Count(got, ";") > 12 {
		t.Errorf("summary %q is too long to print", got)
	}
}

func TestFoodSummaryHandlesBlankItemsAndMissingLabels(t *testing.T) {
	if got := routines.FoodSummary("", "", foodDefs); got != "" {
		t.Errorf("empty scan = %q", got)
	}
	got := routines.FoodSummary("RawRice; MealFine; RawPotatoes; ", "Rice; ", foodDefs)
	want := "Rice"
	if !reflect.DeepEqual([]string{got}, []string{want}) {
		t.Errorf("missing trailing labels = %q, want %q", got, want)
	}
}
