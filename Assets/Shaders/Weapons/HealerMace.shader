Shader "Quiz/Healer Mace"
{
    Properties
    {
        _Field ("Grip", Color) = (0,0,0.2,1)
        _Trim ("Metal", Color) = (1,0.7,0.2,1)
        _Ink ("Crystal", Color) = (1,1,1,1)
        _Glow ("Emission", Range(0,3)) = 0
    }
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
                half4 _Field, _Trim, _Ink;
                float _Glow;
            CBUFFER_END
            struct V { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; };
            struct O { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half4 col : COLOR; half fog : TEXCOORD2; float3 local : TEXCOORD3; };
            O vert(V v)
            {
                O o;
                o.local = v.pos.xyz;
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
                half3 lighting = .46 + .25 * SampleSH(normalize(i.n)) + l.color * saturate(dot(normalize(i.n),l.direction)) * l.shadowAttenuation;
                float3 p = i.local;
                half crystal = step(.48,p.y)*step(i.col.r,.1)*step(.14,i.col.g);
                half trim = max(step(.25,i.col.g), step(.94,frac(p.y*9)));
                half3 paint = lerp(_Field.rgb,_Trim.rgb,trim);
                if (i.col.b > .7) paint = lerp(_Field.rgb,_Ink.rgb,.36);
                half3 jewel = _Ink.rgb*(.55+.6*abs(i.n.y)) + .18*pow(saturate(i.n.z),6);
                half3 c = lerp(paint,jewel,crystal)*lighting + _Glow*crystal*_Ink.rgb;
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
