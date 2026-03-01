Shader "2D/Sprite-DropShadow"
{
    Properties
    {
        _MainTex        ("Sprite Texture", 2D) = "white" {}
        _Color          ("Tint", Color) = (1,1,1,1)

        _ShadowOffset   ("Shadow Offset (UV)", Vector) = (0.02, -0.02, 0, 0)
        _ShadowColor    ("Shadow Color", Color) = (0, 0, 0, 0.5)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile _ PIXELSNAP_ON

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadowColor;
            float4 _ShadowOffset;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                #ifdef PIXELSNAP_ON
                o.vertex = UnityPixelSnap(o.vertex);
                #endif
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Sample sprite at current UV
                fixed4 sprite = tex2D(_MainTex, i.texcoord);
                // Sample same texture at offset UV for shadow shape
                float2 shadowUV = i.texcoord + _ShadowOffset.xy;
                fixed4 shadowTex = tex2D(_MainTex, shadowUV);

                // Composite: shadow behind, sprite in front (same pass, one texture)
                fixed4 col = _ShadowColor;
                col.a *= shadowTex.a;
                col.rgb = lerp(col.rgb, sprite.rgb * i.color.rgb, sprite.a);
                col.a = max(col.a, sprite.a * i.color.a);
                return col;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
