shader_type spatial;
// Scheibe mit angedeutetem Raum dahinter. COLOR.r unterscheidet die Fenster, COLOR.g = 1 für Schaufenster.
uniform float licht = 1.0;
// Anteil der Fenster, hinter denen Licht brennt.
uniform float bewohnt = 0.20;

void fragment() {
	float seed = COLOR.r;
	vec2 p = UV;
	float curtain = max(smoothstep(0.30, 0.26, p.x), smoothstep(0.70, 0.74, p.x));
	float fold = 0.8 + 0.2 * sin(p.x * 90.0);
	float blind = step(1.0 - fract(seed * 7.3) * 0.7, p.y) * step(0.65, fract(seed * 3.7));
	float lit = step(1.0 - bewohnt, fract(seed * 13.1));
	vec3 room = mix(vec3(0.010, 0.014, 0.018), vec3(0.030, 0.036, 0.042), p.y);
	vec3 cloth = vec3(0.30, 0.28, 0.24) * fold;
	float has_curtain = step(0.35, fract(seed * 5.9)) * (1.0 - COLOR.g);
	vec3 inside = mix(room, cloth * 0.45, curtain * has_curtain);
	inside = mix(inside, vec3(0.34, 0.33, 0.30) * (0.85 + 0.15 * sin(p.y * 160.0)), blind * (1.0 - COLOR.g));
	ALBEDO = inside;
	ROUGHNESS = 0.06;
	METALLIC = 0.0;
	SPECULAR = 0.9;
	vec3 glow = vec3(1.0, 0.68, 0.36) * (0.65 + 0.35 * p.y) * mix(1.0, 0.75 * fold, curtain * has_curtain);
	EMISSION = glow * licht * max(lit * 0.55, COLOR.g * 0.30);
}
