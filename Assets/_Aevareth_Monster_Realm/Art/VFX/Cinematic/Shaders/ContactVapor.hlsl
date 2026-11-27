#ifndef AEVARETH_CONTACT_VAPOR_INCLUDED
#define AEVARETH_CONTACT_VAPOR_INCLUDED

// Two interpolated value-noise samples per pixel. The domain advances with
// each particle's normalized age, so seeking or pausing the cast also pauses
// the billows. Stable per-particle phase keeps neighbouring wisps independent.
float VaporHash(float2 cell)
{
    float3 h = frac(cell.xyx * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float VaporNoise(float2 xy)
{
    float2 cell = floor(xy);
    float2 f = frac(xy);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(VaporHash(cell), VaporHash(cell + float2(1, 0)), f.x),
                lerp(VaporHash(cell + float2(0, 1)), VaporHash(cell + 1), f.x), f.y);
}

void ContactVapor_float(float4 ParticleUV, float4 Tint, float Motif, out float3 Color, out float Alpha)
{
    float2 p = ParticleUV.xy * 2 - 1;
    float age = saturate(ParticleUV.z);
    float phase = frac(ParticleUV.w) * 7.9;
    float2 q = p;
    float scroll, frequency, opacity;
    [branch] if (Motif < .5) // Ground dust: low, broad tumbling banks.
    {
        q.y = (q.y + .04) * 1.42;
        q.x += q.y * (.16 + .12 * age);
        scroll = .58; frequency = 2.7; opacity = .61;
    }
    else if (Motif < 1.5) // Water / ice / air: airy, stretched crosswind.
    {
        q.y = (q.y + .18 * p.x * p.x) * 1.65;
        q.x -= .22 * q.y;
        scroll = .82; frequency = 2.0; opacity = .43;
    }
    else if (Motif < 2.5) // Combustion: a buoyant plume, narrowing into a neck.
    {
        q.x = (q.x - .22 * p.y * age) * (1.28 - .32 * p.y);
        scroll = 1.28; frequency = 3.0; opacity = .66;
    }
    else // Dark, poison and psychic: curled, hollowed veils.
    {
        q.x += .40 * (p.y * p.y - .32) + .13 * p.y * age;
        q.y *= 1.16;
        scroll = .48; frequency = 2.3; opacity = .57;
    }
    float2 flow = float2(phase + age * .27, phase * .43 - age * scroll);
    float cloud = VaporNoise(q * frequency + flow);
    float detail = VaporNoise(float2(q.x - q.y, q.x + q.y) * 3.85 + flow + cloud * .74);
    float billow = cloud * .70 + detail * .30;
    float margin = .71 - length(q) + (billow - .5) * .53;
    float body = smoothstep(-.09, .20, margin);
    float erosion = lerp(.16, .55, age * age);
    float density = body * smoothstep(erosion - .14, erosion + .17, billow);
    if (Motif > 2.5)
        density *= lerp(.25, 1, smoothstep(.14, .58, length(q + float2(.14, .03))));
    // Pigment on the underside and soft reflected light on the upper lobe,
    // leaving the silhouette and palette to the skill's authored gradient.
    float top = saturate(.42 + .36 * q.y + .38 * billow);
    Color = Tint.rgb * lerp(.64, 1.04, top);
    Alpha = density * Tint.a * opacity * (1 - smoothstep(.58, 1, age));
}

#endif
