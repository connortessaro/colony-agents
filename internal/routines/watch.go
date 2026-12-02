package routines

import (
	"context"
	"encoding/json"
	"fmt"
	"strings"
	"time"

	"rimworld-colony/internal/gabs"
)

// watch advances time in chunks and stops at the first crisis signal:
// a downed colonist, an untreated bleed, a fire or hostile alert, low food,
// a new letter, or a stalled game. It is the daytime counterpart of night.
func watch(ctx context.Context, c *gabs.Client, args []string) Result {
	const help = "watch [-ms 60000] [-chunk-ms 8000] [-speed 2] [-min-food-days 0.5] [-save]"
	flags := newFlags("watch")
	budgetMs := flags.Int("ms", 60000, "")
	chunkMs := flags.Int("chunk-ms", 8000, "")
	speed := flags.String("speed", "2", "")
	minFoodDays := flags.Float64("min-food-days", 0.5, "")
	save := flags.Bool("save", false, "")
	positional, err := parseArgs(flags, args)
	if err != nil || len(positional) > 0 {
		return usage(help, err)
	}
	if *chunkMs <= 0 || *budgetMs <= 0 {
		return usage(help, fmt.Errorf("-ms and -chunk-ms must be positive"))
	}
	speedName, err := SpeedName(*speed)
	if err != nil {
		return usage(help, err)
	}

	run := &watchRun{
		ctx:         ctx,
		client:      c,
		speed:       speedName,
		chunkMs:     *chunkMs,
		minFoodDays: *minFoodDays,
		save:        *save,
		started:     time.Now(),
	}
	return run.execute(*budgetMs)
}

type watchRun struct {
	ctx         context.Context
	client      *gabs.Client
	speed       string
	chunkMs     int
	minFoodDays float64
	save        bool
	started     time.Time
	stall       int
}

func (r *watchRun) capped(budgetMs int) bool {
	return time.Since(r.started) >= time.Duration(budgetMs)*time.Millisecond
}

func (r *watchRun) execute(budgetMs int) Result {
	if attention, err := r.client.CurrentAttention(r.ctx); err != nil {
		return failed(fmt.Errorf("attention check: %w", err))
	} else if attention != nil {
		return blockedResult(attention)
	}
	for {
		if r.capped(budgetMs) {
			return Result{OK: true, Lines: append([]string{
				fmt.Sprintf("watch: budget out after %.0f s", time.Since(r.started).Seconds()),
			}, r.wrapUp()...)}
		}
		if result := r.playChunk(); result != nil {
			return *result
		}
	}
}

func (r *watchRun) playChunk() *Result {
	raw, err := r.client.CallGame(r.ctx, "rimworld/play_until_letter", map[string]any{
		"speed":     r.speed,
		"timeoutMs": r.chunkMs,
	}, r.chunkMs/1000+30)
	if err != nil {
		return r.fail(err)
	}
	var played PlayUntilLetterReply
	if err := json.Unmarshal(raw, &played); err != nil {
		return r.fail(fmt.Errorf("play_until_letter reply: %w", err))
	}
	if played.AdvancedTicks < stallTickFloor {
		r.stall++
	} else {
		r.stall = 0
	}
	if reason := r.stopReason(played); reason != "" {
		return ptr(r.exit("watch: " + reason))
	}
	if r.stall >= stallChunkLimit {
		return ptr(r.exit("watch: parked (likely dialog); run get_ui_state"))
	}
	return nil
}

// stopReason returns the first crisis signal, or "" to keep going.
func (r *watchRun) stopReason(played PlayUntilLetterReply) string {
	if played.Letter != nil && played.Letter.Label != "" {
		return "letter: " + played.Letter.Label
	}
	colonists, err := listColonists(r.ctx, r.client)
	if err != nil {
		return "colonist check failed: " + err.Error()
	}
	if len(colonists) == 0 {
		return "no colonists left"
	}
	var downed []string
	for _, colonist := range colonists {
		if colonist.Downed {
			downed = append(downed, colonist.Name)
		}
	}
	if len(downed) > 0 {
		return "downed: " + strings.Join(downed, ", ")
	}

	alerts, err := listAlerts(r.ctx, r.client)
	if err != nil {
		return "alert check failed: " + err.Error()
	}
	if reason := alertStopReason(alerts); reason != "" {
		return reason
	}

	pawns, err := healthOf(r.ctx, r.client)
	if err != nil {
		return "health check failed: " + err.Error()
	}
	for _, pawn := range pawns {
		if pawn.BleedPercentPerDay > 0 {
			return fmt.Sprintf("bleeding: %s %.0f%%/day (tend now)", pawn.Name, pawn.BleedPercentPerDay)
		}
	}

	sighting, err := FoodReport(r.ctx, r.client, colonists)
	if err != nil {
		return "food check failed: " + err.Error()
	}
	if sighting.ColonistCount > 0 && sighting.Days < r.minFoodDays {
		return fmt.Sprintf("food low: %.1f days (< %.1f)", sighting.Days, r.minFoodDays)
	}
	return ""
}

func alertStopReason(alerts []Alert) string {
	for _, alert := range alerts {
		label := strings.ToLower(alert.Label)
		if strings.Contains(label, "break risk") {
			continue
		}
		if alert.Priority == "Critical" || strings.Contains(label, "fire") ||
			strings.Contains(label, "hostile") || strings.Contains(label, "raid") ||
			strings.Contains(label, "medical emergency") || strings.Contains(label, "manhunter") {
			return "alert: " + alert.Priority + ":" + alert.Label
		}
	}
	return ""
}

func healthOf(ctx context.Context, c *gabs.Client) ([]PawnHealth, error) {
	raw, err := callColonyTool(ctx, c, "colony/pawn_status", map[string]any{})
	if err != nil {
		return nil, err
	}
	pawns, outcome, err := decodePawnHealth(raw)
	if err != nil {
		return nil, err
	}
	if !outcome.Success {
		return nil, fmt.Errorf("pawn_status: %s", outcome.Message)
	}
	return pawns, nil
}

func (r *watchRun) exit(reason string) Result {
	lines := []string{reason}
	if r.save {
		if err := saveGame(r.ctx, r.client, "watch-exit"); err != nil {
			lines = append(lines, "save failed: "+err.Error())
		} else {
			lines = append(lines, "saved watch-exit")
		}
	}
	return Result{OK: true, Lines: append(lines, r.wrapUp()...)}
}

func (r *watchRun) wrapUp() []string {
	lines, _, err := colonyAudit(r.ctx, r.client)
	if err != nil {
		return []string{"audit failed: " + err.Error()}
	}
	return lines
}

func (r *watchRun) fail(err error) *Result {
	if attention := r.openAttention(); attention != nil {
		return ptr(blockedResult(attention))
	}
	return &Result{Lines: []string{"error: " + err.Error()}}
}

func (r *watchRun) openAttention() *gabs.Attention {
	attention, err := r.client.CurrentAttention(r.ctx)
	if err != nil || attention == nil {
		return nil
	}
	return attention
}

func blockedResult(attention *gabs.Attention) Result {
	return Result{Lines: []string{
		fmt.Sprintf("blocked by %s attention item %s: %s", attention.Severity, attention.ID, attention.Summary),
		"after reading it, run: rw ack",
	}}
}

func ptr(result Result) *Result {
	return &result
}
