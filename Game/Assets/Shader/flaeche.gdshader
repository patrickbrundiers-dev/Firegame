shader_type spatial;
// Oberflächen der Stadt. UV liegt in Metern vor, Bodenflächen nutzen Weltkoordinaten.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec3 farbe : source_color = vec3(0.6);
uniform float rauheit = 0.9;
uniform int muster = 0; // 0 Putz, 1 Dachziegel, 2 Asphalt, 3 Platten, 4 Gras, 5 Trapezblech, 6 Kies, 7 Klinker, 8 Kopfsteine, 9 Gehwegplatten
varying vec3 world;
varying float upward;
global uniform float naesse;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	upward = normalize(MODEL_NORMAL_MATRIX * NORMAL).y;
}

float line(float x, float width) {
	float w = max(fwidth(x), 0.0001);
	float d = abs(fract(x - 0.5) - 0.5);
	return (1.0 - smoothstep(width, width + w, d)) * clamp(1.5 - w * 2.5, 0.0, 1.0);
}

float hash(vec2 p) {
	p = fract(p * vec2(0.3183, 0.3679) + 0.1);
	p += dot(p, p.yx + 19.19);
	return fract(p.x * p.y * 43.7);
}

void fragment() {
	vec2 g = world.xz;
	vec3 c = farbe;
	float h = 0.0;
	float rough = rauheit;
	if (muster == 0) {
		vec2 w = UV;
		float n = texture(rauschen, w * 0.07).r;
		float grain = texture(rauschen, w * 0.9).b;
		float streak = texture(rauschen, vec2(w.x * 0.35, w.y * 0.02)).r;
		c *= 0.86 + 0.20 * n + 0.05 * grain;
		c *= mix(1.0, 0.90, smoothstep(0.55, 0.85, streak));
		c *= mix(0.72, 1.0, smoothstep(0.0, 1.1, world.y + n * 0.5));
		h = grain * 0.0025;
	} else if (muster == 1) {
		vec2 t = UV * vec2(3.4, 2.7);
		float row = floor(t.y);
		float col = floor(t.x);
		float fade = clamp(1.6 - fwidth(t.y) * 2.5, 0.0, 1.0);
		float wave = 0.5 + 0.5 * cos((t.x - col - 0.5) * 6.2832);
		float lip = fract(t.y);
		c *= mix(0.95, 0.80 + 0.35 * hash(vec2(col, row)), fade);
		c *= mix(0.88, 0.60 + 0.30 * wave + 0.32 * smoothstep(0.0, 0.22, lip), fade);
		c *= 0.72 + 0.50 * texture(rauschen, UV * 0.05).r;
		h = (wave * 0.035 + (1.0 - lip) * 0.03) * fade;
	} else if (muster == 2) {
		float big = texture(rauschen, g * 0.013).r;
		float mid = texture(rauschen, g * 0.11 + 0.3).g;
		float grain = texture(rauschen, g * 1.3).b;
		c *= 0.72 + 0.42 * big + 0.16 * mid + 0.22 * (grain - 0.5) * clamp(1.5 - fwidth(g.x) * 12.0, 0.0, 1.0);
		float crack = abs(texture(rauschen, g * 0.045 + 0.7).r - 0.5);
		c *= 1.0 - 0.35 * (1.0 - smoothstep(0.0, 0.006, crack)) * step(0.62, texture(rauschen, g * 0.009).g);
		rough = 0.80 + 0.15 * mid;
		h = grain * 0.004;
	} else if (muster == 3) {
		vec2 t = g * 2.6;
		t.x += 0.5 * mod(floor(t.y), 2.0);
		float joint = max(line(t.x, 0.025), line(t.y, 0.025));
		c *= 0.88 + 0.12 * hash(floor(t)) + 0.16 * texture(rauschen, g * 0.06).r;
		c *= 1.0 - 0.32 * joint;
		h = -joint * 0.006;
	} else if (muster == 4) {
		float big = texture(rauschen, g * 0.008).r;
		float mid = texture(rauschen, g * 0.05 + 0.4).r;
		float fine = texture(rauschen, g * 0.55).r;
		float blade = texture(rauschen, g * 2.1).b;
		c = mix(c, vec3(0.085, 0.082, 0.030), smoothstep(0.50, 0.90, big) * 0.55);
		c *= 0.60 + 0.40 * mid + 0.40 * fine;
		c *= 0.88 + 0.24 * blade * clamp(1.5 - fwidth(g.x) * 9.0, 0.0, 1.0);
		h = fine * 0.05;
		rough = 1.0;
	} else if (muster == 5) {
		float t = UV.x * 4.0;
		float fade = clamp(1.5 - fwidth(t) * 2.0, 0.0, 1.0);
		float rib = smoothstep(0.25, 0.38, abs(fract(t) - 0.5));
		c *= mix(0.93, 0.80 + 0.22 * rib, fade) * (0.90 + 0.16 * texture(rauschen, UV * vec2(0.3, 0.03)).r);
		c *= mix(0.75, 1.0, smoothstep(0.0, 0.8, world.y));
		h = rib * 0.02 * fade;
	} else if (muster == 6) {
		c *= 0.70 + 0.35 * texture(rauschen, g * 0.04).r + 0.30 * texture(rauschen, g * 1.7).b * clamp(1.5 - fwidth(g.x) * 9.0, 0.0, 1.0);
		h = texture(rauschen, g * 1.7).b * 0.01;
	} else if (muster == 8) {
		// Segmentbogen: Reihen kleiner Steine, die in flachen Bögen liegen
		vec2 p = g * 1.0;
		p.y += 0.28 * cos(p.x * 6.2832 / 1.9);
		vec2 t = p * vec2(7.0, 7.4);
		t.x += 0.5 * mod(floor(t.y), 2.0);
		float fade = clamp(1.5 - fwidth(t.y) * 1.8, 0.0, 1.0);
		vec2 cell = abs(fract(t) - 0.5);
		float stone = 1.0 - smoothstep(0.34, 0.49, max(cell.x, cell.y));
		c *= mix(1.0, 0.72 + 0.50 * hash(floor(t)), fade) * (0.80 + 0.36 * texture(rauschen, g * 0.03).r);
		c *= mix(0.92, 0.55 + 0.47 * stone, fade);
		h = stone * 0.012 * fade;
	} else if (muster == 9) {
		vec2 t = g * vec2(1.65, 2.5);
		t.x += 0.5 * mod(floor(t.y), 2.0);
		float joint = max(line(t.x, 0.015), line(t.y, 0.02));
		vec3 warm = mix(vec3(1.0), vec3(1.12, 0.95, 0.84), step(0.55, hash(floor(t) + 3.0)));
		c *= (0.84 + 0.18 * hash(floor(t)) + 0.16 * texture(rauschen, g * 0.05).r) * warm;
		c *= 1.0 - 0.38 * joint;
		h = -joint * 0.006;
	} else {
		vec2 t = UV * vec2(4.0, 13.0);
		t.x += 0.5 * mod(floor(t.y), 2.0);
		float fade = clamp(1.4 - fwidth(t.y) * 1.6, 0.0, 1.0);
		float joint = max(line(t.x, 0.03), line(t.y, 0.08));
		c *= mix(1.0, 0.75 + 0.45 * hash(floor(t)), fade) * (0.85 + 0.25 * texture(rauschen, UV * 0.08).r);
		c = mix(c, vec3(0.32, 0.30, 0.27), joint * 0.7 * fade);
		h = -joint * 0.004;
	}
	// Nasse Flächen sind dunkler und spiegeln, senkrechte Wände bleiben fast trocken. Auf Asphalt stehen Pfützen.
	float wet = naesse * smoothstep(0.2, 0.8, upward) * (muster == 4 ? 0.35 : 1.0);
	float puddle = wet * smoothstep(0.52, 0.66, texture(rauschen, g * 0.021).r);
	ALBEDO = c * (1.0 - 0.38 * wet);
	ROUGHNESS = mix(rough, mix(0.45, 0.08, puddle), wet);
	h *= 1.0 - puddle;
	SPECULAR = 0.35;

	vec3 dx = dFdx(VERTEX);
	vec3 dy = dFdy(VERTEX);
	vec3 r1 = cross(dy, NORMAL);
	vec3 r2 = cross(NORMAL, dx);
	float det = dot(dx, r1);
	vec3 slope = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
	NORMAL = normalize(max(abs(det), 1e-9) * NORMAL - slope * 0.6);
}
