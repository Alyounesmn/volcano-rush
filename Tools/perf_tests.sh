#!/usr/bin/env bash
# Runs the optimized Volcano Rush build on "Game Scene" with different systems disabled
# and prints the average FPS of each run. Uses the TestBoot helper (Assets/Scripts/VolcanoTest).
# Usage: bash perf_tests.sh   (from any folder)
EXE_DIR="C:/ESI/Volcano_Rush/build_optimized"
OUT="C:/ESI/Volcano_Rush/reports/perf"
mkdir -p "$OUT"

run() { # $1 = label, rest = extra args
  local label="$1"; shift
  (cd "$EXE_DIR" && ./Volcano.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
      -loadscene "Game Scene" "$@" -logFile "$OUT/$label.log") &
  sleep 40
  taskkill //F //IM Volcano.exe >/dev/null 2>&1; sleep 3
  # average of the FPS samples after the first one (first = loading)
  local fps=$(grep "TestBoot: FPS" "$OUT/$label.log" | tail -n +2 | sed -E 's/.*FPS ([0-9]+)[.,]([0-9]).*/\1.\2/' \
      | awk '{s+=$1; n++} END {if (n) printf "%.1f", s/n; else print "n/a"}')
  printf "%-28s %s FPS\n" "$label" "$fps"
}

run baseline
run no_alembic      -testdisable Alembic
run no_shadows      -testdisable Alembic -testnoshadows
run no_water        -testdisable Alembic,PWater
run no_enviro       -testdisable Alembic,Enviro
run no_post         -testdisable Alembic,PostProcess,Kino,Bloom
run no_all          -testdisable Alembic,PWater,Enviro,PostProcess,Kino,Bloom -testnoshadows
