shader_type spatial;
#include "res://Shaders/depot_aggregate.gdshaderinc"
render_mode specular_disabled;

varying vec3 world_position;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 p = world_position.xz;
    float sediment = depot_noise(p * 0.087);
    float grain = depot_noise(p * 2.9);
    float streak = depot_noise(vec2(p.x * 0.061, p.y * 0.24));
    vec3 soil = mix(vec3(0.41, 0.29, 0.17), vec3(0.68, 0.52, 0.32), sediment);
    ALBEDO = soil + vec3((grain - 0.5) * 0.065 + (streak - 0.5) * 0.075);
    ROUGHNESS = 0.94;
}
