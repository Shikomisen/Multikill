// LeaderOutline — classic inverted-hull outline for the Built-in pipeline.
// Pushes vertices out along their normals and draws back faces only, so the
// result is a colored rim around the silhouette. _ZTestMode lets the same
// material be occluded by walls (LEqual = 4) or drawn only where hidden behind
// geometry (Greater = 5), which the see-through bounty effect uses.
Shader "Multikill/LeaderOutline"
{
    Properties
    {
        _Color ("Outline Color", Color) = (1, 0.12, 0.1, 1)
        _Outline ("Outline Width", Float) = 0.045
        _ZTestMode ("ZTest Mode", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite Off
            ZTest [_ZTestMode]
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Outline;
            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 n = normalize(v.normal);
                v.vertex.xyz += n * _Outline;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
