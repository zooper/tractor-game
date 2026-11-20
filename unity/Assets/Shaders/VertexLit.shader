// A physically based URP surface for the game's code-built meshes: base colour times the vertex colour,
// roughness and metalness as numbers, lit by the sun (with shadows), the extra lights, ambient and fog.
// Like three.js's MeshStandardMaterial with vertexColors, which is what the web version used everywhere.
Shader "Backlot/VertexLit"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _BaseMap ("Texture", 2D) = "white" {}
        _Roughness ("Roughness", Range(0,1)) = 0.85
        _Metallic ("Metalness", Range(0,1)) = 0
        [HDR] _Emission ("Emission", Color) = (0,0,0,0)
        _UseVertexColor ("Use vertex colour", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 1
        _Surface ("Transparent", Float) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float4 _BaseMap_ST; float _Roughness; float _Metallic; float4 _Emission; float _UseVertexColor; float _Surface;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _INSTCOLOR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // instanced meshes with a colour each (clumps, tufts, trees): set as _InstColor through a property block
            #if defined(UNITY_INSTANCING_ENABLED) && defined(_INSTCOLOR)
            UNITY_INSTANCING_BUFFER_START(PerInst) UNITY_DEFINE_INSTANCED_PROP(float4, _InstColor) UNITY_INSTANCING_BUFFER_END(PerInst)
            #endif

            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 nw : TEXCOORD1; float4 col : TEXCOORD2; float2 uv : TEXCOORD3; float fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A a)
            {
                V o; UNITY_SETUP_INSTANCE_ID(a); UNITY_TRANSFER_INSTANCE_ID(a, o);
                VertexPositionInputs p = GetVertexPositionInputs(a.pos.xyz);
                o.cs = p.positionCS; o.ws = p.positionWS;
                o.nw = TransformObjectToWorldNormal(a.nrm);
                o.col = _UseVertexColor > 0.5 ? a.col : float4(1,1,1,1);
                #if defined(UNITY_INSTANCING_ENABLED) && defined(_INSTCOLOR)
                o.col *= UNITY_ACCESS_INSTANCED_PROP(PerInst, _InstColor);
                #endif
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 albedo = _BaseColor * i.col * tex;
                float3 n = normalize(i.nw); if (front) n = -n; // mirrored camera: "front" is the far side
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo.rgb; s.alpha = albedo.a; s.metallic = _Metallic; s.smoothness = 1 - _Roughness;
                s.occlusion = 1; s.emission = _Emission.rgb; s.specular = 0; s.normalTS = float3(0,0,1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, _Surface > 0.5 ? albedo.a : 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A a) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 ws = TransformObjectToWorld(a.pos.xyz), nw = TransformObjectToWorldNormal(a.nrm);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - ws);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A a) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(a); return TransformObjectToHClip(a.pos.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 nw : TEXCOORD0; };
            V vert(A a) { UNITY_SETUP_INSTANCE_ID(a); V o; o.cs = TransformObjectToHClip(a.pos.xyz); o.nw = TransformObjectToWorldNormal(a.nrm); return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target { float3 n = normalize(i.nw); if (front) n = -n; return half4(n, 0); }
            ENDHLSL
        }
    }
}
