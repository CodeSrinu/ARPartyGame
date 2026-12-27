Shader "ARParty/SoapBubble"
{
    Properties
    {
        _TintColor ("Tint Color", Color) = (0.65, 0.92, 1.0, 1.0)
        _RimColor ("Rim Color", Color) = (0.85, 0.98, 1.0, 1.0)
        _IridescenceStrength ("Iridescence Strength", Range(0, 2)) = 1.15
        _IridescenceScale ("Iridescence Scale", Range(0.5, 10)) = 3.2
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.6
        _CenterOpacity ("Center Opacity", Range(0, 0.6)) = 0.08
        _RimOpacity ("Rim Opacity", Range(0, 1)) = 0.92
        _SpecularPower ("Specular Sharpness", Range(8, 256)) = 96
        _SpecularIntensity ("Specular Intensity", Range(0, 3)) = 1.9
        _WobbleAmount ("Wobble Amount", Range(0, 0.1)) = 0.035
        _WobbleSpeed ("Wobble Speed", Range(0, 8)) = 2.4
        _PulseAmount ("Pulse Amount", Range(0, 0.5)) = 0.0
        _Phase ("Phase Offset", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardSoapBubble"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                half4 _RimColor;
                half _IridescenceStrength;
                half _IridescenceScale;
                half _FresnelPower;
                half _CenterOpacity;
                half _RimOpacity;
                half _SpecularPower;
                half _SpecularIntensity;
                half _WobbleAmount;
                half _WobbleSpeed;
                half _PulseAmount;
                half _Phase;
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
                float3 localPos : TEXCOORD2;
            };

            // Simple cosine rainbow palette for thin-film soap interference
            half3 ThinFilmSpectrum(half t)
            {
                half3 a = half3(0.55, 0.55, 0.60);
                half3 b = half3(0.45, 0.45, 0.40);
                half3 c = half3(1.0, 1.0, 1.0);
                half3 d = half3(0.00, 0.33, 0.67);
                return a + b * cos(6.28318 * (c * t + d));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * _WobbleSpeed + _Phase;

                // Subtle multi-axis organic wobble so the bubble feels like liquid film
                float wobble =
                    sin(IN.positionOS.x * 5.2 + t * 1.1) *
                    cos(IN.positionOS.y * 4.7 - t * 0.9) *
                    sin(IN.positionOS.z * 5.0 + t * 1.3);

                float3 displaced = IN.positionOS.xyz + IN.normalOS * (wobble * _WobbleAmount);

                OUT.localPos = displaced;
                OUT.positionWS = TransformObjectToWorld(displaced);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndotv = saturate(dot(N, V));
                half fresnel = pow(1.0 - ndotv, _FresnelPower);

                // Animated swirling film thickness
                float swirl =
                    sin(IN.localPos.y * _IridescenceScale * 2.2 + _Time.y * 0.7 + _Phase) * 0.35 +
                    cos((IN.localPos.x + IN.localPos.z) * _IridescenceScale * 1.8 - _Time.y * 0.55) * 0.25 +
                    sin(IN.localPos.x * _IridescenceScale * 3.1 + IN.localPos.y * 2.5 + _Time.y * 0.45) * 0.15;

                half filmThickness = fresnel * 1.45 + swirl + (1.0 - ndotv) * 0.4;
                half3 rainbow = ThinFilmSpectrum(filmThickness);

                // Blend soap film iridescence with the bubble type's tint/rim identity
                half3 filmColor = lerp(_TintColor.rgb, rainbow * lerp(half3(1,1,1), _TintColor.rgb, 0.45), _IridescenceStrength * (0.35 + 0.65 * fresnel));
                half3 color = lerp(filmColor, _RimColor.rgb, fresnel * 0.55);

                // Dual specular reflections (overhead room light + soft lower bounce)
                float3 lightDir1 = normalize(float3(0.45, 0.85, -0.35));
                float3 halfVec1 = normalize(lightDir1 + V);
                half spec1 = pow(saturate(dot(N, halfVec1)), _SpecularPower) * _SpecularIntensity;

                // Soft window/ring reflection highlight near upper-left
                float3 lightDir2 = normalize(float3(-0.65, 0.45, -0.55));
                float3 halfVec2 = normalize(lightDir2 + V);
                half spec2 = pow(saturate(dot(N, halfVec2)), _SpecularPower * 0.22) * (_SpecularIntensity * 0.38);

                // Tiny bottom rim bounce light
                float3 lightDir3 = normalize(float3(0.0, -0.85, 0.3));
                float3 halfVec3 = normalize(lightDir3 + V);
                half spec3 = pow(saturate(dot(N, halfVec3)), _SpecularPower * 0.18) * 0.22;

                half3 specColor = (spec1 + spec2 + spec3) * lerp(half3(1,1,1), rainbow, 0.18);
                color += specColor;

                // Subtle edge pulse for hazard / golden bubbles
                half pulse = 1.0 + sin(_Time.y * 7.0 + _Phase) * _PulseAmount;
                color *= pulse;

                // Clear center, crisp translucent rim, opaque bright specular dots
                half baseAlpha = lerp(_CenterOpacity, _RimOpacity, fresnel);
                half alpha = saturate(baseAlpha + spec1 * 0.85 + spec2 * 0.45);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
