// A soft round spot on the track. Used below raised cymbals, see KitShadow.cs
Shader "KitShadow"
{
    Properties
    {
        _Color ("Color", Color) = (0, 0, 0, 0.6)
    }

    SubShader
    {
        // Above the track and its effects on the lanes, below everything transparent on top
        Tags { "RenderType"="Transparent" "Queue"="Transparent-24" "IgnoreProjector"="True" }

        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Art/Shaders/highways.hlsl"

            half4 _Color;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = YargTransformWorldToHClip(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.uv = IN.uv * 2.0 - 1.0;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 color = _Color;
                color.a *= 1.0 - smoothstep(0.5, 1.0, length(IN.uv));
                return color;
            }
            ENDHLSL
        }
    }
}
