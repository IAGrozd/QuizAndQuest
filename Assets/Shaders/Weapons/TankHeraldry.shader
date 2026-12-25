Shader "Quiz/Tank Heraldry"
{
    Properties
    {
        _Field ("Enamel", Color) = (0,0,0.2,1)
        _Trim ("Metal", Color) = (1,0.7,0.2,1)
        _Ink ("Insignia", Color) = (1,1,1,1)
        _Mark ("Insignia mask", 2D) = "black" {}
        _Glow ("Emission", Range(0,3)) = 0
        [Toggle] _Hammer ("Hammer projection", Float) = 0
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
            TEXTURE2D(_Mark);
            SAMPLER(sampler_Mark);
            CBUFFER_START(UnityPerMaterial)
                half4 _Field, _Trim, _Ink;
                float _Glow, _Hammer;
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
                bool cap = p.y > .798 && abs(p.z) < .10;
                float2 hammerUV = cap ? float2(-p.x,p.z) : float2(-p.x,p.y-.685);
                float2 uv = _Hammer > .5 ? hammerUV/.209 : float2(-p.x,p.y-.025)/.42;
                float radius = length(uv);
                half mark = SAMPLE_TEXTURE2D(_Mark,sampler_Mark,uv+.5).a * (radius < .5);
                half metal = _Hammer > .5 ? max(step(.143,abs(p.x)),step(.127,abs(p.y-.685))) : step(i.col.b,i.col.r);
                half3 paint = lerp(_Field.rgb,_Trim.rgb,metal);
                if (radius < .48 && (_Hammer > .5 ? (cap || abs(p.z) > .084) : p.z > .01))
                {
                    paint = _Field.rgb;
                    mark = max(mark,1-smoothstep(.005,.014,abs(radius-.458)));
                }
                else mark = 0;
                if (_Hammer > .5 && p.y < .54)
                    paint = lerp(_Field.rgb*.55,_Trim.rgb,step(.83,frac(p.y*10)));
                half3 c = lerp(paint,_Ink.rgb,mark) * (lighting*.82+.15*i.col.a) + _Glow*mark*_Ink.rgb;
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
