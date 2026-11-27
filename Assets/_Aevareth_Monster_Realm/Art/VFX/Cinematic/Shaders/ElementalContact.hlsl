#ifndef AEVARETH_ELEMENTAL_CONTACT_INCLUDED
#define AEVARETH_ELEMENTAL_CONTACT_INCLUDED

// Distances are in billboard space (-1..1). A derivative-width edge keeps
// the thinnest veins and glints stable as rear-plane particles get smaller.
float ContactInk(float distance)
{
    float edge = clamp(fwidth(distance), 0.009, 0.20);
    return 1.0 - smoothstep(-edge, edge, distance);
}

float ContactSegment(float2 p, float2 a, float2 b)
{
    float2 ab = b - a;
    return length(p - a - ab * saturate(dot(p - a, ab) / dot(ab, ab)));
}

void ElementalContact_float(float4 ParticleUV, float4 Tint, float Motif, out float3 Color, out float Alpha)
{
    float2 p = ParticleUV.xy * 2.0 - 1.0;
    float age = saturate(ParticleUV.z);
    float radius = length(p);
    float2 n = p / max(radius, .001);
    float ink = 0;
    float light = 0;
    float shade = .83;

    // The profile is constant for a complete draw. The outer ring is broken
    // only on its inner echo; the contact remains readable on small screens.
    [branch] if (Motif < .5) // Wave
    {
        float rim = lerp(.59, .83, age);
        float thickness = lerp(.066, .022, age);
        float slope = dot(n, normalize(float2(.65 - age * .4, .8)));
        ink = ContactInk(abs(radius - rim) - thickness) * (.50 + .50 * abs(slope));
        ink += .32 * ContactInk(abs(radius - rim + .14) - .023) * smoothstep(.28, .78, abs(n.x - .20 * n.y));
        light = .20 * saturate(slope);
    }
    else if (Motif < 1.5) // Guard: an interrupted inner seam folded around a six-sided edge.
    {
        float2 a = abs(p);
        float panel = max(a.x, dot(a, float2(.5, .8660254)));
        float rim = lerp(.60, .78, age);
        ink = ContactInk(abs(panel - rim) - .045);
        ink += .30 * ContactInk(abs(panel - rim + .13) - .024) * smoothstep(.1, .5, abs(n.y));
        light = .21 * saturate(n.y - n.x * .45);
    }
    else if (Motif < 2.5) // Glint: lens-shaped nucleus with unequal crossed rays.
    {
        float2 a = abs(p);
        float rays = min(a.x + .16 * a.y - .15, a.y + .075 * a.x - .072);
        ink = max(ContactInk(rays) * saturate(1.0 - radius), .35 * saturate(1.0 - radius * 2.4));
        light = .38 * saturate(1 - radius * 1.7);
    }
    else if (Motif < 3.5) // Leaf: a bowed midrib cuts through a tapered lamina.
    {
        float x = p.x - .17 * (1 - p.y * p.y);
        float width = .50 * max(0.0, 1.0 - abs(p.y / .88)) * (1.12 + .24 * p.y);
        ink = ContactInk(max(abs(x) - width, abs(p.y) - .88));
        light = .19 * ContactInk(abs(x + .055 * p.y) - .022) + .13 * smoothstep(.01, .25, x);
    }
    else if (Motif < 4.5) // Water: pearly lip at the shoulder, a clear belly and a tapered neck.
    {
        float2 q = float2(p.x / max(.28, .70 - .40 * p.y), (p.y + .02) / .86);
        float d = length(q);
        ink = ContactInk(d - 1) * (.70 + .30 * smoothstep(.62, .91, d));
        light = .42 * ContactInk(abs(d - .70) - .075) * smoothstep(.1, .65, q.y - q.x);
        shade = .91;
    }
    else if (Motif < 5.5) // Fire: a swept tongue opening around a smaller amber core.
    {
        float y = (p.y + .9) / 1.8;
        float x = p.x - .46 * y * y + .10;
        float width = .87 * sqrt(saturate(y)) * (1 - saturate(y)) * 1.65;
        ink = ContactInk(max(abs(x) - width, abs(p.y) - .90));
        light = .48 * saturate(1.0 - abs(x + .08) / max(.04, width)) * (1.0 - y);
    }
    else if (Motif < 6.5) // Air: two offset tapered slipstreams.
    {
        float taper = saturate(1 - p.x * p.x / .83);
        float bend = p.y - .49 * p.x * p.x + .12 * p.x;
        ink = ContactInk(max(abs(bend) - .145 * taper, abs(p.x) - .91));
        ink += .46 * ContactInk(max(abs(bend + .23) - .053 * taper, abs(p.x + .14) - .62));
        light = .23 * smoothstep(-.04, .10, bend);
    }
    else if (Motif < 7.5) // Electric: a kinked filament and a short bifurcation.
    {
        float d = min(ContactSegment(p, float2(-.36, -.86), float2(.17, -.10)),
                      ContactSegment(p, float2(.17, -.10), float2(-.17, .08)));
        d = min(d, ContactSegment(p, float2(-.17, .08), float2(.38, .87)));
        float branchTip = ContactSegment(p, float2(-.10, .18), float2(-.50, .40));
        ink = max(ContactInk(d - .053), .68 * ContactInk(branchTip - .032));
        light = .36 * ContactInk(d - .021);
    }
    else if (Motif < 8.5) // Ice: asymmetric cleavage and two contrasting facets.
    {
        float x = p.x - .14 * p.y;
        float d = max(abs(x) * 1.8 + abs(p.y) * .93 - .86, -p.y - .61 - x * .32);
        ink = ContactInk(d);
        light = .32 * smoothstep(-.05, .035, x + .16 * p.y) + .16 * ContactInk(abs(d + .07) - .029);
        shade = .78;
    }
    else if (Motif < 9.5) // Light: a cut four-point star with a small luminous heart.
    {
        float2 a = sqrt(abs(float2(p.x * 1.35, p.y)));
        float d = a.x + a.y - .95;
        ink = ContactInk(d);
        light = .38 * saturate(1.0 - radius * 1.9);
    }
    else if (Motif < 10.5) // Dark: a hooked, notched shadow quill.
    {
        float x = p.x - .34 * p.y * p.y + .08;
        float barbs = .14 * saturate(1 - abs(p.y - .12) * 8) + .10 * saturate(1 - abs(p.y + .25) * 12);
        float d = max(max(x + barbs, -x) - .44 * (1 - abs(p.y) / .88), abs(p.y) - .88);
        ink = ContactInk(d);
        light = .12 * ContactInk(abs(x + .06 * p.y) - .035);
        shade = .72;
    }
    else if (Motif < 11.5) // Poison: a vesicle with two smaller spores at its shoulder.
    {
        float core = length(p - float2(-.12, -.10)) - .48;
        float bud = length(p - float2(.46, .34)) - .20;
        float spore = length(p - float2(-.29, .60)) - .11;
        float d = min(core, min(bud, spore));
        ink = ContactInk(d) * (.64 + .36 * smoothstep(-.21, -.03, d));
        light = .34 * ContactInk(length(p - float2(-.27, .06)) - .10);
    }
    else if (Motif < 12.5) // Psychic: a broken orbit with one satellite.
    {
        float2 q = float2(p.x + .33 * p.y, p.y * 1.50);
        float d = abs(length(q) - .65) - .067;
        ink = ContactInk(max(d, min(.38 - q.x, q.y - .20)));
        ink = max(ink, ContactInk(length(q - float2(.62, .46)) - .13));
        light = .24 * smoothstep(-.1, .7, q.y);
    }
    else if (Motif < 13.5) // Land: an off-centre, chamfered clod with a fault line.
    {
        float d = max(max(abs(p.x + .18 * p.y) - .58, abs(p.y - p.x * .25) - .67),
                      max(p.x + p.y - .83, -.67 - p.x - p.y));
        ink = ContactInk(d);
        light = .24 * smoothstep(-.06, .04, p.y - p.x * .27 - .13);
        shade = .69;
    }
    else if (Motif < 14.5) // Dragonic: a bevelled, overlapping heraldic scale.
    {
        float d = max(abs(p.x) + max(.63 * p.y - .22, -.72 * p.y) - .63, abs(p.y - .02) - .71);
        ink = ContactInk(d);
        light = .25 * ContactInk(abs(abs(p.x) + .70 * p.y - .23) - .066)
              + .10 * saturate(p.y + .5);
    }
    else // Mythic: two folded strips weave around a negative-space diamond.
    {
        float a = abs(p.x + .43 * p.y);
        float b = abs(p.x - .55 * p.y - .11);
        float d = max(min(abs(a - .22) - .068, b - .071), abs(p.y) - .76);
        ink = ContactInk(d);
        light = .28 * smoothstep(.02, .10, a - b);
    }
    Color = lerp(Tint.rgb * shade, Tint.rgb + (1.0 - Tint.rgb) * .72, saturate(light));
    Alpha = saturate(ink) * Tint.a * (1.0 - smoothstep(.82, 1.0, age));
}

#endif
