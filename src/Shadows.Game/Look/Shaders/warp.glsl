// The ripple through shadow when a new dimension has taken the whole view.
//
// Land: the picture already drawn.
// When: x seconds since it began, y seconds it lasts.
// Place: xy where the walker is on the picture, zw the picture's size in units.

float shine(vec2 at)
{
    vec3 colour = texture2D(Land, clamp(at, vec2(0.0), vec2(1.0))).rgb;
    return dot(colour, vec3(0.30, 0.59, 0.11));
}

void main()
{
    float t = clamp(When.x / When.y, 0.0, 1.0);
    float left = 1.0 - t;
    // The front runs out from the walker, past the edges of the picture.
    vec2 ratio = vec2(Place.z / Place.w, 1.0);
    vec2 away = (uv - Place.xy) * ratio;
    float span = length(away);
    vec2 side = span > 0.0001 ? away / span : vec2(0.0);
    vec2 across = side / ratio;
    float front = 1.5 * (1.0 - left * left);
    float wave = (span - front) / (0.10 + 0.10 * left);
    float band = exp(-wave * wave);

    // The picture buckles under the front, with the colours pulled apart a little.
    vec2 bend = uv + across * (band * 0.05 + sin((span - front) * 46.0) * band * 0.012) * left;
    vec2 split = across * band * 0.02 * left;
    vec3 colour = vec3(
        texture2D(Land, clamp(bend + split, vec2(0.0), vec2(1.0))).r,
        texture2D(Land, clamp(bend, vec2(0.0), vec2(1.0))).g,
        texture2D(Land, clamp(bend - split, vec2(0.0), vec2(1.0))).b);

    // What the front passes over shines along its edges, so what has changed stands out.
    vec2 texel = vec2(1.5 / Place.z, 1.5 / Place.w);
    float edge = abs(shine(bend + vec2(texel.x, 0.0)) - shine(bend - vec2(texel.x, 0.0)))
               + abs(shine(bend + vec2(0.0, texel.y)) - shine(bend - vec2(0.0, texel.y)));
    float glow = band * (0.22 + 1.8 * clamp(edge, 0.0, 1.0)) * left + 0.08 * left * left;
    colour += vec3(1.0, 0.86, 0.58) * glow;

    // A shade of shadow lies in the wave, so that it shows even over pale country.
    colour = mix(colour, colour * vec3(0.82, 0.78, 1.12) + vec3(0.05, 0.03, 0.11), band * 0.45 * left);
    gl_FragColor = vec4(min(colour, vec3(1.0)), 1.0) * ink;
}
