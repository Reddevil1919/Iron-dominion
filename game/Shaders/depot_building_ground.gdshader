shader_type spatial;
render_mode specular_disabled, depth_draw_never;
#include "res://Shaders/depot_palette.gdshaderinc"
#include "res://Shaders/depot_aggregate.gdshaderinc"

uniform vec2 half_size;
uniform bool access_lane;
varying vec2 paving_position;
varying vec2 ground_position;

void vertex() {
    paving_position = VERTEX.xz;
    ground_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
    vec2 p = paving_position;
    vec2 site = ground_position;
    vec2 bounds = abs(p) - half_size;
    float edge = max(bounds.x, bounds.y);
    float low = depot_noise(site * 0.77);
    float scale = max(length(dFdx(site)), length(dFdy(site)));
    float fine = (depot_noise(site * 9.0) - 0.5) * (1.0 - smoothstep(0.032, 0.16, scale));
    float rough_edge = edge + (low - 0.5) * 0.38;
    float paved = 1.0 - smoothstep(-0.08, 0.32, rough_edge);

    vec2 joints = abs(fract(p / vec2(3.3, 3.6) + 0.5) - 0.5);
    float seam = smoothstep(0.478, 0.497, max(joints.x, joints.y)) * (1.0 - smoothstep(0.09, 0.25, scale));
    float block_tone = (depot_hash(floor(p / vec2(3.3, 3.6) + 0.5)) - 0.5) * 0.043;
    vec3 cement = DEPOT_CONCRETE + vec3(block_tone - seam * 0.068 + low * 0.044);
    vec3 asphalt = DEPOT_ASPHALT + vec3((low - 0.5) * 0.040);
    float road_paint_wear = smoothstep(0.12, 0.49, low);
    float tracks = 1.0 - smoothstep(0.18, 0.62, abs(abs(p.x) - half_size.x * 0.56));
    asphalt -= vec3(tracks * (0.043 + 0.018 * road_paint_wear));
    float threshold = 1.0 - smoothstep(-half_size.y + 0.85, -half_size.y + 1.65, p.y);
    vec3 surface = access_lane ? mix(asphalt, cement, threshold) : cement;

    float wall = 0.0;
    if (!access_lane) {
        // The slab skirt extends just beyond the plinth. A soft shadow follows that edge.
        wall = 1.0 - smoothstep(-0.73, -0.12, edge);
        surface -= vec3(0.096, 0.103, 0.106) * wall;
    }
    vec3 gravel = DEPOT_GRAVEL + vec3((low - 0.5) * 0.084);
    vec3 pigment = mix(gravel, surface, paved) + vec3(fine * mix(0.074, 0.028, paved));
    ALBEDO = OUTPUT_IS_SRGB ? pigment : depot_palette(pigment);
    ROUGHNESS = mix(0.98, 0.89, paved);

    // Evaluate shallow surface relief from view-space derivatives with distance filtering.
    float relief = fine * mix(0.034, 0.012, paved) - seam * paved * 0.005;
    vec3 along = dFdx(VERTEX);
    vec3 across = dFdy(VERTEX);
    vec3 tangent_x = cross(across, NORMAL);
    vec3 tangent_y = cross(NORMAL, along);
    float area = dot(along, tangent_x);
    NORMAL = normalize(max(abs(area), 0.0000001) * NORMAL - sign(area) * (dFdx(relief) * tangent_x + dFdy(relief) * tangent_y));
    ALPHA = 1.0 - smoothstep(0.25, access_lane ? 0.79 : 1.09, rough_edge);
}
