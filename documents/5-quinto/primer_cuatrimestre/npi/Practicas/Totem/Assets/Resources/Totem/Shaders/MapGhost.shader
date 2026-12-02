// Versión translúcida de MapSolid para cristales (paseo cubierto, ventanas) y para las plantas
// inactivas cuando el usuario aísla una planta concreta en el mapa 3D.
Shader "Totem/MapGhost"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Color ("Tinte", Color) = (1,1,1,1)
        _GhostTint ("Tinte fantasma", Color) = (0.76,0.82,0.92,1)
        _GhostMix ("Mezcla fantasma", Range(0,1)) = 0.55
        _Alpha ("Opacidad", Range(0,1)) = 0.042
        _FogColor ("Color de la niebla", Color) = (0.08,0.05,0.06,1)
        _FogNear ("Niebla desde", Float) = 24
        _FogFar ("Niebla hasta", Float) = 72
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _GhostTint;
            float _GhostMix;
            float _Alpha;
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
                c.rgb = lerp(c.rgb, _GhostTint.rgb, _GhostMix);
                float f = saturate((i.dist - _FogNear) / max(0.001, _FogFar - _FogNear));
                c.rgb = lerp(c.rgb, _FogColor.rgb, f * 0.55);
                c.a = _Alpha;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
