// See-through cartoon ice for frozen passengers.
// - Texture x _Color, see-through by _Opacity, so the passenger inside stays visible.
// - Edges facing away from the camera get brighter and more solid (fresnel), which reads as ice.
// - A soft top highlight from the main light keeps it from looking flat.
Shader "BusJam/Ice"
{
    Properties
    {
        _Color ("Tint", Color) = (0.85, 0.95, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Opacity ("Opacity", Range(0, 1)) = 0.45
        _Brightness ("Brightness", Range(0.5, 2)) = 1.15
        _RimColor ("Edge Color", Color) = (1, 1, 1, 1)
        _RimStrength ("Edge Strength", Range(0, 2)) = 0.8
        _RimPower ("Edge Sharpness", Range(0.5, 8)) = 2.2
        _Highlight ("Light Highlight", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color, _RimColor;
            half _Opacity, _Brightness, _RimStrength, _RimPower, _Highlight;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 viewDir : TEXCOORD2; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb * _Brightness;
                float3 n = normalize(i.normal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float rim = pow(1.0 - saturate(dot(n, normalize(i.viewDir))), _RimPower) * _RimStrength;
                float spec = smoothstep(0.6, 1.0, dot(n, l)) * _Highlight;
                fixed3 col = albedo + _RimColor.rgb * rim + spec;
                float a = saturate(_Opacity + rim * 0.6 + spec);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
