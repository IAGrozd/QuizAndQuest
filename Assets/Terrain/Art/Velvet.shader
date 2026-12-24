Shader "QuizQuest/Velvet" {
Properties { _Tint("Velvet",Color)=(.8,.05,.1,1) _Sway("Sway",Range(0,1))=.4 }
SubShader {
Tags {"RenderPipeline"="UniversalPipeline"}
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _Tint;
float _Sway;
struct V{float4 pos:SV_POSITION;float light:TEXCOORD0;};
V vert(float4 p:POSITION,float3 n:NORMAL){
V o;
float h=saturate(1-p.z*11.6);
p.x+=.01*_Sway*h*sin(_Time.y*1.9+2*h+p.x*50);
o.pos=TransformObjectToHClip(p.xyz);
o.light=.49+.46*saturate(dot(TransformObjectToWorldNormal(n),normalize(float3(-.6,.6,-1))));
return o;
}
half4 frag(V i):SV_Target{return half4(_Tint.rgb*i.light,1);}
ENDHLSL
}
}
}
