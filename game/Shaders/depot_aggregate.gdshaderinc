float depot_hash(vec2 cell) {
    vec3 seed = fract(vec3(cell.xyx) * 0.1031);
    seed += dot(seed, seed.yzx + 33.33);
    return fract((seed.x + seed.y) * seed.z);
}

float depot_noise(vec2 point) {
    vec2 cell = floor(point);
    vec2 weight = smoothstep(vec2(0.0), vec2(1.0), fract(point));
    return mix(
        mix(depot_hash(cell), depot_hash(cell + vec2(1.0, 0.0)), weight.x),
        mix(depot_hash(cell + vec2(0.0, 1.0)), depot_hash(cell + vec2(1.0)), weight.x),
        weight.y
    );
}

const vec3 DEPOT_ASPHALT = vec3(0.31, 0.33, 0.32);
const vec3 DEPOT_GRAVEL = vec3(0.41, 0.38, 0.31);
const vec3 DEPOT_CONCRETE = vec3(0.44, 0.43, 0.38);
