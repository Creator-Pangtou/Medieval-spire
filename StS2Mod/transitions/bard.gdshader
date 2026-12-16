shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// The velvet becomes opaque just before the wings part.
void fragment() {
    float t = threshold;
    float y = UV.y;
    float x = abs(UV.x * 2.0 - 1.0);
    float pull = smoothstep(0.15, 1.0, t);
    float gather = 1.0 - pow(abs(y - 0.69), 1.48) * 1.67;
    float opening = pull * (0.13 + 0.85 * gather) + 0.10 * pow(pull, 5.0);
    float u = (x - opening) / (1.0 - 0.78 * opening);
    float v = u * 38.0 + 0.8 * sin(9.0*u + 2.0*y) + 0.55 * sin(19.0*u - y)
            + 2.1 * y * pull + 0.18 * sin(UV.x * 5.0) + 0.34*sin(6.2*u+2.0*y) + 0.19*sin(27.0*u+3.0*y);
    float pleat = 0.5 + 0.5 * sin(v + 0.38 * sin(v + 0.8));
    float nap = 0.82 + 0.18 * sin(0.46*v - 2.0*y);
    float light = (0.15 + 0.85 * pleat) * nap * (1.0 - 0.48*y) * (1.0 - 0.43*x);
    vec3 velvet = mix(vec3(0.062,0.012,0.033), vec3(0.69,0.084,0.112), light);
    velvet += vec3(0.13,0.041,0.025) * pow(pleat,10.0) * nap;
    float hem = 1.0 - smoothstep(0.003,0.005,abs(u-0.023));
    hem += 0.6 * (1.0 - smoothstep(0.001,0.0025,abs(u-0.035)));
    velvet = mix(velvet,vec3(0.66,0.39,0.17) * (0.56+light),hem);
    velvet *= smoothstep(-0.001,0.004,u) * (1.0 - smoothstep(0.68,0.99,t));
    COLOR = vec4(velvet, smoothstep(0.0,0.18,t));
}
