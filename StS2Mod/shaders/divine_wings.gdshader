shader_type canvas_item;
render_mode blend_mix, unshaded;

// 天神形态金翼：lit=1 金色，lit=0 暗淡。
// 在原图基础上做三件事，减弱“扁平矢量卡通感”：
//   1. 把黑色描边重映射成深金/琥珀色；
//   2. 加纵向渐变 + 轻微噪点颗粒 + 翼缘柔光；
//   3. 金色状态叠一层很淡的流光。
uniform float lit : hint_range(0.0, 1.0) = 1.0;
uniform vec3 gold : source_color = vec3(1.0, 0.84, 0.42);
uniform vec3 deep_gold : source_color = vec3(0.46, 0.27, 0.08);
uniform vec3 dim : source_color = vec3(0.40, 0.32, 0.17);

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash(i);
	float b = hash(i + vec2(1.0, 0.0));
	float c = hash(i + vec2(0.0, 1.0));
	float d = hash(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void fragment() {
	vec2 uv = UV;
	vec2 px = TEXTURE_PIXEL_SIZE;
	vec4 tex = texture(TEXTURE, uv) * COLOR;
	float a = tex.a;
	float lum = max(tex.r, max(tex.g, tex.b));

	// 黑色描边 → 深金，亮面 → 浅金；保留一点原图的琥珀色。
	vec3 base = mix(deep_gold, gold, smoothstep(0.12, 0.85, lum));
	base = mix(base, tex.rgb, 0.62);

	// 翼尖亮、翼根深的纵向渐变。
	base *= mix(0.82, 1.12, smoothstep(0.10, 0.92, uv.y));

	// 轻微颗粒，去掉大面积纯色感。
	float grain = noise(uv * vec2(34.0, 22.0)) - 0.5;
	base += grain * 0.02;

	// 翼缘采样：形状外缘的一圈柔光，让边缘不那么硬。
	float edge = 0.0;
	for (int i = 0; i < 8; i++) {
		float ang = float(i) * 0.7853982;
		vec2 d = vec2(cos(ang), sin(ang)) * px * 5.0;
		edge = max(edge, texture(TEXTURE, uv + d).a);
	}
	float glow = smoothstep(0.0, 0.6, edge) * (1.0 - a);

	// 暗淡：去饱和、压暗；金色：原色 + 柔光。
	vec3 dimmed = mix(base, dim * max(lum, 0.35), 0.62);
	vec3 col = mix(dimmed, base, lit);
	float alpha = max(a, glow * 0.5) * mix(0.42, 1.0, lit);

	// 金色状态下的轻微流光。
	float shimmer = 0.5 + 0.5 * sin(uv.y * 20.0 - TIME * 1.8);
	col += gold * shimmer * 0.035 * lit;

	COLOR = vec4(col, alpha);
}
