shader_type canvas_item;

// The sea, drawn on top of the dirt. Foam lines roll in, climb onto the land, and slide back leaving it wet.

uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 foam : source_color = vec4(0.80, 0.91, 0.96, 1.0); // colour of the foam
uniform float strength : hint_range(0.0, 1.0) = 0.7;  // how visible the foam is, 0 = none
uniform float width : hint_range(0.5, 8.0) = 3.5;     // how far from the land the waves start, in tiles
uniform float spacing : hint_range(0.3, 4.0) = 1.3;   // distance between two waves, in tiles
uniform float speed : hint_range(0.0, 2.0) = 0.25;    // waves per second that reach the land
uniform float wobble : hint_range(0.0, 3.0) = 1.1;    // how uneven the lines are, 0 = exactly along the land
uniform float sway : hint_range(0.0, 8.0) = 2.0;      // how far the drawn waves move, in pixels
uniform float reach : hint_range(0.0, 1.5) = 0.9;     // how far the waves climb onto the land, in tiles
uniform float wet : hint_range(0.0, 1.0) = 0.4;       // how dark the land is where the water just was

uniform sampler2D shore_map : repeat_disable, filter_linear; // distance to the waterline, set by World.cs
uniform float map_size = 32768.0;                            // in pixels, set by World.cs

const float CALM = 0.3; // the water always covers this much of the land, which hides the square edge of the tiles

varying vec2 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 move = round(sin(TIME * 0.9 + world.yx * 0.015) * sway);
	vec4 sea = texture(TEXTURE, UV + move * TEXTURE_PIXEL_SIZE);

	vec2 spot = floor(world / 2.0) * 2.0; // blocks of 2 pixels, to match the pixel art
	float bend = texture(noise, spot / 1400.0 + TIME * 0.004).r - 0.5;
	float gaps = texture(noise, spot / 500.0 - TIME * 0.01).r;
	float tiles = texture(shore_map, spot / map_size).r * 10.0 - 2.0; // above 0 = sea, below 0 = land

	// Out at sea: a line sits where the wave is almost 1. Adding time moves that place towards the land.
	float near = 1.0 - clamp(tiles / width, 0.0, 1.0); // 1 = at the land, 0 = open sea
	float beat = bend * wobble / spacing + TIME * speed;
	float line = step(1.0 - 0.28 * near, fract(tiles / spacing + beat)) * step(0.42, gaps + near * 0.12) * near;

	// On the land: when a line arrives (beat is a whole number) the water climbs fast, then slides back slowly.
	float since = fract(beat);
	float climb = smoothstep(0.0, 0.3, since) * (1.0 - smoothstep(0.3, 1.0, since));
	float highest = CALM + reach * clamp(gaps * 2.0 - 0.1, 0.3, 1.0);
	float edge = mix(CALM, highest, climb);
	float dry = -tiles - edge; // above 0 = the water does not get here right now

	if (dry > 0.0) {
		COLOR = vec4(0.0, 0.0, 0.0, step(-tiles, highest) * step(0.3, since) * (1.0 - since) * wet);
	} else {
		float front = step(-dry, 0.07 + 0.12 * climb);
		float thin = smoothstep(CALM, CALM + 0.6, -tiles) * 0.45; // shallow water lets the dirt through
		float white = tiles > 0.0 ? max(line, front) : front;
		COLOR = vec4(mix(sea.rgb, foam.rgb, white * strength), mix(1.0 - thin, 1.0, white));
	}
}
