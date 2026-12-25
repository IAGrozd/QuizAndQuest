Shader "Quiz/Weapon Facets"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct V { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; };
            struct O { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half4 col : COLOR; half fog : TEXCOORD2; };
            O vert(V v)
            {
                O o;
                o.ws = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.col = v.col;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(O i) : SV_Target
            {
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 n = normalize(i.n);
                half3 lighting = .48 + .25 * SampleSH(n) + l.color * saturate(dot(n,l.direction)) * l.shadowAttenuation;
                half3 pigment = i.col.rgb * _Color.rgb;
                half3 muted = lerp(pigment, dot(pigment,half3(.2126,.7152,.0722)).xxx, .33);
                half3 c = muted * (lighting * .79 + .18 * i.col.a);
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
