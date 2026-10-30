Shader "Drill/Scrolling Background"
{
    Properties
    {
        [PerRendererData] _MainTex ("Soil", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BackAnchor ("Anchor", Vector) = (0,0,0,0)
        _BackScroll ("Scroll", Vector) = (0,0,0,0)
        _BackTileSize ("Texture world size", Vector) = (24,24,0,0)
        _BackCellSize ("Grid cell size", Vector) = (3,3,0,0)
        _BackGridColor ("Grid", Color) = (0.72,0.48,0.28,0.55)
        _BackGridWidth ("Grid width", Float) = 0.09
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _BackAnchor, _BackScroll, _BackTileSize, _BackCellSize, _BackGridColor;
                float _BackGridWidth;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 localWorld : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.localWorld = world.xy - _BackAnchor.xy;
                output.color = input.color * _Color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 ground = input.localWorld + _BackScroll.xy;
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, ground / _BackTileSize.xy) * input.color;
                // Cell centers lie on the player's grid; boundaries are half a cell away.
                float2 distanceToLine = abs(frac(ground / _BackCellSize.xy) - 0.5) * _BackCellSize.xy;
                float2 antialias = max(fwidth(ground), 0.0001);
                float2 lines = 1.0 - smoothstep(_BackGridWidth * 0.5,
                    _BackGridWidth * 0.5 + antialias, distanceToLine);
                color.rgb = lerp(color.rgb, _BackGridColor.rgb, max(lines.x, lines.y) * _BackGridColor.a);
                return color;
            }
            ENDHLSL
        }
    }
}
