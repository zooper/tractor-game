Shader "Backlot/DrySnowPatch"
{
    Properties { _Color("Snow", Color)=(.84,.9,.96,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            StructuredBuffer<float4> _Snow;
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END
            struct Input { float3 position:POSITION; uint vertex:SV_VertexID; };
            struct Output { float4 position:SV_POSITION; float3 normal:TEXCOORD0; float pack:TEXCOORD1; };
            Output Vert(Input i)
            {
                float4 snow=_Snow[i.vertex];
                Output o;
                o.position=TransformObjectToHClip(float3(i.position.x,snow.x,i.position.z));
                o.normal=TransformObjectToWorldNormal(float3(snow.y,sqrt(saturate(1-dot(snow.yz,snow.yz))),snow.z));
                o.pack=snow.w;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                Light sun=GetMainLight();
                half3 n=normalize(i.normal);
                half3 lighting=.32+sun.color*.68*saturate(dot(n,sun.direction));
                return half4(_Color.rgb*lighting*lerp(1,.83,saturate(i.pack)),1);
            }
            ENDHLSL
        }
    }
}
