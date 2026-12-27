shader_type spatial;
// Brennendes, verrußtes oder dunkles Fenster eines Einsatzes, liegt knapp vor der Scheibe des Gebäudes.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform float brand = 0.0;
uniform float russ = 0.0;

void fragment() {
	vec2 p = UV;
	float t = TIME;
	float tongue = texture(rauschen, vec2(p.x * 0.35, p.y * 0.22 - t * 0.35)).r * 0.65 + texture(rauschen, vec2(p.x * 0.9 + 0.3, p.y * 0.5 - t * 0.8)).r * 0.35;
	float heat = clamp(tongue * 1.7 - p.y * 0.75 + brand * 0.55, 0.0, 1.0);
	vec3 fire = mix(vec3(0.55, 0.05, 0.0), vec3(1.0, 0.27, 0.03), smoothstep(0.25, 0.6, heat));
	fire = mix(fire, vec3(1.0, 0.58, 0.16), smoothstep(0.65, 1.0, heat));
	ALBEDO = vec3(0.012);
	ROUGHNESS = 0.9;
	EMISSION = fire * (0.25 + heat * 1.7) * smoothstep(0.0, 0.25, brand);
	ALPHA = max(smoothstep(0.0, 0.15, brand), russ);
}
