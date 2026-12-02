package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"path/filepath"
	"strconv"
	"strings"

	"rimworld-colony/internal/gabs"
)

const ScriptsDir = "/Users/tessaro/rimworld-colony/scripts"

type Result struct {
	OK    bool
	Lines []string
}

type Routine func(ctx context.Context, c *gabs.Client, args []string) Result

func Registry() map[string]Routine {
	return map[string]Routine{
		"advance":  advance,
		"status":   status,
		"tick":     tick,
		"watch":    watch,
		"order":    order,
		"rescue":   rescue,
		"draft":    draft,
		"health":   health,
		"work":     work,
		"research": research,
		"letters":  letters,
		"ack":      ack,
		"food":     food,
		"hunt":     hunt,
		"bills":    bills,
		"night":    night,
		"map":      showMap,
		"path":     showPath,
	}
}

func success(lines ...string) Result {
	return Result{OK: true, Lines: lines}
}

func usage(text string, err error) Result {
	lines := []string{"usage: rw " + text}
	if err != nil {
		lines = append([]string{err.Error()}, lines...)
	}
	return Result{Lines: lines}
}

func failed(err error) Result {
	var blocked *gabs.BlockedError
	if errors.As(err, &blocked) {
		return Result{Lines: []string{
			fmt.Sprintf("blocked by %s attention item %s: %s", blocked.Attention.Severity, blocked.Attention.ID, blocked.Attention.Summary),
			"after reading it, run: rw ack",
		}}
	}
	return Result{Lines: []string{"error: " + err.Error()}}
}

func status(ctx context.Context, c *gabs.Client, args []string) Result {
	if len(args) > 0 {
		return usage("status", nil)
	}
	lines, colonists, err := colonyAudit(ctx, c)
	if err != nil {
		return failed(err)
	}
	if err := WriteSessionFile(SessionFilePath, sessionFromColonists(colonists)); err != nil {
		lines = append(lines, "session file: "+err.Error())
	}
	return success(lines...)
}

func colonyAudit(ctx context.Context, c *gabs.Client) ([]string, []Colonist, error) {
	raw, err := runLuaFile(ctx, c, "daily_audit.lua", map[string]any{"bursts": 0}, 30)
	if err != nil {
		return nil, nil, err
	}
	var audit AuditSummary
	if err := json.Unmarshal(raw, &audit); err != nil {
		return nil, nil, fmt.Errorf("daily_audit result: %w", err)
	}
	lines := FormatAudit(audit)
	alerts, err := listAlerts(ctx, c)
	if err != nil {
		return nil, nil, err
	}
	colonists, err := listColonists(ctx, c)
	if err != nil {
		return nil, nil, err
	}
	fireLines, err := fireReport(ctx, c, colonists, alerts)
	if err != nil {
		return nil, nil, err
	}
	lines = append(lines, fireLines...)
	foodLines, err := foodReportLines(ctx, c, colonists)
	if err != nil {
		return nil, nil, err
	}
	return append(lines, foodLines...), colonists, nil
}

func tick(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "tick [-ms 8000] [-speed 4]"
	flags := newFlags("tick")
	runMs := flags.Int("ms", 8000, "")
	speed := flags.String("speed", "4", "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	speedName, err := SpeedName(*speed)
	if err != nil {
		return usage(help, err)
	}
	raw, err := c.CallGame(ctx, "rimworld/play_until_letter", map[string]any{"speed": speedName, "timeoutMs": *runMs}, *runMs/1000+30)
	if err != nil {
		return failed(err)
	}
	var played PlayUntilLetterReply
	if err := json.Unmarshal(raw, &played); err != nil {
		return failed(fmt.Errorf("play_until_letter reply: %w", err))
	}
	lines := []string{fmt.Sprintf("advanced %d ticks (%s)", played.AdvancedTicks, played.CompletionReason)}
	if played.Letter != nil && played.Letter.Label != "" {
		lines = append(lines, "new letter: "+played.Letter.Label)
	}
	alerts, err := listAlerts(ctx, c)
	if err != nil {
		return failed(err)
	}
	lines = append(lines, formatAlerts(alerts)...)
	colonists, err := listColonists(ctx, c)
	if err != nil {
		return failed(err)
	}
	fireLines, err := fireReport(ctx, c, colonists, alerts)
	if err != nil {
		return failed(err)
	}
	return success(append(lines, fireLines...)...)
}

func listAlerts(ctx context.Context, c *gabs.Client) ([]Alert, error) {
	raw, err := c.CallGame(ctx, "rimworld/list_alerts", map[string]any{}, 15)
	if err != nil {
		return nil, err
	}
	alerts, err := decodeAlerts(raw)
	if err != nil {
		return nil, fmt.Errorf("list_alerts reply: %w", err)
	}
	return alerts, nil
}

func formatAlerts(alerts []Alert) []string {
	if len(alerts) == 0 {
		return []string{"alerts: none"}
	}
	var lines []string
	for _, alert := range alerts {
		lines = append(lines, FormatAlert(alert))
	}
	return lines
}

func fireReport(ctx context.Context, c *gabs.Client, colonists []Colonist, alerts []Alert) ([]string, error) {
	if !hasFireAlert(alerts) {
		return nil, nil
	}
	fires, err := FindFires(ctx, c, colonists, alerts)
	if err != nil {
		return nil, err
	}
	if fires.Cells == 0 {
		return nil, nil
	}
	return []string{FormatFires(fires)}, nil
}

func listColonists(ctx context.Context, c *gabs.Client) ([]Colonist, error) {
	raw, err := c.CallGame(ctx, "rimworld/list_colonists", map[string]any{}, 15)
	if err != nil {
		return nil, err
	}
	colonists, err := decodeColonists(raw)
	if err != nil {
		return nil, fmt.Errorf("list_colonists reply: %w", err)
	}
	return colonists, nil
}

func colonistNamed(colonists []Colonist, name string) (Colonist, error) {
	colonist, found := findColonist(colonists, name)
	if !found {
		var names []string
		for _, other := range colonists {
			names = append(names, other.Name)
		}
		return Colonist{}, fmt.Errorf("%q is not a colonist; colonists: %s", name, strings.Join(names, ", "))
	}
	return colonist, nil
}

func order(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "order <pawn> <x> <z> [-wait-ticks 2500]"
	flags := newFlags("order")
	waitTicks := flags.Int("wait-ticks", 2500, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 3 {
		return usage(help, err)
	}
	x, z, err := parseCell(positional[1], positional[2])
	if err != nil {
		return usage(help, err)
	}

	pawn, err := resolvePawn(ctx, c, positional[0])
	if err != nil {
		return failed(err)
	}
	if pawn.Downed {
		return failed(fmt.Errorf("%s is downed and cannot walk", pawn.Name))
	}
	raw, err := runLuaFile(ctx, c, "move_pawn.lua", map[string]any{
		"pawnName": pawn.Name,
		"x":        x,
		"z":        z,
	}, 30)
	if err != nil {
		return failed(err)
	}
	var outcome MoveOutcome
	if err := json.Unmarshal(raw, &outcome); err != nil {
		return failed(fmt.Errorf("move result: %w", err))
	}

	report, err := playUntil(ctx, c, PawnAt(pawn.Name, x, z), WaitLimit{GameTicks: *waitTicks, RealSeconds: 20})
	if err != nil {
		return failed(err)
	}
	now, _ := findColonist(report.Colonists, pawn.Name)
	if report.Matched {
		return success(fmt.Sprintf("arrived after %d ticks: %s", report.Ticks, FormatColonist(now)))
	}
	return Result{Lines: []string{fmt.Sprintf("not at (%d,%d) after %d ticks: %s", x, z, report.Ticks, FormatColonist(now))}}
}

func draft(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "draft <pawn> [-off]"
	flags := newFlags("draft")
	undraft := flags.Bool("off", false, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) != 1 {
		return usage(help, err)
	}
	colonists, err := listColonists(ctx, c)
	if err != nil {
		return failed(err)
	}
	pawn, err := colonistNamed(colonists, positional[0])
	if err != nil {
		return failed(err)
	}
	raw, err := c.CallGame(ctx, "rimworld/set_draft", map[string]any{"pawnName": pawn.Name, "drafted": !*undraft}, 15)
	if err != nil {
		return failed(err)
	}
	var reply struct {
		gameOutcome
		Drafted bool `json:"drafted"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return failed(fmt.Errorf("set_draft reply: %w", err))
	}
	if !reply.Success {
		return Result{Lines: []string{"set_draft: " + reply.Message}}
	}
	if reply.Drafted {
		return success(pawn.Name + " drafted")
	}
	return success(pawn.Name + " undrafted")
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
	rescuer, err := resolvePawn(ctx, c, *rescuerName)
	if err != nil {
		return failed(err)
	}
	if rescuer.Downed {
		return failed(fmt.Errorf("rescuer %s is downed", rescuer.Name))
	}
	if !patient.Downed {
		return success(fmt.Sprintf("%s is not downed (job=%s), nothing to rescue", patient.Name, patient.Job))
	}

	raw, err := runLuaFile(ctx, c, "rescue_pawn.lua", map[string]any{
		"patient": patient.Name,
		"rescuer": rescuer.Name,
		"x":       patient.Position.X,
		"z":       patient.Position.Z,
	}, 30)
	if err != nil {
		return failed(err)
	}
	var outcome RescueOutcome
	if err := json.Unmarshal(raw, &outcome); err != nil {
		return failed(fmt.Errorf("rescue result: %w", err))
	}
	if outcome.Executed == "" {
		return Result{Lines: []string{"rescue not started: " + outcome.Error, "menu options: " + listOrNone(outcome.Options)}}
	}

	lines := []string{"executed: " + outcome.Executed}
	report, err := playUntil(ctx, c, PawnInBed(patient.Name), WaitLimit{GameTicks: *waitTicks, RealSeconds: 40})
	if err != nil {
		return Result{Lines: append(lines, failed(err).Lines...)}
	}
	patientNow, _ := findColonist(report.Colonists, patient.Name)
	rescuerNow, _ := findColonist(report.Colonists, rescuer.Name)
	if report.Matched {
		lines = append(lines, fmt.Sprintf("in bed after %d ticks: %s", report.Ticks, FormatColonist(patientNow)))
	} else {
		lines = append(lines, fmt.Sprintf("not in bed after %d ticks: %s", report.Ticks, FormatColonist(patientNow)))
	}
	lines = append(lines, "rescuer: "+FormatColonist(rescuerNow))

	if *saveName != "" {
		if err := saveGame(ctx, c, *saveName); err != nil {
			return Result{Lines: append(lines, failed(err).Lines...)}
		}
		lines = append(lines, "saved as "+*saveName)
	}
	return Result{OK: report.Matched, Lines: lines}
}

func saveGame(ctx context.Context, c *gabs.Client, saveName string) error {
	raw, err := c.CallGame(ctx, "rimworld/save_game", map[string]any{"saveName": saveName}, 60)
	if err != nil {
		return err
	}
	var outcome gameOutcome
	if err := json.Unmarshal(raw, &outcome); err != nil {
		return fmt.Errorf("save_game reply: %w", err)
	}
	if !outcome.Success {
		return fmt.Errorf("save_game: %s", outcome.Message)
	}
	return nil
}

const colonyToolsMissing = "colony tools not loaded yet: restart the game to load %s"

func health(ctx context.Context, c *gabs.Client, args []string) Result {
	if len(args) > 1 {
		return usage("health [pawn]", nil)
	}
	arguments := map[string]any{}
	if len(args) == 1 {
		arguments["pawn"] = args[0]
	}
	raw, err := callColonyTool(ctx, c, "colony/pawn_status", arguments)
	if err != nil {
		return colonyFailure(err)
	}
	pawns, outcome, err := decodePawnHealth(raw)
	if err != nil {
		return failed(fmt.Errorf("pawn_status reply: %w", err))
	}
	if !outcome.Success {
		return Result{Lines: []string{"pawn_status: " + outcome.Message}}
	}
	var lines []string
	for _, pawn := range pawns {
		lines = append(lines, FormatPawnHealth(pawn)...)
	}
	return success(lines...)
}

func work(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "work <pawn> <workType> <priority>"
	if len(args) != 3 {
		return usage(help, nil)
	}
	priority, err := strconv.Atoi(args[2])
	if err != nil {
		return usage(help, fmt.Errorf("priority %q is not a whole number", args[2]))
	}
	return readBack(callColonyTool(ctx, c, "colony/set_work_priority", map[string]any{"pawn": args[0], "workType": args[1], "priority": priority}))
}

func research(ctx context.Context, c *gabs.Client, args []string) Result {
	if len(args) != 1 {
		return usage("research <project>", nil)
	}
	return readBack(callColonyTool(ctx, c, "colony/start_research", map[string]any{"project": args[0]}))
}

func callColonyTool(ctx context.Context, c *gabs.Client, tool string, arguments map[string]any) (json.RawMessage, error) {
	return c.CallGame(ctx, tool, arguments, 15)
}

func colonyFailure(err error) Result {
	var missing *gabs.ToolMissingError
	if errors.As(err, &missing) {
		return Result{Lines: []string{fmt.Sprintf(colonyToolsMissing, missing.Tool)}}
	}
	return failed(err)
}

func readBack(raw json.RawMessage, err error) Result {
	if err != nil {
		return colonyFailure(err)
	}
	var outcome gameOutcome
	if err := json.Unmarshal(raw, &outcome); err != nil {
		return failed(fmt.Errorf("read-back: %w", err))
	}
	return Result{OK: outcome.Success, Lines: FormatReadBack(raw)}
}

func letters(ctx context.Context, c *gabs.Client, args []string) Result {
	if len(args) > 0 {
		return usage("letters", nil)
	}
	raw, err := c.CallGame(ctx, "rimworld/list_letters", map[string]any{}, 15)
	if err != nil {
		return failed(err)
	}
	received, err := decodeLetters(raw)
	if err != nil {
		return failed(fmt.Errorf("list_letters reply: %w", err))
	}
	dismissed := 0
	var lines []string
	for _, letter := range received {
		if !letter.Dismissible {
			lines = append(lines, "kept: "+letter.Label)
			continue
		}
		if _, err := c.CallGame(ctx, "rimworld/dismiss_letter", map[string]any{"letterId": letter.ID}, 15); err != nil {
			return Result{Lines: append(lines, failed(err).Lines...)}
		}
		dismissed++
		lines = append(lines, "dismissed: "+letter.Label)
	}
	return success(append([]string{fmt.Sprintf("dismissed %d of %d letters", dismissed, len(received))}, lines...)...)
}

func ack(ctx context.Context, c *gabs.Client, args []string) Result {
	if len(args) > 0 {
		return usage("ack", nil)
	}
	attention, err := c.CurrentAttention(ctx)
	if err != nil {
		return failed(err)
	}
	if attention == nil {
		return success("no open attention item")
	}
	if err := c.AckAttention(ctx, attention.ID); err != nil {
		return failed(err)
	}
	return success(fmt.Sprintf("acked %s attention item %s: %s", attention.Severity, attention.ID, attention.Summary))
}

func runLuaFile(ctx context.Context, c *gabs.Client, scriptName string, parameters map[string]any, timeoutSeconds int) (json.RawMessage, error) {
	raw, err := c.CallGame(ctx, "rimbridge/run_lua_file", map[string]any{
		"scriptPath":         filepath.Join(ScriptsDir, scriptName),
		"parameters":         parameters,
		"includeStepResults": false,
	}, timeoutSeconds)
	if err != nil {
		return nil, err
	}
	var reply scriptReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return nil, fmt.Errorf("%s reply: %w", scriptName, err)
	}
	if !reply.Success {
		return nil, c.WithOpenAttention(ctx, fmt.Errorf("%s failed: %s", scriptName, reply.Message))
	}
	return reply.Result, nil
}

func playUntil(ctx context.Context, c *gabs.Client, condition Condition, limit WaitLimit) (PlayUntilReport, error) {
	script, err := json.Marshal(PlayUntilScript(condition, limit))
	if err != nil {
		return PlayUntilReport{}, err
	}
	raw, err := c.CallGame(ctx, "rimbridge/run_script", map[string]any{
		"scriptJson":         string(script),
		"includeStepResults": false,
	}, limit.scriptDurationMs()/1000+30)
	if err != nil {
		return PlayUntilReport{}, err
	}
	var reply scriptReply
	if err := json.Unmarshal(raw, &reply); err != nil {
		return PlayUntilReport{}, fmt.Errorf("play-until reply: %w", err)
	}
	if !reply.Returned {
		return PlayUntilReport{}, c.WithOpenAttention(ctx, fmt.Errorf("play-until script stopped: %s", reply.Message))
	}
	var report PlayUntilReport
	if err := json.Unmarshal(reply.Result, &report); err != nil {
		return PlayUntilReport{}, fmt.Errorf("play-until result: %w", err)
	}
	return report, nil
}
