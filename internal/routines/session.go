package routines

import (
	"context"
	"encoding/json"
	"os"
	"path/filepath"
	"strings"
	"time"

	"rimworld-colony/internal/gabs"
)

var SessionFilePath = filepath.Join(filepath.Dir(ScriptsDir), "colony-state.json")

type SessionPawn struct {
	ID     string `json:"id"`
	Name   string `json:"name"`
	X      int    `json:"x"`
	Z      int    `json:"z"`
	Downed bool   `json:"downed"`
	Job    string `json:"job"`
}

type SessionState struct {
	UpdatedAt time.Time     `json:"updatedAt"`
	Day       float64       `json:"day"`
	SaveReady bool          `json:"saveReady"`
	Pawns     []SessionPawn `json:"pawns"`
}

func WriteSessionFile(path string, state SessionState) error {
	state.UpdatedAt = time.Now().UTC()
	data, err := json.MarshalIndent(state, "", "  ")
	if err != nil {
		return err
	}
	tempPath := path + ".tmp"
	if err := os.WriteFile(tempPath, data, 0o644); err != nil {
		return err
	}
	return os.Rename(tempPath, path)
}

func ReadSessionFile(path string) (SessionState, bool) {
	data, err := os.ReadFile(path)
	if err != nil {
		return SessionState{}, false
	}
	var state SessionState
	if json.Unmarshal(data, &state) != nil {
		return SessionState{}, false
	}
	return state, true
}

func sessionFromColonists(colonists []Colonist) SessionState {
	var pawns []SessionPawn
	for _, colonist := range colonists {
		pawns = append(pawns, SessionPawn{
			ID:     colonist.ID,
			Name:   colonist.Name,
			X:      colonist.Position.X,
			Z:      colonist.Position.Z,
			Downed: colonist.Downed,
			Job:    colonist.Job,
		})
	}
	return SessionState{Pawns: pawns}
}

func colonistFromSession(pawn SessionPawn) Colonist {
	return Colonist{
		ID:       pawn.ID,
		Name:     pawn.Name,
		Job:      pawn.Job,
		Downed:   pawn.Downed,
		Position: Position{X: pawn.X, Z: pawn.Z},
	}
}

func resolvePawn(ctx context.Context, c *gabs.Client, name string) (Colonist, error) {
	if state, ok := ReadSessionFile(SessionFilePath); ok {
		for _, pawn := range state.Pawns {
			if strings.EqualFold(pawn.Name, name) {
				return colonistFromSession(pawn), nil
			}
		}
	}
	colonists, err := listColonists(ctx, c)
	if err != nil {
		return Colonist{}, err
	}
	return colonistNamed(colonists, name)
}
