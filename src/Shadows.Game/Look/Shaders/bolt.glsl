// Lightning, straight down through the middle of the picture, and the warning that comes before it.
//
// Bolt: x, y: how big the picture is, in pixels. z: seconds. w: which of them this is, so that no two are alike.
// Stage: x: 0 while it is only a warning, 1 when it comes down. y: how far through that it is, 0 to 1.

void main()
{
    vec2 pixel = floor(uv * Bolt.xy) + 0.5;
    float up = Bolt.y - pixel.y;
    float beat = floor(Bolt.z * 24.0) + Bolt.w * 13.0;
    float bend = (noise(vec2(pixel.y / 21.0, beat)) - 0.5) * 17.0 + (noise(vec2(pixel.y / 6.0, beat + 50.0)) - 0.5) * 7.0;
    float off = pixel.x - Bolt.x * 0.5 - bend * min(1.0, up / 26.0);
    vec3 green = vec3(0.30, 1.0, 0.36);
    vec3 colour = vec3(0.0);
    if (Stage.x > 0.5)
    {
        float fade = 1.0 - Stage.y * Stage.y;
        colour = green * exp(-abs(off) * 0.26) * 0.9 + vec3(0.42, 0.10, 0.85) * exp(-abs(off) * 0.09) * 0.55 + vec3(0.85, 1.0, 0.9) * smoothstep(2.6, 0.6, abs(off));
        // It splashes over whatever it hits.
        float low = exp(-up / 9.0);
        colour += (green * 0.8 + vec3(0.4, 0.1, 0.8)) * low * exp(-abs(pixel.x - Bolt.x * 0.5) / 11.0);
        colour *= fade;
    }
    else
    {
        // A mark on the ground that closes in, and a thread of light over it.
        float side = abs(pixel.x - Bolt.x * 0.5);
        float ring = smoothstep(1.6, 0.0, abs(side - (3.0 + 15.0 * (1.0 - Stage.y))));
        colour = green * ring * exp(-up / 5.0) * 1.2;
        colour += vec3(0.48, 0.14, 1.0) * exp(-up / 14.0) * smoothstep(20.0, 0.0, side) * (0.35 + 0.65 * Stage.y);
        colour += green * smoothstep(1.2, 0.0, abs(off * 0.8)) * step(0.62, hash(vec2(floor(pixel.y / 5.0), beat))) * Stage.y * 0.65;
    }
    gl_FragColor = vec4(colour * (1.0 - smoothstep(0.8, 1.0, abs(uv.x * 2.0 - 1.0))), 0.0) * ink;
}
