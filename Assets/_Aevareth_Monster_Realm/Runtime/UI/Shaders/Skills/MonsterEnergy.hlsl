#ifndef AEVARETH_MONSTER_ENERGY_INCLUDED
#define AEVARETH_MONSTER_ENERGY_INCLUDED

// Five sprite taps, procedural energy, no noise textures, scene-color/depth reads or extra passes.
void MonsterEnergy_float(UnityTexture2D Sprite, float2 UV, float4 Primary, float4 Secondary,
    float4 Data, float4 Motion, float4 Frame, float Mode, out float3 Color, out float Alpha)
{
    float clock = Motion.x;
    float phase = Data.z;
    float pattern = Data.y;
    float hit = Data.w;
    Color = lerp(Primary.rgb, Secondary.rgb, .32 + .25 * sin(clock * 1.6 + phase));
    Alpha = 0;
    if (Mode < .5)
    {
        // SpriteRenderer supplies the atlas. Reading mip zero keeps the rim pixel-accurate
        // without enabling per-texture properties unsupported by the 2D SRP batcher.
        uint width, height;
        Sprite.tex.GetDimensions(width, height);
        float2 pixel = rcp(max(float2(width, height), 1.0));
        float2 texel = max(pixel * 2.5, fwidth(UV) * 1.75);
        float2 lo = Frame.xy + pixel * .5;
        float2 hi = Frame.zw - pixel * .5;
        float a = SAMPLE_TEXTURE2D(Sprite.tex, Sprite.samplerstate, UV).a;
        float l = SAMPLE_TEXTURE2D(Sprite.tex, Sprite.samplerstate, clamp(UV - float2(texel.x, 0), lo, hi)).a;
        float r = SAMPLE_TEXTURE2D(Sprite.tex, Sprite.samplerstate, clamp(UV + float2(texel.x, 0), lo, hi)).a;
        float b = SAMPLE_TEXTURE2D(Sprite.tex, Sprite.samplerstate, clamp(UV - float2(0, texel.y), lo, hi)).a;
        float t = SAMPLE_TEXTURE2D(Sprite.tex, Sprite.samplerstate, clamp(UV + float2(0, texel.y), lo, hi)).a;
        float outer = saturate(max(max(l, r), max(b, t)) - a);
        float inner = saturate(a - min(min(l, r), min(b, t)));
        float2 local = (UV - Frame.xy) / max(Frame.zw - Frame.xy, .001);
        float sweep = pow(saturate(1 - abs(frac(local.y * 1.1 - clock * .23 + phase) - .5) * 8), 3);
        float marks = .6 + .4 * sin(local.x * (pattern > .5 && pattern < 1.5 ? 70 : 20) + local.y * 18 + clock * 2);
        // Broad fill is deliberately quiet: the original sprite and cast opacity remain readable.
        Alpha = (outer * .85 + inner * .55 + a * sweep * .12 * marks + a * hit * .09) * Motion.y * Data.x;
        Color = lerp(Color, Secondary.rgb, sweep * .55 + hit * .4);
        return;
    }

    float2 p = UV * 2 - 1;
    float radius = length(p);
    float angle = atan2(p.y, p.x);
    float rim = 1 - smoothstep(.018, .055, abs(radius - .79 - hit * .045));
    float field = 0;
    if (pattern < .5) // Bloom: three climbing leaf ribbons and a soft, breathing perimeter.
    {
        float wave = sin(angle * 3 - clock * 1.5 + phase + p.y * 6);
        field = pow(saturate(wave), 7) * (1 - smoothstep(.045, .13, abs(radius - .75 + sin(p.y * 8 + clock) * .055)));
        field += rim * .3;
    }
    else if (pattern < 1.5) // Thornbind / weakening: angular, counter-rotating broken chains.
    {
        float teeth = abs(sin(angle * 7 + phase - clock * .55));
        field = (1 - smoothstep(.016, .05, abs(radius - .72 - teeth * .09))) * (.25 + .75 * step(.25, sin(angle * 10 + clock)));
        field += (1 - smoothstep(.012, .04, abs(p.x + sin(p.y * 14 + clock) * .11))) * smoothstep(.72, .93, abs(p.y)) * .4;
    }
    else if (pattern < 2.5) // Barrier: faceted shell, moving hex seams and a restrained absorb pulse.
    {
        float sector = floor((angle + 3.14159) / 1.0472);
        float facet = cos(angle - (sector * 1.0472 - 2.61799));
        float shell = 1 - smoothstep(.015, .045, abs(radius * facet - .73));
        float2 grid = p * float2(10, 6);
        grid.x += floor(grid.y) * .5;
        float seams = pow(1 - min(abs(frac(grid.x) - .5), abs(frac(grid.y) - .5)) * 2, 18);
        field = shell * .85 + seams * smoothstep(.56, .86, radius) * .18 + rim * hit;
    }
    else if (pattern < 3.5) // Renewal: orbiting arcs and small constellation nodes.
    {
        float arc = pow(saturate(sin(angle * 2 + clock * 1.5 + phase)), 5);
        field = rim * arc + (1 - smoothstep(.016, .04, abs(radius - .62))) * (1 - arc) * .45;
        field += pow(saturate(cos(angle * 6 - clock)), 24) * rim * .7;
    }
    else if (pattern < 4.5) // Purification: an outward cleansing wave with a lifted light veil.
    {
        float sweep = frac(clock * .35 + phase);
        field = (1 - smoothstep(.015, .07, abs(radius - .4 - sweep * .47))) * sin(sweep * 3.14159);
        field += rim * .25 + pow(saturate(sin(p.x * 20 + clock)), 12) * smoothstep(.8, 1, abs(p.y)) * .3;
    }
    else if (pattern < 5.5) // Revival: divergent feather arcs rising on either side of the body.
    {
        float wing = abs(p.x) - (.48 + (p.y + .5) * .23 + sin(p.y * 15 - clock * 2) * .045);
        field = (1 - smoothstep(.018, .075, abs(wing))) * smoothstep(-.8, -.3, p.y) * (1 - smoothstep(.65, .95, p.y));
        field += rim * .3;
    }
    else // Empowerment: upward tongues and embers, no full-body opaque flame.
    {
        float tongues = sin(angle * 5 - clock * 2 + phase) * .05 + sin(angle * 9 + clock) * .025;
        field = (1 - smoothstep(.02, .09, abs(radius - .77 - tongues))) * (.45 + .55 * saturate(p.y + .5));
    }
    float edge = 1 - smoothstep(.93, 1, radius);
    float dissolve = smoothstep(1 - Motion.w - .08, 1 - Motion.w + .08, UV.y + .1 * sin(UV.x * 16 + phase));
    Alpha = saturate(field) * edge * Data.x * Motion.z * dissolve;
}
#endif
