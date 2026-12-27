shader_type spatial;
render_mode cull_disabled;
uniform sampler2D laub : source_color, filter_linear_mipmap, repeat_disable;
varying float shade;

void vertex() {
	vec3 origin = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float wind = sin(TIME * 1.3 + origin.x * 0.3 + VERTEX.y * 0.7) + 0.5 * sin(TIME * 2.9 + VERTEX.x * 2.0 + origin.z);
	VERTEX.xz += vec2(0.035, 0.02) * wind * clamp(VERTEX.y * 0.2, 0.0, 1.0);
	shade = fract(sin(dot(origin.xz, vec2(12.99, 78.23))) * 4375.5);
}

void fragment() {
	vec4 leaf = texture(laub, UV);
	ALPHA = leaf.a;
	ALPHA_SCISSOR_THRESHOLD = 0.42;
	ALBEDO = leaf.rgb * mix(vec3(0.62, 0.78, 0.60), vec3(1.05, 0.98, 0.72), shade);
	ROUGHNESS = 0.85;
	SPECULAR = 0.2;
	BACKLIGHT = leaf.rgb * 0.22;
	if (!FRONT_FACING)
		NORMAL = -NORMAL;
}
