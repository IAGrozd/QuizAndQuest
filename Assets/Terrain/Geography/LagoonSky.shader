Shader "QuizQuest/LagoonSky"
{
    Properties
    {
        _Horizon ("Sea mist", Color) = (0.95, 0.96, 0.86, 1)
        _Zenith ("Deep sky", Color) = (0.08, 0.52, 0.91, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Horizon, _Zenith;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.direction = vertex.xyz;
                return o;
            }

            // Each bank has a flat base and a scalloped sunlit crown.
            float bank(float2 p)
            {
                float edge = length(p - float2(-.045, .012)) - .071;
                edge = min(edge, length(p - float2(.041, .004)) - .049);
                edge = min(edge, length(p - float2(-.116, -.005)) - .043);
                edge = min(edge, length(p * float2(.16, 1)) - .032);
                return max(edge, -.014 - p.y);
            }

            // Periodic ridges meet the lagoon below its visible waterline.
            float ridge(float a)
            {
                return .032*sin(7*a) + .018*sin(13*a+.4)
                     + .009*sin(29*a+1.3) + .004*sin(61*a);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float3 sky = lerp(_Horizon.rgb, float3(.17,.74,.94), smoothstep(-.05,.20,d.y));
                sky = lerp(sky, _Zenith.rgb, smoothstep(.13,.62,d.y));
                float r = distance(d, normalize(float3(-.035,.235,1)));
                sky += float3(1,.68,.26) * (.66 * exp(-8*r) + 1 - smoothstep(.046,.049,r));

                // Eight sectors wrap continuously around the camera.
                float azimuth = atan2(d.x, d.z);
                float sector = azimuth * (4.0 / PI) + .93;
                float phase = floor(sector) * (PI / 4);
                float2 p = float2((frac(sector)-.5)*.785, d.y-.13-.047*sin(phase*3));
                p /= .95 + .27*cos(phase*3);
                float mask = 1 - smoothstep(-.002,.002,bank(p));
                float light = 1 - smoothstep(-.003,.003,bank(p - float2(-.009,.017)));
                float3 cloud = lerp(float3(.65,.86,.96), float3(1,.99,.90), light);
                sky = lerp(sky, cloud, .9*mask);
                float channel = .085 * (1-smoothstep(.04,.18,abs(sin(azimuth+.025))));
                float farPeak = .017 + 1.35*ridge(azimuth + .32) - channel;
                float nearPeak = -.007 + 1.55*ridge(azimuth - .18) - channel;
                float haze = smoothstep(-.03,.08,d.y);
                float3 distant = lerp(float3(.64,.83,.85),float3(.28,.55,.69),haze);
                sky = lerp(sky,distant,smoothstep(-.002,.002,farPeak-d.y));
                float canopy = smoothstep(.001,.006,nearPeak-d.y);
                float3 coast = lerp(float3(.18,.50,.40),float3(.105,.37,.40),canopy);
                coast = lerp(coast,float3(.46,.74,.75),1-smoothstep(-.024,.045,d.y));
                sky = lerp(sky,coast,smoothstep(-.001,.001,nearPeak-d.y));
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
