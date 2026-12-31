Shader "Hidden/RiseOn/StandInSurface" {
    Properties { _MainTex ("Surface", 2D) = "black" {} }
    SubShader {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _Backdrop;
            fixed4 frag(v2f_img input) : SV_Target {
                float4 color = tex2D(_MainTex, input.uv);
                float3 behind = tex2D(_Backdrop, input.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                behind = LinearToGammaSpace(behind);
                #endif
                float3 result = color.rgb + behind * (1 - color.a);
                #ifndef UNITY_COLORSPACE_GAMMA
                result = GammaToLinearSpace(result);
                #endif
                return float4(result, 1);
            }
            ENDCG
        }
    }
}
