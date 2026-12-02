Shader "QuizQuest/Environment/Grass Wind"
{
    Properties
    {
        [MainTexture] _BaseMap ("Grass Texture (optional)", 2D) = "white" {}
        [MainColor] _BaseColor ("Grass Color", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4

        [Header(Wind)]
        _WindStrength ("Wind Strength (world units)", Range(0,0.6)) = 0.08
        _WindSpeed ("Wind Speed", Range(0,6)) = 1.2
        _WindFrequency ("Wind Variation Across World", Range(0,5)) = 0.7
        _WindDirection ("Wind Direction X Z", Vector) = (1,0,0,0)

        [Header(Bending Mask)]
        [Toggle] _UseUVHeight ("Use UV Y For Bending (otherwise local height)", Float) = 0
        _BendStart ("Local Height Start", Float) = 0
        _BendHeight ("Local Height Range", Float) = 1
        _BendPower ("Tip Bias", Range(1,4)) = 2

        [Header(Lighting)]
        _Ambient ("Ambient Light", Range(0,1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Cutoff;
                float _WindStrength;
                float _WindSpeed;
                float _WindFrequency;
                float4 _WindDirection;
                float _UseUVHeight;
                float _BendStart;
                float _BendHeight;
                float _BendPower;
                float _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            float3 WindDeformOS(float3 posOS, float2 uv)
            {
                float heightMask = saturate((posOS.y - _BendStart) / max(_BendHeight, 0.0001));
                heightMask = lerp(heightMask, saturate(uv.y), saturate(_UseUVHeight));
                heightMask = pow(heightMask, _BendPower);

                float3 posWS = TransformObjectToWorld(posOS);
                // Object-origin phase prevents adjacent grass clusters from looking identical.
                float3 objectOriginWS = TransformObjectToWorld(float3(0,0,0));
                float phase = dot(posWS.xz, float2(0.73, 1.21)) * _WindFrequency
                            + dot(objectOriginWS.xz, float2(1.17, 0.39)) * 0.63;
                float wave = sin(_Time.y * _WindSpeed + phase);
                float2 direction = _WindDirection.xy;
                direction /= max(length(direction), 0.0001);
                float3 offsetWS = float3(direction.x * wave, 0, direction.y * wave)
                                  * (_WindStrength * heightMask);
                // TransformWorldToObject makes world-space wind consistent even if grass is rotated.
                return TransformWorldToObject(posWS + offsetWS);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 bentOS = WindDeformOS(v.positionOS.xyz, v.uv);
                float3 bentWS = TransformObjectToWorld(bentOS);
                o.positionCS = TransformWorldToHClip(bentWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(albedo.a - _Cutoff);

                half3 n = normalize(i.normalWS);
                n *= IS_FRONT_VFACE(face, 1, -1);
                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(n, mainLight.direction));
                half3 lightContribution = half3(_Ambient, _Ambient, _Ambient) + mainLight.color * ndotl * (1.0h - _Ambient);
                half3 finalColor = albedo.rgb * lightContribution;
                finalColor = MixFog(finalColor, i.fogFactor);
                return half4(finalColor, 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
