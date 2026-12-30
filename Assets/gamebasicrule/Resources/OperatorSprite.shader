Shader "TowerDefense/OperatorSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _DepthScale ("Depth per local unit", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex OperatorVert
            #pragma fragment SpriteFrag
            #include "UnityCG.cginc"
            #include "UnitySprites.cginc"
            float _DepthScale;

            v2f OperatorVert(appdata_t input)
            {
                v2f output = SpriteVert(input);
                // 鞋底使用地块深度，向上逐步靠近镜头，仅改变深度测试值。
                float rise = input.vertex.y * _DepthScale;
                float4 clip = output.vertex;
                float2 zw = clip.zw + rise * float2(UNITY_MATRIX_P._m22, UNITY_MATRIX_P._m32);
                output.vertex.z = zw.x * clip.w / max(zw.y, 0.001);
                return output;
            }
            ENDCG
        }
    }
}
