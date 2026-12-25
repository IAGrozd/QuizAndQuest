Shader "QuizQuest/FireballGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float4 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                half falloff = saturate(1 - dot(i.uv, i.uv));
                half intensity = falloff * falloff * i.color.a;
                return half4(i.color.rgb * intensity * 1.65h, intensity * 0.88h);
            }
            ENDHLSL
        }
    }
}
