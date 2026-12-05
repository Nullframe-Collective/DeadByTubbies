Shader "DeadByTubbies/Aura"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.2, 0.1, 1)
        _MainTex ("Mask", 2D) = "white" {}
        _Rim ("Rim", Float) = 1.7
        _Fill ("Fill", Float) = 0.75
        _Flow ("Flow", Float) = 1.3
        _Scale ("Noise Scale", Float) = 2.4
        _Base ("Base", Float) = 0.12
        _ZTest ("ZTest", Float) = 5
        _StencilComp ("Stencil Compare", Float) = 6
        _StencilRead ("Stencil Read", Float) = 64
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }

        Pass
        {
            Name "MASK"
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Cull Back
            Offset -1, -1
            Stencil
            {
                Ref 128
                WriteMask 128
                Comp Always
                Pass Replace
            }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            fixed4 frag() : SV_Target
            {
                return 0;
            }
            ENDCG
        }

        Pass
        {
            Name "AURA"
            ZWrite Off
            ZTest [_ZTest]
            Cull Back
            Blend SrcAlpha One
            Stencil
            {
                Ref 64
                ReadMask [_StencilRead]
                WriteMask 64
                Comp Greater
                Pass Replace
            }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Rim;
            float _Fill;
            float _Flow;
            float _Scale;
            float _Base;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                float3 world : TEXCOORD3;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos - o.world;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i);
                float b = hash(i + float2(1, 0));
                float c = hash(i + float2(0, 1));
                float d = hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float value = 0;
                float amplitude = 0.5;
                for (int index = 0; index < 4; index++)
                {
                    value += noise(p) * amplitude;
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }
                return value;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 mask = tex2D(_MainTex, i.uv);
                float3 normal = normalize(i.normal);
                float3 view = normalize(i.view);
                float rim = 1.0 - saturate(abs(dot(normal, view)));
                rim = rim * rim;
                float t = _Time.y * _Flow;
                float2 p = float2(i.world.x + i.world.z * 0.7, i.world.y) * _Scale;
                float flame = fbm(p + float2(0, -t)) * fbm(p * 1.7 + float2(t * 0.35, -t * 1.8));
                flame = saturate(flame * 2.6 - 0.25);
                float glow = (rim * _Rim + flame * _Fill + _Base) * mask.r;
                float alpha = saturate(glow) * mask.a * _Color.a;
                clip(alpha - 0.004);
                return fixed4(_Color.rgb * (0.6 + glow), alpha);
            }
            ENDCG
        }
    }
}
