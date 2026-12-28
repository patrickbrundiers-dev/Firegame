shader_type spatial;
render_mode cull_disabled;
// Material: r = Reflexstreifen und Lampe, g = Rauheit, b = Metall.
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D material : hint_default_black, filter_linear_mipmap_anisotropic;
uniform sampler2D normalen : hint_normal, filter_linear_mipmap_anisotropic;

void fragment() {
	vec3 color = texture(farbe, UV).rgb;
	vec3 surface = texture(material, UV).rgb;
	ALBEDO = color;
	ROUGHNESS = surface.g;
	METALLIC = surface.b;
	NORMAL_MAP = texture(normalen, UV).rgb;
	NORMAL_MAP_DEPTH = 1.0;
	// Reflexgewebe wirft das Licht zum Betrachter zurück und bleibt deshalb auch im Schatten lesbar.
	EMISSION = color * surface.r * 0.16;
}
