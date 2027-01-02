#!/usr/bin/env bash
set -euo pipefail
source_glb=$(realpath "${1:?Usage: install-abrams.sh path/to/m1_abrams.glb}")
cd "$(dirname "$0")/.."
editor=${GODOT_BIN:-godot}
blender -b -t 2 --factory-startup --disable-autoexec --python-exit-code 1 \
    -P scripts/prepare-abrams.py -- "$source_glb"
"$editor" --headless --path game --editor --import
# The textures are sampled by a custom shader. Godot cannot infer the mip policy.
for file in game/Assets/Abrams/*.{png,jpg}.import; do
    sed -i 's/^mipmaps\/generate=false$/mipmaps\/generate=true/' "$file"
    touch "${file%.import}"
done
"$editor" --headless --path game --editor --import
