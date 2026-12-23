shader_type canvas_item;
// "Clip" mode: sheets of colour that change with the parts of the song. Two sheets at most: the old one and the one that comes over it.
uniform vec4 col_a : source_color = vec4(0.0, 0.0, 0.0, 0.5);
uniform vec4 col_b : source_color = vec4(0.0, 0.0, 0.0, 0.5);
uniform vec2 pat = vec2(0.0);      // pattern of the old and of the new sheet: 0 none, 1 rays, 2 dots, 3 stripes, 4 rings
uniform float wipe = 1.0;          // 0..1, how much the new sheet covers
uniform float kind = 0.0;          // 0 circle, 1 slanted edge, 2 blinds, 3 two doors
uniform vec2 from = vec2(0.5);     // where the circle opens
uniform float asp = 1.777;
uniform float t = 0.0;
uniform float bass = 0.0;
uniform float beat = 0.0;
uniform float flash = 0.0;

float pattern(float k, vec2 p) {
	if (k < 0.5) return 0.0;
	if (k < 1.5) {
		float a = atan(p.y, p.x) + t * 0.10, n = 12.0, s = sin(a * n), w = fwidth(a) * n * 1.2;
		return smoothstep(-min(w, 0.6), min(w, 0.6), s) * smoothstep(0.10, 0.42, length(p)) ;
	}
	if (k < 2.5) {
		vec2 g = mat2(vec2(0.866, 0.5), vec2(-0.5, 0.866)) * p * 26.0 + vec2(t * 0.35, 0.0), c = fract(g) - 0.5;
		float size = 0.46 * smoothstep(0.05, 0.95, 0.5 + p.y * 0.8 - p.x * 0.42 + 0.10 * bass); float w = fwidth(g.x) * 1.2;
		return smoothstep(-w, w, size - length(c));
	}
	if (k < 3.5) {
		float s = (p.x + p.y) * 5.0 - t * 0.35, w = fwidth(s) * 1.5, f = abs(fract(s) - 0.5);
		return smoothstep(0.25 - w, 0.25 + w, f);
	}
	float r = length(p) * 6.0 - t * 0.45 - bass * 0.25, w = fwidth(r) * 1.5, f = abs(fract(r) - 0.5);
	return smoothstep(0.30 - w, 0.30 + w, f);
}
vec4 sheet(vec4 c, float k, vec2 p) {
	float l = dot(c.rgb, vec3(0.30, 0.59, 0.11));
	float a = pattern(k, p);
	c.rgb = mix(c.rgb, l > 0.35 ? c.rgb * 0.86 : c.rgb * 1.35 + 0.030, a * (0.75 + 0.25 * beat));
	return c;
}
void fragment() {
	vec2 p = (UV - 0.5) * vec2(asp, 1.0);
	float m = 1.0;
	if (wipe < 1.0) {
		float w = 0.0025;
		if (kind < 0.5) { float r = length((UV - from) * vec2(asp, 1.0)); m = smoothstep(-w, w, wipe * wipe * 2.3 - r); }
		else if (kind < 1.5) { float e = UV.x * asp + (UV.y - 0.5) * 0.7; m = smoothstep(-w, w, mix(-0.4, asp + 0.4, wipe) - e); }
		else if (kind < 2.5) { float n = 9.0, x = UV.x * n, i = floor(x); m = step(UV.y, clamp(wipe * 1.9 - i / n * 0.9, 0.0, 1.0)); }
		else { m = step(abs(UV.y - 0.5) * 2.0, wipe); }
	}
	vec4 a = sheet(col_a, pat.x, p), b = sheet(col_b, pat.y, p);
	vec4 c = mix(a, b, m);
	c.rgb += flash * (1.0 - c.rgb) * 0.55;
	COLOR = vec4(c.rgb, c.a * COLOR.a);
}
