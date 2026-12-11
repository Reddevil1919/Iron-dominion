shader_type spatial;
#include "res://Shaders/depot_aggregate.gdshaderinc"

uniform bool supply_routes = false;
uniform vec2 resource_pads[5];
varying vec3 world_position;
varying vec3 world_normal;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

float segment_distance(vec2 p, vec2 a, vec2 b) {
    vec2 line = b - a;
    return length(p - (a + line * clamp(dot(p - a, line) / dot(line, line), 0.0, 1.0)));
}

float rectangle(vec2 p, vec2 center, vec2 half_size) {
    vec2 edge = abs(p - center) - half_size;
    return length(max(edge, vec2(0.0))) + min(max(edge.x, edge.y), 0.0);
}

float aggregate_height(vec2 p) {
    return depot_noise(p * 4.6) * 0.23 + depot_noise(p * 12.0) * 0.14;
}

void fragment() {
    vec2 p = world_position.xz;
    vec2 q = p.x <= 0.0 ? p : -p;
    float continental = depot_noise(p * vec2(0.012, 0.022) + vec2(13.0, 7.0));
    float patch = depot_noise(p * 0.052);
    float gravel = depot_noise(p * 0.39);
    float vein = depot_noise(vec2(p.x * 0.047 + p.y * 0.031, p.y * 0.28));
    float runoff = abs(p.y + 0.22 * p.x - 10.0 * sin(p.x * 0.027));
    float silt = 1.0 - smoothstep(4.0, 27.0, runoff + patch * 10.0);
    float grit = smoothstep(0.48, 0.84, continental * 0.77 + gravel * 0.23);
    vec3 sand = mix(vec3(0.31, 0.185, 0.102), vec3(0.54, 0.391, 0.243), patch);
    sand = mix(sand, vec3(0.66, 0.530, 0.357), silt * 0.70);
    sand = mix(sand, mix(vec3(0.16, 0.147, 0.121), vec3(0.34, 0.258, 0.186), vein), grit * 0.87);

    float slope = smoothstep(0.12, 0.60, 1.0 - normalize(world_normal).y);
    float strata = sin(world_position.y * 0.49 + vein * 1.8) * 0.5 + 0.5;
    vec3 escarpment = mix(vec3(0.29, 0.182, 0.12), vec3(0.43, 0.29, 0.19), strata);
    sand = mix(sand, escarpment, slope * 0.93);

    float asphalt = 0.0;
    float compact = 0.0;
    if (supply_routes) {
        // Construction and routing use the original scenario. These are painted surfaces.
        float road = segment_distance(q, vec2(-212.0, 54.0), vec2(-100.0, 43.0));
        road = min(road, segment_distance(q, vec2(-100.0, 43.0), vec2(-58.0, 29.0)));
        road = min(road, segment_distance(q, vec2(-58.0, 29.0), vec2(-25.0, 12.0)));
        road = min(road, segment_distance(q, vec2(-25.0, 12.0), vec2(0.0)));
        float dirt = segment_distance(q, vec2(-74.0, 35.0), vec2(-66.0, 78.0));
        dirt = min(dirt, segment_distance(q, vec2(-25.0, 12.0), vec2(-31.0, -68.0)));
        dirt = min(dirt, segment_distance(q, vec2(-66.0, 78.0), vec2(-28.0, 80.0)));
        float apron = rectangle(q, vec2(-89.0, 47.0), vec2(14.0, 11.0));
        float pavement = min(road - 2.95, apron);
        float shoulder = 1.0 - smoothstep(-0.05, 3.2, pavement + vein * 0.65);
        asphalt = 1.0 - smoothstep(-0.50, 0.65, pavement + vein * 0.85);
        compact = 1.0 - smoothstep(1.7, 4.3, dirt + gravel * 1.5);
        float twin_tracks = 1.0 - smoothstep(0.16, 0.63, abs(dirt - 1.15) + vein * 0.15);
        vec3 compacted = mix(vec3(0.30, 0.230, 0.145), vec3(0.44, 0.343, 0.216), patch);
        sand = mix(sand, compacted - vec3(0.040, 0.029, 0.018) * twin_tracks, compact * 0.94);
        sand = mix(sand, vec3(0.39, 0.316, 0.231) + (gravel - 0.5) * 0.18, shoulder * 0.79);
        float road_dust = smoothstep(0.46, 0.76, vein * 0.55 + patch * 0.45 + max(0.0, pavement + 1.2) * 0.12);
        vec3 pavement_color = mix(vec3(0.135, 0.126, 0.109), vec3(0.35, 0.277, 0.183), road_dust);
        float edge_mark = 1.0 - smoothstep(0.08, 0.20, abs(road - 2.55));
        edge_mark *= smoothstep(0.22, 0.46, vein) * (1.0 - smoothstep(0.0, 4.0, -apron));
        pavement_color = mix(pavement_color, vec3(0.50, 0.42, 0.26), edge_mark * 0.68);
        sand = mix(sand, pavement_color, asphalt);
        for (int i = 0; i < 5; i++) {
            float pad = 1.0 - smoothstep(2.2, 5.9, length(p - resource_pads[i] + vec2(0.7, 0.4)));
            sand = mix(sand, compacted * 0.87, pad * 0.64);
        }
    }

    // Filter relief at the pixel footprint so distant sand stays quiet.
    float foot = length(fwidth(p));
    float detail = 1.0 - smoothstep(0.085, 0.35, foot);
    float height = aggregate_height(p);
    float dx = aggregate_height(p + vec2(0.09, 0.0)) - height;
    float dz = aggregate_height(p + vec2(0.0, 0.09)) - height;
    vec3 perturbation = (VIEW_MATRIX * vec4(-dx, 0.0, -dz, 0.0)).xyz;
    NORMAL = normalize(NORMAL + perturbation * detail * mix(1.05, 0.48, asphalt));
    ALBEDO = sand * (1.0 + (height - 0.18) * 0.56 * detail + (gravel - 0.5) * 0.10);
    ROUGHNESS = clamp(0.90 - asphalt * 0.19 - compact * 0.06 + (height - 0.18) * 0.30, 0.55, 0.99);
    SPECULAR = 0.23;
}
