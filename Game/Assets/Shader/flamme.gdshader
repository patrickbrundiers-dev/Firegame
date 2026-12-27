shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled;
// Einzelne Flammenzunge eines Partikels. INSTANCE_CUSTOM.y ist ihr Alter, .z eine Zufallszahl je Zunge.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
varying float alter;
varying float zufall;

void vertex() {
	alter = INSTANCE_CUSTOM.y;
	zufall = INSTANCE_CUSTOM.z;
	vec3 seite = normalize(INV_VIEW_MATRIX[0].xyz);
	vec3 hoch = normalize(mix(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[1].xyz, 0.45));
	float groesse = length(MODEL_MATRIX[1].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(seite * groesse, 0.0), vec4(hoch * groesse, 0.0), vec4(cross(seite, hoch) * groesse, 0.0), MODEL_MATRIX[3]);
}

void fragment() {
	float h = 1.0 - UV.y;
	float zieht = TIME * 0.55 + zufall * 7.0;
	float gross = texture(rauschen, vec2(UV.x * 0.22 + zufall * 3.1, UV.y * 0.20 + zieht)).r;
	float klein = texture(rauschen, vec2(UV.x * 0.75 + zufall * 5.7, UV.y * 0.50 + zieht * 1.9)).r;
	float x = (UV.x - 0.5) * 2.0 + (gross - 0.5) * (0.35 + h * 1.5);
	float breite = mix(0.62, 0.10, pow(h, 0.75)) * smoothstep(0.0, 0.10, h);
	float kern = 1.0 - abs(x) / max(breite, 0.02);
	float dichte = kern + (klein - 0.5) * 1.5 - h * 0.30 - alter * alter * 1.1;
	vec3 glanz = mix(vec3(0.55, 0.045, 0.004), vec3(1.55, 0.42, 0.045), smoothstep(0.05, 0.45, dichte));
	glanz = mix(glanz, vec3(2.0, 1.15, 0.36), smoothstep(0.45, 1.05, dichte + (0.3 - h) * 0.35));
	ALBEDO = glanz;
	ALPHA = smoothstep(0.0, 0.32, dichte) * smoothstep(0.0, 0.10, alter) * (1.0 - smoothstep(0.75, 1.0, alter)) * smoothstep(0.0, 0.06, 1.0 - abs(UV.x - 0.5) * 2.0) * 0.92 * COLOR.a;
}
