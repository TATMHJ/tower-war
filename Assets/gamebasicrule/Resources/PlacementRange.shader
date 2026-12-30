Shader "TowerDefense/PlacementRange"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 cell : TEXCOORD0;
                float4 edges : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION, float4 cell : TEXCOORD0, float4 edges : TEXCOORD1)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.cell = cell;
                o.edges = edges;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 每格使用 256 个设计单位，跨格保持斜纹相位连续。
                float2 p = i.cell.xy * 256;
                float2 inset = min(p,256-p);
                float d = min(inset.x,inset.y);
                float phase = p.x-p.y+i.cell.z;
                float aa = clamp(fwidth(phase)*0.5,0.5,6);
                float dist = abs(frac((phase-4)/40+0.5)-0.5)*40;
                float stripe = 1-smoothstep(4-aa,4+aa,dist);
                float4 c = lerp(float4(255,255,180,41),float4(255,255,164,178),stripe);
                if(d<6) c = float4(255,255,210,184);
                if(d<3) c = float4(77,83,82,110);

                // 仅暴露在范围外侧的边绘制粗边和角标。
                float4 side = float4(p,256-p)+(1-i.edges)*256;
                float2 corner = min(side.xy,side.zw);
                float outer = min(corner.x,corner.y);
                if(outer<12) c = float4(67,78,79,162);
                if(outer>=3 && outer<9) c = float4(255,255,163,255);
                if(outer<9 && max(corner.x,corner.y)<46) c = float4(255,255,240,255);

                if(i.cell.w>0.5)
                {
                    c = float4(10,125,155,80);
                    if(d<15) c = float4(9,63,72,230);
                    if(d>=4 && d<10) c = float4(45,231,244,255);
                    if(d<14 && max(inset.x,inset.y)<51) c = float4(195,255,255,255);
                }
                c /= 255;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c.rgb = GammaToLinearSpace(c.rgb);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
