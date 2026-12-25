Shader "QuizQuest/CelestialSky" {
 Properties {
 _Dawn("Sunset",Color)=(1,.59,.32,1)
 _Deep("Space",Color)=(.018,.021,.12,1)
 _Lens("Gravity centre",Vector)=(205.55,9,23,1)
 _Clear("Victory",Range(0,1))=0
 }
 SubShader {
 Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Dawn,_Deep,_Lens,_Burst;
 float _Clear;
 struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
 half4 frag(V i):SV_Target {
 float3 d=normalize(i.dir);
 float t=smoothstep(-155,93,_WorldSpaceCameraPos.x);
 float3 v=_Lens.xyz-_WorldSpaceCameraPos;
 float r=distance(d,normalize(v));
 d=normalize(d+normalize(v)*(.023*_Lens.w*(1-smoothstep(42,95,length(v)))/(.019+r*r)));
 float2 uv=float2(atan2(d.x,d.z),asin(clamp(d.y,-1,1)));
 float h=saturate(d.y*2.7+.13);
 float3 sky=lerp(_Dawn.rgb,float3(.12,.21,.56),sqrt(h));
 float cloud=sin(uv.x*10+sin(uv.y*23))+sin(uv.y*30+uv.x*6)+.5*sin(uv.x*38+uv.y*45);
 sky+=.16*smoothstep(.15,1.9,cloud)*(1-h);
 float sun=distance(d,normalize(float3(-.32,.22,1)));
 sky+=float3(1,.75,.32)*(1-smoothstep(.071,.075,sun)+.64*exp(-sun*8));
 float band=uv.y-.15*sin(uv.x*4)-cloud*.028;
 float3 space=_Deep.rgb+float3(.093,.071,.32)*exp(-abs(band)*8)+float3(.014,.19,.28)*exp(-abs(band+.06)*24);
 for(int j=0;j<2;j++){
 float2 p=uv*(52+44*j);
 float seed=frac(sin(dot(floor(p),float2(12.99,76.1)))*4391.3);
 float2 q=frac(p)-.5;
 space+=step(.88,seed)*(1-smoothstep(.015,.132,length(q)))*(1-.52*j);
 space+=step(.995,seed)*saturate(1-length(q)*2.8-abs(q.x*q.y)*95);
 }
 float3 result=lerp(sky,space,t*(1-_Clear));
 if (_Burst.x>0 && _Burst.x<1) {
    float2 q=d.xy-normalize(v).xy;
    float wave=_Burst.x;
    float radius=.95*wave;
    float rim=exp(-abs(r-radius)*100)+.38*exp(-abs(r-radius*.79)*160);
    float rays=pow(abs(cos(atan2(q.y,q.x)*9)),14);
    float flare=exp(-abs(q.y)*110-abs(q.x)*3)+exp(-r*7)*(2+rays);
    result+=float3(.38,.86,1)*rim*_Burst.z*(1-wave)*smoothstep(0,.1,wave);
    result+=float3(1,.79,.43)*flare*_Burst.y;
 }
 return half4(result,1);
 }
 ENDHLSL
 }
 }
}
