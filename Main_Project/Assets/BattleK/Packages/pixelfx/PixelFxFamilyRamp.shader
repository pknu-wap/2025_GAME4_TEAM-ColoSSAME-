// 색 단계만 담은 시트(빨강 = 0~7 단계, 초록 = 하얀 정도)를 가문 색으로. 단계 사이도 부드럽게 이음 (방패병 궁극기 방패)
Shader "PixelFx/FamilyRamp"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Ramp[8]; // 감마 값
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                float3 s = t.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                s = LinearToGammaSpace(s);
            #endif
                float x = saturate(s.r) * 7.0;
                int k = min(6, (int)floor(x));
                float3 c = lerp(_Ramp[k].rgb, _Ramp[k + 1].rgb, x - k);
                c = lerp(c, 1, saturate(s.g));
            #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
            #endif
                return fixed4(c, t.a * i.color.a);
            }
            ENDCG
        }
    }
}
