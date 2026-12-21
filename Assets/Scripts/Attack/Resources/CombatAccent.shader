Shader "Combat/Accent"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings { float4 vertex : SV_POSITION; half4 color : COLOR; };
            Varyings vert(float4 position : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(position);
                o.color = color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
