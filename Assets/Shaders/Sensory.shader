Shader "LSD/Sensory"
{
    Properties
    {
        _UseArt ("Use mode textures", Float) = 0
        _LightTex ("Light texture", 2D) = "white" {}
        _SoundTex ("Sound texture", 2D) = "white" {}
        _ScentTex ("Scent texture", 2D) = "white" {}
        _TileSize ("Floor tile size in world units", Float) = 1
        _Color ("Base color", Color) = (0.2,0.3,0.32,1)
        _Kind ("0 floor, 1 wall, 2 player, 3 creature, 4 scent, 5 bolt, 6 exit, 7 hole, 8 player scent", Float) = 0
        _Freshness ("Scent freshness", Range(0,1)) = 1
        _Resting ("Stationary bolt", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            float4 _Color, _Observer, _Aim, _Echoes[12], _CreatureEchoes[12];
            float _Kind, _Freshness, _Running, _Mode, _Clock, _EchoFade, _Resting, _LayeredSenses;
            float4 _LastFootstep, _LastScream;
            sampler2D _SightMap, _LightTex, _SoundTex, _ScentTex;
            float _UseArt, _TileSize;
            v2f vert(appdata v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 delta = i.world - _Observer.xy;
                float d = length(delta);
                float2 p = i.uv * 2 - 1;
                float shape = 1;
                if (_Kind >= 2 && _Kind <= 5) shape = 1 - smoothstep(.75, 1, length(p));
                if (_Kind == 2) shape = 1 - smoothstep(.75, 1, abs(p.x) + abs(p.y));
                if (_Kind == 8) shape = 1 - smoothstep(.5, 1, abs(p.x) + abs(p.y));
                float4 artwork = float4(1,1,1,1);
                if (_UseArt > .5)
                {
                    float2 artUV = _Kind == 0 ? i.world / max(.01, _TileSize) : i.uv;
                    if (_Running < .5 || _Mode < .5) artwork = tex2D(_LightTex, artUV);
                    else if (_Mode < 1.5) artwork = tex2D(_SoundTex, artUV);
                    else artwork = tex2D(_ScentTex, artUV);
                    shape = artwork.a;
                }
                if (shape < .01) discard;
                float edge = step(.88, max(abs(p.x), abs(p.y)));
                float grid = max(step(.965, frac(i.world.x)), step(.965, frac(i.world.y)));
                float3 baseColor = _Color.rgb * (_Kind == 0 ? .6 + .4 * grid : .65 + .35 * edge);
                if (_UseArt > .5) baseColor = artwork.rgb;
                float hazardStripe = .45 + .55 * step(.45, frac((i.uv.x + i.uv.y) * 14));
                if (_Kind == 7) baseColor = lerp(float3(.008,.011,.014), _Color.rgb * hazardStripe, edge);
                if (_Kind == 6)
                {
                    float stair = step(.56, frac(i.uv.y * 6)) * step(abs(p.x), .65);
                    baseColor *= .4 + .6 * stair;
                }
                if (_Running < .5) return float4(baseColor, shape);
                if (_Kind == 2)
                {
                    float3 playerColor = _Mode < .5 ? float3(1,.85,.15) : (_Mode < 1.5 ? float3(1,1,1) : float3(.65,1,.05));
                    return float4(_UseArt > .5 ? artwork.rgb : playerColor, shape);
                }
                if (_Kind == 4 || _Kind == 8)
                {
                    if (_Mode < 1.5) discard;
                    float a = shape * _Freshness * (.25 + .5 * _Freshness) * saturate(1 - d / 11);
                    return float4(_Color.rgb, a);
                }
                float angle = atan2(delta.y, delta.x) / 6.2831853;
                float visibleDistance = tex2D(_SightMap, float2(frac(angle), .5)).r * 16;
                float unblocked = 1 - smoothstep(visibleDistance + .08, visibleDistance + .23, d);
                float proximity = (1 - smoothstep(.4, 1.25, d)) * unblocked * .38;
                float beam = smoothstep(_Aim.z, min(1, _Aim.z + .07), dot(normalize(delta + .00001), _Aim.xy));
                float light = beam * (1 - smoothstep(_Observer.z * .65, _Observer.z, d)) * _Observer.w * unblocked;
                float echo = 0;
                if (_Mode > .5 && _Mode < 1.5)
                {
                    [unroll] for (int n = 0; n < 12; n++)
                    {
                        float4 pulse = _Kind == 3 ? _CreatureEchoes[n] : _Echoes[n];
                        float age = _Clock - pulse.z;
                        float r = length(i.world - pulse.xy);
                        float wave = step(r, age * 13) * (1 - smoothstep(pulse.w * .7, pulse.w, r));
                        float decay = saturate(1 - max(0, age - r / 13) / max(.1, _EchoFade));
                        echo = max(echo, wave * decay * step(0, age));
                    }
                }
                float3 color = baseColor * max(proximity, light);
                if (_Mode > .5 && _Mode < 1.5)
                {
                    float grey = _Kind == 0 ? .1 + .18 * grid : .4 + .52 * edge;
                    if (_Kind == 3) grey = .85;
                    if (_Kind == 6) grey = .18 + .54 * step(.56, frac(i.uv.y * 6)) * step(abs(p.x), .65);
                    color = (_UseArt > .5 ? artwork.rgb : float3(grey, grey, grey)) * (_Kind == 3 ? echo : max(proximity, echo));
                    if (_Kind == 0)
                    {
                        float phase = saturate((_Clock - _LastFootstep.z) / .32);
                        float ring = abs(length(i.world - _LastFootstep.xy) - lerp(.12, .76, phase));
                        float mark = (1 - smoothstep(.035, .10, ring)) * (1 - phase) * sqrt(_LastFootstep.w);
                        float screamPhase = saturate((_Clock - _LastScream.z) / .6);
                        float screamRing = abs(length(i.world - _LastScream.xy) - lerp(.18, 1.45, screamPhase));
                        mark = max(mark, (1 - smoothstep(.04, .14, screamRing)) * (1 - screamPhase) * sqrt(_LastScream.w));
                        color = max(color, float3(mark, mark, mark));
                    }
                }
                if (_Mode > 1.5) color = baseColor * proximity * .45;
                if (_LayeredSenses > .5) color = max(color, baseColor * max(proximity, light));
                if (_Kind == 7)
                {
                    // An empty opening, not another patch of illuminated floor.
                    // Torch: a readable broken rim around a dark interior. Echo: a void in the floor pattern.
                    float rimLight = (_Mode < .5 || _LayeredSenses > .5) ? light : 0;
                    color = edge * _Color.rgb * hazardStripe * rimLight;
                }
                if (_Kind == 5 && _Resting < .5) color = max(color, float3(.35,.4,.42) * .55 * unblocked);
                return float4(color, shape);
            }
            ENDCG
        }
    }
}
