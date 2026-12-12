shader_type spatial;
#include "res://Shaders/depot_aggregate.gdshaderinc"

uniform vec4 team : source_color = vec4(0.26, 0.48, 0.58, 1.0);
varying vec3 local_point;

void vertex() {
    local_point = VERTEX;
}

void fragment() {
    float finish = floor(UV.x * 8.0);
    vec3 mask = vec3(0.35, 0.33, 0.27);
    float metallic = 0.04;
    float roughness = 0.88;
    if (finish == 1.0) {
        mask = vec3(0.185, 0.209, 0.196);
        metallic = 0.29;
        roughness = 0.68;
    } else if (finish == 2.0) {
        mask = vec3(0.117, 0.135, 0.126);
        metallic = 0.38;
        roughness = 0.73;
    } else if (finish == 3.0) {
        mask = vec3(0.076, 0.119, 0.130);
        metallic = 0.36;
        roughness = 0.32;
    } else if (finish == 4.0) {
        mask = vec3(0.53, 0.466, 0.35);
    } else if (finish == 5.0) {
        mask = team.rgb;
        roughness = 0.71;
    } else if (finish == 6.0) {
        mask = vec3(0.67, 0.45, 0.18);
        roughness = 0.83;
    } else if (finish == 7.0) {
        mask = vec3(0.065, 0.063, 0.057);
        roughness = 0.84;
    }
    vec3 p = local_point;
    float spread = depot_noise(p.xz * 2.6 + p.y * vec2(0.8, 1.9));
    float grain = depot_noise(p.xz * 19.0 + vec2(p.y * 3.0, p.y * 16.0));
    float fine = 1.0 - smoothstep(0.24, 0.84, length(fwidth(p)) * 19.0);
    float streak = depot_noise(p.xz * 6.3 + p.y * 0.23);
    float dust = (1.0 - smoothstep(0.17, 1.38, p.y + spread * 0.52)) * (0.11 + 0.36 * spread);
    vec3 color = mask * (0.81 + 0.23 * spread + 0.08 * grain * fine - 0.13 * streak);
    ALBEDO = mix(color, vec3(0.38, 0.283, 0.175), dust);
    ROUGHNESS = clamp(roughness + 0.12 * dust + 0.04 * grain, 0.25, 0.98);
    METALLIC = metallic;
}
