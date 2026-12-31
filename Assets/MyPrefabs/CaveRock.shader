//Like URP's Mesh2D-Lit-Default shader, but it mixes the textures of up to 4 biomes and uses the vertex colors.
//CaveWalls fills in the textures and tells for every vertex how much of each biome it has.
//The glow textures don't need light, so they also show in the dark.
Shader "Custom/CaveRock"
{
    Properties
    {
        _MainTex("Biome 0", 2D) = "white" {}
        _Biome1("Biome 1", 2D) = "white" {}
        _Biome2("Biome 2", 2D) = "white" {}
        _Biome3("Biome 3", 2D) = "white" {}
        _Glow0("Glow 0", 2D) = "black" {}
        _Glow1("Glow 1", 2D) = "black" {}
        _Glow2("Glow 2", 2D) = "black" {}
        _Glow3("Glow 3", 2D) = "black" {}
        //The rock textures are mid grey, so this brings the colors from CaveWalls back to full strength.
        _Brightness("Brightness", Float) = 1
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            //CaveWalls turns these on for the materials that need them.
            #pragma multi_compile_local_fragment _ MORE_BIOMES
            #pragma multi_compile_local_fragment _ HAS_GLOW

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                half4 biomes : TEXCOORD1;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                half4 biomes : TEXCOORD4;
            };

            float _Brightness;

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            TEXTURE2D(_Biome1);
            TEXTURE2D(_Biome2);
            TEXTURE2D(_Biome3);
            TEXTURE2D(_Glow0);
            TEXTURE2D(_Glow1);
            TEXTURE2D(_Glow2);
            TEXTURE2D(_Glow3);

            Varyings LitVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.color = input.color;
                o.biomes = input.biomes;
                return o;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                half4 amount = input.biomes;
                half3 rock = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                #ifdef MORE_BIOMES
                rock = rock * amount.x
                    + SAMPLE_TEXTURE2D(_Biome1, sampler_MainTex, input.uv).rgb * amount.y
                    + SAMPLE_TEXTURE2D(_Biome2, sampler_MainTex, input.uv).rgb * amount.z
                    + SAMPLE_TEXTURE2D(_Biome3, sampler_MainTex, input.uv).rgb * amount.w;
                #endif
                half3 glow = 0;
                #ifdef HAS_GLOW
                glow = SAMPLE_TEXTURE2D(_Glow0, sampler_MainTex, input.uv).rgb * amount.x;
                #ifdef MORE_BIOMES
                glow += SAMPLE_TEXTURE2D(_Glow1, sampler_MainTex, input.uv).rgb * amount.y
                    + SAMPLE_TEXTURE2D(_Glow2, sampler_MainTex, input.uv).rgb * amount.z
                    + SAMPLE_TEXTURE2D(_Glow3, sampler_MainTex, input.uv).rgb * amount.w;
                #endif
                #endif
                rock *= input.color.rgb * _Brightness;

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(rock, 1, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);
                lit.rgb += glow;
                return lit;
            }
            ENDHLSL
        }
    }
}
