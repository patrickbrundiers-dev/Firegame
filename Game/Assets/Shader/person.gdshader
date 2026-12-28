shader_type spatial;
render_mode cull_disabled;
// Zivilpersonen und Rettungskräfte. Unterhalb der Unterkante ist die Figur verdeckt, etwa hinter einer Fensterbrüstung.
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform float unterkante = -1000.0;
varying float hoehe;

void vertex() {
	hoehe = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y;
}

void fragment() {
	vec4 c = texture(farbe, UV);
	if (hoehe < unterkante) {
		discard;
	}
	ALBEDO = c.rgb;
	ALPHA = c.a;
	ALPHA_SCISSOR_THRESHOLD = 0.35;
	ROUGHNESS = 0.8;
}
