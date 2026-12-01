// Bright cartoon look for the passengers, with an optional black outline.
// - Colour = texture x _Color (set per passenger through a MaterialPropertyBlock), softly shaded,
//   independent of the scene light's intensity so the colours stay vivid.
// - Outline = second pass that draws the back faces pushed outwards ("inverted hull").
//   Width is in screen space, so it looks the same at any distance. Width 0 = no outline.
Shader "BusJam/PassengerToon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Brightness ("Brightness", Range(0.5, 2)) = 1.1
        _ShadeStrength ("Shade Strength", Range(0, 1)) = 0.35
        _ShadowTint ("Shadow Tint", Color) = (0.72, 0.74, 0.86, 1)
        _RimStrength ("Rim Light", Range(0, 1)) = 0.25
        _RimPower ("Rim Sharpness", Range(0.5, 8)) = 3
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width", Range(0, 0.03)) = 0.006
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert (appdata v)
            {
                v2f o;
                float4 pos = UnityObjectToClipPos(v.vertex);
                float3 viewNormal = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                float2 offset = TransformViewToProjection(viewNormal.xy);
                float len = max(length(offset), 1e-5);
                offset /= len;
                offset.x *= _ScreenParams.y / _ScreenParams.x; // same thickness horizontally and vertically
                pos.xy += offset * _OutlineWidth * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_OutlineWidth - 0.00001); // width 0: no outline
                return _OutlineColor;
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadowTint;
            half _Brightness, _ShadeStrength, _RimStrength, _RimPower;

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
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                float3 n = normalize(i.normal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float wrap = dot(n, l) * 0.5 + 0.5;
                float lit = smoothstep(0.3, 0.7, wrap);
                float3 shade = lerp(_ShadowTint.rgb, 1.0, lerp(1.0, lit, _ShadeStrength));
                float rim = pow(1.0 - saturate(dot(n, normalize(i.viewDir))), _RimPower) * _RimStrength;
                return fixed4(albedo.rgb * shade * _Brightness + rim, 1);
            }
            ENDCG
        }
    }

    Fallback "Legacy Shaders/VertexLit" // shadow caster
}
