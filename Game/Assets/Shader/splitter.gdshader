shader_type spatial;
render_mode blend_mix, depth_draw_never;

// Glaskrümel auf der Fahrbahn, zur Mitte hin dichter. Die Fläche hat Texturkoordinaten von 0 bis 1.
uniform float feinheit = 34.0;
varying vec2 ort;

void vertex() {
	ort = UV * 2.0 - 1.0;
}

vec2 zufall(vec2 p) {
	return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453);
}

void fragment() {
	float menge = 1.0 - smoothstep(0.05, 1.0, length(ort) * (0.85 + 0.3 * sin(atan(ort.y, ort.x) * 3.0 + 1.0)));
	vec2 p = ort * feinheit;
	vec2 zelle = floor(p);
	vec2 wahl = zufall(zelle);
	vec2 d = fract(p) - 0.25 - 0.5 * wahl;
	float winkel = wahl.x * TAU;
	d = mat2(vec2(cos(winkel), sin(winkel)), vec2(-sin(winkel), cos(winkel))) * d;
	float groesse = 0.10 + 0.16 * wahl.y;
	float scherbe = step(max(abs(d.x) * 1.5, abs(d.y) + d.x * 0.4), groesse) * step(zufall(zelle + 9.0).x, menge * 0.95);
	float glanz = zufall(zelle + 3.0).y;
	ALBEDO = mix(vec3(0.25, 0.34, 0.34), vec3(0.62, 0.70, 0.70), glanz);
	ROUGHNESS = 0.08;
	SPECULAR = 0.8;
	ALPHA = scherbe * 0.9;
}
