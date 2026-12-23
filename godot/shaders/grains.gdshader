shader_type canvas_item;
render_mode blend_premul_alpha;
// The cover made of grains: colour from the picture, brightness is depth, sound moves the relief. One quad per grain, everything is computed here.

uniform sampler2D cover : source_color, filter_linear_mipmap, repeat_disable, hint_default_black;
uniform sampler2D cover_prev : source_color, filter_linear_mipmap, repeat_disable, hint_default_black;
uniform vec2 screen = vec2(1920.0, 1080.0);
uniform vec2 centre = vec2(0.5, 0.36);   // parts of the screen
uniform float side = 0.60;               // side of the picture, parts of the height
uniform float t = 0.0;
uniform float morph = 1.0;               // 0 -> 1: the old cover flies apart and gathers as the new one
uniform vec4 low = vec4(0.0);            // eight bands of the spectrum, from the bass in the middle to the highs at the edge
uniform vec4 high = vec4(0.0);
uniform float drop = 0.0;
uniform vec4 word = vec4(0.5, 0.7, 9.0, 0.0);   // the word just sung: place, age in seconds, strength
uniform vec3 text_box = vec3(0.0, 0.0, 0.0);   // where the lyrics stand (middle y, half height, half width): grains are fainter there
uniform vec3 neon = vec3(0.8, 0.5, 1.0);
uniform int cols = 180;                  // grains of the picture: cols x cols, the rest is dust around it
uniform int total = 30000;

varying flat vec4 ink;
varying flat float soft;

float h1(float n) { float p = fract(n * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }   // the usual sin() one put the dust in heaps
vec3 h3(float n) { return vec3(h1(n + 0.1), h1(n + 17.3), h1(n + 41.7)); }
float band(float r) { float x = clamp(r, 0.0, 1.0) * 7.0; int i = int(x); float a = i < 4 ? low[i] : high[i - 4]; int j = min(i + 1, 7); float b = j < 4 ? low[j] : high[j - 4]; return mix(a, b, fract(x)); }
float lum(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }
// dark covers are lifted, bright ones held back, so that the relief is seen on any of them
vec4 pick(sampler2D s, vec2 uv, float lod) { float m = lum(textureLod(s, vec2(0.5), 7.0).rgb), g = clamp(0.36 / max(m, 0.02), 0.78, 3.6); return vec4(textureLod(s, uv, lod).rgb * g, m * g); }   // w: average brightness

void vertex() {
	float id = float(INSTANCE_ID); vec3 rnd = h3(id);
	bool dust = INSTANCE_ID >= cols * cols;
	vec2 g;
	if (!dust) { int c = INSTANCE_ID % cols; g = (vec2(float(c), float(INSTANCE_ID / cols)) + 0.5 + (rnd.xy - 0.5) * 0.55) / float(cols) - 0.5; }
	else { g = (rnd.xy - 0.5) * vec2(3.4, 1.7); g.x += 0.10 * sin(t * 0.13 + rnd.z * 6.28); }
	float rad = length(g) * 1.42;

	// song change: every grain leaves and arrives in its own time
	float k = clamp(morph * 1.45 - rnd.z * 0.45, 0.0, 1.0); k = k * k * (3.0 - 2.0 * k);
	float away = sin(k * 3.14159);
	vec2 uv = dust ? 1.0 - abs(1.0 - mod(g * 0.55 + 0.5, 2.0)) : g + 0.5;
	vec4 now = pick(cover, uv, 0.8), old = pick(cover_prev, uv, 0.8);
	vec4 cm = morph >= 1.0 ? now : mix(old, now, smoothstep(0.35, 0.65, k)); vec3 c = cm.rgb;
	float L = min(lum(c), 1.0), D = morph >= 1.0 ? lum(pick(cover, uv, 3.6).rgb) : mix(lum(pick(cover_prev, uv, 3.6).rgb), lum(pick(cover, uv, 3.6).rgb), smoothstep(0.35, 0.65, k));   // depth from a blurred copy: faces keep their shape
	// light from the upper left: the relief looks carved
	float slope = dust ? 0.0 : clamp((D - lum(pick(cover, uv - vec2(0.022, 0.028), 3.2).rgb)) * 1.7 * smoothstep(0.8, 1.0, morph), -0.45, 0.55);

	// relief: brightness, slow folds and the spectrum running from the middle to the edge
	vec3 p = vec3(g, 0.0);
	float b = band(rad), bass = low.x;
	float fold = sin(g.x * 4.1 + t * 0.42) * cos(g.y * 3.3 - t * 0.31) + 0.5 * sin((g.x + g.y) * 7.0 - t * 0.55);
	p.z = (min(D, 1.0) - cm.w) * (0.15 + 0.17 * bass) + fold * 0.040 + b * 0.12 * sin(rad * 15.0 - t * 3.2);
	if (dust) { p.z = (rnd.z - 0.6) * 0.8 + fold * 0.12; p.y += 0.05 * sin(g.x * 3.0 + t * 0.4) ; }
	else {   // the border is frayed: some grains come off it and drift
		float e = smoothstep(0.36, 0.52, max(abs(g.x), abs(g.y))) * pow(rnd.z, 3.0);
		p += (h3(id + 7.0) - 0.5) * e * vec3(0.55, 0.45, 0.5) + vec3(sin(t * 0.5 + id), cos(t * 0.43 + id * 1.3), 0.0) * e * 0.035;
	}
	// flying apart: a swirl and a push of its own
	float burst = drop * drop * (0.25 + 0.75 * rnd.x);
	if (away > 0.0 || burst > 0.0) {
		vec3 d = normalize(rnd - 0.5 + vec3(g * 1.4, 0.0)); float a = away * (0.9 + rnd.y * 1.6);
		p.xy = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * p.xy;
		p += d * (away * (0.35 + rnd.x * 0.75) + burst * 0.42);
	}

	// camera
	float ya = 0.40 * sin(t * 0.21), pi = 0.15 + 0.12 * sin(t * 0.16 + 1.0);
	p.xz = vec2(cos(ya) * p.x + sin(ya) * p.z, cos(ya) * p.z - sin(ya) * p.x);
	p.yz = vec2(cos(pi) * p.y - sin(pi) * p.z, cos(pi) * p.z + sin(pi) * p.y);
	float per = 1.9 / max(1.9 - p.z, 0.35);
	vec2 s = centre * screen + p.xy * per * side * screen.y;

	// the word just sung sends a wave through the grains
	vec2 q = s - word.xy * screen; float qr = length(q) / screen.y, front = word.z * 0.95;
	float wv = exp(-pow((qr - front) * 11.0, 2.0)) * exp(-word.z * 2.3) * word.w;
	s += q / max(length(q), 1.0) * wv * 0.030 * screen.y;

	float tw = pow(rnd.y, 12.0) * (high.y + high.z) * (0.5 + 0.5 * sin(t * 9.0 + id));   // highs sparkle
	float lit = 0.80 + slope + 1.1 * clamp(p.z + 0.12, 0.0, 0.5) + 0.35 * b + wv * 0.75 + tw * 2.0 + away * 0.3;
	vec3 col = mix(c, neon, clamp(0.12 * away + 0.35 * wv + 0.10 * b, 0.0, 0.6)) * lit; col = max(mix(vec3(lum(col)), col, 1.35), vec3(0.0)); col /= 1.0 + 0.75 * max(lum(col) - 0.62, 0.0);   // soft limit: bright covers keep their colours
	float alpha = dust ? (0.10 + 0.34 * rnd.y * rnd.y) * smoothstep(0.42, 0.9, rad) : 0.30 + 0.70 * smoothstep(0.02, 0.45, L);
	alpha *= 1.0 - 0.8 * smoothstep(0.80, 0.86, s.y / screen.y) * (dust ? 0.4 : 1.0);
	alpha *= smoothstep(0.45, 0.8, per) * (1.0 - 0.35 * away);
	vec2 tb = abs(s / screen - vec2(0.5, text_box.x)); if (text_box.y > 0.0) alpha *= mix(0.16, 1.0, max(smoothstep(text_box.y * 0.8, text_box.y * 1.7, tb.y), smoothstep(text_box.z, text_box.z + 0.08, tb.x)));
	float px = side * screen.y / float(cols) * (dust ? 0.55 + 1.5 * pow(rnd.x, 6.0) : 0.70 + 0.34 * min(L, 0.8) + 0.30 * b) * per * (1.0 + tw + 0.5 * wv);
	soft = dust ? 0.0 : 0.45;
	ink = vec4(col, alpha);
	VERTEX = s + (UV - 0.5) * 2.0 * px;
}

void fragment() {
	float r = length(UV - 0.5) * 2.0;
	float a = smoothstep(1.0, soft, r) * ink.a;
	if (a < 0.004) discard;
	COLOR = vec4(ink.rgb * a, a * mix(0.62, 0.92, clamp(lum(ink.rgb) * 1.6, 0.0, 1.0))) * COLOR.a;
}
