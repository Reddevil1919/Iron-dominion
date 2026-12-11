shader_type spatial;
#include "res://Shaders/depot_aggregate.gdshaderinc"
render_mode specular_disabled;

uniform bool supply_routes = false;
uniform vec2 resource_pads[5];
varying vec3 world_position;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float segment_distance(vec2 p, vec2 a, vec2 b) {
    vec2 line = b - a;
    return length(p - (a + line * clamp(dot(p - a, line) / dot(line, line), 0.0, 1.0)));
}

void fragment() {
    vec2 p = world_position.xz;
    float broad = depot_noise(p * 0.023 + vec2(7.0, -2.0));
    float basin = depot_noise(p * 0.075);
    float gravel = depot_noise(p * 0.38);
    float grain = depot_noise(p * 2.95);
    float fine = 1.0 - smoothstep(0.20, 0.68, length(fwidth(p)) * 2.95);
    float stratified = depot_noise(vec2(p.x * 0.073 + p.y * 0.034, p.y * 0.23));
    float tone = broad * 0.55 + basin * 0.33 + stratified * 0.12;
    vec3 soil = mix(vec3(0.35, 0.276, 0.204), vec3(0.57, 0.463, 0.339), smoothstep(0.16, 0.79, tone));
    float outcrop = smoothstep(0.56, 0.82, basin * 0.71 + gravel * 0.29);
    soil = mix(soil, vec3(0.37, 0.337, 0.287), outcrop * 0.69);

    float route = 0.0;
    if (supply_routes) {
        // Symmetric service routes, visible in the terrain only.
        vec2 q = p.x <= 0.0 ? p : -p;
        float road = segment_distance(q, vec2(-115.0, 48.0), vec2(-74.0, 49.0));
        road = min(road, segment_distance(q, vec2(-74.0, 49.0), vec2(-34.0, 55.0)));
        road = min(road, segment_distance(q, vec2(-34.0, 55.0), vec2(-17.0, 9.0)));
        road = min(road, segment_distance(q, vec2(-17.0, 9.0), vec2(0.0)));
        road = min(road, segment_distance(q, vec2(-74.0, 49.0), vec2(-66.0, 78.0)));
        road = min(road, segment_distance(q, vec2(-16.0, -3.0), vec2(-29.0, -70.0)));
        float width = road + (gravel - 0.5) * 1.65;
        route = 1.0 - smoothstep(1.75, 3.25, width);
        float shoulder = (1.0 - smoothstep(3.0, 4.35, width)) * (1.0 - route);
        soil = mix(soil, vec3(0.43, 0.375, 0.30) + vec3((gravel - 0.5) * 0.07), shoulder * 0.72);
        vec3 compact = vec3(0.455, 0.397, 0.319) + vec3((stratified - 0.5) * 0.07);
        compact -= vec3(0.034) * (1.0 - smoothstep(0.05, 0.58, abs(road - 1.30)));
        soil = mix(soil, compact, route * 0.85);

        float pad_range = 30.0;
        for (int i = 0; i < 5; i++) {
            vec2 d = abs(p - resource_pads[i]);
            pad_range = min(pad_range, max(d.x, d.y * 1.2));
        }
        soil = mix(soil, vec3(0.40, 0.354, 0.28), 0.50 * (1.0 - smoothstep(2.7, 4.3, pad_range)));
    }

    float relief = (grain - 0.5) * 0.061 * fine + (gravel - 0.5) * 0.064;
    ALBEDO = soil + vec3(relief);
    ROUGHNESS = mix(0.94, 0.80, route);
}
