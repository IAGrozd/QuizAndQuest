Shader "QuizQuest/Arena Crowd"
{
    Properties
    {
        _CrowdMotion ("Time, idle, cheer, bounce", Vector) = (0, .32, 0, .14)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _CrowdMotion;
            CBUFFER_END
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float4 person : TEXCOORD1; // centre x, floor, row z, torso height
                float2 arm : TEXCOORD2;    // left/right sign, forearm flag
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                half fog : TEXCOORD0;
            };
            float2 Rotate(float2 v, float angle)
            {
                float s,c;
                sincos(angle,s,c);
                return float2(v.x*c-v.y*s,v.x*s+v.y*c);
            }
            Output Vert(Input v)
            {
                float t = _CrowdMotion.x;
                float3 seat = TransformObjectToWorld(v.person.xyz);
                float seed = frac(sin(dot(seat.xz,float2(12.9898,78.233)))*4375.5);
                float phase = 6.283185 * seed;
                float wave = pow(saturate(.5+.5*sin(.84*t-.31*seat.x-.18*seat.z)),6);
                float energy = saturate(_CrowdMotion.y + .32*wave + _CrowdMotion.z);
                float beat = t*(7.6+seed*3.1)+phase;
                float pulse = .5+.5*sin(t*(1.3+seed)+phase*3);
                float lift = smoothstep(.68,1.12,pulse*.68+energy*.8);
                float jump = max(0,sin(beat)) * lift * _CrowdMotion.w;
                float3 p = v.pos;
                float3 n = v.normal;
                if (v.arm.x != 0)
                {
                    // Arms point down at rest. Rotate forward about each shoulder,
                    // then hinge the lower segment around the moving elbow.
                    float side = v.arm.x;
                    float3 shoulder = v.person.xyz + float3(side*.31,v.person.w-.08,0);
                    p -= shoulder;
                    if (v.arm.y > .5)
                    {
                        p.y += .34;
                        float bend = .48 + .33*lift*sin(beat+side*.4);
                        p.yz = Rotate(p.yz,bend);
                        n.yz = Rotate(n.yz,bend);
                        p.y -= .34;
                    }
                    float raise = .18 + lift*(2.49+.21*sin(beat+side*phase));
                    p.yz = Rotate(p.yz,raise);
                    n.yz = Rotate(n.yz,raise);
                    float spread = -side*lift*(.17+.12*cos(beat*.52));
                    p.xy = Rotate(p.xy,spread);
                    n.xy = Rotate(n.xy,spread);
                    p += shoulder;
                }
                float weight = saturate((p.y-v.person.y)/v.person.w);
                p.x += weight*(.027+.045*lift)*sin(t*2.7+phase);
                p.y += jump + weight*.027*sin(beat);
                Output o;
                o.pos = TransformObjectToHClip(p);
                Light sun = GetMainLight();
                half3 normal = TransformObjectToWorldNormal(n);
                o.color = v.color.rgb * (SampleSH(normal) + sun.color*saturate(dot(normal,sun.direction))*.58);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i) : SV_Target { return half4(MixFog(i.color,i.fog),1); }
            ENDHLSL
        }
    }
}
