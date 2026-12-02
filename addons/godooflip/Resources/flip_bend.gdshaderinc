// godooflip: the bend shared by the turning page and its cast shadow (brief godooflip §4.2).
// It copies Core/PageBend.cs exactly; that class and its tests are the reference.
// A row leaves the spine at angle theta0 and bends at rate k: phi(s) = theta0 + k*s, a circular arc,
// written with sin(b)/b and (1 - cos b)/b for b = k*s so there is no division by k.

uniform vec2 page_size = vec2(400.0, 560.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform bool backward = false;
uniform float peak_bend = 1.2;  // TurnShape.PeakBend, radians over the page width at mid-turn
uniform float row_delay = 0.3;  // TurnShape.RowDelay, clamped to 0.9
uniform int curl = 0;           // CurlMode: 0 top first, 1 bottom first, 2 straight
uniform vec2 hinge_from_to = vec2(0.0); // the hinge's x off the middle when the turn starts and lands (covers: their edge of the spine)

// Where the row's hinge is, with row progress r: a cover swings across the spine strip (brief §4.3).
float hinge_x(float r) {
	return mix(hinge_from_to.x, hinge_from_to.y, r);
}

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

// PageBend.Project before the lift: the point at page uv in the turning plane, x from the spine and
// z the height above the book. phi is the bend angle there, r the row's progress.
vec2 bend(vec2 uv, out float phi, out float r) {
	r = row_progress(progress, uv.y);
	float bend_total = peak_bend * sin(PI * r) / page_size.x;  // PageBend.Pose
	float theta0 = backward ? PI * (1.0 - r) : PI * r;
	float k = backward ? bend_total : -bend_total;
	float s = uv.x * page_size.x;
	float b = k * s;                                             // PageBend.Point
	float sb = sinc(b);
	float versine = sin(b * 0.5) * sinc(b * 0.5);
	float c = cos(theta0);
	float n = sin(theta0);
	phi = theta0 + b;
	return s * vec2(c * sb - n * versine, c * versine + n * sb);
}
