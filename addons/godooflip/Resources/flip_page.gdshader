// godooflip: the turning page (brief godooflip §4.2). The bend is in flip_bend.gdshaderinc.
shader_type canvas_item;

#include "res://addons/godooflip/Resources/flip_bend.gdshaderinc"

uniform sampler2D front_texture : source_color, filter_linear, repeat_disable;
uniform sampler2D back_texture : source_color, filter_linear, repeat_disable;
uniform float lift = 0.15;      // TurnShape.Lift
uniform vec2 stack_from_to = vec2(0.0); // stack height (px on screen) the sheet lifts off and lands on

// Shading (brief §4.2). All off by default; FlipBook sets them from FlipBookStyle.
uniform sampler2D spine_shadow : source_color, filter_linear, repeat_disable; // spine (0) to band edge (1), alpha = darkness
uniform float spine_shadow_width = 0.0; // share of the page width; 0 turns it off
uniform float curl_shading = 0.0;       // strength
uniform float light_angle = 0.0;        // radians from the viewer, towards the right page

varying float cos_phi;
varying float sin_phi;
varying float air; // sin(pi * row progress): 0 at rest, 1 mid-turn

void vertex() {
	float phi, r;
	vec2 xz = bend(UV, phi, r);
	// Lifts off the top of one stack and lands on the other (brief §4.1 Thickness).
	float stack = mix(stack_from_to.x, stack_from_to.y, r);
	VERTEX = vec2(xz.x + hinge_x(r), UV.y * page_size.y - lift * xz.y - stack);
	cos_phi = cos(phi);
	sin_phi = sin(phi);
	air = sin(PI * r);
}

void fragment() {
	vec4 colour = cos_phi > 0.0
		? texture(front_texture, UV)
		: texture(back_texture, vec2(1.0 - UV.x, UV.y));

	// Curl shading: the surface normal in the turning plane is (-sin phi, cos phi), the light comes from
	// light_angle off the viewer. Relative to a flat page, so a landed page matches the resting ones.
	vec2 normal = vec2(-sin_phi, cos_phi);
	vec2 light = vec2(sin(light_angle), cos(light_angle));
	colour.rgb *= max(1.0 + curl_shading * (abs(dot(normal, light)) - abs(light.y)), 0.0);

	// Spine shadow: a band along the spine edge (UV.x = 0 on both faces) while the page is in the air.
	if (spine_shadow_width > 0.0 && UV.x < spine_shadow_width) {
		vec4 shade = texture(spine_shadow, vec2(UV.x / spine_shadow_width, 0.5));
		colour.rgb = mix(colour.rgb, shade.rgb, shade.a * air);
	}
	COLOR = colour;
}
