package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"strings"

	"rimworld-colony/internal/gabs"
)

type billRow struct {
	Label      string `json:"label"`
	Recipe     string `json:"recipe"`
	RepeatMode string `json:"repeatMode"`
	Count      *int   `json:"count"`
	Suspended  bool   `json:"suspended"`
}

type recipeRow struct {
	DefName string `json:"defName"`
	Label   string `json:"label"`
}

type listBillsReply struct {
	gameOutcome
	Building string      `json:"building"`
	Bills    []billRow   `json:"bills"`
	Recipes  []recipeRow `json:"recipes"`
}

type addBillReply struct {
	gameOutcome
	Building string   `json:"building"`
	Bill     string   `json:"bill"`
	Bills    []string `json:"bills"`
}

func bill(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "bill <x> <z> [-add RECIPE] [-count N | -until N]"
	flags := newFlags("bill")
	recipe := flags.String("add", "", "")
	makeCount := flags.Int("count", 0, "")
	keepInStock := flags.Int("until", 0, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 2 {
		return usage(help, err)
	}
	x, z, err := parseCell(positional[0], positional[1])
	if err != nil {
		return usage(help, err)
	}
	if *makeCount < 0 || *keepInStock < 0 {
		return usage(help, errors.New("-count and -until must be above 0"))
	}
	if *makeCount > 0 && *keepInStock > 0 {
		return usage(help, errors.New("use -count or -until, not both"))
	}
	if *recipe == "" && (*makeCount > 0 || *keepInStock > 0) {
		return usage(help, errors.New("-count and -until need -add RECIPE"))
	}

	if *recipe == "" {
		return listBills(ctx, c, x, z)
	}
	arguments := map[string]any{"x": x, "z": z, "recipe": *recipe, "repeatMode": "forever"}
	if *makeCount > 0 {
		arguments["repeatMode"] = "count"
		arguments["count"] = *makeCount
	}
	if *keepInStock > 0 {
		arguments["repeatMode"] = "untilYouHave"
		arguments["count"] = *keepInStock
	}
	return addBill(ctx, c, arguments)
}

func listBills(ctx context.Context, c *gabs.Client, x, z int) Result {
	raw, err := callColonyTool(ctx, c, "colony/list_bills", map[string]any{"x": x, "z": z})
	if err != nil {
		return colonyFailure(err)
	}
	var reply listBillsReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return failed(fmt.Errorf("colony/list_bills reply: %w", err))
	}
	if !reply.Success {
		return Result{Lines: []string{reply.Message}}
	}
	lines := []string{reply.Message}
	for _, row := range reply.Bills {
		lines = append(lines, "bill: "+describeBillRow(row))
	}
	var recipes []string
	for _, recipe := range reply.Recipes {
		recipes = append(recipes, fmt.Sprintf("%s (%s)", recipe.Label, recipe.DefName))
	}
	return success(append(lines, "recipes: "+strings.Join(recipes, ", "))...)
}

func describeBillRow(row billRow) string {
	text := row.Label
	switch {
	case row.RepeatMode == "count" && row.Count != nil:
		text += fmt.Sprintf(", make %d", *row.Count)
	case row.RepeatMode == "untilYouHave" && row.Count != nil:
		text += fmt.Sprintf(", until you have %d", *row.Count)
	case row.RepeatMode != "":
		text += ", " + row.RepeatMode
	}
	if row.Suspended {
		text += ", suspended"
	}
	return text
}

func addBill(ctx context.Context, c *gabs.Client, arguments map[string]any) Result {
	raw, err := callColonyTool(ctx, c, "colony/add_bill", arguments)
	if err != nil {
		return colonyFailure(err)
	}
	var reply addBillReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return failed(fmt.Errorf("colony/add_bill reply: %w", err))
	}
	if !reply.Success {
		return Result{Lines: []string{reply.Message}}
	}
	return success(reply.Message, "bills: "+strings.Join(reply.Bills, ", "))
}
