// What the others share.

float hash(vec2 p)
{
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

// Smooth, from 0 to 1.
float noise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Lightning over a surface: bright along lines that fork and jump. It holds still for a moment and then is somewhere else.
float streaks(vec2 p, float time, float width)
{
    float beat = floor(time * 9.0);
    vec2 jag = vec2(noise(p * 1.9 + beat * 1.7), noise(p * 1.9 + 40.0 - beat * 1.3)) - 0.5;
    vec2 q = p + jag * 0.9 + (vec2(noise(p * 5.0), noise(p * 5.0 + 9.0)) - 0.5) * 0.35;
    float big = abs(noise(q + floor(time * 1.1) * 3.1) - 0.5);
    float fork = abs(noise(q * 2.1 + 17.0 + floor(time * 1.7) * 2.3) - 0.5);
    float line = max(1.0 - big / width, 0.7 - fork / (width * 1.3));
    return clamp(line, 0.0, 1.0);
}
