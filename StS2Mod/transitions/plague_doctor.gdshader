shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// Rolling layers of vapour rise from below the viewport.
float mist(vec2 p) {
    vec2 k = floor(p);
    vec2 f = fract(p);
    f = f*f*(3.0-2.0*f);
    vec4 n = dot(k,vec2(1.0,57.0))+vec4(0.0,1.0,57.0,58.0);
    vec4 h = fract(sin(n)*15837.173);
    return mix(mix(h.x,h.y,f.x),mix(h.z,h.w,f.x),f.y);
}
void fragment() {
    float t = threshold;
    vec2 p = vec2(UV.x*5.8, UV.y*3.6 + 5.2*t);
    float wind = mist(p*0.83-vec2(1.3*t,0.0));
    vec2 q = p+vec2(1.35*wind,0.86*sin(2.7*wind+p.x));
    float cloud = 0.59*mist(q) + 0.29*mist(2.23*q-vec2(0.0,t)) + 0.12*mist(4.71*q);
    float d = UV.y + 1.86*t - 1.41 + 0.58*(cloud-0.5) + 0.16*(wind-0.5);
    float lip = 0.33 + 0.67*(1.0-smoothstep(0.0,0.073,abs(d-0.006)));
    float layers = 0.16*floor(5.0*smoothstep(-0.025,0.38,d))+0.20*smoothstep(0.0,0.46,d);
    vec3 smoke = mix(vec3(0.049,0.097,0.087),vec3(0.51,0.69,0.241),cloud*lip);
    COLOR = vec4(smoke*(1.0-layers)*(1.0-smoothstep(0.78,0.99,t)),
        mix(smoothstep(-0.085,0.062,d),1.0,smoothstep(0.85,0.99,t))*smoothstep(0.0,0.10,t));
}
