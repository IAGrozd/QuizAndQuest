Shader "QuizQuest/WoodlandWater" {
Properties { _Tint("Water",Color)=(.05,.48,.56,1) _Fall("Waterfall",Range(0,1))=0 }
SubShader {Tags {"RenderPipeline"="UniversalPipeline"}
Pass {Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _Tint;
float _Fall;
struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;float3 w:TEXCOORD1;};
V vert(float4 p:POSITION,float2 uv:TEXCOORD0){V o;o.w=TransformObjectToWorld(p.xyz);o.pos=TransformWorldToHClip(o.w);o.uv=uv;return o;}
half4 frag(V i):SV_Target{
float t=_Time.y,x=i.w.x,z=i.w.z;
float r=sin(z*8+sin(x*2+t)+sin(z*4-x+t*2))+sin(x*1.4-t+sin(z*5+t));
float3 c=_Tint.rgb*(.85+.14*r)+.39*smoothstep(1.7,2,r);
if(_Fall>.5){
float y=i.uv.y;
float u=i.uv.x+.019*sin(y*13+t*3);
clip(.48-abs(u-.5));
float v=sin(u*44+sin(y*11+t*7))*.32+.31*sin(y*19+t*8+sin(u*17));
c=lerp(_Tint.rgb,float3(.72,1,1),saturate(.46+v+pow(1-y,7)));
}
return half4(c,1);
}
ENDHLSL
}
}
}
