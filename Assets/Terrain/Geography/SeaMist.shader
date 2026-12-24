Shader "QuizQuest/SeaMist" {
Properties { _Intensity("Glow",Range(.1,4))=1 }
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
Pass {
ZWrite Off Cull Off Blend SrcAlpha One
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 col:COLOR;};
float _Intensity;
V vert(float4 vertex:POSITION,float2 uv:TEXCOORD0,half4 col:COLOR){
V o;o.pos=TransformObjectToHClip(vertex.xyz);o.uv=uv;o.col=col;return o;
}
half4 frag(V i):SV_Target{
float2 p=i.uv*2-1;
float a=saturate(1-dot(p,p));
return half4(i.col.rgb*_Intensity,i.col.a*a*a);
}
ENDHLSL
}
}
}
