// Volcano Rush - "flashlight" overlay of the treasure maze mini-game.
// Draws a dark veil over the maze, with a soft round hole around the mouse cursor.
// (The original shader was lost when the project was recovered from the build.)
// _MousePos and _Aspect are given by CursorSpotlightController in the overlay's own UV space (0..1),
// so the hole is always under the cursor, whatever the screen size or the canvas mode.
Shader "UI/SpotlightMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Veil colour", Color) = (0, 0, 0, 1)
        _MousePos ("Cursor position (overlay UV)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Hole radius (fraction of overlay height)", Float) = 0.1
        _Softness ("Soft edge width", Float) = 0.04
        _Aspect ("Overlay width / height", Float) = 1.777

        // Standard UI properties, so masks and stencils keep working
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            fixed4 _Color;
            float4 _MousePos;
            float _Radius, _Softness, _Aspect;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 d = i.uv - _MousePos.xy;
                d.x *= _Aspect;                       // round hole, not an ellipse
                float dist = length(d);
                float veil = smoothstep(_Radius, _Radius + _Softness, dist);   // 0 in the hole, 1 outside
                // The RawImage colour is half transparent in the prefab: ignore it, the veil must hide the X.
                return fixed4(_Color.rgb, _Color.a * veil);
            }
            ENDCG
        }
    }
}
