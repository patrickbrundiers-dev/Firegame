shader_type spatial;
render_mode cull_disabled;
// Vertexfarbe (linear), Alpha = Metall.
void fragment() {
	ALBEDO = COLOR.rgb;
	METALLIC = COLOR.a * 0.8;
	ROUGHNESS = 0.38;
}
