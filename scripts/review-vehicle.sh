#!/usr/bin/env bash
# Generate a disposable Godot project outside the checkout.
set -euo pipefail
cd "$(dirname "$0")/.."
godot=${GODOT_BIN:-godot}
mode=${1:---headless}
case "$mode" in
    --headless|--render) ;;
    *) echo "Usage: $0 [--headless|--render]" >&2; exit 2 ;;
esac
work=$(mktemp -d)
echo "Review directory: $work"
blender -b -t 2 --factory-startup --python-exit-code 1 \
    -P scripts/author-reference-tank.py -- --output "$work/obj" \
    --desert-review --blend "$work/tank.blend" --glb "$work/tank.glb"
blender -b -t 2 --factory-startup --disable-autoexec --python-exit-code 1 \
    -P scripts/vehicle-review/inventory.py -- "$work/tank.glb" > "$work/inventory.log"
grep '^VEHICLE_INVENTORY ' "$work/inventory.log"
mkdir "$work/studio"
mv "$work/tank.glb" "$work/studio/"
cp scripts/vehicle-review/review.gd "$work/studio/"
echo 'config_version=5' > "$work/studio/project.godot"
"$godot" --path "$work/studio" --headless --editor --import
"$godot" --path "$work/studio" --headless --script review.gd
if [[ "$mode" == --render ]]; then
    "$godot" --path "$work/studio" --rendering-method gl_compatibility \
        --resolution 1280x720 --audio-driver Dummy --script review.gd
    for shot in front rear tactical; do test -s "$work/studio/$shot.png"; done
fi
