shader_type spatial;
// Fluss und Teich: zwei gegenläufige Wellenmuster in Weltkoordinaten, damit keine Naht entsteht.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec3 tief : source_color = vec3(0.055, 0.115, 0.115);
uniform vec3 flach : source_color = vec3(0.13, 0.20, 0.17);
varying vec3 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float wave(vec2 p) {
	return texture(rauschen, p * 0.035 + vec2(TIME * 0.012, 0.0)).r * 0.6
		+ texture(rauschen, p.yx * 0.11 - vec2(TIME * 0.02, TIME * 0.008)).g * 0.4;
}

void fragment() {
	vec2 p = world.xz;
	const float step_size = 0.35;
	float here = wave(p);
	float fade = clamp(1.4 - fwidth(p.x) * 1.2, 0.15, 1.0);
	vec3 slope = vec3(here - wave(p + vec2(step_size, 0.0)), 0.0, here - wave(p + vec2(0.0, step_size)));
	vec3 normal = normalize(vec3(slope.x * 1.6 * fade, 1.0, slope.z * 1.6 * fade));
	ALBEDO = mix(tief, flach, smoothstep(0.35, 0.8, texture(rauschen, p * 0.009).r) * 0.7 + here * 0.2);
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
	ROUGHNESS = 0.12;
	SPECULAR = 0.65;
}
