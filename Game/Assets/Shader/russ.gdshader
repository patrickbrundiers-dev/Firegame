shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

uniform float staerke : hint_range(0, 1) = 0.0;
uniform sampler2D rauschen : repeat_enable, filter_linear_mipmap;
varying vec3 ort;

void vertex() {
	ort = VERTEX;
}

void fragment() {
	float grob = texture(rauschen, ort.zy * 0.16 + ort.x * 0.07).r;
	float fein = texture(rauschen, ort.xz * 0.9 + ort.y * 0.6).r;
	float fleck = mix(grob, fein, 0.35);
	float grenze = 1.05 - staerke * 1.15;
	ALBEDO = mix(vec3(0.018, 0.016, 0.015), vec3(0.10, 0.055, 0.035), smoothstep(0.75, 1.0, staerke) * fein);
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
	ALPHA = smoothstep(grenze - 0.18, grenze + 0.18, fleck) * 0.94;
}
