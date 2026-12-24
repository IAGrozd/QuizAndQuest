Shader "QuizQuest/Pigment" {
Properties {
[Enum(Landscape,0,Paintfall,1,Portal,2,Splash,3,Sky,4)] _Mode("Style",Float)=0
_Speed("Speed",Range(0,3))=1
_Phase("Variation",Range(0,6))=0
}
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Cull Off
Pass {
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float _Mode,_Speed,_Phase;
CBUFFER_END
struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 dir:TEXCOORD1;};
V vert(float4 p:POSITION,float2 uv:TEXCOORD0){V o;o.pos=TransformObjectToHClip(p.xyz);o.uv=uv;o.dir=p.xyz;return o;}
float3 ink(float a){return .035+.77*pow(abs(.5+.5*cos(a+float3(0,2.1,4.2))),2);}
half4 frag(V i):SV_Target{
float t=_Time.y*_Speed+_Phase;
float x=i.uv.x,y=i.uv.y;
float2 p=i.uv*2-1;
float r=length(p);
float3 col;
if(_Mode>3.5){
 float3 d=normalize(i.dir);
 float m=smoothstep(0,210,_WorldSpaceCameraPos.x);
 float h=saturate(d.y*2.35);
 col=lerp(float3(1,.66,.5),lerp(float3(.14,.55,.95),float3(.37,.12,.65),m),sqrt(h));
 float cloud=sin(21*d.x+t*.04)+sin(43*d.x+16*d.y)+sin(66*d.y+4*sin(14*d.x));
 col=lerp(col,float3(1,.88,.79),smoothstep(1.3,2.9,cloud)*.68);
 col+=float3(1,.73,.4)*(1-smoothstep(.058,.062,distance(d,normalize(float3(-.44,.23,1)))));
}else if(_Mode>2.5){
 clip(.76+.11*sin(p.x*11+t)+.08*cos(17*p.y)-r);
 col=ink(_Phase+1.4*x+.4*sin(7*y+t))+.16*smoothstep(.6,.9,r);
}else if(_Mode>1.5){
 clip(1-r);
 float a=atan2(p.y,p.x+.00001)+r*5-t*1.6;
 col=ink(a*3+sin(r*18-t*4))+.32*pow(abs(sin(a*6)),12)+.65*(1-smoothstep(.04,.31,r));
}else if(_Mode>.5){
 float u=x+.04*sin(y*5+t*2)+.012*sin(y*15+t*5);
 clip(.95-abs(2*u-1));
 col=ink(u*8+_Phase)+.34*pow(abs(sin(u*28+sin(y*11+t*7)*.4)),16);
}else{
 float phase=floor(t/8);
 float edge=frac(t/8)*1.6-.25+.07*sin(33*y)+.018*sin(y*177);
 float k=phase+1-smoothstep(edge-.025,edge+.025,x);
 float a=x*7+k*2+_Phase;
 col=lerp(float3(1,.57,.17),ink(k+3.6),y);
 col=lerp(col,float3(1,.9,.51),1-smoothstep(.115,.121,length(float2((x-.65)*1.5,y-.69))));
 if(y<.46+.13*sin(a)+.045*sin(a*3))col=.58*ink(k+4);
 if(y<.27+.11*sin(a+2))col=.44*ink(k+2);
 if(y<.16+.04*sin(a*2))col=.5*ink(k+5)+.08*sin(y*99+t);
 col+=.4*(1-smoothstep(.005,.024,abs(x-edge)));
}
return half4(col,1);
}
ENDHLSL
}
}
}
