Shader "BurningEngine/TireSmoke"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Particle
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Fragment Vert(Particle input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                float2 offset = input.uv - .5;
                float core = 1 - smoothstep(.08, .49, length(offset));
                float lobes = .82 + .18 * sin(19 * offset.x + 11 * offset.y) * cos(15 * offset.y);
                return fixed4(input.color.rgb, input.color.a * core * lobes);
            }
            ENDCG
        }
    }
}
