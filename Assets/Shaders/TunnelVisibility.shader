Shader "Drill/Tunnel Visibility"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FogColor ("Cave darkness", Color) = (0.015, 0.011, 0.022, 1)
        _FogAmount ("Darkness", Range(0, 1)) = 0
        _VisionCenter ("Light center", Vector) = (0, 0, 0, 0)
        _VisionRadius ("Clear radius", Float) = 6
        _VisionFeather ("Soft edge", Float) = 3.75
        _PixelSize ("World pixel size", Float) = 0.1875
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct AppData { float4 vertex : POSITION; };
            struct Varyings { float4 vertex : SV_POSITION; float2 world : TEXCOORD0; };
            float4 _VisionCenter, _FogColor;
            float _VisionRadius, _VisionFeather, _FogAmount, _PixelSize;
            Varyings Vert(AppData v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }
            fixed4 Frag(Varyings i) : SV_Target
            {
                float pixel = max(_PixelSize, .0001);
                float2 ground = floor(i.world / pixel + .5) * pixel;
                float distance = length(ground - _VisionCenter.xy);
                float shadow = smoothstep(_VisionRadius, _VisionRadius + max(.001, _VisionFeather), distance);
                return fixed4(_FogColor.rgb, shadow * _FogAmount);
            }
            ENDCG
        }
    }
}
