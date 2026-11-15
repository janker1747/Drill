Shader "Drill/Scrolling Background"
{
    Properties
    {
        [PerRendererData] _MainTex ("Soil", 2D) = "white" {}
        [PerRendererData] _BackLayerFrom ("Previous layer", 2D) = "white" {}
        [PerRendererData] _BackLayerTo ("Next layer", 2D) = "white" {}
        _BackLayerBlend ("Layer blend", Vector) = (0,0,1,0)
        _Color ("Tint", Color) = (1,1,1,1)
        _BackAnchor ("Anchor", Vector) = (0,0,0,0)
        _BackScroll ("Scroll", Vector) = (0,0,0,0)
        _BackTileSize ("Texture world size", Vector) = (24,24,0,0)
        _BackCellSize ("Grid cell size", Vector) = (3,3,0,0)
        _BackGridColor ("Grid", Color) = (0.72,0.48,0.28,0.55)
        _BackGridWidth ("Grid width", Float) = 0.09
        _BackStratumTint ("Depth layer tint", Color) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _BackLayerFrom, _BackLayerTo;
                float4 _Color, _BackAnchor, _BackScroll, _BackTileSize, _BackCellSize, _BackGridColor, _BackStratumTint, _BackLayerBlend;
                float _BackGridWidth;
            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 localWorld : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = mul(unity_ObjectToWorld, float4(input.positionOS, 1)).xyz;
                output.positionCS = UnityObjectToClipPos(float4(input.positionOS, 1));
                output.localWorld = world.xy - _BackAnchor.xy;
                output.color = input.color * _Color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 ground = input.localWorld + _BackScroll.xy;
                float2 tile = ground / _BackTileSize.xy;
                // Both layers use the same world UVs. Only one texture is needed after a transition.
                half4 next = _BackLayerBlend.y > 0 ? tex2D(_BackLayerTo, tile) : tex2D(_MainTex, tile);
                half4 color = next;
                if (_BackLayerBlend.z < 1)
                {
                    half4 previous = _BackLayerBlend.x > 0 ? tex2D(_BackLayerFrom, tile) : tex2D(_MainTex, tile);
                    color = lerp(previous, next, _BackLayerBlend.z);
                }
                color *= input.color;
                // Cell centers lie on the player's grid; boundaries are half a cell away.
                float2 distanceToLine = abs(frac(ground / _BackCellSize.xy) - 0.5) * _BackCellSize.xy;
                float2 antialias = max(fwidth(ground), 0.0001);
                float2 lines = 1.0 - smoothstep(_BackGridWidth * 0.5,
                    _BackGridWidth * 0.5 + antialias, distanceToLine);
                color.rgb = lerp(color.rgb, _BackGridColor.rgb, max(lines.x, lines.y) * _BackGridColor.a);
                float authoredLayer = lerp(_BackLayerBlend.x, _BackLayerBlend.y, _BackLayerBlend.z);
                color.rgb *= lerp(half3(1,1,1), _BackStratumTint.rgb, _BackStratumTint.a * (1 - authoredLayer));
                return color;
            }
            ENDCG
        }
    }
}
