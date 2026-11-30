Shader "LSD/Sense Glitch"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Amount ("Intensity", Range(0, 1)) = 0
        _Bands ("Bands", Float) = 38
        _Seed ("Frame", Float) = 0
        _Overlay ("Transparent gameplay overlay", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            float _Amount, _Bands, _Seed, _Overlay;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float Noise(float value)
            {
                return frac(sin(value * 12.9898) * 43758.5453);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                if (_Amount <= 0 && _Overlay < .5)
                    return tex2D(_MainTex, input.uv) * input.color;

                float band = floor(input.uv.y * max(1, _Bands));
                float noise = Noise(band + _Seed * 103.7 + 1);
                float strength = step(.63, noise) * _Amount;
                float shift = (Noise(band + _Seed * 41.1 + 3) - .5) * .14 * strength;
                float scan = step(.74, frac(input.uv.y * 180));

                if (_Overlay > .5)
                {
                    float block = step(.28, Noise(floor((input.uv.x + shift) * 13) + band * 17 + _Seed * 7));
                    float3 tint = lerp(float3(.09,.14,.2), float3(.52,.8,1), step(.83, noise));
                    return fixed4(tint, (strength * block * .45 + scan * _Amount * .13)) * input.color;
                }

                float2 uv = saturate(input.uv + float2(shift, 0));
                fixed4 color = tex2D(_MainTex, uv);
                float split = strength * .012;
                color.r = tex2D(_MainTex, saturate(uv + float2(split, 0))).r;
                color.b = tex2D(_MainTex, saturate(uv - float2(split, 0))).b;
                color.rgb *= 1 - scan * _Amount * .25;
                return color * input.color;
            }
            ENDCG
        }
    }
}
