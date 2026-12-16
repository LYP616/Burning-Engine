Shader "BurningEngine/RaceBodyDamage"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Livery ("Livery", Color) = (1,1,1,0)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = .5
        _Metallic ("Metallic", Range(0,1)) = 0
        _MetallicGlossMap ("Metallic/Smoothness", 2D) = "white" {}
        _GlossMapScale ("Smoothness scale", Range(0,1)) = 1
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal scale", Float) = 1
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion strength", Range(0,1)) = 1
        _EmissionMap ("Emission", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission color", Color) = (0,0,0,0)
        [HideInInspector] _DamagePoint ("Point and radius", Vector) = (0,0,0,0)
        [HideInInspector] _DamageMotion ("Motion and wear", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow vertex:dent
        #pragma shader_feature_local _NORMALMAP
        #pragma shader_feature_local _METALLICGLOSSMAP
        #pragma shader_feature_local _EMISSION
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _OcclusionMap, _EmissionMap;
        half _Glossiness, _Metallic, _GlossMapScale, _BumpScale, _OcclusionStrength;
        fixed4 _Color, _EmissionColor, _Livery;
        float4 _DamagePoint, _DamageMotion;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldPos;
        };

        float damageFalloff(float3 delta)
        {
            return 1.0 - smoothstep(0.0, max(_DamagePoint.w, .001), length(delta));
        }

        void dent(inout appdata_full v)
        {
            float3 delta = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz - _DamagePoint.xyz);
            v.vertex.xyz += _DamageMotion.xyz * damageFalloff(delta);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 hit = mul(unity_ObjectToWorld, float4(_DamagePoint.xyz, 1.0)).xyz;
            half abrasion = damageFalloff(IN.worldPos - hit) * _DamageMotion.w;
            fixed4 paint = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half high = max(paint.r, max(paint.g, paint.b));
            half low = min(paint.r, min(paint.g, paint.b));
            half mask = smoothstep(.045, .23, high - low) * _Livery.a;
            paint.rgb = lerp(paint.rgb, _Livery.rgb * high, mask);
            o.Albedo = paint.rgb * (1.0 - abrasion * .62);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            #ifdef _METALLICGLOSSMAP
                half4 finish = tex2D(_MetallicGlossMap, IN.uv_MainTex);
                o.Metallic = finish.r;
                o.Smoothness = finish.a * _GlossMapScale;
            #endif
            o.Smoothness *= 1.0 - abrasion * .70;
            o.Occlusion = lerp(1.0, tex2D(_OcclusionMap, IN.uv_MainTex).g, _OcclusionStrength);
            #ifdef _NORMALMAP
                o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            #endif
            #ifdef _EMISSION
                o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb;
            #endif
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
