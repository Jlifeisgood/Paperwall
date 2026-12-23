shader_type canvas_item;
render_mode skip_vertex_transform;
// "Clip" mode: the cover printed in two inks with a dot screen
uniform vec2 centre = vec2(960.0, 470.0);
uniform vec3 tilt = vec3(0.0);
uniform float unit = 1080.0;
uniform vec3 dark = vec3(0.05);
uniform vec3 light = vec3(0.95);
uniform float ink = 1.0;      // 0 = the real colours of the cover, 1 = two inks
uniform float cells = 92.0;
uniform sampler2D cover : source_color, filter_linear_mipmap;

void vertex() {
	vec2 p = ((MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy - centre) / unit;
	float z = max(0.2, 1.0 + p.x * tilt.y + p.y * tilt.x + dot(p, p) * tilt.z);
	VERTEX = centre + p / z * unit;
}
void fragment() {
	vec3 c = texture(cover, UV).rgb;
	float avg = dot(textureLod(cover, vec2(0.5), 8.0).rgb, vec3(0.30, 0.59, 0.11));
	mat2 r = mat2(vec2(0.7071, -0.7071), vec2(0.7071, 0.7071));
	vec2 g = r * UV * cells, id = floor(g) + 0.5;
	vec2 back = (transpose(r) * id) / cells;
	float l = dot(textureLod(cover, clamp(back, 0.0, 1.0), 2.0).rgb, vec3(0.30, 0.59, 0.11));
	l = clamp((l - avg) * 1.5 + 0.5, 0.0, 1.0);
	float d = length(g - id), w = fwidth(g.x) + fwidth(g.y);
	float dot_ = smoothstep(-w, w, sqrt(l) * 0.74 - d);
	float fine = clamp(w * 1.6 - 0.25, 0.0, 1.0);   // far away: a smooth tone instead of flickering dots
	vec3 two = mix(dark, light, mix(dot_, l, fine));
	COLOR = vec4(mix(c, two, ink), COLOR.a);
}
