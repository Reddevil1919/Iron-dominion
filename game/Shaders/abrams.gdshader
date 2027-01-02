shader_type spatial;
render_mode cull_disabled;

uniform sampler2D armor_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D armor_normal : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D armor_orm : filter_linear_mipmap_anisotropic;
uniform vec4 team_tint : source_color;
uniform float damage_stage = 0.0;
uniform bool belt = false;
uniform bool turret = false;
uniform vec2 travel;
varying vec3 panel;

void vertex() {
    panel = VERTEX;
}

void fragment() {
    vec4 base = texture(armor_albedo, UV);
    vec3 orm = texture(armor_orm, UV).rgb;
    NORMAL_MAP = texture(armor_normal, UV).rgb;
    if (belt) {
        if (base.a < 0.42) discard;
        float phase = panel.x < 0.0 ? travel.x : travel.y;
        float path = panel.y < 0.72 ? panel.z : -panel.z;
        float link = fract(path * 5.0 - phase);
        base.rgb *= mix(0.64, 1.1, smoothstep(0.0, 0.13, min(link, 1.0 - link)));
    } else {
        // Paired recognition stripes on the turret cheeks, in local metres.
        float stripe = abs(abs(panel.z - 0.46) - 0.14);
        float mark = (1.0 - smoothstep(0.052, 0.075, stripe)) * smoothstep(0.97, 1.13, abs(panel.x));
        mark *= smoothstep(0.09, 0.16, panel.y) * (1.0 - smoothstep(0.62, 0.73, panel.y));
        if (turret) base.rgb = mix(base.rgb, team_tint.rgb, mark * 0.86);
        base.rgb *= 1.0 - damage_stage * (0.18 + 0.15 * (1.0 - orm.g));
    }
    ALBEDO = base.rgb;
    AO = orm.r;
    ROUGHNESS = clamp(orm.g, 0.24, 1.0);
    METALLIC = orm.b;
}
