shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// The thief turns away. The ragged hem trails the shoulder.
void fragment() {
    float t = threshold;
    float y = UV.y;
    float sweep = -0.11 + 1.88*(t*t*(2.0-t));
    float u = sweep-UV.x - 0.54*y + 0.105*sin(5.2*y-3.5*t);
    float v = 3.8*y - 1.40*u + 0.31*sin(5.0*y-3.0*t) + 0.23*sin(7.0*u+1.7*t) + 0.08*sin(14.0*y+2.0*u);
    float pleat = fract(v);
    float split = min(pleat*2.1,(1.0-pleat)*0.89);
    float rag = 0.018+0.048*(0.5+0.5*sin(floor(v)*3.76));
    float d = u + rag*(2.4*split-0.9);
    float facet = max(0.0,1.0-abs(pleat-0.28)*1.45);
    float sheen = (0.31 + 0.69*facet*facet) * (0.68+0.32*cos(7.3*u-3.0*y));
    vec3 cloth = mix(vec3(0.043,0.039,0.067),vec3(0.214,0.20,0.249),sheen);
    cloth += vec3(0.29,0.23,0.14)*(1.0-smoothstep(0.001,0.007,abs(d)));
    cloth *= 1.0-smoothstep(0.03,0.66,d);
    COLOR = vec4(cloth*(1.0-smoothstep(0.81,0.99,t)),smoothstep(-0.002,0.001,d));
}
