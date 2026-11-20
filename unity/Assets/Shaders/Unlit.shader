// Unlit vertex colour times a colour: the sky dome, glows, beacon lenses. Optional fog and transparency.
Shader "Backlot/Unlit"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _UseVertexColor ("Use vertex colour", Float) = 1
        _Fog ("Fog", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 1
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull] Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _BaseColor; float _UseVertexColor; float _Fog; CBUFFER_END
            struct A { float4 pos : POSITION; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float4 col : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(A a) { UNITY_SETUP_INSTANCE_ID(a); V o; o.cs = TransformObjectToHClip(a.pos.xyz); o.col = (_UseVertexColor > 0.5 ? a.col : 1) * _BaseColor; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 frag(V i) : SV_Target { half4 c = i.col; if (_Fog > 0.5) c.rgb = MixFog(c.rgb, i.fog); return c; }
            ENDHLSL
        }
    }
}
