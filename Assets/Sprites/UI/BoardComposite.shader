Shader "Carcassonne/Board Composite" {
    Properties {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            struct VertexInput {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct FragmentInput {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            FragmentInput Vertex(VertexInput input) {
                FragmentInput output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // Камера вже помножила RGB на альфу, коли малювала плитки й позначки.
            fixed4 Fragment(FragmentInput input) : SV_Target {
                fixed4 board = tex2D(_MainTex, input.uv);
                board.rgb *= input.color.rgb * input.color.a;
                board.a *= input.color.a;
                return board;
            }
            ENDCG
        }
    }
}
