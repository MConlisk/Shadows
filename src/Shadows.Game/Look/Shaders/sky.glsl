// The sky over corrupted land: a slow black boil with lightning going about inside it.
//
// Map: as for the land, of which only how far gone the top row is matters. Size, Grid, When: likewise.

void main()
{
    vec2 pixel = floor(uv * Size.xy);
    vec2 square = (pixel + 0.5 + Grid.xy) / Grid.zw;
    float gone = smoothstep(0.0, 0.8, texture2D(Map, vec2(square.x, 0.0)).r);
    vec2 p = vec2((pixel.x + Size.z * 0.3) / 70.0, pixel.y / 38.0);
    float t = When.x * 0.05;
    float cloud = noise(p + t) * 0.55 + noise(p * 2.3 - t * 1.7) * 0.3 + noise(p * 5.1 + t * 3.0) * 0.15;
    vec3 colour = mix(vec3(0.02, 0.0, 0.045), vec3(0.17, 0.04, 0.32), smoothstep(0.35, 0.8, cloud));
    // It is lit up from within now and then, never for long.
    float beat = floor(When.x * 0.8);
    vec2 where = vec2(hash(vec2(beat, 3.0)), hash(vec2(beat, 8.0)) * 0.45) * Size.xy;
    float flash = step(0.55, hash(vec2(beat, 1.0))) * step(0.35, hash(vec2(floor(When.x * 22.0), beat))) * pow(1.0 - fract(When.x * 0.8), 2.0);
    float near = exp(-dot(pixel - where, pixel - where) / 7000.0);
    colour += vec3(0.08, 0.55, 0.16) * near * flash * (0.4 + cloud);
    colour += vec3(0.35, 1.0, 0.42) * streaks(p * 1.7, When.x, 0.028) * near * flash * 1.6;
    gl_FragColor = vec4(colour, 1.0) * gone * ink;
}
