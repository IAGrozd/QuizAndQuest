Shader "QuizQuest/Vapour" {
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent"}
 Blend SrcAlpha OneMinusSrcAlpha
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
 V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
    V o;o.p=TransformObjectToHClip(p.xyz);o.uv=uv;o.color=color;return o;
 }
 half4 frag(V i):SV_Target {
    float r=length(i.uv-.5);
    return half4(i.color.rgb,i.color.a*(1-smoothstep(.12,.49,r)));
 }
 ENDHLSL
 }
 }
}
