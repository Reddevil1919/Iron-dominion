#!/usr/bin/env bash
set -euo pipefail
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
report_dir=${1:?Usage: scripts/validate-g1.sh OUTPUT_DIR}
mkdir -p "$report_dir"
report_dir=$(cd "$report_dir" && pwd)
failed=0
for opening in economy infantry armor defense research; do
    case "$opening" in
        economy|armor|research) other_seed=28 ;;
        *) other_seed=73 ;;
    esac
    for seed in 11 "$other_seed"; do
        slot=$(mktemp -d)
        code=0
        XDG_DATA_HOME="$slot" timeout 300s "${GODOT_BIN:-godot}" --headless --path "$repo/game"             --fixed-fps 20 --quit-after 18200 --script "$repo/tests/godot/g1_economic_matrix.gd" --             --profile economy --validation-duel --g1-opening "$opening" --g1-seed "$seed"             >"$report_dir/$opening-$seed.log" 2>&1 || code=$?
        rm -rf "$slot"
        printf '%s\n' "$code" >"$report_dir/$opening-$seed.exit"
        if [[ $code != 0 ]] || ! grep -q '^G1_REPORT ' "$report_dir/$opening-$seed.log" || grep -Eq '(^|[[:space:]])(ERROR|Error):' "$report_dir/$opening-$seed.log"; then
            printf '%s %s reported an error or timed out\n' "$opening" "$seed" >&2
            failed=1
        fi
        grep '^G1_REPORT ' "$report_dir/$opening-$seed.log" | sed 's/^G1_REPORT //' >"$report_dir/$opening-$seed.json" || true
    done
done
exit "$failed"
