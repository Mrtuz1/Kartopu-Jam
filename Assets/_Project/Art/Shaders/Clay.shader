// Oyundaki her şeyin (kartopu, zemin, modeller, oyuncu, güç kutuları) oyun hamuru görünümü.
// Aynı renk verilen yüzeyler aynı görünür: kar her yerde kartoplarıyla aynı tonda.
//  - Yoğrulma izi: UV istemez, obje uzayında üç yönden uygulanır (R yükseklik, GB eğim).
//    İkinci kat açılırsa büyük çukurların üstüne küçük parmak basmaları biner.
//  - Parmak izi (isteğe bağlı): Art/Models/beykent3.blend'deki gibi modelin UV'sinde,
//    Bump ile normal + Color Ramp ile parlaklık.
//  - Parlak yerler yumuşak kırpılır, ışık alan yüzeyde kabartma kaybolmaz.
//  - Kil kaynaması: yoğrulma ve parmak izi her pozda hafifçe kayar (_ClayBoil'u Claymation.cs verir).
Shader "Kartopu/Clay"
{
    Properties
    {
        _Color ("Renk", Color) = (1,1,1,1)
        [HideInInspector] _Boil ("Kil kaynaması (yalnız hareket edende)", Float) = 0
        [NoScaleOffset] _MainTex ("Boya (modelin UV'si, Renk ile çarpılır)", 2D) = "white" {}

        [Header(Yogrulma izi)]
        [NoScaleOffset] _DetailTex ("Doku (R yükseklik, GB eğim)", 2D) = "gray" {}
        _DetailScale ("Sıklık (1/birim)", Float) = 0.6
        _Bump ("Kabartma", Range(0,3)) = 0.3
        _DetailScale2 ("İkinci kat sıklığı", Float) = 0.5
        _Bump2 ("İkinci kat kabartması", Range(0,3)) = 0
        _Tint ("Renk oynaması", Range(0,0.3)) = 0.04
        [Toggle] _ScaledDetail ("Uzatılmış küpte doku sünmesin", Float) = 0

        [Header(Isik)]
        _Wrap ("Yumuşak ışık geçişi", Range(0,1)) = 0.3
        _Spec ("Parlama", Range(0,1)) = 0.15
        _Power ("Parlama keskinliği", Range(4,96)) = 28
        _Rim ("Kenar ışığı", Range(0,1)) = 0.3

        [Header(Parmak izi)]
        [Toggle] _UseFingerprint ("Kullan (modelin UV'si gerekir)", Float) = 0
        [NoScaleOffset] _Fingerprint ("Parmak izi dokusu", 2D) = "black" {}
        _Mapping ("Doku ölçeği (Blender Mapping)", Float) = 0.55
        _RampStart ("Rampa başlangıcı", Range(0,1)) = 0.389
        _RampEnd ("Rampa sonu", Range(0,1)) = 0.804
        _RoughLow ("Rampanın parlak ucu", Range(0,1)) = 0.025
        _FingerBump ("Bump Strength", Range(0,1)) = 0.25
        _BumpDistance ("Bump Distance (Blender 1 x model ölçeği)", Float) = 2.9
        _FingerShine ("Parlak yerlerde ek parlama", Range(0,3)) = 1

        [Toggle] _SeeThrough ("Oyuncuyu kapatıyorsa seyrelt", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            sampler2D _MainTex, _DetailTex, _Fingerprint;
            float _DetailScale, _Bump, _DetailScale2, _Bump2, _Tint, _ScaledDetail;
            float _Wrap, _Spec, _Power, _Rim;
            float _UseFingerprint, _Mapping, _RampStart, _RampEnd, _RoughLow, _FingerBump, _BumpDistance, _FingerShine;
            float _SeeThrough;
            float4 _ClayBoil;       // claymotion: her pozda dokunun kayması (global)
            float _Boil;            // 1 = bu görüntü şu an hareket ediyor (Claymation.Boil verir); duranda 0
            float4 _KartopuPlayer; // xy: ekrandaki yeri, z: kameraya derinliği, w: yarıçap (CamFollow verir)

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;      // dünya
                float3 world : TEXCOORD1;
                float3 local : TEXCOORD2;       // obje uzayı (yoğrulma izi için)
                float3 localNormal : TEXCOORD3;
                float2 uv : TEXCOORD4;
                float4 screen : TEXCOORD5;      // w = kameraya derinlik
                SHADOW_COORDS(6)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.local = v.vertex.xyz;
                if (_ScaledDetail > 0.5)
                    o.local *= float3(length(unity_ObjectToWorld._m00_m10_m20),
                                      length(unity_ObjectToWorld._m01_m11_m21),
                                      length(unity_ObjectToWorld._m02_m12_m22));
                o.localNormal = v.normal;
                o.uv = v.texcoord.xy;
                o.screen = ComputeScreenPos(o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            // Dünya normalini yoğrulma izine göre eğer, dokunun yüksekliğini döndürür
            float Knead(float3 local, float3 localNormal, inout float3 N, float scale, float bump)
            {
                float3 p = local * scale + _ClayBoil.xyz * _Boil;
                float3 w = abs(normalize(localNormal));
                w *= w;
                w /= w.x + w.y + w.z;
                float3 sx = tex2D(_DetailTex, p.zy).rgb;
                float3 sy = tex2D(_DetailTex, p.xz).rgb;
                float3 sz = tex2D(_DetailTex, p.xy).rgb;
                float2 gx = sx.gb * 2 - 1, gy = sy.gb * 2 - 1, gz = sz.gb * 2 - 1;
                float3 slope = float3(gy.x * w.y + gz.x * w.z,
                                      gx.y * w.x + gz.y * w.z,
                                      gx.x * w.x + gy.y * w.y);
                // Yalnızca dönüş uygulansın: eksenler ayrı ayrı normalize edilir (ölçek karışmaz)
                float3x3 o = (float3x3)unity_ObjectToWorld;
                slope = slope.x * normalize(float3(o._m00, o._m10, o._m20))
                      + slope.y * normalize(float3(o._m01, o._m11, o._m21))
                      + slope.z * normalize(float3(o._m02, o._m12, o._m22));
                N = normalize(N - (slope - dot(slope, N) * N) * bump);
                return sx.r * w.x + sy.r * w.y + sz.r * w.z;
            }

            // Blender'ın Bump düğümü: yükseklik dokusunun ekran türevlerinden normali eğer (Invert açık)
            float3 FingerBump(float3 N, float3 world, float2 uv)
            {
                float3 dPdx = ddx(world), dPdy = ddy(world);
                float2 dx = ddx(uv), dy = ddy(uv);
                // Biraz bulanık mip: karıncalanma olmasın
                float2 sx = dx * 1.7, sy = dy * 1.7;
                float height = tex2Dgrad(_Fingerprint, uv, sx, sy).r;
                float hx = tex2Dgrad(_Fingerprint, uv + dx, sx, sy).r;
                float hy = tex2Dgrad(_Fingerprint, uv + dy, sx, sy).r;

                float3 rx = cross(dPdy, N), ry = cross(N, dPdx);
                float det = dot(dPdx, rx);
                float3 gradient = (hx - height) * rx + (hy - height) * ry;
                float3 bumped = normalize(max(abs(det), 1e-12) * N + _BumpDistance * sign(det) * gradient);
                return normalize(lerp(N, bumped, _FingerBump));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                fixed4 color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);

                float3 N = normalize(i.normal);
                float gloss = 0;
                if (_UseFingerprint > 0.5)
                {
                    float2 uv = i.uv * _Mapping + _ClayBoil.xy * _Boil;
                    float ridge = tex2D(_Fingerprint, uv).r;
                    gloss = 1 - lerp(_RoughLow, 1, saturate((ridge - _RampStart) / (_RampEnd - _RampStart)));
                    N = FingerBump(N, i.world, uv);
                }
                float height = Knead(i.local, i.localNormal, N, _DetailScale, _Bump);
                if (_Bump2 > 0) height = (height + Knead(i.local, i.localNormal, N, _DetailScale2, _Bump2)) * 0.5;

                // Oyuncunun önündeki engel o bölgede seyrelir, oyuncu görünür
                // (türev alan kod yukarıda kalmalı: clip'ten sonra komşu pikseller bozulur)
                if (_SeeThrough > 0.5 && i.screen.w < _KartopuPlayer.z - 1.0)
                {
                    float2 d = i.screen.xy / i.screen.w - _KartopuPlayer.xy;
                    d.x *= _ScreenParams.x / _ScreenParams.y;
                    float keep = smoothstep(_KartopuPlayer.w * 0.5, _KartopuPlayer.w, length(d));
                    float dither = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                    clip(lerp(0.3, 1.01, keep) - dither);
                }

                float3 L = _WorldSpaceLightPos0.xyz;
                float3 V = normalize(_WorldSpaceCameraPos - i.world);
                UNITY_LIGHT_ATTENUATION(atten, i, i.world);

                float diffuse = saturate((dot(N, L) + _Wrap) / (1 + _Wrap));
                // Boyalı modelde (kedi) UV dokusu; siyah boya kömür tonunda kalsın, kil kabartması seçilsin
                float3 paint = max(tex2D(_MainTex, i.uv).rgb, 0.006);
                float3 albedo = color.rgb * paint * (1 + (height - 0.5) * 2 * _Tint);
                float3 ambient = ShadeSH9(float4(N, 1));
                float shine = 1 + gloss * _FingerShine;

                float3 col = albedo * (ambient + _LightColor0.rgb * (diffuse * atten));
                col += _LightColor0.rgb * (pow(saturate(dot(N, normalize(L + V))), _Power * shine) * _Spec * shine * atten);
                col += ambient * (pow(1 - saturate(dot(N, V)), 3) * _Rim);

                // Yumuşak kırpma: 0.65'in üstü sıkışır, beyaz yüzeyde de kabartma seçilir
                float3 over = max(col - 0.65, 0);
                col = col - over + 0.33 * (1 - exp(-over / 0.33));
                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    FallBack "Legacy Shaders/VertexLit" // gölge düşürme geçişi
}
