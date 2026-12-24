Shader "Quiz/English Relics"
{
    Properties
    {
        _Field ("Grip", Color) = (0,0,0.2,1)
        _Trim ("Metal", Color) = (1,0.7,0.2,1)
        _Ink ("Energy", Color) = (1,1,1,1)
        _Mark ("Insignia mask", 2D) = "black" {}
        _Glow ("Emission", Range(0,3)) = 0
        [Enum(Sword,0,Dagger,1,Staff,2,Mace,3,Scythe,4)] _Kind ("Weapon", Float) = 0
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
                float _Glow, _Kind;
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
                half3 paint = lerp(_Field.rgb,_Trim.rgb,step(.27,i.col.g));
                half energy = 0;
                float2 uv = 0;
                if (_Kind < 1.5)
                {
                    half blade = step(.36,i.col.b)*step(.15,p.y);
                    half3 steel = _Kind < .5 ? half3(.61,.74,.92) : _Ink.rgb;
                    paint = lerp(paint,steel*(.6+.4*abs(i.n.z)),blade);
                    uv = float2(-p.x,frac((p.y-.26)*9)*.088-.044)/.088;
                    energy = blade * step(.26,p.y);
                }
                else if (_Kind < 3.5)
                {
                    half gem = _Kind < 2.5 ? step(.95,p.y)*step(.12,i.col.b+i.col.a) : step(.48,p.y)*step(.14,i.col.g)*step(i.col.r,.1);
                    paint = lerp(paint,_Ink.rgb,gem);
                    if (i.col.b > .7 && _Kind > 2.5) paint = half3(.82,.77,.65);
                    energy = gem;
                    uv = float2(-p.x,p.y-.72)/.18;
                }
                else
                {
                    half blade = step(.6,i.col.g);
                    paint = lerp(paint,_Field.rgb*.55,blade);
                    uv = float2(frac(p.x*7)-.5,(p.y-1.17)*6);
                    energy = blade;
                }
                half glyph = SAMPLE_TEXTURE2D(_Mark,sampler_Mark,uv+.5).a * step(max(abs(uv.x),abs(uv.y)),.49);
                if (_Kind < 1.5) glyph *= energy;
                half3 ink = _Kind < .5 ? _Ink.rgb : _Trim.rgb;
                half3 c = lerp(paint,ink,glyph)*lighting + _Glow*(glyph*ink+energy*_Ink.rgb*.36);
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
