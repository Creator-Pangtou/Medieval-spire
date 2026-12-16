shader_type canvas_item;
render_mode unshaded;

uniform float threshold : hint_range(0.0, 1.0) = 0.0;

// A single page rolls from the lower right towards the spine.
void fragment() {
    float t = threshold;
    float turn = smoothstep(0.0,1.0,t);
    float y = UV.y;
    float edge = 1.34 - 1.91*turn + (0.5-y)*(0.57-0.34*turn) - 0.085*sin(3.14159*y);
    float width = 0.43*sin(3.14159*turn) + 0.012;
    float d = UV.x - edge;
    float u = clamp(d / width,0.0,1.0);
    float angle = asin(2.0*u-1.0)/3.14159+0.5;
    float lit = (0.35+0.65*sin(3.14159*angle)) * (1.0 - 0.68*u);
    vec3 page = mix(vec3(0.065,0.04,0.119),vec3(0.91,0.79,0.64),lit);
    float row = (y+0.07*angle+0.045*sin(angle*3.14159))*39.0;
    float lines = (1.0-smoothstep(0.09,0.19,abs(fract(row)-0.5))) * smoothstep(0.21,0.22,angle)
        * (1.0-smoothstep(0.70,0.73,angle+0.07*sin(floor(row)*3.1)));
    float letter = 0.5+0.5*sin(angle*545.0+floor(row)*19.3+sin(124.0*angle));
    float word = smoothstep(0.08,0.26,fract(13.0*angle+cos(2.17*floor(row))));
    float gap = smoothstep(0.0,0.25,fract(floor(row)/9.0));
    page *= 1.0-0.49*lines*(0.46+0.54*letter)*word*gap;
    page *= 1.0-0.27*(1.0-smoothstep(0.001,0.004,abs(angle-0.144)));
    page *= 1.0-0.36*(1.0-smoothstep(0.002,0.007,abs(angle-0.16)));
    page *= smoothstep(0.0,0.012,d) * (1.0-smoothstep(0.93,1.0,u));
    float shadow = 0.56*smoothstep(-0.09,0.0,d);
    COLOR = vec4(page, mix(shadow,1.0,smoothstep(-0.001,0.001,d))*smoothstep(0.0,0.09,t));
}
