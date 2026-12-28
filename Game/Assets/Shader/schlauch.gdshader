shader_type spatial;
// Gewebe eines Druckschlauchs. UV: einmal um den Schlauch, Meter entlang der Länge.
uniform vec3 farbe : source_color = vec3(0.8);
uniform vec3 streifen : source_color = vec3(0.2);
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;

void fragment() {
	vec2 weave = vec2(UV.x * 44.0, UV.y * 110.0);
	float fade = clamp(1.4 - max(fwidth(weave.x), fwidth(weave.y)) * 1.6, 0.0, 1.0);
	float twill = sin((weave.x + weave.y) * PI) * sin((weave.x - weave.y) * PI) * fade;
	float band = 1.0 - smoothstep(0.018, 0.026, abs(UV.x - 0.36));
	float dirt = texture(rauschen, vec2(UV.x * 0.5, UV.y * 0.23)).r;
	vec3 c = mix(farbe, streifen, band * 0.85);
	c *= mix(0.68, 1.06, smoothstep(0.25, 0.7, dirt)) * (1.0 + twill * 0.16);
	ALBEDO = c;
	ROUGHNESS = 0.88;
	SPECULAR = 0.25;
}
