package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"

	"rimworld-colony/internal/gabs"
)

type orderReply struct {
	gameOutcome
	Pawn    string `json:"pawn"`
	Action  string `json:"action"`
	Job     string `json:"job"`
	Drafted bool   `json:"drafted"`
}

func act(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "act <pawn> <move|attack|rescue|tend|equip|haul> [x z | -target NAME]"
	flags := newFlags("act")
	targetName := flags.String("target", "", "")
	positional, err := parseArgs(flags, args)
	if err != nil {
		return usage(help, err)
	}
	if len(positional) != 2 && len(positional) != 4 {
		return usage(help, nil)
	}
	if len(positional) == 2 && *targetName == "" {
		return usage(help, errors.New("give a target cell (x z) or -target NAME"))
	}

	arguments := map[string]any{"pawn": positional[0], "action": positional[1]}
	if len(positional) == 4 {
		x, z, err := parseCell(positional[2], positional[3])
		if err != nil {
			return usage(help, err)
		}
		arguments["targetX"] = x
		arguments["targetZ"] = z
	}
	if *targetName != "" {
		arguments["targetName"] = *targetName
	}

	reply, err := giveOrder(ctx, c, arguments)
	if err != nil {
		return colonyFailure(err)
	}
	return Result{OK: reply.Success, Lines: orderLines(reply)}
}

func giveOrder(ctx context.Context, c *gabs.Client, arguments map[string]any) (orderReply, error) {
	var reply orderReply
	raw, err := callColonyTool(ctx, c, "colony/order", arguments)
	if err != nil {
		return reply, err
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return reply, fmt.Errorf("colony/order reply: %w", err)
	}
	return reply, nil
}

func orderLines(reply orderReply) []string {
	if reply.Pawn == "" {
		return []string{reply.Message}
	}
	return []string{reply.Message, fmt.Sprintf("%s: job=%s drafted=%t", reply.Pawn, reply.Job, reply.Drafted)}
}

func rescue(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "rescue <patient> -rescuer <name> [-save name] [-wait-ticks 5000]"
	flags := newFlags("rescue")
	rescuerName := flags.String("rescuer", "", "")
	saveName := flags.String("save", "", "")
	waitTicks := flags.Int("wait-ticks", 5000, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 1 {
		return usage(help, err)
	}
	if *rescuerName == "" {
		return usage(help, errors.New("-rescuer is required"))
	}

	patient, err := resolvePawn(ctx, c, positional[0])
	if err != nil {
		return failed(err)
	}
	reply, err := giveOrder(ctx, c, map[string]any{"pawn": *rescuerName, "action": "rescue", "targetName": patient.Name})
	if err != nil {
		return colonyFailure(err)
	}
	lines := orderLines(reply)
	if !reply.Success {
		return Result{Lines: lines}
	}

	inBed := true
	if *waitTicks > 0 {
		report, err := playUntil(ctx, c, PawnInBed(patient.Name), WaitLimit{GameTicks: *waitTicks, RealSeconds: 40})
		if err != nil {
			return Result{Lines: append(lines, failed(err).Lines...)}
		}
		patientNow, _ := findColonist(report.Colonists, patient.Name)
		inBed = report.Matched
		if inBed {
			lines = append(lines, fmt.Sprintf("in bed after %d ticks: %s", report.Ticks, FormatColonist(patientNow)))
		} else {
			lines = append(lines, fmt.Sprintf("not in bed after %d ticks: %s", report.Ticks, FormatColonist(patientNow)))
		}
	}

	if *saveName != "" {
		if err := saveGame(ctx, c, *saveName); err != nil {
			return Result{Lines: append(lines, failed(err).Lines...)}
		}
		lines = append(lines, "saved as "+*saveName)
	}
	return Result{OK: inBed, Lines: lines}
}
