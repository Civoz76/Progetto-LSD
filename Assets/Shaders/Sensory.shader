Shader "LSD/Sensory"
{
    Properties
    {
        _CreatureScentColor ("Creature scent tint", Color) = (1,1,1,1)
        _CreatureScentRange ("Creature scent visibility range", Float) = 11
        [HideInInspector] _SurfaceId ("Lit obstacle ID", Float) = 0
        _UseArt ("Use mode textures", Float) = 0
        _LightTex ("Light texture", 2D) = "white" {}
        _SoundTex ("Sound texture", 2D) = "white" {}
        _ScentTex ("Scent texture", 2D) = "white" {}
        _FloorVariantPercent ("Floor variant percentage", Range(0,100)) = 0
        _FloorVariantSeed ("Floor variant seed", Float) = 1
        _FloorLightVariant ("Floor variant - sight", 2D) = "white" {}
        _FloorSoundVariant ("Floor variant - hearing", 2D) = "white" {}
        _FloorScentVariant ("Floor variant - smell", 2D) = "white" {}
        _TileSize ("Floor tile size in world units", Float) = 1
        _Color ("Base color", Color) = (0.2,0.3,0.32,1)
        _Kind ("0 floor, 1 wall, 2 player, 3 creature, 4 scent, 5 bolt, 6 exit, 7 hole, 8 player scent, 9 vial", Float) = 0
        _Freshness ("Scent freshness", Range(0,1)) = 1
        _ScentSeed ("Scent particle seed", Float) = 0
        _ScentDispersion ("Scent particle dispersion", Range(0,1)) = .45
        _ScentAge ("Scent age in seconds", Float) = 0
        _ScentSpeed ("Scent normalized spray speed", Float) = .8
        _LeftFootTex ("Left footprint", 2D) = "white" {}
        _RightFootTex ("Right footprint", 2D) = "white" {}
        _FootSide ("Foot side", Float) = 0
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
            float _ScentSeed, _ScentDispersion, _ScentAge, _ScentSpeed;
            float4 _LastFootstep, _LastScream;
            float _SurfaceId;
            float OwnSurface(float2 encoded)
            {
                float id = dot(floor(encoded * 255 + .5), float2(256, 1));
                return step(.5, _SurfaceId) * (1 - step(.5, abs(id - _SurfaceId)));
            }
            sampler2D _LeftFootTex, _RightFootTex;
            float _FootSide;
            sampler2D _SightMap, _LightTex, _SoundTex, _ScentTex;
            float _UseArt, _TileSize, _CreatureScentRange;
            float4 _CreatureScentColor;
            sampler2D _FloorLightVariant, _FloorSoundVariant, _FloorScentVariant;
            float _FloorVariantPercent, _FloorVariantSeed;
            float FloorTileRandom(float2 cell)
            {
                // Spatial hash: no time or sense input, so a tile never changes when switching senses.
                float3 p = frac(float3(cell.x, cell.y, cell.x) * .1031 + _FloorVariantSeed * .017);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            int _WindowCount;
            float4 _WindowPoses[8], _WindowSettings[8];
            sampler2D _WindowShadows;
            float WindowIllumination(float2 world)
            {
                float result = 0;
                [loop] for (int n = 0; n < _WindowCount; n++)
                {
                    float4 pose = _WindowPoses[n], settings = _WindowSettings[n];
                    float2 delta = world - pose.xy;
                    float forward = dot(delta, pose.zw);
                    float side = dot(delta, float2(pose.w, -pose.z));
                    float depth = forward + settings.z;
                    float angle = atan2(side, max(.00001, depth));
                    float aperture = depth * tan(settings.y);
                    float cone = step(0, forward) * (1 - smoothstep(max(0, aperture - .08), aperture + .001, abs(side)));
                    float4 packed = tex2D(_WindowShadows, float2(saturate(angle / (2 * settings.y) + .5), (n + .5) / 8.0));
                    float visible = dot(packed.rg, float2(65280.0 / 65535.0, 255.0 / 65535.0)) * 256;
                    float unblocked = 1 - smoothstep(visible + .04, visible + .14, length(float2(side, depth)));
                    unblocked = max(unblocked, OwnSurface(packed.ba));
                    float fade = 1 - smoothstep(settings.x * .65, settings.x, forward);
                    result = max(result, cone * fade * unblocked * settings.w);
                }
                return result;
            }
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
                if (_Kind == 4)
                {
                    // A bounded cluster per pooled trail segment: no textures or runtime objects.
                    shape = 0;
                    float age = max(0, _ScentAge);
                    [unroll] for (int particle = 0; particle < 9; particle++)
                    {
                        float seed = _ScentSeed + particle * 19.19;
                        float2 random = frac(sin(float2(seed + 1.7, seed + 8.3)) * 43758.5453);
                        float angle = random.x * 6.283185;
                        float2 direction = float2(cos(angle), sin(angle));
                        // The quad is three monster widths; the initial disk is one width.
                        float2 center = direction * sqrt(random.y) * .28;
                        float travel = (1 - exp(-age * max(.01, _ScentSpeed) * 2)) * .32;
                        center += (direction + float2(-.45, 0)) * travel;
                        center += float2(sin(age * 2.3 + seed), cos(age * 1.8 + seed))
                            * (1 - exp(-age)) * _ScentDispersion * .12;
                        float radius = lerp(.035, .065, random.y) + (1 - exp(-age)) * .025;
                        float2 offset = (p - center) / float2(1.35, .8);
                        shape = max(shape, (1 - smoothstep(radius * .25, radius, length(offset))) * (.55 + .45 * random.x));
                    }
                    shape *= 1 - smoothstep(.8, 1, max(abs(p.x), abs(p.y)));
                }
                if (_Kind == 8) shape = _FootSide < .5 ? tex2D(_LeftFootTex, i.uv).a : tex2D(_RightFootTex, i.uv).a;
                float4 artwork = float4(1,1,1,1);
                if (_UseArt > .5)
                {
                    float2 artUV = _Kind == 0 ? i.world / max(.01, _TileSize) : i.uv;
                    if (_Running < .5 || _Mode < .5) artwork = tex2D(_LightTex, artUV);
                    else if (_Mode < 1.5) artwork = tex2D(_SoundTex, artUV);
                    else artwork = tex2D(_ScentTex, artUV);
                    if (_Kind == 0 && FloorTileRandom(floor(artUV)) < saturate(_FloorVariantPercent * .01))
                    {
                        if (_Running < .5 || _Mode < .5) artwork = tex2D(_FloorLightVariant, artUV);
                        else if (_Mode < 1.5) artwork = tex2D(_FloorSoundVariant, artUV);
                        else artwork = tex2D(_FloorScentVariant, artUV);
                    }
                    shape = artwork.a;
                }
                if (shape < .01) discard;
                // Textured holes mask the illuminated floor using the authored silhouette.
                // Their transparent corners remain ordinary, walkable floor.
                if (_Kind == 7 && _UseArt > .5) return float4(0, 0, 0, shape);
                float edge = step(.88, max(abs(p.x), abs(p.y)));
                float grid = max(step(.965, frac(i.world.x)), step(.965, frac(i.world.y)));
                float3 baseColor = _Color.rgb * (_Kind == 0 ? .6 + .4 * grid : .65 + .35 * edge);
                if (_UseArt > .5) baseColor = artwork.rgb;
                float hazardStripe = .45 + .55 * step(.45, frac((i.uv.x + i.uv.y) * 14));
                if (_Kind == 7) baseColor = lerp(float3(.008,.011,.014), _Color.rgb * hazardStripe, edge);
                if (_Kind == 6 && _UseArt < .5)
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
                if (_Kind == 9 && _Mode > 1.5)
                    return float4(artwork.rgb, shape * saturate(1 - d / 11));
                float angle = atan2(delta.y, delta.x) / 6.2831853;
                float4 sight = tex2D(_SightMap, float2(frac(angle), .5));
                float visibleDistance = sight.r * 16;
                float unblocked = 1 - smoothstep(visibleDistance + .08, visibleDistance + .23, d);
                unblocked = max(unblocked, OwnSurface(sight.gb));
                float proximity = (1 - smoothstep(.4, 1.25, d)) * unblocked * .38;
                float beam = smoothstep(_Aim.z, min(1, _Aim.z + .07), dot(normalize(delta + .00001), _Aim.xy));
                float light = beam * (1 - smoothstep(_Observer.z * .65, _Observer.z, d)) * _Observer.w * unblocked;
                if (_Mode < .5 || _LayeredSenses > .5) light = max(light, WindowIllumination(i.world));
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
                if (_Kind == 3 && _UseArt > .5)
                {
                    // Each sense has its own visibility rule; proximity alone never reveals the body.
                    float3 creatureColor = artwork.rgb * light;
                    float creatureAlpha = shape;
                    if (_Mode > .5 && _Mode < 1.5) creatureColor = artwork.rgb * echo;
                    if (_Mode > 1.5)
                    {
                        float scent = saturate(1 - d / max(.01, _CreatureScentRange));
                        creatureColor = artwork.rgb * _CreatureScentColor.rgb;
                        creatureAlpha *= scent * _CreatureScentColor.a;
                    }
                    if (_LayeredSenses > .5)
                    {
                        float4 normalArt = tex2D(_LightTex, i.uv);
                        float lit = saturate(light);
                        creatureColor = lerp(creatureColor, normalArt.rgb, lit);
                        creatureAlpha = max(creatureAlpha, normalArt.a * lit);
                    }
                    return float4(creatureColor, creatureAlpha);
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
                if (_Kind == 5 && _Resting < .5) color = max(color, (_UseArt > .5 ? artwork.rgb : float3(.35,.4,.42)) * .55 * unblocked);
                return float4(color, shape);
            }
            ENDCG
        }
    }
}
