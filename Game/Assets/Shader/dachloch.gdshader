shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

// Durchgebranntes Dach über ausgebrannten Räumen: schwarzes Loch mit verkohlten Sparren, der Rand glüht, solange es brennt.
uniform sampler2D rauschen : repeat_enable, filter_linear_mipmap;
// Ost, Süd, Halbmesser in Metern, Glut
uniform vec4 loch[12];
uniform int anzahl = 0;
varying vec3 welt;

void vertex() {
	welt = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float grob = texture(rauschen, welt.xz * 0.11).r;
	float fein = texture(rauschen, welt.xz * 0.47 + 0.3).r;
	float tiefe = -9.0;
	float glut = 0.0;
	for (int i = 0; i < anzahl; i++) {
		float innen = loch[i].z * (0.55 + 0.9 * mix(grob, fein, 0.4)) - length(welt.xz - loch[i].xy);
		if (innen > tiefe) {
			tiefe = innen;
			glut = loch[i].w;
		}
	}
	float offen = smoothstep(0.0, 0.10, tiefe);
	float russ = smoothstep(-2.4, 0.1, tiefe) * (0.55 + 0.6 * fein);
	// Alle 80 cm liegt ein Sparren frei.
	float sparren = 1.0 - smoothstep(0.05, 0.07, abs(fract(welt.x / 0.8) - 0.5) * 0.8);
	ALBEDO = mix(vec3(0.02), mix(vec3(0.004), vec3(0.055, 0.045, 0.04), sparren), offen);
	float rand = smoothstep(-0.10, 0.05, tiefe) * (1.0 - smoothstep(0.05, 0.4, tiefe));
	EMISSION = vec3(1.0, 0.30, 0.05) * glut * (rand * 1.6 * fein + offen * (1.0 - sparren) * 0.55 * grob);
	ROUGHNESS = 1.0;
	SPECULAR = 0.05;
	ALPHA = clamp(max(offen, russ * 0.9), 0.0, 1.0);
}
