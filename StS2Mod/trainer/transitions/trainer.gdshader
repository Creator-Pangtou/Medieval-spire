shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// Fixed along the stroke so the torn edges stay still as the claws pass.
float grain(float x) {
    float i = floor(x);
    float f = fract(x);
    vec2 h = fract(sin(vec2(i, i + 1.0)) * 4375.53);
    return mix(h.x, h.y, f * f * (3.0 - 2.0 * f)) - 0.5;
}

void fragment() {
    float t = clamp(threshold, 0.0, 1.0);
    float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
    vec2 p = (UV - 0.5) * vec2(aspect, 1.0);
    vec2 axis = normalize(vec2(-0.73, 1.0));
    float along = dot(p, axis);
    float across = dot(p, vec2(axis.y, -axis.x));
    float aa = max(SCREEN_PIXEL_SIZE.y, fwidth(across));
    float tear = 2.0;
    float spark = 0.0;
    for (int i = -1; i <= 1; i++) {
        float k = float(i);
        float length_scale = 1.15 - 0.16 * abs(k);
        float s = (along + 0.05 * k) / length_scale + 0.5;
        float phase = clamp((t - 0.034 * (k + 1.0)) / 0.41, 0.0, 1.0);
        float tip = phase * (1.62 - 0.62 * phase);
        float curve = 0.17 * k * (1.0 + 0.28 * along) + 0.34 * along * along - 0.042;
        float seed = along + 3.7 * k;
        float fibers = 0.011 * grain(seed * 49.0) + 0.005 * grain(seed * 191.0);
        float width = max(0.0, 4.0 * s * (1.0 - s)) * (0.046 - 0.009 * abs(k) + fibers);
        float offset = across - curve + fibers * 0.55;
        float cut = abs(offset) - width * smoothstep(0.0, 0.14, tip - s);
        tear = min(tear, max(cut, max(-s, s - tip)));
        spark = max(spark, (1.0 - smoothstep(0.0, 0.095, length(vec2(offset, s - tip))))
            * (1.0 - smoothstep(0.76, 1.0, phase)) * smoothstep(0.0, 0.08, phase));
    }
    // Let all three silhouettes read before the gaps open into black.
    float spread = smoothstep(0.52, 1.0, t);
    float d = tear - spread * spread * (aspect + 1.0);
    float rim = 1.0 - smoothstep(0.001, 0.006 + aa, abs(d));
    float halo = 1.0 - smoothstep(0.0, 0.023, abs(d));
    float light = 1.0 - smoothstep(0.40, 0.78, t);
    vec3 fire = vec3(0.76, 0.24, 0.045) * halo + vec3(0.69, 0.58, 0.31) * rim;
    vec3 rgb = fire * light + vec3(1.0, 0.80, 0.48) * spark;
    float alpha = max(1.0 - smoothstep(-aa, aa, d), max(halo * light, spark));
    float shade = 0.36 * smoothstep(0.0, 0.4, t) + 0.64 * smoothstep(0.56, 0.90, t);
    COLOR = vec4(rgb, mix(shade, 1.0, alpha) * smoothstep(0.0, 0.04, t));
}
