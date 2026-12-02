package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"strconv"

	"rimworld-colony/internal/gabs"
)

type stockRow struct {
	Label       string  `json:"label"`
	DefName     string  `json:"defName"`
	PriceToBuy  float64 `json:"priceToBuy"`
	PriceToSell float64 `json:"priceToSell"`
	TraderCount int     `json:"traderCount"`
	ColonyCount int     `json:"colonyCount"`
}

type traderStockReply struct {
	gameOutcome
	Trader       string     `json:"trader"`
	ColonySilver int        `json:"colonySilver"`
	TraderSilver int        `json:"traderSilver"`
	Rows         []stockRow `json:"rows"`
}

type tradeReply struct {
	gameOutcome
	SilverBefore int    `json:"silverBefore"`
	SilverAfter  int    `json:"silverAfter"`
	Item         string `json:"item"`
	Quantity     int    `json:"quantity"`
}

func trade(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "trade <pawn> [-with TRADER] [-buy ITEM N | -sell ITEM N]"
	flags := newFlags("trade")
	traderName := flags.String("with", "any", "")
	buyItem := flags.String("buy", "", "")
	sellItem := flags.String("sell", "", "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) == 0 {
		return usage(help, err)
	}
	negotiator := positional[0]
	if *buyItem != "" && *sellItem != "" {
		return usage(help, errors.New("use -buy or -sell, not both"))
	}

	if *buyItem == "" && *sellItem == "" {
		if len(positional) != 1 {
			return usage(help, nil)
		}
		return traderStock(ctx, c, negotiator, *traderName)
	}

	if len(positional) != 2 {
		return usage(help, errors.New("give how many after the item, for example -buy medicine 4"))
	}
	amount, err := strconv.Atoi(positional[1])
	if err != nil || amount <= 0 {
		return usage(help, fmt.Errorf("amount %q must be a whole number above 0", positional[1]))
	}
	item, quantity := *buyItem, amount
	if *sellItem != "" {
		item, quantity = *sellItem, -amount
	}
	return tradeItem(ctx, c, map[string]any{"negotiator": negotiator, "trader": *traderName, "item": item, "quantity": quantity})
}

func traderStock(ctx context.Context, c *gabs.Client, negotiator, traderName string) Result {
	raw, err := callColonyTool(ctx, c, "colony/trader_stock", map[string]any{"negotiator": negotiator, "trader": traderName})
	if err != nil {
		return colonyFailure(err)
	}
	var reply traderStockReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return failed(fmt.Errorf("colony/trader_stock reply: %w", err))
	}
	if !reply.Success {
		return Result{Lines: []string{reply.Message}}
	}
	lines := []string{reply.Message, fmt.Sprintf("silver: colony %d, trader %d", reply.ColonySilver, reply.TraderSilver)}
	for _, row := range reply.Rows {
		lines = append(lines, fmt.Sprintf("%s (%s): buy %.1f, sell %.1f, trader has %d, colony has %d",
			row.Label, row.DefName, row.PriceToBuy, row.PriceToSell, row.TraderCount, row.ColonyCount))
	}
	return success(lines...)
}

func tradeItem(ctx context.Context, c *gabs.Client, arguments map[string]any) Result {
	raw, err := callColonyTool(ctx, c, "colony/trade", arguments)
	if err != nil {
		return colonyFailure(err)
	}
	var reply tradeReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return failed(fmt.Errorf("colony/trade reply: %w", err))
	}
	if !reply.Success {
		return Result{Lines: []string{reply.Message}}
	}
	return success(reply.Message, fmt.Sprintf("silver: %d -> %d", reply.SilverBefore, reply.SilverAfter))
}
