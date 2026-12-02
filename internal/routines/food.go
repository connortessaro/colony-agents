package routines

import "strings"

var defaultFoodDefs = []string{"MealSimple", "MealFine", "MealLavish", "MealSurvivalPack", "MealNutrientPaste", "Pemmican", "RawRice", "RawPotatoes", "Meat_Muffalo"}

func FoodSummary(defNames, labels string, foodDefs []string) string {
	wanted := map[string]bool{}
	for _, def := range foodDefs {
		wanted[def] = true
	}
	defList := semicolonList(defNames)
	labelList := semicolonList(labels)
	seen := map[string]bool{}
	var matched []string
	for i, defName := range defList {
		if !wanted[defName] || i >= len(labelList) {
			continue
		}
		label := labelList[i]
		if !seen[label] {
			seen[label] = true
			matched = append(matched, label)
		}
	}
	return strings.Join(matched, "; ")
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
