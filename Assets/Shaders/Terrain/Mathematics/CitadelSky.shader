Shader "QuizQuest/CitadelSky" {
Properties {
_Sunset ("Sunset horizon",Color)=(.72,.89,1,1)
_Night ("Cursed horizon",Color)=(.19,.16,.51,1)
_StartX ("Dusk begins",Float)=40
}
SubShader {
Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
Cull Off ZWrite Off
Pass {
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _Sunset,_Night;
float _StartX;
struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
half4 frag(V i):SV_Target{
float dusk=smoothstep(_StartX,190,_WorldSpaceCameraPos.x); float3 d=normalize(i.dir);
float h=saturate(d.y*2.7);
float3 sky=lerp(lerp(_Sunset.rgb,_Night.rgb,dusk),lerp(float3(.046,.27,.87),float3(.017,.009,.058),dusk),sqrt(h));
float s=distance(d,normalize(float3(-.34,.235,1)));
sky+=lerp(float3(1,.63,.22),float3(.28,.92,.78),dusk)*(1-smoothstep(.063,.066,s)+.46*exp(-s*10));
float2 uv=d.xz/max(.04,d.y)*42;
float star=frac(sin(dot(floor(uv),float2(12.99,76.1)))*4391.3);
sky+=dusk*step(.986,star)*(1-smoothstep(.03,.16,length(frac(uv)-.5)))*h;
return half4(sky,1);
}
ENDHLSL
}
}
}

