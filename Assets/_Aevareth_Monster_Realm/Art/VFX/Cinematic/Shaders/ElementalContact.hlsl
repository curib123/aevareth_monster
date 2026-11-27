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

// A thin, directionally lit edge carries the silhouette. The interior transmits
// the monster's detail, with two low-frequency strokes moving along the pigment.
void ContactStroke(float distance, float lip, float facing, float2 p, float age, float seed,
                   out float ink, out float shade, out float light, out float3 temperature)
{
    float2 slope = float2(ddx(distance), ddy(distance));
    float pixel = clamp(abs(slope.x) + abs(slope.y), .012, .12);
    float key = saturate(.5 + .48 * dot(slope, float2(-.52, -.85)) / max(length(slope), .0001));
    float flow = p.x * 8.4 + p.y * 5.2 + seed * 3.4 - age * 2.7;
    float ribbon = .5 + .5 * sin(flow + .75 * sin(p.x * 3.2 - p.y * 4.7 + age * 2.1));
    float plane = 1 - smoothstep(-pixel * .67, pixel * .67, distance);
    float rim = 1 - smoothstep(.004, max(lip * .90, pixel * .83), abs(distance + lip * .35));
    float exterior = saturate(1 - max(distance, 0) / (lip * 2.15 + pixel));
    float paper = .20 + .12 * ribbon + .11 * smoothstep(.55, .92, facing);
    float edge = lerp(.52, .93, key) * (.84 + .16 * ribbon);
    ink = lerp(plane * paper, edge, rim) + (1 - plane) * exterior * exterior * key * .14;
    shade = lerp(.72 + .18 * ribbon, lerp(.38, 1.04, key), rim);
    light = .035 * ribbon + rim * key * (.32 + .25 * saturate(facing));
    temperature = lerp(float3(1, 1, 1), lerp(float3(.90, .95, 1.07), float3(1.07, 1.01, .92), key), rim);
}

void ElementalContact_float(float4 ParticleUV, float4 Tint, float Motif, out float3 Color, out float Alpha)
{
    float2 p = ParticleUV.xy * 2.0 - 1.0;
    float age = saturate(ParticleUV.z);
    float seed = frac(ParticleUV.w);
    float radius = length(p);
    float2 n = p / max(radius, .001);
    float ink = 0;
    float light = 0;
    float shade = .83;
    float3 temperature = 1;

    // The profile is constant for a complete draw. The outer ring is broken
    // only on its inner echo; the contact remains readable on small screens.
    [branch] if (Motif < .5) // Wave
    {
        float rim = lerp(.59, .83, age);
        float thickness = lerp(.066, .022, age);
        float slope = dot(n, normalize(float2(.65 - age * .4, .8)));
        ContactStroke(abs(radius - rim) - thickness - .022, .029, .52 + .48 * slope, p, age, seed, ink, shade, light, temperature);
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
        // The inner bevel retains the incoming elemental hue on pale terrain.
        float seam = ContactInk(abs(panel - rim + .031) - .026);
        float facing = saturate(.5 + .5 * (n.y - n.x * .45));
        shade = lerp(.83, .25, seam * (.94 - .38 * facing));
        light = .21 * saturate(n.y - n.x * .45) * (1 - seam);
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
        float lean = (seed - .5) * .43;
        float2 q = float2((p.x - lean * p.y * p.y) / max(.28, .66 + .12 * seed - .40 * p.y), (p.y + .02) / .86);
        float d = length(q);
        float rim = smoothstep(.67, .95, d);
        float cap = smoothstep(.16, .79, q.y - .77 * q.x);
        float spec = ContactInk(length((q - float2(-.34, .48)) * float2(1.05, 2.1)) - .16);
        float glint = (1 - smoothstep(.03, .14, abs(d - .76))) * cap;
        float bounce = smoothstep(.53, .93, d) * smoothstep(.16, .72, q.x - q.y);
        float meniscus = ContactInk(abs(d - .83) - .10) * smoothstep(-.30, .52, q.x - q.y);
        ink = ContactInk(d - 1) * saturate(.13 + .28 * rim + .25 * glint + .64 * spec + .19 * bounce + .34 * meniscus);
        shade = lerp(.69 + .21 * cap, .19, meniscus);
        light = saturate(.11 * bounce + .41 * glint + .76 * spec) * (1 - .82 * meniscus);
        temperature = float3(.95, 1.01, 1.05);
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
        float fold = ContactInk(abs(bend + .075 * taper) - .065 * taper);
        shade = lerp(.90, .21, fold);
        light = .26 * smoothstep(-.04, .10, bend) * (1 - fold);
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
        float cleavage = x + .16 * p.y;
        float face = smoothstep(-.05, .035, cleavage);
        float seam = ContactInk(abs(cleavage + .075) - .056);
        shade = lerp(lerp(.63, .86, face), .18, seam);
        light = (.32 * face + .16 * ContactInk(abs(d + .07) - .029)) * (1 - .80 * seam);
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
        float broad = step(.48, seed);
        float2 q = p * lerp(float2(1.03, .94), float2(.85, 1.17), broad);
        q.x += (seed - .5) * .35 * p.y;
        float chip = max(0, .15 - abs(q.y - lerp(.15, -.37, seed)) * 1.26);
        float d = max(max(abs(q.x + .18 * q.y) - .59, abs(q.y - q.x * .25) - .67),
                      max(q.x + q.y - lerp(.74, .91, seed), -.68 - q.x - q.y));
        d = max(d, q.x + .18 * q.y + chip - .59);
        d = max(d, q.y - q.x * (.77 - seed * .28) - (.63 - broad * .11));
        ink = ContactInk(d);
        float cleave = q.y - q.x * lerp(.48, -.30, broad) - .09 + .10 * abs(q.x + .20);
        float flank = q.x + q.y * lerp(.28, -.64, seed) + .27;
        float cap = smoothstep(-.04, .04, cleave);
        float side = smoothstep(-.04, .04, -flank) * (1 - cap);
        float seam = (1 - smoothstep(.018, .075, abs(cleave))) * saturate(.67 - q.x);
        float grain = .5 + .5 * sin(q.x * 11 + q.y * 8 + seed * 6);
        shade = .49 + .29 * cap + .13 * side + .06 * grain;
        light = .095 * cap + .17 * seam;
        temperature = lerp(float3(.94, .97, 1.06), float3(1.07, 1.01, .93), cap);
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
        ContactStroke(min(spear, min(rim, echo)), .037, .58 + .38 * p.x, p, age, seed, ink, shade, light, temperature);
    }
    else if (Motif < 17.5) // Rake: two foreshortened cuts with unequal bellies and knife-point ends.
    {
        float taper = saturate(1 - p.x * p.x / .85);
        float bow = p.y - (.66 - .17 * age) * p.x * p.x + .20 * p.x + .18;
        float blade = max(abs(bow) - (.19 + .066 * p.x) * taper, abs(p.x) - .92);
        float echoTaper = saturate(1 - abs(p.x + .13) / .66);
        float echo = max(abs(bow + .39 - .07 * p.x) - .082 * echoTaper, abs(p.x + .13) - .66);
        ContactStroke(min(blade, echo), .044, .48 + bow * 2.6 + p.x * .29, p, age, seed, ink, shade, light, temperature);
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
        ContactStroke(d, .036, .57 + p.y * .41 - p.x * .24, p, age, seed, ink, shade, light, temperature);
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
        ContactStroke(d, .037, .54 + .36 * p.y - .15 * p.x, p, age, seed, ink, shade, light, temperature);
    }
    Color = saturate(lerp(Tint.rgb * shade, Tint.rgb + (1.0 - Tint.rgb) * .72, saturate(light)) * temperature);
    Alpha = saturate(ink) * Tint.a * (1.0 - smoothstep(.82, 1.0, age));
}

#endif
