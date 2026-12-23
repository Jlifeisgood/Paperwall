shader_type canvas_item;
// Land made of the last seconds of sound: a new row is born at the horizon and flies to the viewer. Drawn from far to near, so near hills cover the far ones.
uniform sampler2D hist : filter_linear, repeat_enable, hint_default_black;   // 32 bands x 64 moments
uniform float head = 0.0;
uniform float part = 0.0;                // how far the rows moved since the last one was born
uniform vec2 screen = vec2(1920.0, 1080.0);
uniform float horizon = 0.50;
uniform float sway = 0.0;
uniform vec3 neon = vec3(0.8, 0.5, 1.0);
uniform vec3 deep = vec3(0.3, 0.2, 0.6);
uniform float beat = 0.0;
uniform float hit = 9.0;                 // seconds since the last sung word: a light runs away along the valley
uniform float drop = 0.0;
varying float far;
varying float hgt;
varying vec2 net;
const float ROWS = 60.0; const float COLS = 88.0;

float land(float u, float r) {
	float a = abs(u), b = clamp((a - 0.07) * 1.02, 0.0, 0.93);
	float s = texture(hist, vec2(b * 0.9 + 0.03, (head - r + 0.5) / 64.0)).r;
	float side = u < 0.0 ? 1.7 : 0.0, id = head - r;
	float rough = 0.60 + 0.40 * sin(u * 23.0 + side + id * 0.9) * cos(u * 9.0 - id * 0.37);
	return s * rough * smoothstep(0.07, 0.34, a) * (0.8 + 1.5 * a);
}
void vertex() {
	float u = VERTEX.x, r = VERTEX.y; float q = r + part;
	float z = 13.5 - q * 0.212; float grow = smoothstep(0.0, 9.0, q);
	hgt = land(u, r) * grow; float x = u * 9.0 + sway * z * 0.10;
	float f = 0.86 * screen.y;
	VERTEX = vec2(0.5 * screen.x + x / z * f, horizon * screen.y + (0.95 - hgt * (2.0 + drop)) / z * f);
	far = clamp(q / ROWS, 0.0, 1.0); net = vec2((u * 0.5 + 0.5) * COLS, r);
}
void fragment() {
	vec2 d = abs(fract(net - 0.5) - 0.5), w = max(fwidth(net), vec2(0.0001));
	vec2 l = 1.0 - smoothstep(w * 0.5, w * 1.6, d); l *= clamp(0.55 / w, 0.0, 1.0);   // lines thinner than a pixel fade instead of flickering
	float line = max(l.y, l.x * 0.55);
	vec3 col = mix(vec3(0.012, 0.010, 0.022), deep * 0.30, clamp(hgt * 0.8, 0.0, 1.0)) ;
	vec3 lc = mix(mix(deep, neon, 0.35 + 0.4 * far), vec3(1.0), clamp(hgt * hgt * 0.55, 0.0, 0.6));
	float run = exp(-pow((far - (1.0 - hit * 1.1)) * 9.0, 2.0)) * exp(-hit * 1.2);
	col += lc * line * (0.20 + 0.75 * clamp(hgt * 1.6, 0.0, 1.0) + 0.16 * beat + run * 1.5 + drop * 0.8);
	col += neon * run * 0.10;
	float fog = smoothstep(0.0, 0.42, far);
	col = mix(neon * 0.16 + deep * 0.10, col, 0.25 + 0.75 * fog);
	COLOR = vec4(col, smoothstep(0.0, 0.10, far)) * COLOR.a;
	COLOR.rgb = col;
}
