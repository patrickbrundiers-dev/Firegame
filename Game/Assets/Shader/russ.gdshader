shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

uniform float staerke : hint_range(0, 1) = 0.0;
// 1 für Fahrzeuge, deren Lack Blasen wirft, 0 für Hauswände.
uniform float lack : hint_range(0, 1) = 1.0;
uniform sampler2D rauschen : repeat_enable, filter_linear_mipmap;
varying vec3 ort;

void vertex() {
	ort = VERTEX;
}

void fragment() {
	float grob = texture(rauschen, ort.zy * 0.16 + ort.x * 0.07).r;
	// An Hauswänden steigt der Ruß in senkrechten Fahnen auf und sitzt oben am dichtesten.
	float fahne = texture(rauschen, vec2((ort.x + ort.z) * 0.11, ort.y * 0.025)).r;
	grob = mix(clamp(fahne + ort.y * 0.012 - 0.08, 0.0, 1.0), grob, lack);
	float fein = texture(rauschen, ort.xz * 0.9 + ort.y * 0.6).r;
	float fleck = mix(grob, fein, 0.35);
	float grenze = 1.05 - staerke * 1.15;
	ALBEDO = mix(vec3(0.018, 0.016, 0.015), vec3(0.10, 0.055, 0.035), smoothstep(0.75, 1.0, staerke) * fein * lack);
	// Am Rand der Rußschicht hat der Lack Blasen geworfen, darunter kommen Rost und blankes Blech hervor.
	float rand = smoothstep(0.16, 0.0, abs(fleck - grenze + 0.12)) * smoothstep(0.2, 0.5, staerke) * lack;
	float blasen = texture(rauschen, ort.zy * 1.9 + ort.x * 1.3).r;
	ALBEDO = mix(ALBEDO, mix(vec3(0.17, 0.075, 0.035), vec3(0.34, 0.31, 0.28), smoothstep(0.45, 0.65, blasen)), rand);
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
	ALPHA = smoothstep(grenze - 0.18, grenze + 0.18, fleck) * 0.94;
}
