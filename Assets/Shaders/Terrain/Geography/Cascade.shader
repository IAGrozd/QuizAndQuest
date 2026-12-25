Shader "QuizQuest/Cascade" {
Properties {
    _Water("Stream", Color)=(.08,.72,.84,1)
    _White("Aerated water", Color)=(.88,1,1,1)
    _Speed("Flow speed",Range(0,3))=1
    _Froth("Whitewater",Range(0,1))=.68
}
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Water, _White;
float _Speed, _Froth;
CBUFFER_END
struct V {float4 pos:SV_POSITION; float2 flow:TEXCOORD0; float fog:TEXCOORD1;};
V vert(float4 vertex:POSITION){
    V o;
    // CascadeBay FBX uses centimetres in local Z for height, negative Y downstream.
    float3 p=vertex.xyz*100;
    float t=_Time.y*_Speed;
    float foot=saturate((1.5-p.z)/1.25);
    // Keep the lower sheet above the sloping beach until it reaches the surf.
    p.z+=1.05*saturate(1-abs(p.z-1.5));
    p.y-=foot*1.35;
    p.z-=foot*.45;
    p.y+=.065*sin(p.x*3+p.z*1.6+t*7);
    o.flow=float2(p.x,10.2-p.z-.34*(p.y+3));
    o.pos=TransformObjectToHClip(p*.01);
    o.fog=ComputeFogFactor(o.pos.z);
    return o;
}
half4 frag(V i):SV_Target{
    float x=i.flow.x, d=i.flow.y;
    float t=_Time.y*_Speed;
    float travel=2*(sqrt(max(.1,d+2))-1);
    float u=x+.045*sin(d*1.8-7*t+x*5);
    float streak=.5+.5*sin(u*11+sin(u*6));
    float surge=.5+.5*sin(6*travel-t*9+sin(u*4)*2);
    float thread=smoothstep(.57,.98,.46*streak+.54*surge);
    float edge=smoothstep(1.86,2.25,abs(x));
    float foam=smoothstep(10.3,12.6,d+surge)+.45*(1-smoothstep(0,1.3,abs(d)));
    float a=saturate(.17*streak+_Froth*(thread+.67*edge+foam));
    return half4(MixFog(lerp(_Water.rgb,_White.rgb,a),i.fog),1);
}
ENDHLSL
}
}
}
