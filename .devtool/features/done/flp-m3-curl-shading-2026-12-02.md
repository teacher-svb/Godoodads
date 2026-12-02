---
id: "flp-m3-curl-shading-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:33:59.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:10.957Z"
labels: ["v1.0.0", "m3", "runtime", "resources"]
order: "Zu"
---
# FLP M3: Curl shading

Board request (not in the brief before M3; brief §4.2 updated): the turning page is lit by its bend so the curl reads as 3D. The surface normal in the turning plane is (−sin φ, cos φ); with a light direction tilted by an angle α from the viewer, brightness = mix(1, |dot(n, L)|, strength), the same on both faces. A flat page (φ = 0 or π) with α = 0 is unshaded, so a landed page matches the resting pages. Style: `CurlShading` (strength) and `LightAngle`.

Files: `Resources/flip_page.gdshader`, `Resources/FlipBookStyle.cs`, `Runtime/TurningPage.cs`.

## Acceptance
- Unshaded at rest with α = 0; darker where the page stands up (windowed shader check).
- Looks right in the test bench (manual check).

## Result
- **Formula changed from the card:** brightness = max(1 + s·(|n·L| − cos α), 0) instead of mix(1, |n·L|, s). With α ≠ 0 the card's formula shades a flat page by cos α, so a landed page would jump to the unshaded resting page. Relative to a flat page, the landed page matches at any α; a page standing up darkens, one tilted towards the light brightens a little. Brief §4.2 updated.
- `flip_page.gdshader`: vertex passes sin φ next to cos φ; `curl_shading` and `light_angle` uniforms, off by default. `FlipBookStyle`: `CurlShading` (0.4), `LightAngle` (25°, shown in degrees). Set per turn with the spine shadow.
- Windowed `shader_check.tscn`: at rest no shading (with α = 25°); at p = 0.5 with α = 0 every sampled pixel is 1 + s·(|cos φ| − 1) from Core within 0.06. All checks pass.
- **Manual check:** look in the test bench.
- Board checked it in the test bench and approved it on 2026-12-02.
