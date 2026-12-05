Shader "DeadByTubbies/AuraLens"
{
    Properties
    {
        _Color ("Rim Color", Color) = (1, 0.3, 0.1, 1)
        _Open ("Open", Range(0, 1)) = 1
        _Dark ("Darkness", Range(0, 1)) = 0.98
        _Bend ("Fisheye", Float) = 1.2
        _FlipY ("Flip Y", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }

        Pass
        {
            Name "LENS"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _DbtGrab;
            fixed4 _Color;
            float _Open;
            float _Dark;
            float _Bend;
            float _FlipY;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float4 center : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2.0 - 1.0;
                o.screen = ComputeScreenPos(o.pos);
                o.center = ComputeScreenPos(UnityObjectToClipPos(float4(0, 0, 0, 1)));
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
                float r = length(i.uv);
                clip(1.0 - r);
                float2 sp = i.screen.xy / i.screen.w;
                float2 cp = i.center.xy / i.center.w;
                float z = sqrt(saturate(1.0 - r * r));
                float bend = _Bend * (1.0 - z) * smoothstep(1.0, 0.86, r);
                float2 offset = sp - cp;
                float flip = step(0.5, _FlipY);
                float2 uvR = cp + offset * (1.0 + bend * 1.02);
                float2 uvG = cp + offset * (1.0 + bend);
                float2 uvB = cp + offset * (1.0 + bend * 0.98);
                uvR.y = lerp(uvR.y, 1.0 - uvR.y, flip);
                uvG.y = lerp(uvG.y, 1.0 - uvG.y, flip);
                uvB.y = lerp(uvB.y, 1.0 - uvB.y, flip);
                fixed3 scene = fixed3(tex2D(_DbtGrab, uvR).r, tex2D(_DbtGrab, uvG).g, tex2D(_DbtGrab, uvB).b);
                float t = _Time.y;
                float smoke = fbm(i.uv * 2.2 + float2(t * 0.12, -t * 0.3));
                float wisp = fbm(i.uv * 5.5 - float2(t * 0.25, t * 0.08));
                float core = 0.68 + (smoke - 0.5) * 0.2 + (wisp - 0.5) * 0.1;
                float fog = smoothstep(core + 0.14, core - 0.05, r) * _Dark;
                fixed3 haze = fixed3(0.012 + 0.03 * wisp, 0.01 + 0.008 * wisp, 0.014 + 0.004 * wisp);
                fixed3 col = scene;
                col = lerp(col, haze, fog);
                float edge = 1.0 - smoothstep(0.93, 1.0, r);
                return fixed4(col, edge * _Open);
            }
            ENDCG
        }
    }
}
