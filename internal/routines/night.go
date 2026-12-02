package routines

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"strings"
	"time"

	"rimworld-colony/internal/gabs"
)

const (
	ticksPerDay       = 60000
	dawnTickOfDay     = 15000
	stallTickFloor    = 25
	stallChunkLimit   = 3
	normalTicksPerSec = 60
)

const defaultJunkLetter = "Ancient danger"

type nightRun struct {
	ctx         context.Context
	client      *gabs.Client
	speed       string
	chunkMs     int
	save        bool
	junk        []string
	started     time.Time
	lettersLine string
	target      int64
	targetSet   bool
	stall       int
}

func night(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "night [-speed 1] [-chunk-ms 8000] [-save] [-max-real-min 30] [-junk Label1,Label2]"
	flags := newFlags("night")
	speed := flags.String("speed", "1", "")
	chunkMs := flags.Int("chunk-ms", 8000, "")
	save := flags.Bool("save", false, "")
	maxRealMin := flags.Int("max-real-min", 30, "")
	junk := flags.String("junk", defaultJunkLetter, "")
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
	run := &nightRun{
		ctx:         ctx,
		client:      c,
		speed:       speedName,
		chunkMs:     *chunkMs,
		save:        *save,
		junk:        junkLabels(defaultJunkLetter, *junk),
		started:     time.Now(),
		lettersLine: "letters: dismissed 0, blocking: none",
	}
	return run.execute(*maxRealMin)
}

func junkLabels(defaults, extra string) []string {
	seen := map[string]bool{}
	var labels []string
	for _, label := range append(strings.Split(defaults, ","), strings.Split(extra, ",")...) {
		label = strings.TrimSpace(label)
		if label == "" || seen[label] {
			continue
		}
		seen[label] = true
		labels = append(labels, label)
	}
	return labels
}

func ticksToDawn(tick int64) int64 {
	return (dawnTickOfDay - tick%ticksPerDay + ticksPerDay) % ticksPerDay
}

func pastDawn(tick int64) bool {
	return tick%ticksPerDay >= dawnTickOfDay
}

func (r *nightRun) chunkTicks() int64 {
	estimate := int64(r.chunkMs) * normalTicksPerSec / 1000
	if estimate < 1 {
		return 1
	}
	return estimate
}

func (r *nightRun) capped(maxRealMin int) bool {
	return time.Since(r.started) >= time.Duration(maxRealMin)*time.Minute
}

func (r *nightRun) execute(maxRealMin int) Result {
	if r.capped(maxRealMin) {
		return r.capExit()
	}
	attention, err := r.client.CurrentAttention(r.ctx)
	if err != nil {
		return r.blockedText("attention check failed: " + err.Error())
	}
	if attention != nil {
		return r.blocked(attention)
	}
	tick, err := r.currentTick()
	if err != nil {
		if attention := r.openAttention(); attention != nil {
			return r.blocked(attention)
		}
		r.stall++
	} else if result := r.preflight(tick); result != nil {
		return *result
	}
	for {
		if r.capped(maxRealMin) {
			return r.capExit()
		}
		if result := r.playChunk(); result != nil {
			return *result
		}
	}
}

func (r *nightRun) preflight(tick int64) *Result {
	if result := r.triageWake(); result != nil {
		return result
	}
	left := ticksToDawn(tick)
	oneChunk := r.chunkTicks()
	if left == 0 || left > ticksPerDay-oneChunk {
		result := r.dawnExit(tick)
		return &result
	}
	r.target = tick + left
	if left < oneChunk {
		r.target += ticksPerDay
	}
	r.targetSet = true
	return nil
}

func (r *nightRun) playChunk() *Result {
	raw, err := r.client.CallGame(r.ctx, "rimworld/play_until_letter", map[string]any{"speed": r.speed, "timeoutMs": r.chunkMs}, r.chunkMs/1000+30)
	if err != nil {
		return r.failure(err)
	}
	var played PlayUntilLetterReply
	if err := json.Unmarshal(raw, &played); err != nil {
		return r.failure(fmt.Errorf("play_until_letter reply: %w", err))
	}
	tick, err := r.wakeTick(played)
	if err != nil {
		return r.failure(err)
	}
	if played.AdvancedTicks < stallTickFloor {
		r.stall++
	} else {
		r.stall = 0
	}
	if result := r.triageWake(); result != nil {
		return result
	}
	if result := r.downedCheck(); result != nil {
		return result
	}
	if r.stall >= stallChunkLimit {
		result := r.parkedExit()
		return &result
	}
	if r.targetSet && tick >= r.target {
		result := r.dawnExit(tick)
		return &result
	}
	if !r.targetSet {
		if pastDawn(tick) {
			result := r.dawnExit(tick)
			return &result
		}
		r.target = tick + ticksToDawn(tick)
		r.targetSet = true
	}
	return nil
}

func (r *nightRun) wakeTick(played PlayUntilLetterReply) (int64, error) {
	if played.CurrentGameTick != nil {
		return *played.CurrentGameTick, nil
	}
	if played.State != nil && played.State.Tick != nil {
		return *played.State.Tick, nil
	}
	return r.currentTick()
}

func (r *nightRun) currentTick() (int64, error) {
	raw, err := r.client.CallGame(r.ctx, "rimworld/list_alerts", map[string]any{}, 15)
	if err != nil {
		return 0, err
	}
	var reply struct {
		CurrentGameTick *int64 `json:"currentGameTick"`
		State           *State `json:"state"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return 0, fmt.Errorf("list_alerts reply: %w", err)
	}
	if reply.CurrentGameTick != nil {
		return *reply.CurrentGameTick, nil
	}
	if reply.State != nil && reply.State.Tick != nil {
		return *reply.State.Tick, nil
	}
	return 0, errors.New("list_alerts reply carries no game tick")
}

func (r *nightRun) triageWake() *Result {
	raw, err := runLuaFile(r.ctx, r.client, "letter_triage.lua", map[string]any{"junkLabels": r.junk}, 30)
	if err != nil {
		return r.failure(err)
	}
	var outcome struct {
		Dismissed      int    `json:"dismissed"`
		BlockingLabels string `json:"blockingLabels"`
		BlockingIDs    string `json:"blockingIds"`
	}
	if err := json.Unmarshal(raw, &outcome); err != nil {
		return r.failure(fmt.Errorf("letter_triage result: %w", err))
	}
	labels := semicolonList(outcome.BlockingLabels)
	ids := semicolonList(outcome.BlockingIDs)
	r.lettersLine = fmt.Sprintf("letters: dismissed %d, blocking: %s", outcome.Dismissed, listOrNone(outcome.BlockingLabels))
	if len(labels) > 0 {
		result := r.choiceExit(labels, ids)
		return &result
	}
	return nil
}

func (r *nightRun) downedCheck() *Result {
	colonists, err := listColonists(r.ctx, r.client)
	if err != nil {
		return r.failure(err)
	}
	var downed []string
	for _, colonist := range colonists {
		if colonist.Downed {
			downed = append(downed, fmt.Sprintf("%s (%d,%d)", colonist.Name, colonist.Position.X, colonist.Position.Z))
		}
	}
	if len(downed) == 0 {
		return nil
	}
	result := Result{Lines: []string{"woke: downed: " + strings.Join(downed, ", "), r.lettersLine}}
	return &result
}

func (r *nightRun) dawnExit(tick int64) Result {
	lines := []string{fmt.Sprintf("woke: dawn (day %d)", tick/ticksPerDay), r.lettersLine}
	if r.save {
		name := fmt.Sprintf("auto-day-%d", tick/ticksPerDay)
		if err := saveGame(r.ctx, r.client, name); err != nil {
			if attention := r.openAttention(); attention != nil {
				return r.blocked(attention)
			}
			lines = append(lines, "save failed: "+err.Error())
		} else {
			lines = append(lines, "saved "+name)
		}
	}
	auditLines, _, err := colonyAudit(r.ctx, r.client)
	if err != nil {
		if attention := r.openAttention(); attention != nil {
			return r.blocked(attention)
		}
		lines = append(lines, "audit failed: "+err.Error())
	} else {
		lines = append(lines, auditLines...)
	}
	return Result{OK: true, Lines: lines}
}

func (r *nightRun) choiceExit(labels, ids []string) Result {
	lines := []string{"woke: choice letter: " + strings.Join(labels, "; "), r.lettersLine}
	if len(ids) > 0 {
		lines = append(lines, "ids: "+strings.Join(ids, "; "))
	}
	return Result{OK: true, Lines: lines}
}

func (r *nightRun) parkedExit() Result {
	return Result{Lines: []string{"woke: parked (likely dialog)", "run get_ui_state; a dialog is likely open", r.lettersLine}}
}

func (r *nightRun) capExit() Result {
	return Result{Lines: []string{fmt.Sprintf("woke: cap after %.1f min", time.Since(r.started).Minutes()), r.lettersLine}}
}

func (r *nightRun) blocked(attention *gabs.Attention) Result {
	return r.blockedText(attention.Summary)
}

func (r *nightRun) blockedText(text string) Result {
	return Result{Lines: []string{"woke: blocked: " + text, r.lettersLine}}
}

func (r *nightRun) failure(err error) *Result {
	if attention := r.openAttention(); attention != nil {
		result := r.blocked(attention)
		return &result
	}
	r.stall++
	return nil
}

func (r *nightRun) openAttention() *gabs.Attention {
	attention, err := r.client.CurrentAttention(r.ctx)
	if err != nil || attention == nil {
		return nil
	}
	return attention
}
