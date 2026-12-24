Shader "QuizQuest/Meadow Grass"
{
    Properties
    {
        _Root("Root", Color) = (.17,.34,.085,1)
        _Tip("Tip", Color) = (.74,.87,.28,1)
        _Height("Blade height", Range(.25,2)) = 1
        _Wind("Wind strength", Range(0,.35)) = .095
        _Speed("Wind speed", Range(0,5)) = 1.65
        _Distance("Draw distance", Range(20,90)) = 58
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Root, _Tip;
                float _Height, _Wind, _Speed, _Distance;
            CBUFFER_END
            struct Input { float3 pos:POSITION; float2 blade:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; half3 color:TEXCOORD0; half fog:TEXCOORD1; };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 baseWS = TransformObjectToWorld(float3(0,0,0));
                float fade = 1 - smoothstep(.67*_Distance,_Distance,distance(baseWS,_WorldSpaceCameraPos));
                float t = _Time.y * _Speed;
                float wave = sin(dot(baseWS.xz,float2(.91,.42))+t)
                    + .38*sin(dot(baseWS.xz,float2(2.1,-.8))+t*1.72);
                v.pos.y *= _Height*fade;
                float3 world = TransformObjectToWorld(v.pos);
                world.xz += float2(1,.32)*wave*_Wind*v.pos.y*v.blade.x;
                Output o;
                o.pos = TransformWorldToHClip(world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(world));
                half tint = .88 + .14*sin(dot(baseWS.xz,float2(.78,1.31)));
                o.color = lerp(_Root.rgb,_Tip.rgb,v.blade.x*v.blade.x)
                    * v.blade.y * tint * (.45 + .55 * sun.color * sun.shadowAttenuation);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i):SV_Target { return half4(MixFog(i.color,i.fog),1); }
            ENDHLSL
        }
    }
}
