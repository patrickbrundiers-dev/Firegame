shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled;
// Eine waagerechte Lage der Rauchschicht in einem Raum. Mehrere davon übereinander ergeben den Rauch unter der Decke.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform float dichte : hint_range(0, 1) = 0.3;
uniform float dampf : hint_range(0, 1) = 0.0;
uniform float flammen : hint_range(0, 1) = 0.0;
uniform float schein : hint_range(0, 1) = 0.0;
uniform vec2 herd = vec2(0.5);
uniform float lage = 0.0;
varying vec3 ort;

void vertex() {
	ort = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 weg = ort.xz - herd;
	// Jede Lage zieht langsam in ihre eigene Richtung.
	vec2 fort = vec2(cos(lage * 1.9), sin(lage * 1.9)) * TIME * 0.022;
	float gross = texture(rauschen, ort.xz * 0.075 - fort + lage * 0.31).r;
	float klein = texture(rauschen, ort.xz * 0.26 - fort * 2.2 + lage * 0.67).r;
	float wolke = smoothstep(0.24, 0.78, mix(gross, klein, 0.42));
	vec2 rand = smoothstep(vec2(0.0), vec2(0.05), UV) * smoothstep(vec2(0.0), vec2(0.05), 1.0 - UV);
	float nah = exp(-length(weg) * 0.42);
	vec3 c = mix(vec3(0.018, 0.016, 0.015), vec3(0.085, 0.078, 0.073), wolke);
	c = mix(c, vec3(0.72, 0.75, 0.77), dampf * 0.40);
	c += vec3(0.85, 0.26, 0.05) * schein * nah * 0.22;
	// Brennende Rauchgase ziehen vom Herd aus unter der Decke entlang.
	float zunge = texture(rauschen, ort.xz * 0.16 - fort * 6.0 + lage * 0.2).r * 0.6 + texture(rauschen, ort.xz * 0.45 - fort * 11.0).r * 0.4;
	float feuer = smoothstep(0.98 - flammen * 0.55, 1.12 - flammen * 0.45, zunge + nah * 0.35);
	c = mix(c, mix(vec3(1.3, 0.30, 0.03), vec3(1.9, 0.95, 0.25), smoothstep(0.4, 1.0, feuer)), feuer);
	ALBEDO = c;
	ALPHA = clamp((dichte * (0.35 + 1.0 * wolke) + feuer * 0.45 * step(0.01, flammen)) * rand.x * rand.y, 0.0, 0.9);
}
