Shader "ARParty/ARScanGrid"
{
    Properties
    {
        _ScanningColor ("Active Scanning Color", Color) = (0.98, 0.65, 0.12, 0.96)
        _ScannedFloorColor ("Scanned Floor Color", Color) = (0.22, 0.74, 0.97, 0.90)
        _ScannedWallColor ("Scanned Wall Color", Color) = (0.66, 0.33, 0.97, 0.90)
        _ScannedTableColor ("Scanned Elevated Color", Color) = (0.13, 0.77, 0.37, 0.90)
        _FillAlpha ("Fill Alpha", Range(0, 0.5)) = 0.16
        _HexScale ("Hex Scale (meters)", Float) = 0.22
        _PulseSpeed ("Pulse Speed", Float) = 2.0
        _ScanProgress ("Scan Progress (0=Scanning, 1=Done)", Range(0, 1)) = 0.0
        _IsElevated ("Is Elevated Surface", Range(0, 1)) = 0.0
        _ScanOrigin ("Radar Origin (World)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ARScanHexForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ScanningColor;
                half4 _ScannedFloorColor;
                half4 _ScannedWallColor;
                half4 _ScannedTableColor;
                float _FillAlpha;
                float _HexScale;
                float _PulseSpeed;
                float _ScanProgress;
                float _IsElevated;
                float4 _ScanOrigin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            // Distance to closest hex cell edge (0 = on edge, 0.5 = center)
            float HexEdge(float2 p)
            {
                p = abs(p);
                float c = dot(p, normalize(float2(1.0, 1.7320508)));
                return max(c, p.x);
            }

            float HexGrid(float2 uv, float thickness)
            {
                float2 r = float2(1.0, 1.7320508);
                float2 h = r * 0.5;
                float2 a = fmod(abs(uv), r) - h;
                float2 b = fmod(abs(uv + h), r) - h;
                float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
                float d = 0.5 - HexEdge(gv);
                float aa = fwidth(d) * 1.2 + 0.008;
                return 1.0 - smoothstep(thickness - aa, thickness + aa, d);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = abs(IN.normalWS);
                float2 uv;
                if (n.y > n.x && n.y > n.z)
                    uv = IN.positionWS.xz / max(0.05, _HexScale);
                else if (n.x > n.z)
                    uv = IN.positionWS.zy / max(0.05, _HexScale);
                else
                    uv = IN.positionWS.xy / max(0.05, _HexScale);

                float hex = HexGrid(uv, 0.032);

                // Camera-centered expanding sonar ring wave
                float distFromCam = length(IN.positionWS - _ScanOrigin.xyz);
                float wave = smoothstep(0.65, 1.0, sin(distFromCam * 3.2 - _Time.y * _PulseSpeed));

                // Surface classification tint once scanned
                float isVertical = 1.0 - saturate(n.y * 1.4);
                half3 horizColor = lerp(_ScannedFloorColor.rgb, _ScannedTableColor.rgb, _IsElevated);
                half3 doneColor = lerp(horizColor, _ScannedWallColor.rgb, isVertical);

                // Actively scanning = bright pulsing amber; Already scanned = calm cyan/green/purple
                half3 activeColor = _ScanningColor.rgb * (0.72 + 0.14 * sin(_Time.y * 3.0));
                half3 baseCol = lerp(activeColor, doneColor, saturate(_ScanProgress));
                half3 lineCol = lerp(baseCol, half3(1, 1, 1), wave * 0.12);

                float fillAlpha = lerp(_FillAlpha * 0.85, _FillAlpha * 0.5, _ScanProgress);
                float lineAlpha = lerp(0.40, 0.28, _ScanProgress) + wave * 0.10;
                float alpha = saturate(fillAlpha + hex * lineAlpha);

                half3 finalRgb = lerp(baseCol * 0.55, lineCol, hex);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
