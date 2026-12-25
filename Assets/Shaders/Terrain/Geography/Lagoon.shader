Shader "QuizQuest/Lagoon" {
Properties {
_Shallow("Reef", Color)=(0.11,0.84,0.76,1)
_Deep("Open sea", Color)=(0.025,0.31,0.61,1)
_Foam("Foam", Color)=(0.86,1,0.97,1)
_Speed("Wave speed",Range(0,3))=1
}
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10"}
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Shallow,_Deep,_Foam;
float _Speed;
CBUFFER_END
struct V {float4 pos:SV_POSITION; float3 w:TEXCOORD0; float fog:TEXCOORD1;};
V vert(float4 vertex:POSITION){
V o;
o.w=TransformObjectToWorld(vertex.xyz);
float t=_Time.y*_Speed;
o.w.y+=.045*sin(o.w.z*1.6+t*1.8)+.035*sin(o.w.x*.71+o.w.z-t);
o.pos=TransformWorldToHClip(o.w);
o.fog=ComputeFogFactor(o.pos.z);
return o;
}
half4 frag(V i):SV_Target{
float x=i.w.x,z=i.w.z,t=_Time.y*_Speed;
float coast=14+2.5*sin(x*.13)+1.4*sin(x*.32)+5*exp(-pow(abs((x+67)/20),2));
float d=z-coast;
float sw=sin(x*1.7+sin(z*3+t))+sin(x*3.4-z*2-t);
float ripple=sin(z*5+t*2+sw*.65)+.5*sin(z*11-x*.8+t*3);
float3 col=lerp(_Shallow.rgb,_Deep.rgb,smoothstep(0,45,d+sw*1.5));
col+=.035*ripple+.28*smoothstep(1.38,1.5,ripple);
float surf=d+.32*sw+.55*sin(t*1.6+x*.6);
col=lerp(col,_Foam.rgb,1-smoothstep(.35,1.15,surf));
col=lerp(col,_Foam.rgb,.65*(1-smoothstep(.04,.18,abs(surf-1.6)))*saturate(sw+.5));
return half4(MixFog(col,i.fog),1);
}
ENDHLSL
}
}
}
