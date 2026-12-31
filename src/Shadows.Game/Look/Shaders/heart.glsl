// The heart of the darkness. It is black, so what there is to see of it is the lightning over it and the glow round it.
//
// Picture: nothing, but there has to be something to draw.
// Ball: x, y: how big the picture is, in pixels. z: from the middle of it to its edge. w: how much of it is left, 0 to 1.
// State: x: seconds. y: how worked up it is, 0 to 1. z: 1 when it has nothing left to defend itself with. w: just hurt, 1 down to 0.

void main()
{
    vec2 p = (floor(uv * Ball.xy) + 0.5 - Ball.xy * 0.5) / Ball.z;
    float far = length(p), t = State.x;
    vec2 way = p / max(far, 0.001);

    // Never quite round: it swells and grows thorns, more of them when it is worked up.
    float edge = 1.0 + 0.10 * (noise(way * 2.2 + t * 0.9) - 0.5) + 0.05 * sin(t * 2.6);
    float thorn = noise(way * 5.5 + vec2(t * 0.35, -t * 0.28));
    edge += (0.28 + 0.4 * State.y) * pow(smoothstep(0.52, 0.95, thorn), 1.5) + 0.05 * noise(way * 14.0 - t * 1.5);
    float inside = 1.0 - smoothstep(edge - 0.05, edge + 0.02, far);

    // Like a ball, so that the lightning goes round it and not across it.
    float deep = sqrt(max(0.0, 1.0 - min(1.0, far * far * 0.8)));
    vec2 over = p / (0.45 + deep) * 1.55 + vec2(t * 0.12, t * 0.05);
    float storm = streaks(over, t * (1.0 + State.y), 0.055 + 0.03 * State.z);
    float pulse = 0.55 + 0.45 * sin(t * (3.0 + 6.0 * State.y) + noise(over * 2.0) * 8.0);
    vec3 green = vec3(0.30, 1.0, 0.36);
    vec3 body = vec3(0.012, 0.0, 0.022) + vec3(0.14, 0.02, 0.28) * pow(clamp(far / edge, 0.0, 1.0), 6.0);
    body += green * storm * (0.35 + storm) * (0.6 + 0.8 * pulse) + vec3(0.7, 1.0, 0.75) * pow(storm, 7.0) * 0.8;
    // Spent, it comes open, and there is something in there.
    body += vec3(0.62, 0.16, 1.0) * State.z * smoothstep(0.75, 0.0, far) * (0.55 + 0.3 * sin(t * 9.0));
    body = mix(body, vec3(0.95, 1.0, 0.95), State.w * 0.75);

    // Arcs that leap off it, a few at a time, each for a moment.
    float arcs = 0.0;
    float beat = floor(t * 7.0);
    for (int n = 0; n < 6; n++)
    {
        float seed = float(n) * 7.3 + beat;
        float lean = hash(vec2(seed, 2.0)) * 6.2832;
        float span = 0.5 + 1.5 * hash(vec2(seed, 5.0)) * (0.5 + State.y);
        vec2 along = vec2(cos(lean), sin(lean));
        float out_ = dot(p, along) - edge * 0.85;
        float off = dot(p, vec2(-along.y, along.x)) + (noise(vec2(out_ * 5.0, seed)) - 0.5) * 0.6 * smoothstep(0.0, 0.5, out_);
        float on = step(0.0, out_) * step(out_, span) * step(0.45, hash(vec2(seed, 9.0)));
        arcs += on * (smoothstep(0.045, 0.0, abs(off)) + 0.30 * exp(-abs(off) * 13.0)) * (1.0 - out_ / span);
    }

    // The black light it gives off, seen in the air.
    float glow = exp(-max(0.0, far - edge) * 1.5) * (0.75 + 0.2 * sin(t * 2.6) + 0.35 * State.y);
    float halo = exp(-max(0.0, far - edge) * 6.0);
    vec3 air = vec3(0.30, 0.05, 0.66) * glow * 0.8 + vec3(0.50, 0.15, 1.0) * halo * 0.55 + green * arcs;
    // Nothing of it is left at the edge of the picture.
    float room = min(Ball.x, Ball.y) * 0.5 / Ball.z;
    air *= 1.0 - smoothstep(room * 0.55, room * 0.98, far);

    // Light adds to what is behind it, and the body hides it.
    gl_FragColor = vec4(mix(air, body, inside), inside) * ink;
}
