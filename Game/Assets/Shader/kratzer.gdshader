shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

// Abgeplatzter Lack, blankes Blech und Schmutz. UV2.x trägt, wie stark die Stelle getroffen ist.
varying vec3 ort;
varying float wucht;

void vertex() {
	ort = VERTEX;
	wucht = UV2.x;
}

float zufall(vec3 p) {
	return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453);
}

float rauschen(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(zufall(i), zufall(i + vec3(1, 0, 0)), f.x), mix(zufall(i + vec3(0, 1, 0)), zufall(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(zufall(i + vec3(0, 0, 1)), zufall(i + vec3(1, 0, 1)), f.x), mix(zufall(i + vec3(0, 1, 1)), zufall(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void fragment() {
	float grob = rauschen(ort * 5.0);
	float fein = rauschen(ort * vec3(9.0, 46.0, 9.0) + 7.0);
	float schmutz = rauschen(ort * 3.1 + 20.0);
	float kratzer = smoothstep(1.02 - wucht * 0.75, 1.16 - wucht * 0.75, grob * 0.55 + fein * 0.6);
	float grau = smoothstep(0.15, 0.8, wucht) * smoothstep(0.35, 0.8, schmutz) * 0.75;
	ALBEDO = mix(vec3(0.03, 0.028, 0.026), vec3(0.42, 0.42, 0.41), kratzer);
	METALLIC = kratzer * 0.5;
	ROUGHNESS = mix(0.95, 0.5, kratzer);
	ALPHA = max(kratzer * 0.9, grau);
}
