Shader "QuizQuest/BonusTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Interpolator { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            sampler2D _MainTex;
            Interpolator vert(Vertex v)
            {
                Interpolator o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            float4 frag(Interpolator i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                // Preserve the gold rim, neutral highlights and alpha of the normal sprite.
                if (c.r < min(c.g, c.b))
                    c.rgb = float3(lerp(c.r, c.g, 0.56), c.r, max(c.b, c.g));
                return c * i.color;
            }
            ENDCG
        }
    }
}
