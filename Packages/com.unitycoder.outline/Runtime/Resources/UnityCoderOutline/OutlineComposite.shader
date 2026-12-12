Shader "Hidden/UnityCoder/Outline/Composite"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZTest Always
        ZWrite Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        TEXTURE2D_X(_KMO_FilteredMask);
        float4 _KMO_Radius;   // UV radius xy, mask texel radius zw
        float4 _KMO_Sampling; // directions, rings
        float4 _KMO_Style;    // placement, visibility, fill opacity, hidden opacity
        float4 _KMO_Pattern;  // pattern, period, speed, time
        float4 _KMO_Animation;// pulse minimum, frequency, render width, render height
        float4 _KMO_Color;
        float4 _KMO_HiddenColor;
        float4 _KMO_AlternateColor;

        // The two mask channels are full silhouette and visible silhouette.
        half2 Mask(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rg;
        }
        static const float2 Directions[16] = {
            float2(1,0), float2(0.9238795,0.3826834), float2(0.7071068,0.7071068), float2(0.3826834,0.9238795),
            float2(0,1), float2(-0.3826834,0.9238795), float2(-0.7071068,0.7071068), float2(-0.9238795,0.3826834),
            float2(-1,0), float2(-0.9238795,-0.3826834), float2(-0.7071068,-0.7071068), float2(-0.3826834,-0.9238795),
            float2(0,-1), float2(0.3826834,-0.9238795), float2(0.7071068,-0.7071068), float2(0.9238795,-0.3826834)
        };
        half4 RoundedExtrema(float2 uv, half2 center)
        {
            half2 hi = center, lo = center;
            int dirs = (int)_KMO_Sampling.x;
            int rings = (int)_KMO_Sampling.y;
            int stride = dirs == 16 ? 1 : 2;
            [loop] for (int ring = 1; ring <= rings; ++ring)
            {
                float2 radius = _KMO_Radius.xy * ((float)ring / rings);
                [loop] for (int i = 0; i < 16; i += stride)
                {
                    half2 m = Mask(uv + Directions[i] * radius);
                    hi = max(hi, m); lo = min(lo, m);
                }
            }
            return half4(hi, lo);
        }
        half4 FragHorizontal(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half2 hi = Mask(uv), lo = hi;
            float radius = max(_KMO_Radius.z, 0.0001);
            int steps = (int)ceil(radius);
            float stepUV = _KMO_Radius.x / radius;
            [loop] for (int i = 1; i <= steps; ++i)
            {
                float offset = min((float)i, radius) * stepUV;
                half2 a = Mask(uv + float2(offset,0));
                half2 b = Mask(uv - float2(offset,0));
                hi = max(hi, max(a,b)); lo = min(lo, min(a,b));
            }
            return half4(hi, lo);
        }
        half4 FilterSample(float2 uv)
        { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0); }
        half4 FragVertical(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half4 c = FilterSample(uv);
            half2 hi = c.rg, lo = c.ba;
            float radius = max(_KMO_Radius.w, 0.0001);
            int steps = (int)ceil(radius);
            float stepUV = _KMO_Radius.y / radius;
            [loop] for (int i = 1; i <= steps; ++i)
            {
                float offset = min((float)i, radius) * stepUV;
                half4 a = FilterSample(uv + float2(0,offset));
                half4 b = FilterSample(uv - float2(0,offset));
                hi = max(hi, max(a.rg,b.rg)); lo = min(lo, min(a.ba,b.ba));
            }
            return half4(hi, lo);
        }
        half2 Edge(half2 center, half4 extrema, int placement)
        {
            half2 outer = saturate(extrema.rg - center);
            half2 inner = saturate(center - extrema.ba);
            if (placement == 0) return outer;
            if (placement == 1) return inner;
            if (placement == 2) return saturate(outer + inner);
            return half2(0,0);
        }
        // Accumulate premultiplied layers, then convert for the alpha blend state.
        void Layer(inout float3 rgb, inout float a, float4 tint, float coverage)
        {
            float alpha = saturate(tint.a * coverage);
            rgb = tint.rgb * alpha + rgb * (1.0 - alpha);
            a = alpha + a * (1.0 - alpha);
        }
        float4 Compose(float2 uv, half2 center, half4 extrema)
        {
            int placement = (int)_KMO_Style.x;
            int visibility = (int)_KMO_Style.y;
            int pattern = (int)_KMO_Pattern.x;
            half2 edge = Edge(center, extrema, placement);
            float fill = placement == 3 ? 1.0 : _KMO_Style.z;
            if (placement == 3 && _KMO_Style.z > 0) fill = _KMO_Style.z;
            float visibleEdge = visibility == 1 ? edge.r : edge.g;
            float visibleFill = visibility == 1 ? center.r : center.g;
            float hiddenEdge = 0.0, hiddenFill = 0.0;
            if (visibility == 2)
            {
                // Draw only the full-object boundary, not the occluder's cut line.
                visibleEdge = min(edge.r, edge.g);
                hiddenEdge = saturate(edge.r - visibleEdge);
                hiddenFill = saturate(center.r - center.g);
            }
            float4 lineColor = _KMO_Color;
            float4 hiddenLine = _KMO_HiddenColor;
            float modulation = 1.0;
            if (pattern == 1 || pattern == 2)
            {
                float2 pixel = uv * _KMO_Animation.zw;
                float phase = frac((pixel.x + pixel.y - _KMO_Pattern.w * _KMO_Pattern.z) / _KMO_Pattern.y);
                float stripe = step(0.5, phase);
                if (pattern == 1) modulation = stripe;
                else
                {
                    lineColor = lerp(lineColor, _KMO_AlternateColor, stripe);
                    hiddenLine = lerp(hiddenLine, _KMO_AlternateColor, stripe);
                }
            }
            else if (pattern == 3)
                modulation = lerp(_KMO_Animation.x, 1.0, 0.5 + 0.5 * sin(_KMO_Pattern.w * _KMO_Animation.y * 6.2831853));
            float3 rgb = 0;
            float a = 0;
            Layer(rgb, a, _KMO_HiddenColor, hiddenFill * fill * _KMO_Style.w);
            Layer(rgb, a, _KMO_Color, visibleFill * fill);
            Layer(rgb, a, hiddenLine, hiddenEdge * _KMO_Style.w * modulation);
            Layer(rgb, a, lineColor, visibleEdge * modulation);
            return float4(a > 0.00001 ? rgb / a : float3(0,0,0), a);
        }
        float4 FragRounded(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half2 center = Mask(uv);
            int placement = (int)_KMO_Style.x;
            half4 extrema = half4(center, center);
            // Avoid the neighbor loop for pixels that cannot contribute to an inner edge.
            if (placement != 3 && !(placement == 1 && center.r <= 0.0) && !(placement == 0 && center.r >= 1.0 && center.g >= 1.0))
                extrema = RoundedExtrema(uv, center);
            return Compose(uv, center, extrema);
        }
        float4 FragBox(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half2 center = Mask(uv);
            half4 extrema = SAMPLE_TEXTURE2D_X_LOD(_KMO_FilteredMask, sampler_LinearClamp, uv, 0);
            return Compose(uv, center, extrema);
        }
        ENDHLSL
        Pass
        {
            Name "RoundedComposite"
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragRounded
            ENDHLSL
        }
        Pass
        {
            Name "HorizontalFilter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragHorizontal
            ENDHLSL
        }
        Pass
        {
            Name "VerticalFilter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragVertical
            ENDHLSL
        }
        Pass
        {
            Name "BoxComposite"
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBox
            ENDHLSL
        }
    }
    Fallback Off
}
