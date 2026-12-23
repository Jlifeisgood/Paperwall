shader_type canvas_item;
// Жидкая обложка + неон по краям + виньетка + зерно. Все числа можно крутить в Main.cs / на лету.

uniform sampler2D cover : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D cover_prev : source_color, filter_linear_mipmap, repeat_disable;
uniform float mix_prev = 0.0;      // 1 -> показываем старую обложку, 0 -> новую
uniform bool has_cover = false;
uniform vec3 tint = vec3(0.4, 0.3, 0.5);   // средний цвет обложки
uniform vec3 neon = vec3(0.8, 0.5, 1.0);   // яркий цвет неона
uniform float bass = 0.0;
uniform float beat = 0.0;
uniform float tm = 0.0;
uniform float speed = 1.0;
uniform float blur_lod = 4.2;
uniform float neon_width = 0.075;
uniform float grain_amt = 0.022;
uniform float poster_tone = 0.0;
uniform float cover_sat = 0.5;   // насыщенность обложки: у чёрно-белых обложек цвет не выдумываем
uniform float drop = 0.0;        // дроп: вспышка, кольцо и лучи
uniform float wake = 1.0;         // start: the picture opens from the player button, 0 -> 1
uniform sampler2D under : filter_linear, repeat_disable, hint_default_black;   // the ordinary Windows wallpaper: the picture opens from it and closes back into it
uniform float wave = 0.0;         // a ring that runs from a pressed button, 0 -> 1 (0 = none)
uniform vec2 wave_at = vec2(0.5, 0.87);
uniform float calm = 0.0;         // pause: quieter and greyer
uniform float taskbar = 0.043;      // доля высоты, которую занимает панель задач

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

vec3 layer(sampler2D t, vec2 uv, float asp, float k, float rot_speed, float scale, vec2 off) {
	vec2 p = uv - 0.5; p.x *= asp;
	float a = tm * rot_speed * speed + k * 2.1;
	float c = cos(a), s = sin(a);
	p = vec2(c * p.x - s * p.y, s * p.x + c * p.y) / scale + off + 0.5;
	p = 1.0 - abs(1.0 - mod(p, 2.0));   // mirrored tiling: no hard seams where the cover repeats
	return textureLod(t, p, blur_lod).rgb;
}

vec3 liquid(sampler2D t, vec2 uv, float asp) {
	vec3 a = layer(t, uv, asp, 0.0, 0.035, 0.9, vec2(0.05 * sin(tm * 0.11), 0.04 * cos(tm * 0.09)));
	vec3 b = layer(t, uv, asp, 1.0, -0.05, 1.25, vec2(0.08 * cos(tm * 0.07), -0.06 * sin(tm * 0.1)));
	vec3 c = layer(t, uv, asp, 2.0, 0.028, 1.6, vec2(-0.05 * sin(tm * 0.13), 0.07 * cos(tm * 0.06)));
	return (a * 0.45 + b * 0.35 + c * 0.35);
}

// a hash without sin(): the sin one gave different values for the same cell corner after compiler optimisations, visible as rectangles
float cell(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vnoise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(cell(i), cell(i + vec2(1, 0)), f.x), mix(cell(i + vec2(0, 1)), cell(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 4; i++) { v += a * vnoise(p); p *= 2.0; a *= 0.5; } return v; }

void fragment() {
	vec2 uv = (UV - 0.5) * (1.0 - 0.05 * drop) + 0.5;
	float asp = 1.7778;
	vec2 raw = uv;
	float ring_w = 0.0;
	if (wave > 0.0) {   // the ring also bends the picture under it, like a wave on water
		vec2 q = (UV - wave_at) * vec2(asp, 1.0); float r = length(q);
		ring_w = exp(-pow((r - wave * 1.5) * mix(11.0, 5.0, wave), 2.0)) * pow(1.0 - wave, 1.6);
		uv += q / max(r, 0.001) * vec2(1.0 / asp, 1.0) * ring_w * 0.035;
	}
	// slow folds, like paint in water
	uv += 0.030 * vec2(sin(uv.y * 5.3 + tm * 0.21), cos(uv.x * 4.7 - tm * 0.17)) + 0.016 * vec2(sin(uv.y * 11.0 - tm * 0.31 + uv.x * 3.0), cos(uv.x * 9.0 + tm * 0.27));
	vec3 base = vec3(tint.r * 0.25, tint.g * 0.2, tint.b * 0.3 + 0.04 * smoothstep(0.06, 0.3, cover_sat));
	// цветные пятна
	for (int i = 0; i < 3; i++) {
		float fi = float(i);
		vec2 c = vec2(0.5 + sin(tm * 0.12 * speed + fi * 2.1) * 0.36, 0.5 + cos(tm * 0.1 * speed + fi * 1.7) * 0.37);
		vec2 d = (uv - c) * vec2(asp, 1.0);
		float g = exp(-dot(d, d) * 2.2);
		float m = fi == 0.0 ? 1.0 : (fi == 1.0 ? 0.6 : 1.25);
		base += vec3(tint.r * m, tint.g * (2.0 - m), tint.b * m) * g * 0.18;
	}
	vec3 col = base;
	if (has_cover) {
		vec3 cur = liquid(cover, uv, asp);
		vec3 prv = liquid(cover_prev, uv, asp);
		// смена обложки «дымом»: старая растворяется по шуму
		float smk = smoothstep(fbm(uv * vec2(asp, 1.0) * 3.0 + tm * 0.15) - 0.15, fbm(uv * vec2(asp, 1.0) * 3.0 + tm * 0.15) + 0.15, mix_prev * 1.3 - 0.15);
		vec3 L = mix(cur, prv, smk);
		L += tint * 0.18 * smk * (1.0 - smk) * 4.0;
		col = mix(base * 0.4, L, 0.9) * (0.8 + 0.25 * bass);
		// насыщенность
		float g = dot(col, vec3(0.299, 0.587, 0.114));
		col = mix(vec3(g), col, mix(1.0, 1.7, smoothstep(0.06, 0.3, cover_sat)));
		// a light cover gives a deep picture, not a pale one: the words are white. The average goes down, the contrast up, the hue stays
		const vec3 W = vec3(0.299, 0.587, 0.114);
		float avg = max(mix(dot(textureLod(cover, vec2(0.5), 9.0).rgb, W), dot(textureLod(cover_prev, vec2(0.5), 9.0).rgb, W), mix_prev), 0.02);
		float light = smoothstep(0.26, 0.62, avg), l = max(dot(max(col, 0.0), W), 0.002), l2 = min(avg, 0.36) * pow(l / avg, mix(1.0, 1.7, light));
		l2 = mix(l * mix(1.0, clamp(0.17 / avg, 1.0, 1.9), smoothstep(0.06, 0.3, cover_sat)), l2, smoothstep(0.30, 0.38, avg)); l2 = l2 < 0.34 ? l2 : 0.34 + 0.16 * (1.0 - exp(-(l2 - 0.34) / 0.16));
		col = max(mix(vec3(l2), max(col, 0.0) * l2 / l, 1.0 + 1.5 * light * smoothstep(0.06, 0.3, cover_sat)), 0.0);
		float top = max(col.r, max(col.g, col.b)); if (top > 0.52) { float t2 = 0.52 + 0.16 * (1.0 - exp(-(top - 0.52) / 0.16)); col = mix(col * t2 / top, vec3(l2) + (col - vec3(l2)) * clamp((t2 - l2) / max(top - l2, 0.01), 0.0, 1.0), 0.5); }   // pure red or blue does not burn
	}
	uv = raw;
	// светящиеся точки, поднимаются вверх, ярче на басу
	for (int i = 0; i < 6; i++) {
		float fi = float(i);
		float y = fract(1.0 - tm * (0.01 + 0.004 * fi) * speed + fi * 0.37);
		float x = fract(fi * 0.317 + sin(tm * 0.3 + fi) * 0.02);
		vec2 d = (uv - vec2(x, y)) * vec2(asp, 1.0);
		float r = 0.12 + 0.05 * fi * 0.2;
		col += tint * exp(-dot(d, d) / (r * r)) * (0.05 + bass * 0.1);
	}
	if (poster_tone > 0.01) {   // единая тёплая гамма под текст
		float lum = dot(col, vec3(0.299, 0.587, 0.114));
		vec3 warm = mix(vec3(0.82), mix(neon, vec3(0.94, 0.84, 0.67), 0.45), smoothstep(0.06, 0.3, cover_sat));
		col = mix(col, vec3(lum) * warm * 1.05, 0.70 * poster_tone);
	}
	// чёрно-белые обложки (как у EsDeeKid): тёмная, почти чёрная тема
	col *= mix(0.5, 1.0, smoothstep(0.06, 0.3, cover_sat));
	// виньетка
	float v = smoothstep(0.2, 0.9, length((uv - 0.5) * vec2(asp * 0.8, 1.0)));
	col *= mix(0.80, 0.34, v);
	// низ экрана (панель задач) спокойнее
	col *= 1.0 - 0.5 * smoothstep(0.78, 1.0, uv.y) * clamp(taskbar / 0.043, 0.0, 1.0);

	// light along the edges: soft aurora instead of a solid frame, stronger at the bottom, breathing with the bass
	float bottom = 1.0 - taskbar;
	float k = clamp(0.20 + bass * 0.55 + beat * 0.22, 0.0, 1.0);
	vec2 half_box = vec2(asp, bottom) * 0.5;
	vec2 qb = abs(vec2(uv.x * asp, uv.y) - half_box) - half_box + 0.10;
	float dist = -(length(max(qb, 0.0)) + min(max(qb.x, qb.y), 0.0) - 0.10);      // distance to a rounded border, > 0 inside
	float n = vnoise(vec2(uv.x * asp * 1.6 + tm * 0.10, uv.y * 1.6 - tm * 0.07)) * 0.65 + vnoise(vec2(uv.x * asp * 3.4 - tm * 0.16, uv.y * 3.4)) * 0.35;
	float w = neon_width * (0.7 + 2.4 * n * n) * (1.0 + 0.8 * smoothstep(0.55, 1.0, uv.y));
	float e = clamp(1.0 - max(dist, 0.0) / w, 0.0, 1.0);
	float glow = e * e * (0.25 + 0.95 * n) * k;
	if (uv.y > bottom) glow = 0.0;
	vec3 nn = max(mix(vec3(dot(neon, vec3(0.299, 0.587, 0.114))), neon, 1.0 + 0.8 * smoothstep(0.06, 0.3, cover_sat)), 0.0);
	col += mix(nn, nn.brg, 0.22 * smoothstep(0.06, 0.3, cover_sat) * n) * glow * 0.9;

	if (drop > 0.001) {
		vec2 q = (UV - 0.5) * vec2(asp, 1.0); float ang = atan(q.y, q.x), rad = length(q);
		float rays = pow(abs(sin(ang * 9.0 + tm * 2.0)), 14.0) * smoothstep(0.05, 0.6, rad) * drop;
		float ring = exp(-pow(rad - (1.0 - drop) * 1.1, 2.0) * 60.0) * drop;
		col += neon * (rays * 0.55 + ring * 0.9) + vec3(drop * drop * 0.22);
	}
	if (calm > 0.001) { float g = dot(col, vec3(0.299, 0.587, 0.114)); col = mix(col, vec3(g), 0.45 * calm) * (1.0 - 0.28 * calm); }
	col += neon * ring_w * 0.30;
	if (wake < 1.0) {
		vec2 q = (UV - vec2(0.5, 0.87)) * vec2(asp, 1.0); float r = length(q); r += (vnoise(q * 3.0 + tm * 0.5) - 0.5) * 0.24 * smoothstep(0.05, 0.75, r); float front = wake * 1.75 - 0.05;
		col = mix(texture(under, UV).rgb, col, smoothstep(front, front - 0.28, r)); col += mix(neon * neon, vec3(1.0), 0.12) * exp(-pow((r - front + 0.12) * 9.0, 2.0)) * 1.1 * (1.0 - wake);
	}
	// зерно
	col += (hash(uv * vec2(1920.0, 1080.0) + fract(tm) * 100.0) - 0.5) * grain_amt;
	COLOR = vec4(col, 1.0);
}







