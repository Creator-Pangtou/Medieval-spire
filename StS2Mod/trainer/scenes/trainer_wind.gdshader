shader_type canvas_item;
render_mode unshaded;

// The composition and pivots are in the source illustration's pixel coordinates.
uniform float preview_seconds = -1.0;
const vec2 SIZE = vec2(1672.0, 941.0);
varying vec4 tint;
varying float phase;
varying vec4 stride;
varying vec4 gust;

void vertex() {
    tint = COLOR;
    float seconds = preview_seconds < 0.0 ? TIME : preview_seconds;
    phase = TAU * mod(seconds, 10.0) / 10.0;
    stride = sin(phase * vec4(3.0, 4.0, 3.0, 5.0) + vec4(0.0, 1.5, 2.1, 2.8));
    gust = cos(phase * vec4(1.0, 2.0, 3.0, 4.0));
}

float area(vec2 p, vec2 center, vec2 size, float soft) {
    vec2 d = (p - center) / size;
    return 1.0 - smoothstep(soft, 1.0, dot(d,d));
}

float band(float x, float a, float b, float fade) {
    return smoothstep(a-fade,a,x)*(1.0-smoothstep(b,b+fade,x));
}

vec2 noise2(vec2 cell) {
    vec3 h = fract(cell.xyx*vec3(.1031,.1030,.0973));
    h += dot(h,h.yzx+33.33);
    return fract((h.xx+h.yz)*h.zy);
}

// Two depths of windblown cinders. The travel is an integer number of cells per loop.
float sparks(vec2 p, float cycle, float speed, float width) {
    vec2 w = vec2(dot(p,vec2(.84,-.543)),dot(p,vec2(.543,.84))) / width;
    w.x -= cycle * speed;
    vec2 cell = floor(w);
    vec2 seed = noise2(vec2(mod(cell.x,speed),cell.y));
    vec2 d = (fract(w)-.16-.68*seed)*width;
    d.y += sin(seed.x*32.0 + cycle*TAU*3.0)*6.0;
    float flash = .5+.5*sin(cycle*TAU*4.0+seed.y*51.0);
    d.x /= 1.7+seed.y*3.8;
    float r2 = dot(d,d);
    return flash*(1.0-smoothstep(0.0,4.5,r2)+.23*(1.0-smoothstep(0.0,38.0,r2)));
}

float gleam(vec2 p, vec2 eye, float pulse) {
    vec2 v = p-eye;
    v.y += v.x*.44;
    vec2 core = v/vec2(6.2,2.7);
    vec2 ray = v/vec2(36.0,1.2);
    return pulse*(exp(-dot(core,core))+.42*exp(-dot(ray,ray))+.23*exp(-dot(v,v)/155.0));
}

void fragment() {
    vec2 screen = UV*SIZE;
    float t = phase;
    float cycle = t/TAU;
    // Gentle tracking motion with overscan, preserving the UI's original cover crop.
    vec2 p = (screen-SIZE*.5)*(.976+.006*gust.x)+SIZE*.5+vec2(7.0*sin(t),3.0*gust.y);
    vec2 q = p;
    float x = p.x;
    float y = p.y;

    // Eagle glides independently. The rising wing leads its long primary feathers.
    float eagle = area(p,vec2(700.,171.),vec2(226.,160.),.42);
    float wing = band(y+.245*(x-810.),-80.,180.,53.)*band(x,793.,1300.,140.);
    float lift = smoothstep(730.,1280.,x);
    q += max(eagle,wing)*vec2(6.0*gust.z,8.0*stride.x+lift*19.0*sin(t*3.0-.005*(x-730.)));
    q.y += area(p,vec2(642.,266.),vec2(119.,71.),.25)*4.0*stride.z;

    // Bear shoulder, reaching paw and jaw have different pivots.
    float bear = area(p,vec2(759.,381.),vec2(244.,156.),.38);
    q += bear*vec2(4.0*gust.y,5.5*stride.z);
    q += area(p,vec2(485.,563.),vec2(232.,143.),.36)*vec2(10.0*stride.z,-5.0*gust.z);
    q.y += area(p,vec2(683.,452.),vec2(80.,51.),.2)*3.6*stride.y;
    float ties = band(y+.42*(x-955.),211.,260.,30.)*band(x,963.,1115.,55.);
    q.y += ties*10.0*sin(6.0*t-x*.021);

    // Helmet and hand follow the chest. The loose whistle counter-swings.
    float helm = area(p,vec2(1035.,402.),vec2(249.,244.),.42);
    q += helm*vec2(3.6*gust.z,5.3*stride.x);
    q += area(p,vec2(581.,689.),vec2(311.,122.),.21)*vec2(6.0*stride.x,-3.0*gust.z);
    q.x += area(p,vec2(1107.,610.),vec2(64.,55.),.12)*6.0*stride.y;

    // Stream the cloak away from the shoulder, with a separate whip arc and tassel.
    float cloth = smoothstep(1190.,1630.,x)*band(y,45.,416.,88.);
    q.y += cloth*9.0*sin(t*4.0-x*.015-y*.006);
    q += area(p,vec2(1440.,134.),vec2(260.,154.),.46)*vec2(3.0*gust.z,5.0*stride.x);
    q.y += area(p,vec2(1567.,250.),vec2(98.,73.),.2)*9.0*sin(t*6.0+x*.021);
    q.y += area(p,vec2(1455.,483.),vec2(119.,98.),.2)*10.0*sin(5.0*t-x*.023);

    // Foreground wolf runs against the bear's stride. Wind travels down the long fur.
    float wolf = area(p,vec2(810.,815.),vec2(369.,197.),.36);
    q += wolf*vec2(7.5*stride.y,7.0*gust.w);
    q.y += band(y,649.,798.,73.)*smoothstep(967.,1510.,x)*13.0*sin(t*4.0-x*.013);
    q.x += area(p,vec2(890.,867.),vec2(51.,53.),.25)*3.5*stride.w;

    vec3 art = texture(TEXTURE,clamp(q/SIZE,vec2(.001),vec2(.999))).rgb;
    float sun = sin(.0052*(p.x+p.y*.71)-2.0*t);
    float light = smoothstep(.62,1.0,sun);
    float focus = smoothstep(210.,680.,x);
    art *= 1.0 + focus*(.13*light+.035*gust.y);
    float pulse = pow(.5+.5*cos(2.0*t),8.0);
    float eyes = gleam(q,vec2(1001.,475.),.27+.68*pulse)
        + gleam(q,vec2(701.,781.),.23+.78*pow(.5+.5*cos(2.0*t-.75),10.0))
        + gleam(q,vec2(700.,333.),.18+.67*pow(.5+.5*cos(2.0*t-1.3),9.0))
        + gleam(q,vec2(649.,189.),.16+.61*pow(.5+.5*cos(2.0*t-1.9),9.0));
    art += vec3(1.0,.56,.13)*eyes;
    float motes = .48*sparks(screen,cycle,8.,131.) + .86*sparks(screen+27.,cycle,13.,242.);
    float edge = smoothstep(0.,.26,UV.y)*(1.-smoothstep(.80,1.,UV.y));
    art += vec3(1.,.54,.19)*motes*(.15+.85*focus)*edge;
    COLOR = vec4(art,1.)*tint;
}
