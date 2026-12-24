Shader "QuizQuest/FoundrySky" {
 Properties {
    _Day("Garden horizon",Color)=(.88,.97,1,1)
    _Smog("Factory horizon",Color)=(.39,.65,.42,1)
    _Range("Transition X",Vector)=(-60,195,0,0)
 }
 SubShader {
 Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Day,_Smog,_Range;
 struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
 half4 frag(V i):SV_Target {
    float3 d=normalize(i.dir);
    float t=smoothstep(_Range.x,_Range.y,_WorldSpaceCameraPos.x);
    float3 sky=lerp(lerp(_Day.rgb,_Smog.rgb,t),lerp(float3(.025,.49,.82),float3(.009,.049,.095),t),sqrt(saturate(d.y*2.7)));
    float r=distance(d,normalize(float3(-.25,.285,1)));
    return half4(sky+lerp(float3(1,.84,.42),float3(.57,1,.26),t)*(1-smoothstep(.058,.061,r)+.42*exp(-r*9)),1);
 }
 ENDHLSL
 }
 }
}
