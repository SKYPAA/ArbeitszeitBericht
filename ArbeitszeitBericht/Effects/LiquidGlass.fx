// Liquid-glass lens for a rounded rectangle (ps_3_0, WPF ShaderEffect).
//
// The effect is applied to a patch that shows a copy of the content lying beneath it
// (Views/LiveBlurLayer in its "Lens" gate). Inside a bezel along the edge the copy is
// sampled from further in, so the content at the rim looks pulled outward and magnified
// while the centre stays untouched - the "edge lensing" of Apple's glass. Optionally the
// colour channels are displaced slightly differently (chromatic fringe), and a specular
// highlight runs along the rim, brighter towards the light.
//
// Compile with tools/CompileShaders.ps1 (the compiled LiquidGlass.ps is committed and
// built into the assembly as a Resource, so a normal build does not need the compiler).

sampler2D Input : register(s0);

float2 Size            : register(c0);   // size of the patch in device-independent pixels
float  CornerRadius    : register(c1);   // clamped to half the shorter side (a capsule)
float  BezelWidth      : register(c2);   // width of the lensing band along the edge
float  Refraction      : register(c3);   // how far (px) the sample moves inward at the very rim
float  Chroma          : register(c4);   // 0..1, difference in displacement between R and B
float  Specular        : register(c5);   // 0..1, strength of the rim highlight
float  LightAngle      : register(c6);   // radians, direction the light comes from

// Signed distance to a rounded rectangle centred on the origin: negative inside.
float RoundRectSdf(float2 p, float2 halfSize, float r)
{
    float2 q = abs(p) - (halfSize - r);
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

float4 main(float2 uv : TEXCOORD0) : COLOR0
{
    float2 halfSize = Size * 0.5;
    float2 p = uv * Size - halfSize;
    float r = min(CornerRadius, min(halfSize.x, halfSize.y));

    float d = RoundRectSdf(p, halfSize, r);
    float coverage = saturate(0.5 - d);            // 1 inside, antialiased edge

    // Outward unit normal = gradient of the distance field.
    float2 n = float2(
        RoundRectSdf(p + float2(1.0, 0.0), halfSize, r) - RoundRectSdf(p - float2(1.0, 0.0), halfSize, r),
        RoundRectSdf(p + float2(0.0, 1.0), halfSize, r) - RoundRectSdf(p - float2(0.0, 1.0), halfSize, r));
    n = n / max(length(n), 0.0001);

    // 1 at the rim, falling to 0 at the inner end of the bezel.
    float t = saturate(1.0 - (-d) / max(BezelWidth, 1.0));
    float bend = t * t;                            // lens profile: gentle inside, strong at the rim

    float2 shift = -n * (bend * Refraction) / Size;   // sample from further inside
    float2 uvR = uv + shift * (1.0 + Chroma);
    float2 uvG = uv + shift;
    float2 uvB = uv + shift * (1.0 - Chroma);

    float4 g = tex2D(Input, uvG);
    float4 col = float4(tex2D(Input, uvR).r, g.g, tex2D(Input, uvB).b, g.a);

    // Specular rim: strong on the side facing the light, a faint counter-light opposite.
    float2 lightDir = float2(cos(LightAngle), sin(LightAngle));
    float rim = t * t * t;
    float spec = Specular * rim * (saturate(dot(n, lightDir)) + 0.3 * saturate(dot(n, -lightDir)));

    col.rgb = min(col.rgb + spec, max(col.a, spec));   // premultiplied: rgb must not exceed alpha
    col.a = max(col.a, spec);

    return col * coverage;
}
