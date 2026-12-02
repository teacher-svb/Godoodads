// godooflip: the shadow the turning page casts on the resting pages (brief godooflip §4.2).
// Same bend as the page, but each point drops onto the book at x + offset * z on its own row.
shader_type canvas_item;

#include "res://addons/godooflip/Resources/flip_bend.gdshaderinc"

uniform vec4 shadow_colour : source_color = vec4(0.0, 0.0, 0.0, 0.0); // alpha is the strength; 0 turns it off
uniform float shadow_offset = 0.3;  // how far the shadow falls beside the page, per unit of height
uniform float shadow_reach = 0.25;  // height (share of the page width) at which the shadow is full
uniform vec2 book_extent = vec2(-1.0, 1.0); // pages under the sheet, in page widths from the spine
uniform vec2 stack_heights = vec2(0.0);     // left and right stacks under the sheet, px on screen

varying vec2 book_position; // in the page node's space: the spine is x = 0, the book y in [0, H]
varying float height;

// Where along the row (as u) the shadow turns back on itself, or 1 when it does not. Its x along the row
// has slope cos(phi) + offset*sin(phi) = |.| cos(phi - beta), beta = atan(offset), so it turns back where
// phi = beta + pi/2 + n*pi; the bend spans less than pi over a row, so that happens at most once.
float fold_u(float r) {
	float theta0 = backward ? PI * (1.0 - r) : PI * r;  // as in bend(): PageBend.Pose
	float k = (backward ? 1.0 : -1.0) * peak_bend * sin(PI * r) / page_size.x;
	if (abs(k) < 1e-9) {
		return 1.0;
	}
	float target = atan(shadow_offset) + PI * 0.5;
	for (int n = -2; n <= 1; n++) {
		float s = (target + float(n) * PI - theta0) / k;
		if (s > 0.0 && s < page_size.x) {
			return s / page_size.x;
		}
	}
	return 1.0;
}

void vertex() {
	float phi, r;
	vec2 xz = bend(UV, phi, r);
	// Past the fold the shadow would run back over the part already drawn and darken it twice (canvas
	// items have no max blend): those points stay at the fold, so the folded-back part has no area.
	float fold = fold_u(r);
	if (UV.x > fold) {
		xz = bend(vec2(fold, UV.y), phi, r);
	}
	VERTEX = vec2(xz.x + shadow_offset * xz.y + hinge_x(r), UV.y * page_size.y);
	book_position = VERTEX;
	height = xz.y / page_size.x;
	// On the top page of the stack it falls on.
	VERTEX.y -= VERTEX.x < 0.0 ? stack_heights.x : stack_heights.y;
}

void fragment() {
	float x = book_position.x / page_size.x;
	if (x < book_extent.x || x > book_extent.y || book_position.y < 0.0 || book_position.y > page_size.y) {
		discard; // only on the pages under the sheet
	}
	// Grows with the height, so there is none where the page still touches the book; soft at the edges.
	float soft = smoothstep(0.0, 0.08, UV.y) * smoothstep(1.0, 0.92, UV.y) * smoothstep(1.0, 0.85, UV.x);
	float strength = clamp(height / max(shadow_reach, 1e-3), 0.0, 1.0);
	COLOR = vec4(shadow_colour.rgb, shadow_colour.a * strength * soft);
}
