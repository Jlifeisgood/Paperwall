shader_type canvas_item;
// Жидкая обложка + неон по краям + виньетка + зерно. Все числа можно крутить в Main.cs / на лету.

uniform sampler2D cover : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D cover_prev : source_color, filter_linear_mipmap, repeat_enable;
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
uniform float grain_amt = 0.045;
uniform float poster_tone = 0.0;
uniform float cover_sat = 0.5;   // насыщенность обложки: у чёрно-белых обложек цвет не выдумываем
uniform float drop = 0.0;        // дроп: вспышка, кольцо и лучи
uniform float taskbar = 0.043;      // доля высоты, которую занимает панель задач

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

vec3 layer(sampler2D t, vec2 uv, float asp, float k, float rot_speed, float scale, vec2 off) {
	vec2 p = uv - 0.5; p.x *= asp;
	float a = tm * rot_speed * speed + k * 2.1;
	float c = cos(a), s = sin(a);
	p = vec2(c * p.x - s * p.y, s * p.x + c * p.y) / scale + off + 0.5;
	return textureLod(t, p, blur_lod).rgb;
}

vec3 liquid(sampler2D t, vec2 uv, float asp) {
	vec3 a = layer(t, uv, asp, 0.0, 0.035, 0.9, vec2(0.05 * sin(tm * 0.11), 0.04 * cos(tm * 0.09)));
	vec3 b = layer(t, uv, asp, 1.0, -0.05, 1.25, vec2(0.08 * cos(tm * 0.07), -0.06 * sin(tm * 0.1)));
	vec3 c = layer(t, uv, asp, 2.0, 0.028, 1.6, vec2(-0.05 * sin(tm * 0.13), 0.07 * cos(tm * 0.06)));
	return (a * 0.45 + b * 0.35 + c * 0.35);
}

float vnoise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 4; i++) { v += a * vnoise(p); p *= 2.0; a *= 0.5; } return v; }

void fragment() {
	vec2 uv = (UV - 0.5) * (1.0 - 0.05 * drop) + 0.5;
	float asp = 1.7778;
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
	}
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
		col = mix(col, vec3(lum) * warm * 1.7, 0.75 * poster_tone);
	}
	// чёрно-белые обложки (как у EsDeeKid): тёмная, почти чёрная тема
	col *= mix(0.5, 1.0, smoothstep(0.06, 0.3, cover_sat));
	// виньетка
	float v = smoothstep(0.2, 0.9, length((uv - 0.5) * vec2(asp * 0.8, 1.0)));
	col *= mix(0.7, 0.3, v);
	// низ экрана (панель задач) спокойнее
	col *= 1.0 - 0.5 * smoothstep(0.78, 1.0, uv.y) * clamp(taskbar / 0.043, 0.0, 1.0);

	// неон по краям (рамка над панелью задач)
	float bottom = 1.0 - taskbar;
	float k = clamp(0.32 + bass * 0.55 + beat * 0.25, 0.0, 1.0);
	float dx = min(uv.x, 1.0 - uv.x) * asp;       // расстояние до левого/правого края в единицах высоты
	float dy = min(uv.y, bottom - uv.y);
	float d = min(dx, dy);
	float w = neon_width;
	float e = clamp(1.0 - d / w, 0.0, 1.0);
	float glow = (0.75 * e * e + 0.18 * e) * k;
	if (uv.y > bottom) glow = 0.0;
	// два блика бегут по рамке
	float per = 2.0 * (asp + bottom);
	for (int i = 0; i < 2; i++) {
		float p = fract(tm * 0.00004 * 1000.0 * speed + float(i) * 0.5) * per;
		vec2 sp;
		if (p < asp) sp = vec2(p, 0.0);
		else if (p < asp + bottom) sp = vec2(asp, p - asp);
		else if (p < 2.0 * asp + bottom) sp = vec2(asp - (p - asp - bottom), bottom);
		else sp = vec2(0.0, bottom - (p - 2.0 * asp - bottom));
		vec2 q = vec2(uv.x * asp, uv.y) - sp;
		float sz = 0.45 + bass * 0.25;
		glow += exp(-dot(q, q) / (sz * sz * 0.08)) * (0.35 + k * 0.4) * 0.5;
	}
	col += neon * glow * 0.85;

	if (drop > 0.001) {
		vec2 q = (UV - 0.5) * vec2(asp, 1.0); float ang = atan(q.y, q.x), rad = length(q);
		float rays = pow(abs(sin(ang * 9.0 + tm * 2.0)), 14.0) * smoothstep(0.05, 0.6, rad) * drop;
		float ring = exp(-pow(rad - (1.0 - drop) * 1.1, 2.0) * 60.0) * drop;
		col += neon * (rays * 0.55 + ring * 0.9) + vec3(drop * drop * 0.22);
	}
	// зерно
	col += (hash(uv * vec2(1920.0, 1080.0) + fract(tm) * 100.0) - 0.5) * grain_amt;
	COLOR = vec4(col, 1.0);
}







