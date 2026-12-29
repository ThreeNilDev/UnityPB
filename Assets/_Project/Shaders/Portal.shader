// A glowing spiral tunnel, for the ends of a teleport.
//
// Ported from Chris's PS1/PortalBox in the price-ceiling project, where it is
// the thing you run into. That one is URP and this pipeline is built-in, so
// the plumbing is rewritten -- GetVertexPositionInputs became
// UnityObjectToClipPos, the tangent-space view direction is built by hand
// rather than by GetVertexNormalInputs, and ComputeFogFactor/MixFog became the
// UNITY_*_FOG macros.
//
// The effect itself is unchanged, because all of it is arithmetic: Swirl is
// sin(angle * arms + radius * twist - time), the depth is five parallax layers
// marched into the face with each one smaller and dimmer than the last, and
// the edges are a pulsing band off the 0..1 face UVs.
//
// Works on any mesh whose faces carry 0..1 UVs, which includes Unity's cube
// and its quad. A quad is what a teleport wants: the spiral is a disc you
// arrive through, not a box.
//
// On glow. In price-ceiling the HDR colours above 1 are made to bloom by a
// post-processing volume. UnityPB has no post-processing at all, so nothing
// here will actually bleed light -- it will be bright, not glowing. Adding
// bloom is a whole-project decision (it costs fill rate on a phone, which is
// the platform that matters here) and is deliberately not taken in this file.
//
// The PS1 controls default to OFF, as in UnityPB/Dissolve, for the same
// reason: this game is not PS1-styled and the jitter would read as a fault.

Shader "UnityPB/Portal"
{
    Properties
    {
        [Header(Portal)]
        [HDR] _PortalColorA ("Portal Colour (near)", Color) = (0, 2.5, 2, 1)
        [HDR] _PortalColorB ("Portal Colour (deep)", Color) = (1.5, 0, 2.5, 1)
        _Depth ("Portal Depth", Range(0, 2)) = 0.6
        _SwirlSpeed ("Swirl Speed", Float) = 1.5
        [IntRange] _Arms ("Swirl Arms", Range(1, 8)) = 3
        _Twist ("Swirl Twist", Float) = 10
        _CoreGlow ("Centre Glow", Range(0, 2)) = 0.8

        [Header(Edges)]
        [HDR] _EdgeColor ("Edge Colour", Color) = (4, 3, 0.4, 1)
        _EdgeWidth ("Edge Width", Range(0.0, 0.3)) = 0.07
        _PulseSpeed ("Edge Pulse Speed", Float) = 4

        [Header(Fade)]
        _Alpha ("Overall Alpha", Range(0, 1)) = 1
        _Round ("Round Off The Corners", Range(0, 1)) = 1

        [Header(PS1 Look   off by default here)]
        [Toggle] _Affine ("Affine Texture Warp", Float) = 0
        _ColorSteps ("Colour Steps", Range(2, 64)) = 64
        _Dither ("Dither Strength", Range(0, 1)) = 0
    }

    SubShader
    {
        // Transparent and additive, unlike price-ceiling's opaque box: this is
        // hung in mid-air for about a second, so it has to be able to fade in
        // and out rather than pop. Additive also means the dark parts of the
        // swirl simply do not draw, which is what makes it read as light.
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        LOD 100

        Pass
        {
            Name "PortalUnlit"
            Tags { "LightMode"="ForwardBase" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "UnityCG.cginc"

            float4 _PortalColorA, _PortalColorB, _EdgeColor;
            float _Depth, _SwirlSpeed, _Arms, _Twist, _CoreGlow;
            float _EdgeWidth, _PulseSpeed;
            float _Alpha, _Round;
            float _Affine, _ColorSteps, _Dither;

            struct appdata
            {
                float4 vertex  : POSITION;
                float3 normal  : NORMAL;
                float4 tangent : TANGENT;
                float2 uv      : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos     : SV_POSITION;
                float3 uvw     : TEXCOORD0;
                float2 uvPersp : TEXCOORD1;
                float3 viewTS  : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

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

            float Swirl(float2 p, float t)
            {
                float r = length(p);
                float a = atan2(p.y, p.x);
                float s = sin(a * round(_Arms) + r * _Twist - t);
                return saturate(s * 0.5 + 0.5);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);

                o.uvw = float3(v.uv * o.pos.w, o.pos.w);
                o.uvPersp = v.uv;

                // Tangent space by hand, since there is no
                // GetVertexNormalInputs here. Same three vectors it builds.
                float3 normalWS = UnityObjectToWorldNormal(v.normal);
                float3 tangentWS = normalize(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz));
                float3 bitangentWS = cross(normalWS, tangentWS) * v.tangent.w * unity_WorldTransformParams.w;

                float3 viewWS = WorldSpaceViewDir(v.vertex);
                o.viewTS = float3(dot(viewWS, tangentWS),
                                  dot(viewWS, bitangentWS),
                                  dot(viewWS, normalWS));

                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uvAffine = i.uvw.xy / i.uvw.z;
                float2 uv = lerp(i.uvPersp, uvAffine, _Affine);

                float t = _Time.y * _SwirlSpeed;

                // How far "into" the face each layer shifts.
                float3 v = normalize(i.viewTS);
                float2 parallax = v.xy / max(v.z, 0.25);

                // March a few layers in, to fake a tunnel.
                float3 col = 0;
                const int LAYERS = 5;
                [unroll]
                for (int k = 0; k < LAYERS; k++)
                {
                    float d = (k + 1.0) / LAYERS;
                    float2 p = (uv - 0.5) - parallax * d * _Depth;
                    p *= 1.0 + d * 1.5;                 // deeper = smaller = tunnel
                    float s = Swirl(p, t + d * 3.0);
                    float fade = 1.0 - d * 0.8;         // dimmer further in
                    col += lerp(_PortalColorA.rgb, _PortalColorB.rgb, d) * s * fade;
                }
                col *= 0.45;

                // Bright core at the far end of the tunnel.
                float2 coreP = (uv - 0.5) - parallax * _Depth;
                col += _PortalColorA.rgb * _CoreGlow * smoothstep(0.3, 0.0, length(coreP));

                // Pulsing edge band around the face.
                float2 e2 = min(uv, 1.0 - uv);
                float edge = step(min(e2.x, e2.y), _EdgeWidth);
                float pulse = 0.7 + 0.3 * sin(_Time.y * _PulseSpeed);
                col = lerp(col, _EdgeColor.rgb * pulse, edge);

                // Colour banding with an ordered dither. Neutral by default.
                float dither = Bayer4(i.pos.xy) * _Dither;
                col = floor(col * _ColorSteps + dither + 0.5) / _ColorSteps;

                // Round the square off into a disc, so a quad reads as a
                // portal rather than as a poster. _Round 0 leaves it square.
                float r = length(uv - 0.5) * 2.0;
                float disc = lerp(1.0, 1.0 - smoothstep(0.85, 1.0, r), _Round);

                float a = saturate(_Alpha * disc);

                // Additive, so alpha scales the light rather than cutting it.
                fixed4 outCol = fixed4(col * a, a);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, outCol, fixed4(0, 0, 0, 0));
                return outCol;
            }
            ENDCG
        }
    }

    Fallback Off
}
