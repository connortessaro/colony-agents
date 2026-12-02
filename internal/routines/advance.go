package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"math"
	"strings"
	"time"

	"rimworld-colony/internal/gabs"
)

type PawnFacts struct {
	Name     string  `json:"-"`
	Pain     float64 `json:"pain"`
	Mood     float64 `json:"mood"`
	Food     float64 `json:"food"`
	Bleeding float64 `json:"bleeding"`
	Downed   bool    `json:"downed"`
}

type firing struct {
	breakpoint Breakpoint
	pawnName   string
	value      any
	alertLabel string
}

type exitOutcome struct {
	result Result
	reason string
}

func advance(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "advance [-hours 1] [-speed 1] [-chunk-ms 8000] [-until dawn] [-break downed,letter,fire] [-trace advance] [-max-real-min 30]"
	flags := newFlags("advance")
	hours := flags.Float64("hours", 1, "")
	speed := flags.String("speed", "1", "")
	chunkMs := flags.Int("chunk-ms", 8000, "")
	until := flags.String("until", "", "")
	breakFlag := flags.String("break", "downed,letter,fire", "")
	traceLabel := flags.String("trace", "advance", "")
	maxRealMin := flags.Int("max-real-min", 30, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	if *chunkMs <= 0 {
		return usage(help, errors.New("-chunk-ms must be a positive number of milliseconds"))
	}
	if *maxRealMin < 0 {
		return usage(help, errors.New("-max-real-min cannot be negative"))
	}
	speedName, err := SpeedName(*speed)
	if err != nil {
		return usage(help, err)
	}
	breakpoints, err := ParseBreakpoints(*breakFlag)
	if err != nil {
		return usage(help, err)
	}
	untilDawn := false
	switch strings.TrimSpace(*until) {
	case "":
	case "dawn":
		untilDawn = true
	default:
		return usage(help, fmt.Errorf("-until %q: use dawn or leave it empty", *until))
	}
	if !untilDawn && *hours <= 0 {
		return usage(help, errors.New("-hours must be positive unless -until dawn is set"))
	}
	if *traceLabel == "" || strings.ContainsAny(*traceLabel, `/\`) || strings.Contains(*traceLabel, "..") {
		return usage(help, fmt.Errorf("-trace %q must be a plain label", *traceLabel))
	}
	run := &advanceRun{
		timeRun: timeRun{
			ctx:     ctx,
			client:  c,
			speed:   speedName,
			chunkMs: *chunkMs,
			started: time.Now(),
		},
		hours:       *hours,
		untilDawn:   untilDawn,
		breakpoints: breakpoints,
		traceLabel:  *traceLabel,
		maxRealMin:  *maxRealMin,
	}
	return run.execute()
}

type advanceRun struct {
	timeRun
	hours       float64
	untilDawn   bool
	breakpoints []Breakpoint
	traceLabel  string
	maxRealMin  int
	trace       *traceWriter
	traceNote   string
	tracePath   string
	startTick   int64
	baselineSet bool
	letterIDs   map[string]bool
}

func (r *advanceRun) execute() Result {
	if r.capped(r.maxRealMin) {
		return r.exit(r.capExit(), "cap")
	}
	attention, err := r.client.CurrentAttention(r.ctx)
	if err != nil {
		return r.exit(r.blockedText("attention check failed: "+err.Error()), "blocked")
	}
	if attention != nil {
		return r.exit(r.blocked(attention), "blocked")
	}
	trace, err := openTrace(r.traceLabel)
	if err != nil {
		r.traceNote = "trace disabled: " + err.Error()
	} else {
		r.trace = trace
		r.tracePath = trace.path
		r.traceStart()
	}
	if outcome := r.preflight(); outcome != nil {
		return r.exit(outcome.result, outcome.reason)
	}
	for {
		if r.capped(r.maxRealMin) {
			return r.exit(r.capExit(), "cap")
		}
		if outcome := r.playChunk(); outcome != nil {
			return r.exit(outcome.result, outcome.reason)
		}
	}
}

func (r *advanceRun) preflight() *exitOutcome {
	alerts, tick, hasTick, err := r.readAlerts()
	if err != nil {
		return r.failureOutcome(err)
	}
	letters, err := r.readLetters()
	if err != nil {
		return r.failureOutcome(err)
	}
	r.letterIDs = letterIDs(letters)
	r.baselineSet = true
	facts, err := r.readFacts()
	if err != nil {
		return r.failureOutcome(err)
	}
	if hasTick {
		r.startTick = tick
	}
	r.traceFacts(tick, hasTick, alerts, letters, facts, nil)
	if firings := r.evaluate(facts, alerts); len(firings) > 0 {
		return r.firedOutcome(firings, tick, hasTick, true)
	}
	if !hasTick {
		return nil
	}
	if r.untilDawn {
		left := ticksToDawn(tick)
		oneChunk := r.chunkTicks()
		if left == 0 || left > ticksPerDay-oneChunk {
			return r.doneOutcome(tick)
		}
		r.target = tick + left
		if left < oneChunk {
			r.target += ticksPerDay
		}
		r.targetSet = true
		return nil
	}
	r.target = tick + int64(math.Round(r.hours*ticksPerHour))
	r.targetSet = true
	return nil
}

func (r *advanceRun) playChunk() *exitOutcome {
	raw, err := r.client.CallGame(r.ctx, "rimworld/play_until_letter", map[string]any{"speed": r.speed, "timeoutMs": r.chunkMs}, r.chunkMs/1000+30)
	if err != nil {
		return r.failureOutcome(err)
	}
	var played PlayUntilLetterReply
	if err := json.Unmarshal(raw, &played); err != nil {
		return r.failureOutcome(fmt.Errorf("play_until_letter reply: %w", err))
	}
	tick, err := r.wakeTick(played)
	if err != nil {
		return r.failureOutcome(err)
	}
	if played.AdvancedTicks < stallTickFloor {
		r.stall++
	} else {
		r.stall = 0
	}
	r.traceChunk(tick, played.AdvancedTicks)
	if played.Letter != nil && played.Letter.Label != "" {
		return r.letterOutcome([]string{played.Letter.Label})
	}
	alerts, alertsTick, hasTick, err := r.readAlerts()
	if err != nil {
		return r.failureOutcome(err)
	}
	facts, err := r.readFacts()
	if err != nil {
		return r.failureOutcome(err)
	}
	letters, err := r.readLetters()
	if err != nil {
		return r.failureOutcome(err)
	}
	var newLabels []string
	if r.baselineSet {
		for _, letter := range letters {
			if !r.letterIDs[letter.ID] {
				newLabels = append(newLabels, letter.Label)
			}
		}
	} else {
		r.letterIDs = letterIDs(letters)
		r.baselineSet = true
	}
	r.traceFacts(alertsTick, hasTick, alerts, letters, facts, newLabels)
	firings := r.evaluate(facts, alerts)
	if fires := firingsOf(firings, "fire"); len(fires) > 0 {
		return r.firedOutcome(fires, tick, true, false)
	}
	if len(newLabels) > 0 {
		return r.letterOutcome(newLabels)
	}
	if pawnFires := firingsOf(firings, "pain", "mood", "food", "bleeding", "downed"); len(pawnFires) > 0 {
		return r.firedOutcome(pawnFires, tick, true, false)
	}
	if r.stall >= stallChunkLimit {
		return r.parkedExit()
	}
	if r.targetSet && tick >= r.target {
		return r.doneOutcome(tick)
	}
	if !r.targetSet {
		if r.untilDawn {
			if pastDawn(tick) {
				return r.doneOutcome(tick)
			}
			r.target = tick + ticksToDawn(tick)
		} else {
			r.target = tick + int64(math.Round(r.hours*ticksPerHour))
		}
		r.targetSet = true
	}
	return nil
}

func (r *advanceRun) readAlerts() ([]Alert, int64, bool, error) {
	raw, err := r.client.CallGame(r.ctx, "rimworld/list_alerts", map[string]any{}, 15)
	if err != nil {
		return nil, 0, false, err
	}
	alerts, tick, hasTick, err := decodeAlertsTick(raw)
	if err != nil {
		return nil, 0, false, fmt.Errorf("list_alerts reply: %w", err)
	}
	return alerts, tick, hasTick, nil
}

func (r *advanceRun) readLetters() ([]Letter, error) {
	raw, err := r.client.CallGame(r.ctx, "rimworld/list_letters", map[string]any{}, 15)
	if err != nil {
		return nil, err
	}
	letters, err := decodeLetters(raw)
	if err != nil {
		return nil, fmt.Errorf("list_letters reply: %w", err)
	}
	return letters, nil
}

func (r *advanceRun) readFacts() ([]PawnFacts, error) {
	pawns, err := healthOf(r.ctx, r.client)
	if err != nil {
		return nil, err
	}
	return pawnFactsOf(pawns), nil
}

func pawnFactsOf(pawns []PawnHealth) []PawnFacts {
	var facts []PawnFacts
	for _, pawn := range pawns {
		facts = append(facts, PawnFacts{
			Name:     pawn.Name,
			Pain:     pawn.PainPercent,
			Mood:     pawn.MoodPercent,
			Food:     needPercent(pawn.Needs, "food"),
			Bleeding: pawn.BleedPercentPerDay,
			Downed:   pawn.Downed,
		})
	}
	return facts
}

func needPercent(needs map[string]float64, label string) float64 {
	for name, percent := range needs {
		if strings.EqualFold(name, label) {
			return percent
		}
	}
	return 0
}

func letterIDs(letters []Letter) map[string]bool {
	ids := map[string]bool{}
	for _, letter := range letters {
		ids[letter.ID] = true
	}
	return ids
}

func (r *advanceRun) evaluate(facts []PawnFacts, alerts []Alert) []firing {
	var firings []firing
	for _, breakpoint := range r.breakpoints {
		if one := r.breakpointFires(breakpoint, facts, alerts); one != nil {
			firings = append(firings, *one)
		}
	}
	return firings
}

func (r *advanceRun) breakpointFires(breakpoint Breakpoint, facts []PawnFacts, alerts []Alert) *firing {
	if breakpoint.Kind == "fire" {
		for _, alert := range alerts {
			if strings.Contains(strings.ToLower(alert.Label), "fire") {
				return &firing{breakpoint: breakpoint, alertLabel: alert.Label, value: alert.Label}
			}
		}
		return nil
	}
	for _, pawn := range facts {
		switch breakpoint.Kind {
		case "pain", "mood", "food", "bleeding":
			value := factValue(pawn, breakpoint.Kind)
			if valueFires(breakpoint.Kind, value, breakpoint.Threshold) {
				return &firing{breakpoint: breakpoint, pawnName: pawn.Name, value: value}
			}
		case "downed":
			if pawn.Downed {
				return &firing{breakpoint: breakpoint, pawnName: pawn.Name, value: true}
			}
		}
	}
	return nil
}

func factValue(pawn PawnFacts, kind string) float64 {
	switch kind {
	case "pain":
		return pawn.Pain
	case "mood":
		return pawn.Mood
	case "food":
		return pawn.Food
	case "bleeding":
		return pawn.Bleeding
	}
	return 0
}

func valueFires(kind string, value, threshold float64) bool {
	if kind == "mood" || kind == "food" {
		return value < threshold
	}
	return value > threshold
}

func firingsOf(firings []firing, kinds ...string) []firing {
	var matched []firing
	for _, one := range firings {
		for _, kind := range kinds {
			if one.breakpoint.Kind == kind {
				matched = append(matched, one)
				break
			}
		}
	}
	return matched
}

func (r *advanceRun) firedOutcome(firings []firing, tick int64, hasTick, initial bool) *exitOutcome {
	var lines []string
	for _, one := range firings {
		lines = append(lines, firingLine(one, tick, initial))
		r.traceFired(one, tick, hasTick, initial)
	}
	return &exitOutcome{result: Result{OK: true, Lines: lines}, reason: "breakpoint"}
}

func firingLine(one firing, tick int64, initial bool) string {
	var line string
	switch one.breakpoint.Kind {
	case "fire":
		line = fmt.Sprintf("broke: %s (%s) at tick %d", one.breakpoint, one.alertLabel, tick)
	case "downed":
		line = fmt.Sprintf("broke: %s on %s at tick %d", one.breakpoint, one.pawnName, tick)
	default:
		line = fmt.Sprintf("broke: %s on %s (%s %g) at tick %d", one.breakpoint, one.pawnName, one.breakpoint.Kind, one.value, tick)
	}
	if initial {
		line += " (initial)"
	}
	return line
}

func (r *advanceRun) letterOutcome(labels []string) *exitOutcome {
	return &exitOutcome{result: Result{OK: true, Lines: []string{"letter: " + strings.Join(labels, "; ")}}, reason: "letter"}
}

func (r *advanceRun) doneOutcome(tick int64) *exitOutcome {
	tickOfDay := tick % ticksPerDay
	hour := tickOfDay / ticksPerHour
	minute := (tickOfDay % ticksPerHour) * 60 / ticksPerHour
	line := fmt.Sprintf("advanced %.1fh to %02d:%02d (day %d)", float64(tick-r.startTick)/ticksPerHour, hour, minute, tick/ticksPerDay)
	return &exitOutcome{result: Result{OK: true, Lines: []string{line}}, reason: "done"}
}

func (r *advanceRun) parkedExit() *exitOutcome {
	return &exitOutcome{result: Result{Lines: []string{
		"parked (likely dialog)",
		"run get_ui_state; a dialog is likely open",
	}}, reason: "parked"}
}

func (r *advanceRun) capExit() Result {
	return Result{Lines: []string{fmt.Sprintf("cap after %.1f min", time.Since(r.started).Minutes())}}
}

func (r *advanceRun) blocked(attention *gabs.Attention) Result {
	return r.blockedText(attention.Summary)
}

func (r *advanceRun) blockedText(text string) Result {
	return Result{Lines: []string{"blocked: " + text}}
}

func (r *advanceRun) failureOutcome(err error) *exitOutcome {
	if attention := r.openAttention(); attention != nil {
		return &exitOutcome{result: r.blocked(attention), reason: "blocked"}
	}
	r.stall++
	return nil
}

func (r *advanceRun) openAttention() *gabs.Attention {
	attention, err := r.client.CurrentAttention(r.ctx)
	if err != nil || attention == nil {
		return nil
	}
	return attention
}

func (r *advanceRun) exit(result Result, reason string) Result {
	if r.trace != nil {
		code := 1
		if result.OK {
			code = 0
		}
		r.trace.event(map[string]any{"kind": "end", "reason": reason, "exit": code})
		r.trace.close()
	}
	if r.tracePath != "" {
		result.Lines = append(result.Lines, "trace: "+r.tracePath)
	}
	if r.traceNote != "" {
		result.Lines = append(result.Lines, r.traceNote)
	}
	return result
}

func (r *advanceRun) traceStart() {
	if r.trace == nil {
		return
	}
	start := map[string]any{
		"kind":        "start",
		"hours":       r.hours,
		"speed":       r.speed,
		"chunkMs":     r.chunkMs,
		"breakpoints": breakpointStrings(r.breakpoints),
		"maxRealMin":  r.maxRealMin,
	}
	if r.untilDawn {
		start["until"] = "dawn"
	}
	r.trace.event(start)
}

func (r *advanceRun) traceChunk(tick int64, advancedTicks int) {
	if r.trace == nil {
		return
	}
	r.trace.event(map[string]any{"kind": "chunk", "tick": tick, "chunkMs": r.chunkMs, "advancedTicks": advancedTicks})
}

func (r *advanceRun) traceFacts(tick int64, hasTick bool, alerts []Alert, letters []Letter, facts []PawnFacts, newLabels []string) {
	if r.trace == nil {
		return
	}
	pawns := map[string]PawnFacts{}
	for _, pawn := range facts {
		pawns[pawn.Name] = pawn
	}
	alertLabels := make([]string, 0, len(alerts))
	for _, alert := range alerts {
		alertLabels = append(alertLabels, alert.Label)
	}
	event := map[string]any{"kind": "facts", "pawns": pawns, "alerts": alertLabels, "letters": len(letters)}
	if hasTick {
		event["tick"] = tick
	}
	if len(newLabels) > 0 {
		event["newLetters"] = newLabels
	}
	r.trace.event(event)
}

func (r *advanceRun) traceFired(one firing, tick int64, hasTick, initial bool) {
	if r.trace == nil {
		return
	}
	event := map[string]any{"kind": "fired", "breakpoint": one.breakpoint.String(), "value": one.value}
	if hasTick {
		event["tick"] = tick
	}
	if one.pawnName != "" {
		event["pawn"] = one.pawnName
	}
	if initial {
		event["initial"] = true
	}
	r.trace.event(event)
}

func breakpointStrings(breakpoints []Breakpoint) []string {
	var forms []string
	for _, breakpoint := range breakpoints {
		forms = append(forms, breakpoint.String())
	}
	return forms
}
