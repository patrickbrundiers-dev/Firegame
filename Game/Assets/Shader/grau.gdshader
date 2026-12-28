shader_type canvas_item;
// Icons von Befehlen, die gerade nicht gehen: ohne Farbe und dunkler.
void fragment() {
	COLOR.rgb = vec3(dot(COLOR.rgb, vec3(0.3, 0.59, 0.11)) * 0.62);
}
