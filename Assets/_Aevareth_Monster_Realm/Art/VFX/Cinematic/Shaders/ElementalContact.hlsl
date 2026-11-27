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

// Painted contact strokes have a narrow dark lip and a light-facing interior.
// This preserves the cut against pale feathers, lit scales and dark fur.
void ContactStroke(float distance, float lip, float facing, out float ink, out float shade, out float light)
{
    ink = ContactInk(distance);
    float interior = ContactInk(distance + lip);
    shade = lerp(.26, .98, interior);
    light = interior * lerp(.15, .54, saturate(facing));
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
        ContactStroke(abs(radius - rim) - thickness - .022, .029, .52 + .48 * slope, ink, shade, light);
        ink *= .66 + .34 * abs(slope);
        ink += .32 * ContactInk(abs(radius - rim + .14) - .023) * smoothstep(.28, .78, abs(n.x - .20 * n.y));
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
    else if (Motif < 15.5) // Mythic: two folded strips weave around a negative-space diamond.
    {
        float a = abs(p.x + .43 * p.y);
        float b = abs(p.x - .55 * p.y - .11);
        float d = max(min(abs(a - .22) - .068, b - .071), abs(p.y) - .76);
        ink = ContactInk(d);
        light = .28 * smoothstep(.02, .10, a - b);
    }
    else if (Motif < 16.5) // Pierce: a drawn needle breaks through two swept pressure fronts.
    {
        float front = .43 + .21 * age;
        float ay = abs(p.y);
        float frontX = front - .77 * ay - .44 * ay * ay;
        float taper = saturate(1 - ay / .85);
        float rim = max(abs(p.x - frontX) - .098 * taper, ay - .85);
        float echo = max(abs(p.x - frontX + .28) - .047 * taper, abs(ay - .46) - .25);
        float spear = abs(p.y) + abs(p.x - .03) * .13 - .125;
        ContactStroke(min(spear, min(rim, echo)), .037, .58 + .38 * p.x, ink, shade, light);
    }
    else if (Motif < 17.5) // Rake: two foreshortened cuts with unequal bellies and knife-point ends.
    {
        float taper = saturate(1 - p.x * p.x / .85);
        float bow = p.y - (.66 - .17 * age) * p.x * p.x + .20 * p.x + .18;
        float blade = max(abs(bow) - (.19 + .066 * p.x) * taper, abs(p.x) - .92);
        float echoTaper = saturate(1 - abs(p.x + .13) / .66);
        float echo = max(abs(bow + .39 - .07 * p.x) - .082 * echoTaper, abs(p.x + .13) - .66);
        ContactStroke(min(blade, echo), .044, .48 + bow * 2.6 + p.x * .29, ink, shade, light);
    }
    else if (Motif < 18.5) // Fracture: an uneven shearing fault, two splintering forks and a displaced plate.
    {
        float2 origin = float2(-.04, -.02);
        float2 west = float2(-.35, .29);
        float2 east = float2(.34, .14);
        float fault = min(ContactSegment(p, origin, west), ContactSegment(p, origin, east));
        fault = min(fault, ContactSegment(p, west, float2(-.85, .18)));
        fault = min(fault, ContactSegment(p, east, float2(.85, .39)));
        float fork = min(ContactSegment(p, west, float2(-.58, .66)), ContactSegment(p, east, float2(.58, -.28)));
        float splinter = max(abs(p.x + .15 + .72 * p.y) + .34 * abs(p.y + .25) - .125, abs(p.y + .24) - .39);
        float d = min(fault - lerp(.108, .026, saturate(abs(p.x))), min(fork - .045, splinter));
        ContactStroke(d, .036, .57 + p.y * .41 - p.x * .24, ink, shade, light);
    }
    else // Gather: inward facing stepped seals close around a clear centre.
    {
        float2 q = abs(p);
        float radiusX = lerp(.80, .58, age);
        float2 corner = float2(radiusX, .30);
        float bevel = ContactSegment(q, corner, float2(radiusX - .31, .66));
        float side = ContactSegment(q, float2(radiusX, .12), corner);
        float slot = ContactSegment(q, float2(radiusX - .23, .10), float2(radiusX - .38, .27));
        float d = min(min(bevel, side) - .084, slot - .045);
        ContactStroke(d, .037, .54 + .36 * p.y - .15 * p.x, ink, shade, light);
    }
    Color = lerp(Tint.rgb * shade, Tint.rgb + (1.0 - Tint.rgb) * .72, saturate(light));
    Alpha = saturate(ink) * Tint.a * (1.0 - smoothstep(.82, 1.0, age));
}

#endif
