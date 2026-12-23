shader_type canvas_item;
// The sky over the land: stars and a sun that shows the cover, cut by dark stripes at the bottom.
uniform sampler2D cover : source_color, filter_linear_mipmap, repeat_disable, hint_default_black;
uniform sampler2D cover_prev : source_color, filter_linear_mipmap, repeat_disable, hint_default_black;
uniform float mixp = 0.0;
uniform vec2 at = vec2(0.5, 0.34);
uniform float rad = 0.2;
uniform float asp = 1.7778;
uniform float t = 0.0;
uniform float bass = 0.0;
uniform float horizon = 0.50;
uniform vec3 neon = vec3(0.8, 0.5, 1.0);
uniform vec3 deep = vec3(0.3, 0.2, 0.6);
float cell(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
void fragment() {
	vec2 p = (UV - at) * vec2(asp, 1.0); float r = length(p), y = p.y / rad;
	vec3 col = mix(vec3(0.006, 0.005, 0.014), deep * 0.34, pow(clamp(UV.y / horizon, 0.0, 1.0), 2.5));
	vec2 g = UV * vec2(asp, 1.0) * 34.0, c = floor(g); float s = cell(c);
	if (s > 0.86) { vec2 o = vec2(cell(c + 3.1), cell(c + 7.7)) * 0.7 + 0.15; float tw = 0.55 + 0.45 * sin(t * (0.6 + s) + s * 90.0); col += vec3(0.8, 0.85, 1.0) * smoothstep(0.07, 0.0, length(g - c - o)) * tw * (s - 0.8) * 4.0 * (1.0 - UV.y / horizon * 0.7); }
	col += mix(neon, deep, 0.3) * (exp(-max(r - rad, 0.0) * 8.5) * (0.30 + 0.34 * bass) + exp(-abs(UV.y - horizon) * 26.0) * 0.30 * exp(-abs(p.x) * 1.3));
	float edge = smoothstep(rad, rad - 0.0022, r);
	if (edge > 0.0) {
		// a slight bulge, as on a ball
		vec2 q = p / rad; q *= mix(1.0, 0.86, 1.0 - dot(q, q)); vec2 uv = q * 0.5 + 0.5;
		vec3 a = mix(textureLod(cover, uv, 0.0).rgb, textureLod(cover_prev, uv, 0.0).rgb, mixp);
		vec3 sun = a * 0.92 + neon * 0.14 * (0.5 + 0.5 * y) + 0.03; sun *= 0.66 + 0.34 * sqrt(max(1.0 - r * r / rad / rad, 0.0)) + 0.12 * bass;
		float cut = 1.0;
		if (y > 0.08) { float k = (y - 0.08) / 0.92, n = k * 6.5 - t * 0.22; cut = smoothstep(k * 0.62, k * 0.62 + 0.07, fract(n)); }
		col = mix(col, sun, edge * cut);
	}
	COLOR = vec4(col, COLOR.a);
}
