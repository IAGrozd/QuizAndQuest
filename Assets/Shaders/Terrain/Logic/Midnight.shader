Shader "QuizQuest/LogicMidnight"
{
 Properties {
    _Horizon ("Horizon", Color) = (.57,.32,.69,1)
    _Zenith ("Zenith", Color) = (.065,.035,.23,1)
    _Moon ("Moon direction and radius", Vector) = (-.36,.27,1,.077)
 }
 SubShader {
 Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Horizon, _Zenith, _Moon;
 struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
 half4 frag(V i):SV_Target {
    float3 d=normalize(i.dir);
    float h=saturate(d.y*2.9);
    float3 sky=lerp(_Horizon.rgb,_Zenith.rgb,sqrt(h));
    float2 uv=float2(atan2(d.x,d.z),d.y)*57;
    float seed=frac(sin(dot(floor(uv),float2(12.99,76.1)))*4391.3);
    float2 cell=frac(uv)-.5;
    float star=1-smoothstep(.02,.16,length(cell));
    star+=saturate(1-length(cell)*3-abs(cell.x*cell.y)*160)*step(.985,seed);
    sky+=step(.86,seed)*star*h;
    float3 v=d-normalize(_Moon.xyz);
    float r=length(v)/_Moon.w;
    float inner=length(v/_Moon.w-float3(.42,.28,.09));
    float crescent=(1-smoothstep(.98,1,r))*smoothstep(.85,.87,inner);
    return half4(sky+float3(1,.82,.59)*(crescent+.31*exp(-r*1.35)),1);
 }
 ENDHLSL
 }
 }
}
