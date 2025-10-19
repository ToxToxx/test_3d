Shader "Custom/Spotlight_Circle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _CenterX ("Center X", Range(0.0, 1.0)) = 0.25
        _CenterY ("Center Y", Range(0.0, 1.0)) = 0.25
        _Radius  ("Radius",  Range(0.01, 1.0)) = 0.1
        _Sharpness ("Sharpness", Range(1, 20)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _CenterX, _CenterY;
            float _Radius;
            float _Sharpness;

            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
                #endif

                float2 center = float2(_CenterX, _CenterY);
                float aspect = abs(_MainTex_TexelSize.y / _MainTex_TexelSize.x);
                float2 d = uv - center;
                d.x *= aspect;
                float dist = length(d);

                float mask = saturate(1.0 - pow(dist / _Radius, _Sharpness));
                fixed4 col = tex2D(_MainTex, i.uv);
                return col * mask;
            }
            ENDCG
        }
    }
}
