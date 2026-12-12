shader_type spatial;
render_mode unshaded, shadows_disabled;
#include "res://Shaders/depot_palette.gdshaderinc"

uniform sampler2D visibility_mask : filter_linear, repeat_disable;

uniform vec2 playable_fraction = vec2(1.0);

void fragment() {
    vec2 mask_uv = (UV - vec2(0.5)) / playable_fraction + vec2(0.5);
    vec2 outside = max(abs(UV - vec2(0.5)) - playable_fraction * 0.5, vec2(0.0));
    float feather = 1.0 - smoothstep(0.0, 1.0, length(outside * 2.0 / max(vec2(0.001), 1.0 - playable_fraction)));
    float visibility = texture(visibility_mask, clamp(mask_uv, vec2(0.0), vec2(1.0))).r;
    vec3 tint = vec3(0.055, 0.078, 0.12);
    ALBEDO = OUTPUT_IS_SRGB ? tint : depot_palette(tint);
    ALPHA = 0.76 * (1.0 - visibility) * feather;
}
