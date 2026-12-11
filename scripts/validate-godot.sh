#!/usr/bin/env bash
set -euo pipefail

repo_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
godot=${GODOT_BIN:-godot}
version=$("$godot" --version)
if [[ $version != 4.6.3.stable.mono.* ]]; then
    printf 'Expected Godot 4.6.3 .NET, got %s\n' "$version" >&2
    exit 1
fi

log=$(mktemp)
save_test_data=$(mktemp -d)
audio_test_data=$(mktemp -d)
repair_test_data=$(mktemp -d)
construction_test_data=$(mktemp -d)
legacy_production_data=$(mktemp -d)
flight_data=$(mktemp -d)
workshop_data=$(mktemp -d)
building_art_data=$(mktemp -d)
factory_dispatch_data=$(mktemp -d)
ai_loop_data=$(mktemp -d)
desert_data=$(mktemp -d)
advanced_data=$(mktemp -d)
formation_data=$(mktemp -d)
economy_data=$(mktemp -d)
economy_ai_data=$(mktemp -d)
tactical_hud_data=$(mktemp -d)
graphics_data=$(mktemp -d)
economy_duel_data=$(mktemp -d)
trap 'rm -f "$log"; rm -rf "$save_test_data" "$audio_test_data" "$repair_test_data" "$construction_test_data" "$legacy_production_data" "$flight_data" "$workshop_data" "$building_art_data" "$factory_dispatch_data" "$ai_loop_data" "$desert_data" "$advanced_data" "$formation_data" "$economy_data" "$economy_ai_data" "$tactical_hud_data" "$economy_duel_data" "$graphics_data"' EXIT

run_godot() {
    "$godot" --headless --path "$repo_root/game" "$@" 2>&1 | tee "$log"
    # Engine and resource errors can appear in the log even when Godot exits zero.
    if grep -Eq '(^|[[:space:]])(ERROR|Error):' "$log"; then
        return 1
    fi
}

dotnet build "$repo_root/game/IronDominion.Game.csproj" --configuration Debug
run_godot --editor --import
run_godot --fixed-fps 20 --quit-after 10
run_smoke_test() {
    local script=$1
    local success=$2
    local frame_limit=${3:-600}
    local mode=${4:-passive}
    shift "$(( $# < 4 ? $# : 4 ))"
    local user_args=()
    if [[ $mode == passive ]]; then
        user_args=(--passive-opponent)
    fi
    run_godot --fixed-fps 60 --quit-after "$frame_limit" --script "$repo_root/tests/godot/$script" -- "${user_args[@]}" "$@"
    if ! grep -Fxq "$success" "$log"; then
        printf 'The Godot smoke test %s did not finish.\n' "$script" >&2
        return 1
    fi
}

run_smoke_test rts_camera_smoke.gd 'RTS camera smoke checks passed.'
run_smoke_test unit_selection_smoke.gd 'Unit selection smoke checks passed.'
run_smoke_test unit_movement_smoke.gd 'Unit movement smoke checks passed.' 4500
run_smoke_test unit_combat_smoke.gd 'Unit combat smoke checks passed.' 4200
run_smoke_test fog_of_war_smoke.gd 'Fog of war smoke checks passed.' 2900
run_smoke_test tactical_orders_smoke.gd 'Tactical order smoke checks passed.' 3100
run_smoke_test unit_production_smoke.gd 'Unit production smoke checks passed.' 3000
run_smoke_test sector_capture_smoke.gd 'Sector capture smoke checks passed.' 1500
run_smoke_test infantry_cover_smoke.gd 'Infantry cover smoke checks passed.' 2400
run_smoke_test infantry_turn_smoke.gd 'Infantry turn smoke checks passed.' 650
run_smoke_test enemy_ai_smoke.gd 'Enemy AI smoke checks passed.' 8500 active
run_smoke_test battlefield_hud_smoke.gd 'Battlefield HUD smoke checks passed.' 2000
run_smoke_test match_lifecycle_smoke.gd 'Match lifecycle smoke checks passed.' 8000

XDG_DATA_HOME="$save_test_data" run_smoke_test save_load_smoke.gd 'Save and load smoke checks passed.' 1500
XDG_DATA_HOME="$audio_test_data" run_smoke_test battlefield_audio_smoke.gd 'Battlefield audio smoke checks passed.' 2800
XDG_DATA_HOME="$repair_test_data" run_smoke_test engineer_repair_smoke.gd 'Engineer repair smoke checks passed.' 2800

XDG_DATA_HOME="$construction_test_data" run_smoke_test construction_menu_smoke.gd 'Construction menu smoke checks passed.' 3800

run_smoke_test building_selection_smoke.gd 'Building selection smoke checks passed.' 2700
XDG_DATA_HOME="$legacy_production_data" run_smoke_test legacy_production_smoke.gd 'Legacy production smoke checks passed.' 1000

XDG_DATA_HOME="$flight_data" run_smoke_test recon_helicopter_smoke.gd 'Recon helicopter smoke checks passed.' 5200

XDG_DATA_HOME="$workshop_data" run_smoke_test workshop_research_smoke.gd 'Workshop research smoke checks passed.' 4200

XDG_DATA_HOME="$ai_loop_data" run_smoke_test ai_production_loop_smoke.gd 'AI production loop smoke checks passed.' 9500 active

XDG_DATA_HOME="$building_art_data" run_smoke_test depot_buildings_smoke.gd 'Depot building art smoke checks passed.'

XDG_DATA_HOME="$factory_dispatch_data" run_smoke_test factory_dispatch_smoke.gd 'Factory dispatch smoke checks passed.'

XDG_DATA_HOME="$desert_data" run_smoke_test desert_outpost_smoke.gd 'Desert Outpost smoke checks passed.' 3500 active --scenario desert_outpost

# Use an isolated profile slot for the second combat ruleset.
XDG_DATA_HOME="$advanced_data" run_smoke_test advanced_combat_smoke.gd 'Advanced combat smoke checks passed.' 9000 passive --advanced-combat

XDG_DATA_HOME="$formation_data" run_smoke_test formation_movement_smoke.gd 'Formation movement smoke checks passed.' 16000 passive --advanced-combat


XDG_DATA_HOME="$economy_data" run_smoke_test economic_profile_smoke.gd 'Economic profile smoke checks passed.' 20000 passive --profile economy
XDG_DATA_HOME="$economy_ai_data" run_smoke_test economic_ai_smoke.gd 'Economic AI smoke checks passed.' 11000 active --profile economy


XDG_DATA_HOME="$tactical_hud_data" run_smoke_test tactical_hud_smoke.gd 'Tactical HUD smoke checks passed.' 1800
XDG_DATA_HOME="$graphics_data" run_smoke_test graphics_foundation_smoke.gd 'Graphics foundation smoke passed.' 1500 passive --profile economy
run_smoke_test narrow_passage_regression.gd 'Narrow passage reproduction completed.' 800
XDG_DATA_HOME="$economy_duel_data" run_smoke_test economic_full_match_smoke.gd 'Fresh economy match validation completed.' 56000 active --profile economy --validation-duel
