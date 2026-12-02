package routines

import (
	"context"
	"encoding/json"
	"fmt"
	"strings"

	"rimworld-colony/internal/gabs"
)

// bills reads the bill list of the workbench at a cell and, with -add, adds a
// new bill by clicking through the Bills tab UI. Workbench selection needs the
// table graphic under the cursor, so the cell must name the table itself.
func bills(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "bills <x> <z> [-add RecipeLabel]"
	flags := newFlags("bills")
	addRecipe := flags.String("add", "", "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 2 {
		return usage(help, err)
	}
	x, z, err := parseCell(positional[0], positional[1])
	if err != nil {
		return usage(help, err)
	}

	if err := clearSelection(ctx, c); err != nil {
		return failed(err)
	}
	raw, err := c.CallGame(ctx, "rimworld/click_cell", map[string]any{"x": x, "z": z, "button": "left"}, 20)
	if err != nil {
		return failed(err)
	}
	var click struct {
		SelectionAfter struct {
			SelectedCount int `json:"selectedCount"`
		} `json:"selectionAfter"`
	}
	if err := json.Unmarshal(raw, &click); err != nil {
		return failed(fmt.Errorf("click_cell reply: %w", err))
	}
	if click.SelectionAfter.SelectedCount == 0 {
		return Result{Lines: []string{
			fmt.Sprintf("no workbench selected at (%d,%d); click the table graphic itself", x, z),
		}}
	}

	tabs, err := listInspectTabs(ctx, c)
	if err != nil {
		return failed(err)
	}
	billsTab, found := findTab(tabs, "Bills")
	if !found {
		return Result{Lines: []string{"selected thing has no Bills tab at (" + itoa(x) + "," + itoa(z) + ")"}}
	}
	if _, err := c.CallGame(ctx, "rimworld/open_inspect_tab", map[string]any{"inspectTabId": billsTab.ID}, 20); err != nil {
		return failed(err)
	}

	layout, err := uiLayout(ctx, c)
	if err != nil {
		return failed(err)
	}
	lines := billLines(layout)
	if *addRecipe == "" {
		return success(append([]string{fmt.Sprintf("bills at (%d,%d):", x, z)}, lines...)...)
	}

	added, err := addBill(ctx, c, *addRecipe)
	if err != nil {
		return Result{Lines: append([]string{"add failed: " + err.Error()}, lines...)}
	}
	return success(append([]string{"added bill: " + added}, lines...)...)
}

func addBill(ctx context.Context, c *gabs.Client, recipe string) (string, error) {
	addButton, err := findButton(ctx, c, "Add bill")
	if err != nil {
		return "", err
	}
	if err := clickUI(ctx, c, addButton); err != nil {
		return "", err
	}
	recipeButton, err := findButton(ctx, c, recipe)
	if err != nil {
		return "", fmt.Errorf("recipe %q not in bill menu: %w", recipe, err)
	}
	if err := clickUI(ctx, c, recipeButton); err != nil {
		return "", err
	}
	return recipe, nil
}

func clearSelection(ctx context.Context, c *gabs.Client) error {
	_, err := c.CallGame(ctx, "rimworld/clear_selection", map[string]any{}, 15)
	return err
}

func listInspectTabs(ctx context.Context, c *gabs.Client) ([]inspectTab, error) {
	raw, err := c.CallGame(ctx, "rimworld/list_inspect_tabs", map[string]any{}, 15)
	if err != nil {
		return nil, err
	}
	var reply struct {
		Tabs []inspectTab `json:"tabs"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return nil, fmt.Errorf("list_inspect_tabs reply: %w", err)
	}
	return reply.Tabs, nil
}

type inspectTab struct {
	ID    string `json:"id"`
	Label string `json:"label"`
}

func findTab(tabs []inspectTab, label string) (inspectTab, bool) {
	for _, tab := range tabs {
		if strings.EqualFold(tab.Label, label) {
			return tab, true
		}
	}
	return inspectTab{}, false
}

func uiLayout(ctx context.Context, c *gabs.Client) (uiLayoutData, error) {
	var layout uiLayoutData
	raw, err := c.CallGame(ctx, "rimworld/get_ui_layout", map[string]any{}, 20)
	if err != nil {
		return layout, err
	}
	if err := json.Unmarshal(raw, &layout); err != nil {
		return layout, fmt.Errorf("get_ui_layout reply: %w", err)
	}
	return layout, nil
}

type uiLayoutData struct {
	Surfaces []struct {
		Elements []struct {
			TargetID string `json:"targetId"`
			Kind     string `json:"kind"`
			Label    string `json:"label"`
		} `json:"elements"`
	} `json:"surfaces"`
}

func billLines(layout uiLayoutData) []string {
	var lines []string
	for _, surface := range layout.Surfaces {
		for _, element := range surface.Elements {
			if strings.EqualFold(element.Label, "Details") || strings.Contains(element.Label, "Do until") {
				lines = append(lines, "bill row: "+element.Label)
			}
		}
	}
	if len(lines) == 0 {
		return []string{"no bills configured"}
	}
	return lines
}

func findButton(ctx context.Context, c *gabs.Client, label string) (string, error) {
	layout, err := uiLayout(ctx, c)
	if err != nil {
		return "", err
	}
	for _, surface := range layout.Surfaces {
		for _, element := range surface.Elements {
			if strings.EqualFold(element.Label, label) && element.TargetID != "" {
				return element.TargetID, nil
			}
		}
	}
	return "", fmt.Errorf("button %q not found in the UI layout", label)
}

func clickUI(ctx context.Context, c *gabs.Client, targetID string) error {
	_, err := c.CallGame(ctx, "rimworld/click_ui_target", map[string]any{"targetId": targetID}, 20)
	return err
}

func itoa(value int) string {
	return fmt.Sprintf("%d", value)
}
