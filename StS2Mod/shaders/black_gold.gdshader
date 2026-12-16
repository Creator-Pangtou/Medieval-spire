shader_type canvas_item;

// 【测试功能】把本体的顶栏牌组图标刷成"黑金"配色（白底 → 黑、红色花纹 → 金）。
//
// 为什么不复用本体的 hsv.gdshader：它只做**全局**色相旋转 + 色度缩放 + 明度缩放 ——
// 白色没有色度（旋转/加饱和都动不了），明度又是乘同一个系数，没法"白变黑的同时红变金"
// （黑要 ×0、金要 ×1 以上，互相矛盾）。所以这里直接按**红度**分流做两色映射。
//
// ⚠️ 三个 uniform 的名字**必须**跟本体那个着色器一致：`NTopBarButton` 的按下/悬停动效
// 就是拿 `_icon.Material` 往 `v` 上写值的（按下压到 0.4、悬停提到 1.1）——
// 我们换了自己的材质，就得自己把这个 `v` 用起来，否则动效会失效。
uniform float h: hint_range(0,1) = 1;   // 保留（本着色器不用，但保持与本体同名，便于将来对照）
uniform float s: hint_range(0,5) = 1;   // 同上
uniform float v = 1;                    // 明度倍率：动效写的就是它

// 配色（改这两个常量就能微调）
const vec3 BLACK = vec3(0.07, 0.07, 0.085);   // 原图白色部分 → 近黑（留一点蓝味，免得死黑一块）
const vec3 GOLD  = vec3(0.945, 0.733, 0.376); // 原图红色花纹 → 金（#f1bb60，与头顶预谋槽同一支金）
const float SHADE = 0.45;                     // 最暗处保留的亮度比例（保住立体感，别糊成一片）

void fragment() {
    vec4 tex = texture(TEXTURE, UV);

    //本体 hsv.gdshader 的老套路：COLOR 进来时已经是"顶点色 × 贴图"，
    //除以贴图就还原出顶点色（= 节点的 modulate），最后再乘回去 —— 这样别处对图标的着色不会被吃掉。
    vec4 modular = COLOR / tex;

    //按"红度"分流：白色 R≈G≈B → 0（走底色）；红色 R≫G,B → 1（走花纹）。中间值线性过渡，抗锯齿边不硬。
    float redness = clamp((tex.r - max(tex.g, tex.b)) * 4.0, 0.0, 1.0);

    //亮度照搬原图（RGB→Y），用来做明暗：形状、立体感都靠它。
    float luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));

    vec3 rgb = mix(BLACK, GOLD, redness) * (SHADE + (1.0 - SHADE) * luma) * v;

    COLOR = vec4(rgb, tex.a) * modular;
}
