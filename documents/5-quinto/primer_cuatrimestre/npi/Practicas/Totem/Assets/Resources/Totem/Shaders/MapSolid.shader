// Maqueta del mapa 3D: textura × color de vértice (la luz va calculada en el color), opaca y con
// profundidad, para que los edificios se tapen bien entre sí. Sin caras traseras ocultas porque el
// STL no trae todas las caras orientadas igual. Está en Resources para que la build lo incluya.
Shader "Totem/MapSolid"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Color ("Tinte", Color) = (1,1,1,1)
        _FogColor ("Color de la niebla", Color) = (0.08,0.05,0.06,1)
        _FogNear ("Niebla desde", Float) = 18
        _FogFar ("Niebla hasta", Float) = 42
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _FogColor;
            float _FogNear;
            float _FogFar;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float dist : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                o.dist = length(UnityObjectToViewPos(v.vertex));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                // Un poco de niebla hacia el fondo: da profundidad sin luces de verdad.
                float f = saturate((i.dist - _FogNear) / (_FogFar - _FogNear));
                c.rgb = lerp(c.rgb, _FogColor.rgb, f * 0.65);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
