shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// Two heavy, pointed-arch oak leaves meeting at the nave centre.
float ridge(float d, float radius) {
    return 1.0 - smoothstep(radius-0.0015,radius+0.0015,abs(d));
}
void fragment() {
    float t = threshold;
    float x = abs(2.0*UV.x-1.0);
    float y = UV.y;
    float close = smoothstep(0.0,0.84,t);
    float u = x - 1.025*(1.0-close);
    float p = max(u,0.0) / (0.78+0.22*close);
    float a = abs(p-0.50);
    float arch = max(a-0.388, length(vec2(a+0.161,max(0.47-y,0.0)))-0.549);
    float plank = fract(p*7.0);
    vec3 wood = vec3(0.18,0.119,0.091)*(0.72+0.20*plank+0.08*cos(p*89.0));
    wood *= 1.0-0.46*ridge(plank-0.5,0.012);
    wood *= 0.57+0.43*smoothstep(-0.052,-0.021,arch);
    float fluting = ridge(arch,0.022)+ridge(arch+0.047,0.005)+ridge(arch-0.045,0.004);
    float mid = ridge(p-0.028,0.026)+ridge(p-0.07,0.004);
    float rails = ridge(y-0.87,0.024)+ridge(y-0.918,0.005);
    float bevel = ridge(arch+0.016,0.003)+ridge(p-0.009,0.005)+ridge(y-0.851,0.003);
    float inset = abs(a-0.151);
    float lancet = max(inset-0.124,length(vec2(inset+0.074,max(0.497-y,0.0)))-0.198);
    fluting += 0.49*ridge(lancet,0.009)+0.32*ridge(lancet+0.022,0.003);
    fluting += 0.42*ridge(length(vec2(p-0.50,y-0.29))-0.087,0.009);
    vec3 brass = vec3(0.54,0.36,0.16)*(0.67+0.29*cos(4.0*y+2.0*p)+0.68*bevel);
    vec3 door = mix(wood,brass,clamp(mid+fluting+rails,0.0,1.0));
    door += vec3(0.69,0.45,0.19)*exp(-100.0*abs(u))*(1.0-smoothstep(0.77,0.87,t));
    door *= (1.0-smoothstep(0.76,0.995,t))*(1.0-0.53*y);
    COLOR = vec4(door,smoothstep(-0.002,0.001,u));
}
