shader_type canvas_item;

// Colours a biome with slow noise, so it gets darker and lighter areas instead of one flat colour.
// The noise is read at the position in the world, so the shading runs smoothly across the tiles.

uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 dark : source_color = vec4(0.2, 0.2, 0.2, 1.0);  // colour of the dark areas
uniform vec4 light : source_color = vec4(0.8, 0.8, 0.8, 1.0); // colour of the light areas
uniform float strength : hint_range(0.0, 1.0) = 0.5;          // 0 = no shading
uniform float steps : hint_range(0.0, 12.0, 1.0) = 0.0;       // 0 = smooth, otherwise the number of shades
uniform vec2 size = vec2(5000.0, 5000.0);                     // size of the areas, in pixels. Uneven = stretched
uniform bool green_only = false; // for Grass.png, which has dirt painted around the grass
uniform vec2 offset;             // set by World.cs from the seed

varying vec2 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 spot = (floor(world / 4.0) * 4.0) / size + offset; // blocks of 4 pixels, to match the pixel art
	float n = texture(noise, spot).r * 0.7 + texture(noise, spot * 3.3).r * 0.3; // big areas + small variation
	n = smoothstep(0.2, 0.8, n);
	if (steps > 0.0) n = floor(n * steps + 0.5) / steps;

	if (!green_only || COLOR.g > COLOR.r) {
		vec3 target = n < 0.5 ? dark.rgb : light.rgb;
		COLOR.rgb = mix(COLOR.rgb, target, abs(n - 0.5) * 2.0 * strength);
	}
}
