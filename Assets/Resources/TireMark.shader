Shader "BurningEngine/TireMark"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float _MarkClock;
            float4 _MarkAge;

            struct Vertex
            {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                float edge = smoothstep(0, .17, min(input.uv.x, 1 - input.uv.x));
                float fade = 1 - smoothstep(_MarkAge.x, _MarkAge.y, _MarkClock - input.uv.y);
                return fixed4(input.color.rgb, edge * fade * input.color.a);
            }
            ENDCG
        }
    }
}
