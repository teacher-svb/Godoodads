// godooflip: the turning page (brief godooflip §4.2).
// The vertex step copies Core/PageBend.cs exactly; that class and its tests are the reference.
// A row leaves the spine at angle theta0 and bends at rate k: phi(s) = theta0 + k*s, a circular arc,
// written with sin(b)/b and (1 - cos b)/b for b = k*s so there is no division by k.
shader_type canvas_item;

uniform sampler2D front_texture : source_color, filter_linear, repeat_disable;
uniform sampler2D back_texture : source_color, filter_linear, repeat_disable;
uniform vec2 page_size = vec2(400.0, 560.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform bool backward = false;
uniform float peak_bend = 1.2;  // TurnShape.PeakBend, radians over the page width at mid-turn
uniform float row_delay = 0.3;  // TurnShape.RowDelay, clamped to 0.9
uniform int curl = 0;           // CurlMode: 0 top first, 1 bottom first, 2 straight
uniform float lift = 0.15;      // TurnShape.Lift

varying float cos_phi;

float sinc(float x) {
	return abs(x) < 1e-3 ? 1.0 - x * x / 6.0 : sin(x) / x;
}

// PageBend.RowProgress
float row_progress(float p, float row) {
	if (curl == 2) {
		return clamp(p, 0.0, 1.0);
	}
	float delay = clamp(row_delay, 0.0, 0.9);
	float lag = curl == 0 ? row : 1.0 - row;
	return clamp((p - delay * lag) / (1.0 - delay), 0.0, 1.0);
}

void vertex() {
	// PageBend.Project
	float r = row_progress(progress, UV.y);
	float bend = peak_bend * sin(PI * r) / page_size.x;   // PageBend.Pose
	float theta0 = backward ? PI * (1.0 - r) : PI * r;
	float k = backward ? bend : -bend;
	float s = UV.x * page_size.x;
	float b = k * s;                                       // PageBend.Point
	float sb = sinc(b);
	float versine = sin(b * 0.5) * sinc(b * 0.5);
	float c = cos(theta0);
	float n = sin(theta0);
	vec2 xz = s * vec2(c * sb - n * versine, c * versine + n * sb);
	VERTEX = vec2(xz.x, UV.y * page_size.y - lift * xz.y);
	cos_phi = cos(theta0 + b);
}

void fragment() {
	COLOR = cos_phi > 0.0
		? texture(front_texture, UV)
		: texture(back_texture, vec2(1.0 - UV.x, UV.y));
}
