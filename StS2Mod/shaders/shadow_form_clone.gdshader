shader_type canvas_item;
render_mode blend_mix, unshaded;

// 暗影形态：角色立绘的实时拷贝 → 更大的“上半身黑影” + 一圈白色描边。
//
// 拷贝画面以**脚底**为锚（400×435 世界像素，脚底在 UV y≈0.88），
// body_cut 以下快速淡出，只留头/肩/胸，腿和脚完全去掉。
// 描边用邻域 alpha 膨胀减自身，只在轮廓外侧画一条白线。
uniform float pulse : hint_range(0.0, 1.0) = 0.0;
uniform vec3 shadow_color : source_color = vec3(0.006, 0.003, 0.012);
uniform vec3 stroke_color : source_color = vec3(0.90, 0.95, 1.0);
uniform float body_cut = 0.615;

void fragment() {
	vec2 uv = UV;
	vec2 px = TEXTURE_PIXEL_SIZE;
	vec4 tex = texture(TEXTURE, uv) * COLOR;
	float fade = COLOR.a;
	float a = tex.a;

	// 只保留上半身：腰带（UV≈0.615）以下快速淡出，腿和脚完全去掉。
	float body = 1.0 - smoothstep(body_cut, body_cut + 0.07, uv.y);

	// 白色描边：8 向膨胀取邻域 alpha，再乘 (1 - 自身 alpha)，
	// 只留在黑影外缘；自身 alpha 高的像素保持纯黑。
	float edge = 0.0;
	for (int i = 0; i < 8; i++) {
		float ang = float(i) * 0.7853982;
		vec2 d = vec2(cos(ang), sin(ang)) * px * 1.6;
		edge = max(edge, texture(TEXTURE, uv + d).a);
	}
	float stroke = smoothstep(0.10, 0.65, edge) * (1.0 - smoothstep(0.25, 0.80, a));

	// 预谋溢出时描边整体亮一下。
	vec3 col = shadow_color + stroke_color * stroke * (0.80 + 0.55 * pulse);
	float alpha = body * max(a * 0.86, stroke * 0.95 * fade);
	COLOR = vec4(col, clamp(alpha, 0.0, 1.0));
}
