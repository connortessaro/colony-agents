package routines

import (
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"time"
)

var TracesDir = "traces"

type traceWriter struct {
	file *os.File
	path string
}

func openTrace(label string) (*traceWriter, error) {
	if err := os.MkdirAll(TracesDir, 0o755); err != nil {
		return nil, err
	}
	base := time.Now().UTC().Format("20060102T150405") + "-" + label
	path := filepath.Join(TracesDir, base+".jsonl")
	for attempt := 2; ; attempt++ {
		file, err := os.OpenFile(path, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0o644)
		if err == nil {
			return &traceWriter{file: file, path: path}, nil
		}
		if !os.IsExist(err) {
			return nil, err
		}
		path = filepath.Join(TracesDir, fmt.Sprintf("%s-%d.jsonl", base, attempt))
	}
}

func (t *traceWriter) event(fields map[string]any) {
	if t == nil {
		return
	}
	fields["t"] = time.Now().UTC().Format(time.RFC3339)
	line, err := json.Marshal(fields)
	if err != nil {
		return
	}
	t.file.Write(append(line, '\n'))
}

func (t *traceWriter) close() {
	if t == nil || t.file == nil {
		return
	}
	t.file.Close()
	t.file = nil
}
