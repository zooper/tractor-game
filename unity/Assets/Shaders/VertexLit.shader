// A physically based URP surface for the game's code-built meshes: base colour times the vertex colour,
// roughness and metalness as numbers, lit by the sun (with shadows), the extra lights, ambient and fog.
// Like three.js's MeshStandardMaterial with vertexColors, which is what the web version used everywhere.
Shader "Backlot/VertexLit"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _BaseMap ("Texture", 2D) = "white" {}
        _Display ("Unlit display", Float) = 0
        _Roughness ("Roughness", Range(0,1)) = 0.85
        _Metallic ("Metalness", Range(0,1)) = 0
        [HDR] _Emission ("Emission", Color) = (0,0,0,0)
        _EmissionMap ("Emission texture", 2D) = "white" {}
        _UseVertexColor ("Use vertex colour", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 1
        _Surface ("Transparent", Float) = 0
        [HideInInspector] _IceTerrain ("Rink gloss in vertex alpha", Float) = 0
        [HideInInspector] _WinterGlass ("Glass frost and snow", Vector) = (0,0,0,0)
        [HideInInspector] _SweepOrigin ("Wiper origin", Vector) = (0,0,0,0)
        [HideInInspector] _SweepUp ("Wiper up", Vector) = (0,1,0,0)
        [HideInInspector] _SweepRight ("Wiper right", Vector) = (1,0,0,0)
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
            float4 _BaseColor; float4 _BaseMap_ST; float _Roughness; float _Metallic; float4 _Emission; float _UseVertexColor; float _Surface; float _Display; float _IceTerrain;
            float4 _SweepOrigin; float4 _SweepUp; float4 _SweepRight; float4 _WinterGlass;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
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
                if (_Display > .5) return half4(tex.rgb, 1);
                half4 albedo = _BaseColor * i.col * tex;
                float crystal=0;
                if (_Surface > .5 && _WinterGlass.x+_WinterGlass.y > .001)
                {
                    float3 p=TransformWorldToObject(i.ws);
                    float2 g=float2(p.x+p.z*.71,p.y+p.z*.23);
                    float2 cell=floor(g*30), local=frac(g*30)-.5;
                    float3 seed=frac(sin(float3(dot(cell,float2(57.2,23.4)),dot(cell,float2(12.7,76.3)),dot(cell,float2(37.3,67.7))))*43758.54);
                    local-=(seed.xy-.5)*.59;
                    float blade=1-smoothstep(.025,.09,min(abs(local.x),min(abs(local.x-local.y*.72),abs(local.x+local.y*.72))));
                    float arms=blade*(1-smoothstep(.19,.43,length(local)));
                    crystal=arms*smoothstep(1-_WinterGlass.x*.96,1-_WinterGlass.x*.96+.19,seed.z);
                    float frost=_WinterGlass.x*.14+crystal*.60;
                    float snow=_WinterGlass.y*(.14+.35*smoothstep(.48,.87,seed.y));
                    albedo.a=lerp(albedo.a,.87,saturate(frost+snow));
                    albedo.rgb=lerp(albedo.rgb,float3(.84,.92,.98),saturate(frost*2+snow));
                }
                if (_Surface > .5 && _SweepOrigin.w > 0)
                {
                    float3 offset = i.ws - _SweepOrigin.xyz;
                    float x = dot(offset, _SweepRight.xyz), y = dot(offset, _SweepUp.xyz);
                    float depth = abs(dot(offset, cross(_SweepRight.xyz, _SweepUp.xyz)));
                    float radius = length(float2(x,y));
                    float angle = atan2(x,max(.0001,y));
                    float arc = smoothstep(.31,.36,radius) * (1-smoothstep(.68,.73,radius));
                    arc *= (1-smoothstep(.046,.085,depth)) * (1-smoothstep(.58,.73,abs(angle+.26))) * step(0,y);
                    albedo.a = lerp(albedo.a, max(lerp(_SweepUp.w,.87,saturate(_WinterGlass.x*.14+crystal*.60)), albedo.a - _SweepOrigin.w), arc);
                }
                float3 n = normalize(i.nw); if (front) n = -n; // mirrored camera: "front" is the far side
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo.rgb; s.alpha = albedo.a; s.metallic = _Metallic; s.smoothness = 1 - _Roughness;
                s.occlusion = 1; s.emission = _Emission.rgb * SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb + crystal*.24; s.specular = 0; s.normalTS = float3(0,0,1);
                half glaze = _IceTerrain * saturate(i.col.a);
                s.smoothness = lerp(s.smoothness, .93, glaze);
                half4 c = UniversalFragmentPBR(d, s);
                if (glaze > .001)
                {
                    // Sky sheen remains visible outside the narrow sun glint, particularly from the cab.
                    half horizon = pow(1 - saturate(dot(n, d.viewDirectionWS)), 3);
                    half3 sky = max(SampleSH(half3(0,1,0)), half3(.045,.059,.085));
                    c.rgb += glaze * sky * (.11 + .72 * horizon);
                }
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
