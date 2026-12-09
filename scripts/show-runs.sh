#!/bin/bash
running=$(pgrep -lf "python[0-9.]* scripts/run_game.py")
if [ -n "$running" ]; then
  echo "Gate runs in progress:"
  echo "$running"
else
  echo "No gate run in progress."
fi
newest_run=$(ls -td "$HOME"/colony-agents/data/runs/*/ 2>/dev/null | head -1)
if [ -n "$newest_run" ] && [ -f "$newest_run/days.jsonl" ]; then
  echo "Newest run $(basename "$newest_run"), last day line:"
  tail -n 1 "$newest_run/days.jsonl" | cut -c1-400
fi
if [ -n "$newest_run" ] && [ -f "$newest_run/verdict.json" ]; then
  echo "Verdict: $(cat "$newest_run/verdict.json")"
fi
