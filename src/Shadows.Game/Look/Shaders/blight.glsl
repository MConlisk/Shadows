// Lights the land, and has corruption over whatever part of it is corrupted.
//
// Land: everything there is, each in its own colours. Light: how bright it is, a texel to a square.
// Map: also a texel to a square. r: how far gone whatever is there is. g: how black that can go, which for open air is not at all.
//      b: how much black light falls on it. a: how near the ground it is, from 1 on it down to 0 a few squares over it.
// Size: the picture, in units of two pixels, and where its corner is in the world.
// Grid: the first two take a pixel to a place on Light and Map, by adding and then dividing by the last two.
// When: x: seconds.

void main()
{
    vec4 land = texture2D(Land, uv);
    vec2 pixel = floor(uv * Size.xy);
    vec2 at = pixel + Size.zw;
    vec2 square = (pixel + 0.5 + Grid.xy) / Grid.zw;
    vec3 light = texture2D(Light, square).rgb;
    vec4 map = texture2D(Map, square);
    // Ground ends where its squares do. All the rest of it runs from one into the next.
    float solid = texture2D(Map, (floor((floor(uv * Size.xy * 2.0) * 0.5 + 0.25 + Grid.xy) / 8.0) + 0.5) * 8.0 / Grid.zw).g;

    // The edge of it is ragged, and crawls.
    float gone = smoothstep(0.02, 0.4, map.r * 1.25 - 0.45 * noise(at / 11.0 + vec2(0.0, When.x * 0.35)) * (1.0 - map.r));
    float black = clamp(max(map.b, gone * 0.8), 0.0, 1.0);

    vec3 own = land.a > 0.0 ? land.rgb / land.a : vec3(0.0);
    float top = max(own.r, max(own.g, own.b)), low = min(own.r, min(own.g, own.b));
    float strong = top > 0.0 ? (top - low) / top : 0.0;

    // Under a black light nearly everything is a deep violet, pale things shine blue white, and strong colours shine as themselves.
    vec3 vivid = pow(own / max(top, 0.001), vec3(2.2)) * (0.35 + top);
    vec3 pale = vec3(0.70, 0.58, 1.6) * top;
    vec3 shine = mix(pale, vivid, smoothstep(0.25, 0.65, strong)) * smoothstep(0.04, 0.55, top) * (0.65 + 1.3 * map.b);
    vec3 violet = vec3(0.34, 0.07, 0.72) * (0.16 + (1.0 + 2.4 * map.b) * dot(own, vec3(0.4, 0.45, 0.15)));
    vec3 lit = own * light;
    vec3 seen = mix(lit, violet + shine + lit * 0.22, black);

    // The ground itself goes black, with lightning in it.
    float ground = solid * gone;
    float vein = streaks(at / 26.0, When.x, 0.045);
    float pulse = 0.35 + 0.65 * pow(0.5 + 0.5 * sin(When.x * 1.9 + noise(at / 40.0) * 12.0), 3.0);
    vec3 skin = own * vec3(0.10, 0.07, 0.13) + vec3(0.030, 0.008, 0.055) * (0.5 + noise(at / 5.0));
    skin += vec3(0.16, 0.02, 0.30) * smoothstep(0.12, 0.0, abs(noise(at / 26.0) - 0.5)) * 0.35;
    skin += vec3(0.25, 1.0, 0.32) * vein * vein * pulse;
    skin += vec3(0.05, 0.42, 0.12) * smoothstep(0.0, 1.0, vein + 0.35) * pulse * 0.25;
    // Along the face of it, whatever black light there is gets caught.
    skin += vec3(0.42, 0.10, 0.88) * (1.0 - map.g) * (0.35 + 1.5 * map.b);
    seen = mix(seen, skin, clamp(ground * 0.94, 0.0, 1.0));

    // Black tongues of it stand up out of the ground, and a violet mist lies between them.
    float over = map.a * (1.0 - step(0.1, solid)) * gone;
    float tongue = noise(vec2(at.x / 3.5 + sin(at.y / 6.0 + When.x * 1.3) * 0.7, When.x * 0.5 + at.x / 90.0));
    float stands = smoothstep(0.0, 0.10, tongue - 0.43 - (1.0 - map.a) * 0.58) * step(0.001, over);
    float tip = stands * smoothstep(0.75, 0.35, map.a) * step(0.82, hash(vec2(floor(at.x), floor(When.x * 7.0))));
    vec3 mist = vec3(0.34, 0.06, 0.66) * over * over * (0.30 + 0.25 * noise(at / 17.0 + vec2(When.x * 0.4, 0.0)));

    vec3 colour = seen * land.a;
    colour = mix(colour, vec3(0.015, 0.0, 0.03) + vec3(0.2, 1.0, 0.3) * tip, stands * gone);
    float cover = max(land.a, stands * gone);
    gl_FragColor = vec4(colour + mist * (1.0 - 0.6 * stands), max(cover, dot(mist, vec3(0.5)))) * ink;
}
