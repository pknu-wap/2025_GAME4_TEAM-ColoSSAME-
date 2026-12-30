// 환영: 유닛을 한 장으로 그린 그림(_MainTex)을 가문 색 빛의 병사로. _Mode 1이면 테두리 빛만 (아군 보호 표시)
Shader "PixelFx/Phantom"
{
    Properties { _MainTex ("Unit", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Ramp[8];   // 가문 색 8단계 (감마 값)
            float4 _Look;      // x 발부터 드러난 만큼, y 남은 만큼(흩어짐), z 하얗게, w 투명도
            float4 _Shape;     // x 발 높이(uv), y 그림 높이(시트 px), z 텍셀/시트 px
            float _Mode;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // 드러나는 선 위까지의 거리 (0보다 작으면 이미 보임)
            float over(float2 uv, float n) { return (uv.y - _Shape.x) * _Shape.y - n * 14.0 - _Look.x * 82.0; }

            float solid(float2 uv)
            {
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) return 0;
                float n = hash(floor(uv * _MainTex_TexelSize.zw / 3.0));
                return tex2Dlod(_MainTex, float4(uv, 0, 0)).a > 0.5 && over(uv, n) < 0 && n < _Look.y ? 1 : 0;
            }

            float3 ramp(float x) // 0 어둡게 ~ 1 하얗게
            {
                x = saturate(x) * 4.0;
                float3 c = lerp(_Ramp[1].rgb, _Ramp[3].rgb, saturate(x));
                c = lerp(c, _Ramp[4].rgb, saturate(x - 1));
                c = lerp(c, _Ramp[6].rgb, saturate(x - 2));
                return lerp(c, _Ramp[7].rgb, saturate(x - 3));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 px = _MainTex_TexelSize.xy;
                float2 uv = (floor(i.uv * _MainTex_TexelSize.zw) + 0.5) * px;
                float here = solid(uv);
                float near = max(max(solid(uv + float2(px.x, 0)), solid(uv - float2(px.x, 0))), max(solid(uv + float2(0, px.y)), solid(uv - float2(0, px.y))));

                float glow = 0;
                for (int k = 0; k < 12; k++)
                {
                    float2 d = float2(cos(k * 0.5236), sin(k * 0.5236)) * (k % 2 ? 8.0 : 4.0);
                    glow += solid(uv + d * px) / 12.0;
                }

                float3 c = _Ramp[5].rgb;
                float a;
                if (_Mode > 0.5)
                {
                    float wide = max(near, max(max(solid(uv + px), solid(uv - px)), max(solid(uv + float2(px.x, -px.y)), solid(uv + float2(-px.x, px.y)))));
                    c = wide > 0.5 ? lerp(_Ramp[5].rgb, _Ramp[6].rgb, 0.5) : c;
                    a = here > 0.5 ? 0 : wide > 0.5 ? 0.95 : glow * 0.5;
                    a *= _Look.w;
                }
                else
                {
                    a = glow * 0.32;
                    if (here > 0.5)
                    {
                        float3 t = tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        t = LinearToGammaSpace(t);
                    #endif
                        float l = dot(t, float3(0.3, 0.59, 0.11));
                        float n = hash(floor(uv * _MainTex_TexelSize.zw / 3.0));
                        bool ink = l < 0.12;
                        c = ink ? _Ramp[1].rgb : ramp(0.2 + 0.95 * pow(l, 0.7));
                        a = ink ? 0.59 : (150.0 + 90.0 * l) / 255.0;
                        if (_Look.x < 1 && over(uv, n) > -7) c = 1;
                        c = lerp(c, 1, _Look.z);
                        a = min(1, a * (1 + 0.6 * _Look.z));
                    }
                    else if (near > 0.5) { c = lerp(_Ramp[6].rgb, 1, 0.5); a = 1; }
                    a *= _Look.w;
                }
            #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
            #endif
                return fixed4(c, a);
            }
            ENDCG
        }
    }
}
