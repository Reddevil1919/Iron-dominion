shader_type spatial;
render_mode specular_disabled;
#include "res://Shaders/depot_palette.gdshaderinc"
#include "res://Shaders/depot_aggregate.gdshaderinc"

varying vec3 parcel;

void vertex() {
    parcel = VERTEX;
}

void fragment() {
    vec2 p = parcel.xz;
    float coarse = depot_hash(floor(p * 1.8));
    float fine = depot_hash(floor(p * 17.0));
    float wear = sin(p.x * 2.7 + sin(p.y * 1.6)) * 0.022 + (coarse - 0.5) * 0.042;
    float rut = 1.0 - smoothstep(0.14, 0.42, abs(abs(p.y) - 0.95));
    vec3 gravel = DEPOT_GRAVEL + vec3(wear + (fine - 0.5) * 0.044 - rut * 0.048);
    ALBEDO = OUTPUT_IS_SRGB ? gravel : depot_palette(gravel);
    ROUGHNESS = 0.96;
}
