package routines

import (
	"encoding/json"
	"strings"
)

type Position struct {
	X int `json:"x"`
	Z int `json:"z"`
}

type Colonist struct {
	ID       string   `json:"id"`
	Name     string   `json:"name"`
	Job      string   `json:"job"`
	Downed   bool     `json:"downed"`
	Drafted  bool     `json:"drafted"`
	Position Position `json:"position"`
}

type Alert struct {
	Priority string        `json:"priority"`
	Label    string        `json:"label"`
	Targets  []AlertTarget `json:"targets"`
}

type AlertTarget struct {
	Position *Position `json:"position"`
}

type Letter struct {
	ID          string `json:"id"`
	Label       string `json:"label"`
	Dismissible bool   `json:"canDismissWithRightClick"`
}

type AuditSummary struct {
	People  string `json:"people"`
	Alerts  string `json:"alerts"`
	Letters string `json:"letters"`
}

type State struct {
	Tick *int64 `json:"tick"`
}

type PlayUntilLetterReply struct {
	AdvancedTicks    int     `json:"advancedTicks"`
	CompletionReason string  `json:"completionReason"`
	Letter           *Letter `json:"letter"`
	CurrentGameTick  *int64  `json:"currentGameTick"`
	State            *State  `json:"state"`
}

type PlayUntilReport struct {
	Matched   bool       `json:"matched"`
	Ticks     int        `json:"ticks"`
	Colonists []Colonist `json:"colonists"`
}

type RescueOutcome struct {
	Executed string `json:"executed"`
	Error    string `json:"error"`
	Options  string `json:"options"`
}

type MoveOutcome struct {
	Executed string `json:"executed"`
	Pawn     string `json:"pawn"`
	X        int    `json:"x"`
	Z        int    `json:"z"`
}

type Hediff struct {
	Label    string  `json:"label"`
	Part     string  `json:"part"`
	Severity float64 `json:"severity"`
	Tended   bool    `json:"tended"`
	Bleeding bool    `json:"bleeding"`
}

type PawnHealth struct {
	Name               string             `json:"name"`
	Downed             bool               `json:"downed"`
	InBed              bool               `json:"inBed"`
	Job                string             `json:"job"`
	BleedPercentPerDay float64            `json:"bleedRatePerDay"`
	HoursUntilBleedOut *float64           `json:"hoursUntilBleedOut"`
	PainPercent        float64            `json:"pain"`
	MoodPercent        float64            `json:"moodPercent"`
	Needs              map[string]float64 `json:"needs"`
	Hediffs            []Hediff           `json:"hediffs"`
	IncapableWork      []string           `json:"incapableWork"`
	WorkPriorities     map[string]int     `json:"workPriorities"`
}

type gameOutcome struct {
	Success bool   `json:"success"`
	Message string `json:"message"`
}

type scriptReply struct {
	Success  bool            `json:"success"`
	Message  string          `json:"message"`
	Returned bool            `json:"returned"`
	Result   json.RawMessage `json:"result"`
}

func decodeColonists(raw json.RawMessage) ([]Colonist, error) {
	var reply struct {
		Colonists []Colonist `json:"colonists"`
	}
	err := json.Unmarshal(raw, &reply)
	return reply.Colonists, err
}

func decodeAlerts(raw json.RawMessage) ([]Alert, error) {
	var reply struct {
		Alerts []Alert `json:"alerts"`
	}
	err := json.Unmarshal(raw, &reply)
	return reply.Alerts, err
}

func decodeAlertsTick(raw json.RawMessage) ([]Alert, int64, bool, error) {
	var reply struct {
		Alerts          []Alert `json:"alerts"`
		CurrentGameTick *int64  `json:"currentGameTick"`
		State           *State  `json:"state"`
	}
	if err := json.Unmarshal(raw, &reply); err != nil {
		return nil, 0, false, err
	}
	if reply.CurrentGameTick != nil {
		return reply.Alerts, *reply.CurrentGameTick, true, nil
	}
	if reply.State != nil && reply.State.Tick != nil {
		return reply.Alerts, *reply.State.Tick, true, nil
	}
	return reply.Alerts, 0, false, nil
}

func decodeLetters(raw json.RawMessage) ([]Letter, error) {
	var reply struct {
		Letters []Letter `json:"letters"`
	}
	err := json.Unmarshal(raw, &reply)
	return reply.Letters, err
}

func decodePawnHealth(raw json.RawMessage) ([]PawnHealth, gameOutcome, error) {
	var reply struct {
		gameOutcome
		Pawns []PawnHealth `json:"pawns"`
	}
	err := json.Unmarshal(raw, &reply)
	return reply.Pawns, reply.gameOutcome, err
}

func findColonist(colonists []Colonist, name string) (Colonist, bool) {
	for _, colonist := range colonists {
		if strings.EqualFold(colonist.Name, name) {
			return colonist, true
		}
	}
	return Colonist{}, false
}
