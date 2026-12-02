package routines_test

import (
	"reflect"
	"testing"

	"rimworld-colony/internal/gabs/gabstest"
)

func TestBillWithoutAddListsTheBillsOfTheWorkbenchOnTheCell(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/list_bills": `{"success":true,"message":"fueled stove has 1 bill(s).","building":"fueled stove",
		"bills":[{"label":"Cook simple meal","recipe":"CookMealSimple","repeatMode":"count","count":4,"suspended":false}],
		"recipes":[{"defName":"CookMealSimple","label":"Cook simple meal"}]}`})

	result := runRoutine(t, fake, "bill", "131", "114")

	if !result.OK {
		t.Fatalf("bill failed: %q", result.Lines)
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, []string{"colony/list_bills"}) {
		t.Errorf("tools %v", got)
	}
	if got := callsTo(fake, "colony/list_bills")[0].Arguments; !reflect.DeepEqual(got, map[string]any{"x": float64(131), "z": float64(114)}) {
		t.Errorf("list_bills arguments %v", got)
	}
	if !linesMention(result, "Cook simple meal") {
		t.Errorf("lines %q do not name the bill", result.Lines)
	}
}

func TestBillAddSendsTheRecipeAndTheRepeatMode(t *testing.T) {
	for _, testCase := range []struct {
		flags []string
		want  map[string]any
	}{
		{[]string{"-add", "CookMealSimple"}, map[string]any{"x": float64(131), "z": float64(114), "recipe": "CookMealSimple", "repeatMode": "forever"}},
		{[]string{"-add", "CookMealSimple", "-count", "5"}, map[string]any{"x": float64(131), "z": float64(114), "recipe": "CookMealSimple", "repeatMode": "count", "count": float64(5)}},
		{[]string{"-add", "CookMealSimple", "-until", "10"}, map[string]any{"x": float64(131), "z": float64(114), "recipe": "CookMealSimple", "repeatMode": "untilYouHave", "count": float64(10)}},
	} {
		fake := gabstest.New(t)
		fake.GameTool = replyFor(map[string]string{"colony/add_bill": `{"success":true,"message":"Added Cook simple meal to fueled stove.","building":"fueled stove","bill":"Cook simple meal","bills":["Cook simple meal"]}`})

		result := runRoutine(t, fake, "bill", append([]string{"131", "114"}, testCase.flags...)...)

		if !result.OK {
			t.Errorf("%v failed: %q", testCase.flags, result.Lines)
		}
		calls := callsTo(fake, "colony/add_bill")
		if len(calls) != 1 || !reflect.DeepEqual(calls[0].Arguments, testCase.want) {
			t.Errorf("%v: add_bill calls %v", testCase.flags, calls)
		}
	}
}

func TestBillThatTheGameRefusesIsAFailureWithTheGamesMessage(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/add_bill": `{"success":false,"message":"fueled stove has no recipe 'stew'. It offers: Cook simple meal (CookMealSimple)."}`})

	result := runRoutine(t, fake, "bill", "131", "114", "-add", "stew")

	if result.OK {
		t.Errorf("refused bill reported success: %q", result.Lines)
	}
	if !linesMention(result, "It offers: Cook simple meal") {
		t.Errorf("lines %q do not carry the game's message", result.Lines)
	}
}

func TestBillWithBadArgumentsPrintsUsageAndCallsNothing(t *testing.T) {
	for _, args := range [][]string{
		{},
		{"131"},
		{"131", "north"},
		{"131", "114", "-count", "5"},
		{"131", "114", "-add", "CookMealSimple", "-count", "5", "-until", "10"},
		{"131", "114", "-add", "CookMealSimple", "-count", "-2"},
	} {
		fake := gabstest.New(t)

		result := runRoutine(t, fake, "bill", args...)

		if result.OK || !linesMention(result, "usage: rw bill") {
			t.Errorf("%v: want usage, got %q", args, result.Lines)
		}
		if calls := fake.GameCalls(); len(calls) != 0 {
			t.Errorf("%v: game calls %v", args, calls)
		}
	}
}

func TestTradeWithoutBuyOrSellAsksForTheStock(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/trader_stock": `{"success":true,"message":"Kaeron trades 2 kinds of goods.","trader":"Kaeron","colonySilver":290,"traderSilver":1200,
		"rows":[{"label":"Glitterworld medicine","defName":"MedicineUltratech","priceToBuy":72,"priceToSell":30,"traderCount":4,"colonyCount":0}]}`})

	result := runRoutine(t, fake, "trade", "Yoder")

	if !result.OK {
		t.Fatalf("trade failed: %q", result.Lines)
	}
	if got := toolsCalled(fake); !reflect.DeepEqual(got, []string{"colony/trader_stock"}) {
		t.Errorf("tools %v", got)
	}
	if got := callsTo(fake, "colony/trader_stock")[0].Arguments; !reflect.DeepEqual(got, map[string]any{"negotiator": "Yoder", "trader": "any"}) {
		t.Errorf("trader_stock arguments %v", got)
	}
	if !linesMention(result, "MedicineUltratech") {
		t.Errorf("lines %q do not list the stock", result.Lines)
	}
}

func TestTradeBuysWithAPositiveQuantityAndSellsWithANegativeOne(t *testing.T) {
	for _, testCase := range []struct {
		args []string
		want map[string]any
	}{
		{[]string{"Yoder", "-buy", "medicine", "4"}, map[string]any{"negotiator": "Yoder", "trader": "any", "item": "medicine", "quantity": float64(4)}},
		{[]string{"Yoder", "-with", "Kaeron", "-sell", "Leather_Plain", "30"}, map[string]any{"negotiator": "Yoder", "trader": "Kaeron", "item": "Leather_Plain", "quantity": float64(-30)}},
	} {
		fake := gabstest.New(t)
		fake.GameTool = replyFor(map[string]string{"colony/trade": `{"success":true,"message":"Bought 4 medicine for 88 silver with Kaeron.","silverBefore":290,"silverAfter":202,"item":"medicine","quantity":4}`})

		result := runRoutine(t, fake, "trade", testCase.args...)

		if !result.OK {
			t.Errorf("%v failed: %q", testCase.args, result.Lines)
		}
		calls := callsTo(fake, "colony/trade")
		if len(calls) != 1 || !reflect.DeepEqual(calls[0].Arguments, testCase.want) {
			t.Errorf("%v: trade calls %v", testCase.args, calls)
		}
	}
}

func TestTradeThatTheGameRefusesIsAFailureWithTheGamesMessage(t *testing.T) {
	fake := gabstest.New(t)
	fake.GameTool = replyFor(map[string]string{"colony/trade": `{"success":false,"message":"Not enough silver: 4 glitterworld medicine cost 288, the colony has 100 where the trader can see it."}`})

	result := runRoutine(t, fake, "trade", "Yoder", "-buy", "MedicineUltratech", "4")

	if result.OK {
		t.Errorf("refused trade reported success: %q", result.Lines)
	}
	if !linesMention(result, "Not enough silver") {
		t.Errorf("lines %q do not carry the game's message", result.Lines)
	}
}

func TestTradeWithBadArgumentsPrintsUsageAndCallsNothing(t *testing.T) {
	for _, args := range [][]string{
		{},
		{"Yoder", "extra"},
		{"Yoder", "-buy", "medicine"},
		{"Yoder", "-buy", "medicine", "0"},
		{"Yoder", "-buy", "medicine", "four"},
		{"Yoder", "-buy", "medicine", "4", "-sell", "leather", "2"},
	} {
		fake := gabstest.New(t)

		result := runRoutine(t, fake, "trade", args...)

		if result.OK || !linesMention(result, "usage: rw trade") {
			t.Errorf("%v: want usage, got %q", args, result.Lines)
		}
		if calls := fake.GameCalls(); len(calls) != 0 {
			t.Errorf("%v: game calls %v", args, calls)
		}
	}
}
