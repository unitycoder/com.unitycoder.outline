Shader "Hidden/UnityCoder/Outline/Mask"
{
    Properties
    {
        [HideInInspector] _KMO_AlphaTex("Alpha Texture", 2D) = "white" {}
        [HideInInspector] _KMO_AlphaST("Alpha ST", Vector) = (1,1,0,0)
        [HideInInspector] _KMO_AlphaParams("Alpha Params", Vector) = (-1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Mask"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One One
            BlendOp Max
            ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MaskVert
            #pragma fragment MaskFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_KMO_AlphaTex);
            SAMPLER(sampler_KMO_AlphaTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _KMO_AlphaST;
                float4 _KMO_AlphaParams;
            CBUFFER_END
            float4 _KMO_MaskSize;
            float4 _KMO_DepthParams;
            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings MaskVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS);
                o.positionCS = pos.positionCS;
                o.eyeDepth = -pos.positionVS.z;
                o.uv = input.uv * _KMO_AlphaST.xy + _KMO_AlphaST.zw;
                return o;
            }
            float SceneEyeDepth(float raw)
            {
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        raw = 1.0 - raw;
                    #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
                }
                return LinearEyeDepth(raw, _ZBufferParams);
            }
            half4 MaskFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_KMO_AlphaParams.x >= 0.0)
                {
                    half alpha = SAMPLE_TEXTURE2D(_KMO_AlphaTex, sampler_KMO_AlphaTex, input.uv).a;
                    clip(alpha * _KMO_AlphaParams.y - _KMO_AlphaParams.x);
                }
                half visible = 1.0;
                if (_KMO_DepthParams.x > 0.5)
                {
                    float2 uv = input.positionCS.xy * _KMO_MaskSize.zw;
                    float sceneDepth = SceneEyeDepth(SampleSceneDepth(uv));
                    float bias = _KMO_DepthParams.y + input.eyeDepth * _KMO_DepthParams.z;
                    visible = step(input.eyeDepth, sceneDepth + bias);
                }
                return half4(1.0, visible, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
