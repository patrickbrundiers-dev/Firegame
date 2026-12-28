shader_type spatial;
// Alles, was in einem Brandraum verkohlen, verrußen oder nass werden kann. VERTEX liegt in Metern über dem Geschossboden.
uniform sampler2D rauschen : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec3 farbe : source_color = vec3(0.6);
uniform float rauheit = 0.8;
uniform int muster = 0; // 0 glatt, 1 Holz, 2 Stoff, 3 Parkett, 4 Fliesen, 5 Tapete, 6 Teppich
uniform float verkohlt : hint_range(0, 1) = 0.0;
uniform float brennt : hint_range(0, 1) = 0.0;
uniform float glut : hint_range(0, 1) = 0.0;
uniform float russ : hint_range(0, 1) = 0.0;
uniform float russgrenze = 2.5;
uniform float rauchgrenze = 2.5;
uniform float rauch : hint_range(0, 1) = 0.0;
uniform float nass : hint_range(0, 1) = 0.0;
uniform vec3 herd = vec3(0.0);
varying vec3 ort;
varying vec3 richtung;

void vertex() {
	ort = VERTEX;
	richtung = abs(NORMAL);
}

float fuge(float x, float breite) {
	float w = max(fwidth(x), 0.0001);
	float d = abs(fract(x - 0.5) - 0.5);
	return (1.0 - smoothstep(breite, breite + w, d)) * clamp(1.5 - w * 2.5, 0.0, 1.0);
}

float streu(vec2 p) {
	p = fract(p * vec2(0.3183, 0.3679) + 0.1);
	p += dot(p, p.yx + 19.19);
	return fract(p.x * p.y * 43.7);
}

void fragment() {
	vec2 p = richtung.y > 0.5 ? ort.xz : (richtung.x > 0.5 ? ort.zy : ort.xy);
	float grob = texture(rauschen, p * 0.23 + ort.y * 0.11).r;
	float fein = texture(rauschen, p * 1.3 + ort.y * 0.7).r;
	float korn = texture(rauschen, p * 5.0).b;
	vec3 c = farbe;
	float rau = rauheit;
	if (muster == 1) {
		c *= 0.72 + 0.55 * texture(rauschen, vec2(p.x * 0.45, p.y * 5.0)).r;
	} else if (muster == 2) {
		c *= 0.80 + 0.22 * korn + 0.18 * fein;
	} else if (muster == 3) {
		vec2 t = vec2(p.x * 0.9, p.y * 7.5);
		t.x += streu(vec2(floor(t.y), 3.0));
		c *= 0.72 + 0.42 * streu(floor(t)) ;
		c *= 0.85 + 0.30 * texture(rauschen, vec2(p.x * 0.6, p.y * 6.0 + floor(t.y) * 0.37)).r;
		c *= 1.0 - 0.55 * max(fuge(t.y, 0.03), fuge(t.x, 0.004));
	} else if (muster == 4) {
		vec2 t = p * 3.3;
		c *= 0.94 + 0.10 * streu(floor(t));
		c = mix(c, vec3(0.42), max(fuge(t.x, 0.015), fuge(t.y, 0.015)) * 0.8);
	} else if (muster == 5) {
		c *= 0.96 + 0.05 * step(0.5, fract(p.x * 4.0)) + 0.05 * fein;
	} else if (muster == 6) {
		vec2 t = p * 3.2;
		float raute = abs(fract(t.x) - 0.5) + abs(fract(t.y) - 0.5);
		c *= mix(0.72, 1.12, smoothstep(0.42, 0.50, raute)) * (0.85 + 0.3 * korn);
	}

	// Ruß setzt sich über der Rauchgrenze ab und zieht über dem Brandherd als Keil nach unten.
	float keil = exp(-length((ort - herd).xz) * 0.55);
	float unten = russgrenze - keil * 0.9 + (grob - 0.5) * 0.55;
	float belag = russ * smoothstep(unten - 0.12, unten + 0.55, ort.y);
	belag = max(belag, russ * 0.42 * (0.6 + 0.8 * grob));
	c = mix(c, vec3(0.022, 0.020, 0.018), clamp(belag, 0.0, 0.95));

	// Verkohlung: erst bräunt das Material, dann wird es schwarz und rissig. In den Rissen glimmt es, solange es brennt.
	float fleck = mix(fein, texture(rauschen, p * 0.55 + ort.y * 0.4).g, 0.4);
	float gebraeunt = smoothstep(0.0, 0.45, verkohlt + (fleck - 0.5) * 0.5) * step(0.001, verkohlt);
	float kohle = smoothstep(0.25, 0.80, verkohlt + (fleck - 0.5) * 0.55);
	float risse = 1.0 - smoothstep(0.0, 0.035, abs(texture(rauschen, p * 1.6 + ort.y).r - 0.5));
	c = mix(c, c * vec3(0.34, 0.24, 0.17), gebraeunt);
	c = mix(c, mix(vec3(0.020, 0.018, 0.017), vec3(0.075, 0.072, 0.070), smoothstep(0.55, 0.85, korn) * 0.7), kohle);
	rau = mix(rau, 0.95, max(kohle, belag * 0.6));
	float puls = 0.6 + 0.4 * sin(TIME * 2.3 + fleck * 21.0);
	float glimmt = risse * smoothstep(0.42, 0.68, texture(rauschen, p * 0.8 + 0.3).r);
	EMISSION = vec3(1.0, 0.24, 0.03) * kohle * glimmt * (brennt * 1.3 + glut * puls * 2.2);

	float pfuetze = richtung.y > 0.5 ? smoothstep(1.0 - nass, 1.25 - nass, grob + 0.25) * step(0.01, nass) : nass * 0.35;
	c *= 1.0 - 0.35 * pfuetze;
	rau = mix(rau, 0.10, pfuetze);

	// Hohe Wände verschwinden oberhalb der Rauchgrenze im Rauch.
	float dunst = rauch * smoothstep(rauchgrenze - 0.10, rauchgrenze + 0.45, ort.y + (texture(rauschen, p * 0.35 + vec2(TIME * 0.02, 0.0)).r - 0.5) * 0.5);
	c = mix(c, vec3(0.055, 0.050, 0.047), dunst * 0.85);
	ALBEDO = c;
	ROUGHNESS = rau;
	SPECULAR = mix(0.30, 0.6, pfuetze);
}
