// A magical dissolve. _Dissolve: 0 = solid, 1 = gone.
//
// Ported from Chris's PS1/DissolveItem in the price-ceiling project, which is
// URP. UnityPB is the built-in pipeline, so a straight copy would have failed
// to compile at all: that shader includes URP's ShaderLibrary and tags its
// pass UniversalForward, neither of which exists here.
//
// What came across unchanged is the part worth keeping -- Hash31, ValueNoise,
// DissolveValue and ApplyDissolve are pure arithmetic with no pipeline in
// them, and so are the glowing edge, the sparkles and the rim shimmer. What
// was rewritten is only plumbing: GetVertexPositionInputs became
// UnityObjectToClipPos, URP's Forward+ cluster light loop became the built-in
// main directional light plus spherical harmonics, and ComputeFogFactor/MixFog
// became the UNITY_*_FOG macros.
//
// The PS1 controls are all still here and all default to OFF, which is the one
// deliberate change of intent. In price-ceiling the vertex jitter, affine
// texture warp and colour banding are the look; UnityPB is not a PS1 game and
// a wobbling, swimming character would read as a fault rather than a style.
// Turn _Affine, _Dither up and _ColorSteps down if you ever want it back.
//
// The ShadowCaster pass clips too, so a body's shadow dissolves with it. That
// is not a detail here: your own body is drawn shadows-only in first person,
// so in first person the shadow IS the effect.

Shader "UnityPB/Dissolve"
{
    Properties
    {
        [Header(Surface)]
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Dissolve)]
        _Dissolve ("Dissolve (0 = solid, 1 = gone)", Range(0, 1)) = 0
        [HideInInspector] _Origin ("Body Origin (world, set per body)", Vector) = (0, 0, 0, 0)
        _NoiseScale ("Noise Scale", Float) = 6
        _Blockiness ("Block Size (0 = smooth)", Range(0, 0.25)) = 0
        _Sweep ("Bottom-to-Top Sweep", Range(0, 1)) = 0.35
        _SweepBottom ("Sweep Bottom (object Y)", Float) = 0
        _SweepTop ("Sweep Top (object Y)", Float) = 1.8

        [Header(Magic Edge)]
        [HDR] _EdgeColor ("Edge Colour (outer)", Color) = (0.5, 1.2, 4, 1)
        [HDR] _EdgeCoreColor ("Edge Colour (core)", Color) = (4, 2.5, 6, 1)
        _EdgeWidth ("Edge Width", Range(0.01, 0.4)) = 0.12
        _Sparkle ("Sparkle Amount", Range(0, 1)) = 0.5
        [HDR] _RimColor ("Rim Shimmer", Color) = (0.4, 1, 3, 1)

        [Header(PS1 Look   off by default here)]
        [Toggle] _Affine ("Affine Texture Warp", Float) = 0
        _ColorSteps ("Colour Steps", Range(2, 64)) = 64
        _Dither ("Dither Strength", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 200

        // ------------------------------------------------------- shared code
        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_ST;
        fixed4 _Color;

        float _Dissolve, _NoiseScale, _Blockiness, _Sweep, _SweepBottom, _SweepTop;
        float4 _Origin;
        float4 _EdgeColor, _EdgeCoreColor, _RimColor;
        float _EdgeWidth, _Sparkle;
        float _Affine, _ColorSteps, _Dither;

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float ValueNoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);

            float n000 = Hash31(i);
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));

            float x00 = lerp(n000, n100, f.x);
            float x10 = lerp(n010, n110, f.x);
            float x01 = lerp(n001, n101, f.x);
            float x11 = lerp(n011, n111, f.x);
            return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
        }

        // 0..1 per point on the body; lower values dissolve first.
        //
        // Takes a position in BODY space: world position minus the body's own
        // origin, which a driver sets through _Origin per body per frame.
        //
        // Object space would have been simpler and is what price-ceiling uses,
        // because an item there is one mesh. A mannequin here is forty-odd
        // primitives parented to bones, each with its own tiny object space --
        // so in object space every limb would dissolve identically and
        // simultaneously, a row of little independent dissolves rather than one
        // body going. World space alone fixes that but anchors the pattern to
        // the map, so a body walking across the arena would swim through it,
        // and the bottom-to-top sweep would be an absolute altitude.
        float DissolveValue(float3 posBS)
        {
            float3 p = posBS;
            if (_Blockiness > 0.0001)
                p = (floor(posBS / _Blockiness) + 0.5) * _Blockiness;

            float n = ValueNoise(p * _NoiseScale) * 0.65
                    + ValueNoise(p * _NoiseScale * 2.3 + 17.0) * 0.35;

            float h = saturate((p.y - _SweepBottom) / max(_SweepTop - _SweepBottom, 0.0001));
            return lerp(n, h, _Sweep);
        }

        // Discards dissolved pixels; returns how close this one is to the
        // burning edge, 0..1.
        float ApplyDissolve(float3 posBS)
        {
            float v = DissolveValue(posBS);
            float cutoff = lerp(-_EdgeWidth, 1.001, _Dissolve);
            float d = v - cutoff;
            clip(d);
            return 1.0 - saturate(d / _EdgeWidth);
        }

        static const float kBayer4[16] =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5
        };

        float Bayer4(float2 pixel)
        {
            uint2 q = (uint2)pixel % 4;
            return (kBayer4[q.y * 4 + q.x] + 0.5) / 16.0 - 0.5;
        }
        ENDCG

        // ------------------------------------------------------- main pass
        Pass
        {
            Name "ForwardDissolve"
            Tags { "LightMode"="ForwardBase" }
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "AutoLight.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float3 uvw      : TEXCOORD0;   // uv * w and w, for the affine warp
                float2 uvPersp  : TEXCOORD1;
                float3 posBS    : TEXCOORD2;   // world position minus _Origin
                float3 normalWS : TEXCOORD3;
                float3 viewWS   : TEXCOORD4;
                SHADOW_COORDS(5)
                UNITY_FOG_COORDS(6)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);

                float2 uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uvw = float3(uv * o.pos.w, o.pos.w);
                o.uvPersp = uv;

                o.posBS = mul(unity_ObjectToWorld, v.vertex).xyz - _Origin.xyz;
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.viewWS = WorldSpaceViewDir(v.vertex);

                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float edge = ApplyDissolve(i.posBS);

                float2 uv = lerp(i.uvPersp, i.uvw.xy / i.uvw.z, _Affine);
                fixed4 tex = tex2D(_MainTex, uv) * _Color;

                float3 normalWS = normalize(i.normalWS);

                // The main directional light plus ambient, which is all the
                // built-in forward base pass offers without a second pass.
                // URP's cluster loop over the forecourt lamps has no
                // equivalent here and is not wanted: neither arena has point
                // lights on the bodies.
                fixed shadow = SHADOW_ATTENUATION(i);
                float3 lighting = _LightColor0.rgb
                                * saturate(dot(normalWS, _WorldSpaceLightPos0.xyz))
                                * shadow
                                + ShadeSH9(float4(normalWS, 1));

                float3 col = tex.rgb * lighting;

                // Glowing edge: outer colour fading into a hot core at the cut.
                float3 edgeCol = lerp(_EdgeColor.rgb, _EdgeCoreColor.rgb,
                                      smoothstep(0.6, 1.0, edge));

                // Twinkling sparkles inside the edge band.
                float3 cell = floor(i.posBS * _NoiseScale * 4.0);
                float twinkle = Hash31(cell + floor(_Time.y * 12.0));
                edgeCol += _EdgeCoreColor.rgb * step(1.0 - _Sparkle * 0.3, twinkle);

                float band = step(0.01, edge);
                col = lerp(col, edgeCol * (0.5 + edge), band);

                // Rim shimmer, strongest halfway through the transition.
                float transition = sin(saturate(_Dissolve) * UNITY_PI);
                float3 v = normalize(i.viewWS);
                float rim = pow(1.0 - saturate(dot(normalWS, v)), 3.0);
                col += _RimColor.rgb * rim * transition;

                // Colour banding with an ordered dither. Neutral by default.
                float dither = Bayer4(i.pos.xy) * _Dither;
                col = floor(col * _ColorSteps + dither + 0.5) / _ColorSteps;

                fixed4 outCol = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }

        // ------------------------------------------------------- shadows
        //
        // Clips with the same function, so the shadow dissolves with the body.
        // Load-bearing rather than decorative: in first person your own body is
        // drawn shadows-only, so this pass is the only one of yours you can see.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            CGPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #pragma target 3.0

            struct appdataShadow
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2fShadow
            {
                V2F_SHADOW_CASTER;
                float3 posBS : TEXCOORD1;
            };

            v2fShadow vertShadow (appdataShadow v)
            {
                v2fShadow o;
                // Before the transfer macro, which moves v.vertex for the normal
                // offset -- after it the world position would be the nudged one.
                o.posBS = mul(unity_ObjectToWorld, v.vertex).xyz - _Origin.xyz;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 fragShadow (v2fShadow i) : SV_Target
            {
                ApplyDissolve(i.posBS);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    Fallback "Diffuse"
}
