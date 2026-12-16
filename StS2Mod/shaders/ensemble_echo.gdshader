shader_type canvas_item;
render_mode blend_add, unshaded;

// 合奏形态的左右虚影：TEXTURE 是角色立绘的实时拷贝（SubViewport），
// 只取 alpha 做轮廓/侵蚀，再叠扫描线与轻微闪烁；金/绿由 tint 区分。
uniform vec4 tint : source_color = vec4(1.0, 0.85, 0.45, 1.0);
uniform float alpha : hint_range(0.0, 1.0) = 0.42;
uniform float shift = 0.0;
uniform float edge_px = 3.0;

void fragment() {
	vec2 px = TEXTURE_PIXEL_SIZE;
	float a = texture(TEXTURE, UV).a;
	float sum = 0.0;
	float lo = 1.0;
	for (int i = 0; i < 8; i++) {
		float ang = float(i) * 0.7853982;
		vec2 d = vec2(cos(ang), sin(ang)) * px * edge_px;
		float a1 = texture(TEXTURE, UV + d).a;
		float a2 = texture(TEXTURE, UV + d * 0.5).a;
		sum += a1 + a2;
		lo = min(lo, min(a1, a2));
	}
	float shape = clamp(max(a, sum / 16.0 * 1.25), 0.0, 1.0);
	float core = min(a, lo);
	float glow = shape - core * 0.55;
	float fade = 1.0 - smoothstep(0.80, 1.0, UV.y) * 0.75;
	float scan = 0.82 + 0.18 * sin(UV.y * 70.0 - TIME * 4.0 + shift);
	float flick = 0.92 + 0.08 * sin(TIME * 9.0 + shift * 3.0);
	COLOR = vec4(tint.rgb, clamp(glow * fade * scan * flick * alpha, 0.0, 1.0));
}
