shader_type canvas_item;
render_mode blend_add, unshaded;

// 瘟疫形态：复用本体恶魔形态的持久形态特效，把红色火焰/光环整体染成青色。
// 保留原图的亮度与 alpha（用最大通道做亮度），只替换色相；strength=0.92 留一点原色层次。
uniform float strength : hint_range(0.0, 1.0) = 0.92;
const vec3 CYAN = vec3(0.25, 1.0, 1.0);

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec4 src = tex * COLOR;
	float lum = max(src.r, max(src.g, src.b));
	vec3 recol = mix(src.rgb, CYAN * lum, strength);
	COLOR = vec4(recol, src.a);
}
