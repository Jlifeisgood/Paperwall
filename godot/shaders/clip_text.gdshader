shader_type canvas_item;
render_mode skip_vertex_transform;
// "Clip" mode: the whole sheet of words is tilted and bent in space, so flat letters get a real perspective
uniform vec2 centre = vec2(960.0, 470.0);
uniform vec3 tilt = vec3(0.0);   // around x, around y, bend
uniform float unit = 1080.0;

void vertex() {
	vec2 p = ((MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy - centre) / unit;
	float z = max(0.2, 1.0 + p.x * tilt.y + p.y * tilt.x + dot(p, p) * tilt.z);
	VERTEX = centre + p / z * unit;
}
