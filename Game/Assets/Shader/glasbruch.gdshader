shader_type spatial;

// Gesplitterte Scheibe: ein Netz aus Rissen um den Aufprall, in der Mitte zu Krümeln zerfallen.
uniform vec4 treffer[3];
uniform int anzahl = 1;
varying vec3 ort;
varying vec3 seite;

void vertex() {
	ort = VERTEX;
	seite = NORMAL;
}

vec2 zufall(vec2 p) {
	return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453);
}

// Abstand zur nächsten Kante zwischen zwei Scherben. Bei runde > 0 schließt sich das Muster in y.
float kante(vec2 p, float runde) {
	vec2 zelle = floor(p);
	float nah = 9.0;
	float zweit = 9.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 n = zelle + vec2(float(x), float(y));
			vec2 wahl = runde > 0.0 ? vec2(n.x, mod(n.y, runde)) : n;
			float d = length(n + 0.15 + 0.7 * zufall(wahl) - p);
			if (d < nah) {
				zweit = nah;
				nah = d;
			} else if (d < zweit) {
				zweit = d;
			}
		}
	}
	return zweit - nah;
}

void fragment() {
	float weiss = 0.0;
	for (int i = 0; i < anzahl; i++) {
		vec3 d = ort - treffer[i].xyz;
		float reichweite = treffer[i].w;
		float r = length(d);
		if (r > reichweite) {
			continue;
		}
		vec2 p = abs(seite.x) > 0.75 ? vec2(d.z, d.y) : (abs(seite.z) > 0.9 ? vec2(d.x, d.y) : vec2(d.x, d.y * 1.5));
		float weite = max(length(p), 0.02);
		const float strahlen = 22.0;
		vec2 netz = vec2(log(weite) * 3.6, atan(p.y, p.x) / TAU * strahlen);
		float riss = 1.0 - smoothstep(0.02, 0.13, kante(netz, strahlen));
		float kruemel = 1.0 - smoothstep(0.03, 0.20, kante(p * 17.0, 0.0));
		float nah = 1.0 - smoothstep(0.25 * reichweite, reichweite, r);
		float mitte = 1.0 - smoothstep(0.12 * reichweite, 0.45 * reichweite, r);
		weiss = max(weiss, clamp(riss * nah * 0.85 + kruemel * mitte * 0.8 + mitte * 0.22, 0.0, 1.0));
	}
	ALBEDO = mix(vec3(0.014, 0.019, 0.024), vec3(0.62, 0.70, 0.72), weiss);
	ROUGHNESS = mix(0.06, 0.45, weiss);
}
