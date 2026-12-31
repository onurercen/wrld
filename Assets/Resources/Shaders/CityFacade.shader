// Bina cepheleri (Unity'ye özel; FacGeo mesh'i, ChunkManager.Arch*.cs). Tek malzeme üç yüzey çizer (uv1.x):
//   0 duvar: köşe alfası malzeme (tuğla, sıva, kesme taş, beton, metal, derzli sıva); derz, leke, yağmur izi, kurum
//   1 pencere/kapı: doğrama (uv0.w tipi) köşe renginde, camın arkasında derinliği olan oda (perde, stor, ışık), gökyüzü yansıması
//   2 giydirme cephe: aks × kat ızgarası, katlar arası parapet camı, aynı oda
// Desenler uzakta (piksel altına inince) ortalama tona döner. Gece pencereler CityWall'daki kuralla (~%42, farklı anlarda) yanar.
Shader "AsfaltSehir/CityFacade"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf City fullforwardshadows addshadow vertex:vert finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma target 3.5
        #include "CityLight.cginc"
        fixed4 _Color;
        #include "CityPbr.cginc"
        float _CityNight;

        struct Input { float4 q0; float4 q1; float4 color : COLOR; float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.q0 = v.texcoord; o.q1 = v.texcoord1;
            v.tangent = float4(normalize(cross(v.normal, abs(v.normal.y) > .9 ? float3(1, 0, 0) : float3(0, 1, 0))), 1);
        }

        float h12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vn(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(h12(i), h12(i + float2(1, 0)), f.x), lerp(h12(i + float2(0, 1)), h12(i + 1), f.x), f.y);
        }
        // periyodik çizgi (derz) örtüsü: x hücre biriminde, w çizgi genişliği (hücre oranı), fw piksel genişliği
        float ln(float x, float w, float fw) { float d = abs(frac(x) - .5); return smoothstep(.5 - w * .5 - fw, .5 - w * .5 + fw, d) * saturate(1.4 - fw * 2.2) + w * saturate(fw * 2.2 - .4); }
        float bar(float x, float c, float w, float fw) { return 1 - smoothstep(w * .5 - fw, w * .5 + fw, abs(x - c)); }

        // cam arkasındaki oda: pencere düzleminde p (0..1), oda (w,h,derinlik) metre; r teğet uzayda bakış (z içeri)
        float3 Room(float2 p, float2 size, float3 r, float seed, out float lampy)
        {
            float3 dim = float3(size.x + .9 + 1.6 * h12(float2(seed, 5)), 2.75, 3.2 + 1.6 * h12(float2(seed, 6)));
            float3 o = float3((p.x - .5) * size.x, (p.y - .5) * size.y + .1, 0);
            r.z = max(r.z, .06);
            float3 lim = float3(dim.x * .5 * sign(r.x), dim.y * .5 * sign(r.y), dim.z);
            float3 t = (lim - o) / (abs(r) < 1e-4 ? 1e-4 : r);
            float m = min(t.x, min(t.y, t.z)); float3 h = o + r * m;
            float3 wall = lerp(float3(.62, .58, .5), lerp(float3(.5, .56, .58), float3(.6, .5, .44), h12(float2(seed, 9))), h12(float2(seed, 8)));
            float3 c;
            if (m == t.z)
            {   // arka duvar: kapı boşluğu ya da tablo/dolap
                float2 w = h.xy; c = wall * .82; float k = h12(float2(seed, 11));
                if (k < .5) c = lerp(c, float3(.12, .1, .09), step(abs(w.x - (k - .25) * 3), .42) * step(w.y, .72));
                else c = lerp(c, lerp(float3(.2, .3, .35), float3(.45, .3, .2), k), step(abs(w.x + (k - .75) * 2), .45) * step(abs(w.y - .2), .3));
            }
            else if (m == t.y) c = r.y > 0 ? float3(.72, .71, .68) : lerp(float3(.24, .17, .12), float3(.32, .31, .3), step(.5, h12(float2(seed, 12))));
            else c = wall * .68;
            // mobilya: pencerenin arkasında koyu kütle
            float fz = (.9 + h12(float2(seed, 13))) / r.z; float3 f = o + r * fz;
            if (fz < m && f.y < -dim.y * .5 + .85 && abs(f.x - (h12(float2(seed, 14)) - .5) * 1.4) < .8) c = lerp(float3(.16, .13, .11), float3(.24, .27, .3), h12(float2(seed, 15)));
            lampy = .55 + .45 * saturate(1 - m / (dim.z * 1.5));
            return c * lerp(.55, 1, saturate(1 - h.z / dim.z * .7));
        }

        void surf (Input IN, inout CityOut o)
        {
            float3 wn = normalize(WorldNormalVector(IN, float3(0, 0, 1))), wp = IN.worldPos; o.Normal = float3(0, 0, 1);
            float3 V = normalize(_WorldSpaceCameraPos - wp); float mat = IN.color.a; float3 base = IN.color.rgb * _Color.rgb;
            float2 uv = IN.q0.xy; float2 fw0 = max(fwidth(uv), 1e-5); float seed = floor(IN.q0.z * 4096 + .5) / 4096;   // yuvarlanır: interpolasyon farkı pencere tohumunu piksel piksel değiştirmesin
            float dist = distance(_WorldSpaceCameraPos, wp);
            float3 em = 0; float3 al; float rough = .9, f0 = .035, met = 0; float3 sn = wn; bool tr = false;
            if (IN.q1.x < .5)
            {
                // ---------------- duvar ----------------
                float2 q = float2(wp.x + wp.z, wp.y), q2 = float2(wp.x - wp.z, wp.y);
                float blot = vn(q * .33) * .55 + vn(q2 * 1.6) * .45, streak = vn(float2(q.x * 2.2, wp.y * .16 + seed)), fine = vn(q * 9);
                al = base; float4 dt = DET(uv * 1.1), dn = DETN(uv * 1.1); float nk = saturate(1.3 - dist / 45); fine = lerp(fine, dt.g, .6); float2 bev = 0;
                if (mat > .93)
                {   // tuğla: 22,5 × 7,5 cm, şaşırtmalı örgü; ton farkı, yer yer yenilenmiş bölge
                    float2 b = uv / float2(.225, .075), f = fw0 / float2(.225, .075); float row = floor(b.y); b.x += frac(row * .5);
                    float2 id = float2(floor(b.x), row); float far = saturate(max(f.x * 2.2, f.y) * 1.5 - .45);
                    float va = h12(id + seed * 3.7), mort = max(ln(b.y, .13, f.y), ln(b.x, .05, f.x));
                    float3 br = al * (.86 + .25 * va); br = lerp(br, br * float3(.7, .68, .72), step(.95, h12(id + 11)));     // tek tük yanık tuğla
                    br = lerp(br, al * float3(1.12, 1.02, .9), step(.9, h12(id + 23)) * .6);
                    float3 mc = lerp(al, float3(.6, .57, .52), .7); float patch_ = smoothstep(.66, .7, vn(uv * float2(.22, .3) + seed * 7));
                    float3 pt = lerp(br, mc, mort); pt = lerp(pt, pt * float3(1.1, 1.06, 1.02), patch_);
                    float2 fb = frac(b) - .5; bev = smoothstep(float2(.4, .3), float2(.475, .44), abs(fb)) * sign(fb) * (1 - mort) * float2(.5, .6) * (1 - far);   // tuğlanın yuvarlanmış kenarı
                    pt *= .84 + .32 * dt.g; al = lerp(pt, lerp(al, mc, .16) * .97, far);
                    o.Normal = normalize(float3((va - .5) * .1, (h12(id + 5) - .5) * .1, 1) * float3(1 - far, 1 - far, 1));
                }
                else if (mat > .78)
                {   // sıva: hafif dalga, kılcal çatlak, dökülmüş boya
                    float ck = abs(vn(q * 1.1 + seed) - .5) + .02 * fine; al *= .95 + .07 * fine;
                    al *= lerp(1, .84, (1 - smoothstep(.004, .012, ck)) * step(.62, vn(q * .25 + 9)) * saturate(1.5 - dist / 40));
                    al = lerp(al, al * float3(.86, .82, .74), smoothstep(.62, .8, blot) * .6);
                }
                else if (mat > .62)
                {   // kesme taş: 90 × 45 cm bloklar, ince derz, blok blok ton
                    float2 b = uv / float2(.9, .45), f = fw0 / float2(.9, .45); float row = floor(b.y); b.x += frac(row * .5);
                    float2 id = float2(floor(b.x), row); al *= .92 + .14 * h12(id + seed) + .05 * (fine - .5);
                    al = lerp(al, al * .62, max(ln(b.y, .028, f.y), ln(b.x, .014, f.x)) * .8); float2 fb = frac(b) - .5; bev = smoothstep(float2(.482, .462), .5, abs(fb)) * sign(fb) * .6 * saturate(1.3 - max(f.x, f.y) * 3);
                }
                else if (mat > .48)
                {   // beton / prekast: 3 m panel derzi, kalıp izi, ankraj noktaları
                    float2 f = fw0 / float2(3, 3.2); al *= .9 + .1 * fine + .06 * (vn(uv * float2(.9, 14)) - .5);
                    al = lerp(al, al * .55, max(ln(uv.x / 3, .01, f.x), ln(uv.y / 3.2, .01, f.y)) * .7);
                    streak = lerp(streak, vn(float2(q.x * 5, wp.y * .1)), .5);
                }
                else if (mat > .32) { rough = .38 + .2 * blot; f0 = .05; met = .35; al *= .94 + .06 * blot; }
                else
                {   // derzli zemin kat sıvası: 38 cm sıralar, 1,1 m bloklar, derin derz
                    float2 b = uv / float2(1.1, .38), f = fw0 / float2(1.1, .38); b.x += frac(floor(b.y) * .5);
                    float2 e = abs(frac(b) - .5); al *= .95 + .06 * fine;
                    float g1 = max(ln(b.y, .1, f.y), ln(b.x, .036, f.x)); al = lerp(al, al * .55, g1 * .85); float2 fb = frac(b) - .5; bev = smoothstep(float2(.45, .39), .49, abs(fb)) * sign(fb) * .9 * saturate(1.3 - max(f.x, f.y) * 3);
                }
                // taranmış malzeme (CityPbr): tuğlada desenin yerine geçer (sıra yine 7,5 cm), ötekilerde derz ve lekelerin altındaki yüzeydir
                float pk = mat > .32 && mat < .48 ? 0 : PbrAmt(wp, dist); float2 pn = 0; float2 px_ = ddx(uv), py_ = ddy(uv);
                float3 pT = float3(-wn.z, 0, wn.x); float side = dot(ddx(wp), pT) * px_.x + dot(ddy(wp), pT) * py_.x < 0 ? -1 : 1;   // uv duvarda ters yöne akıyorsa normalin x'i çevrilir
                UNITY_BRANCH if (pk > .003)
                {
                    Pbr s; float hs = h12(float2(seed * 71.3, 5.1)); float2 so = float2(hs, h12(float2(seed * 43.7, 8.3))) * 40;
                    if (mat > .93)
                    {
                        float lum = dot(base, float3(.3, .59, .11)); s = PbrBrick(lum < .33 && base.r - base.b < .12 ? P_DARK : base.r < base.g * 1.45 ? P_LONDON : hs < .5 ? P_RED : P_OLD, uv, px_, py_, hs);
                        float3 fl = lerp(base, float3(.6, .57, .52), .112) * .97; fl *= lerp(1, float3(1.1, 1.06, 1.02), smoothstep(.66, .7, vn(uv * float2(.22, .3) + seed * 7)));   // uzak tuğla tonu ve yenilenmiş bölge
                        al = lerp(al, fl * s.k, pk); bev *= 1 - pk; o.Normal.xy *= 1 - pk;
                    }
                    else
                    {
                        if (mat > .78) s = PbrFree(hs < .6 ? P_PLAS : P_PLASW, uv + so, px_, py_, vn(uv * .45 + so));
                        else if (mat > .48 && mat < .62) s = PbrFree(hs < .5 ? P_CONC : P_CONCW, uv + so, px_, py_, vn(uv * .35 + so));
                        else
                        {   // her blok taşın başka yerinden kesilmiş
                            float2 b = uv / (mat > .62 ? float2(.9, .45) : float2(1.1, .38)); b.x += frac(floor(b.y) * .5); b = floor(b); s = PbrTap(mat > .62 ? P_STONE : P_PLAS, uv + float2(h12(b + so), h12(b + so + 17)) * 9, px_, py_);
                        }
                        al *= lerp(1, s.k, pk);
                    }
                    pn = s.n * float2(side, 1) * pk; PbrR = s.r * pk; MatAO = lerp(1, s.ao, pk);
                }
                // yıpranma: leke, yağmur izi, yola yakın kir, tepede kurum
                float porous = mat > .32 && mat < .48 ? .4 : 1;
                al *= 1.06 * lerp(1, .86 + .16 * blot, porous) * lerp(1, .91 + .11 * streak, porous);
                al *= lerp(1, lerp(float3(.66, .63, .58), 1, saturate(wp.y / (1.1 + 1.2 * blot))), porous);
                al = lerp(al, al * float3(.78, .77, .75), smoothstep(.55, .85, vn(float2(q.x * .7, wp.y * .09 + seed * 3))) * .5 * porous);
                if (wn.y > .5) al = lerp(al, float3(.36, .35, .32), .35);
                o.Normal = normalize(float3(o.Normal.xy + bev + (dn.ba * 2 - 1) * (mat > .32 && mat < .48 ? .05 : .3) * nk * (1 - pk) + pn, o.Normal.z)); rough = clamp(lerp(rough, rough * (.86 + .2 * dt.g), nk * (1 - pk)) + PbrR, .2, 1);
            }
            else
            {
                // ---------------- pencere / giydirme ----------------
                float2 size, l; float wid = seed, frame = 0, solid = 0, spand = 0, cwp = 0; float3 tint = 1; float cf0 = .055; float3 fc = base; float type = IN.q0.w;
                if (IN.q1.x < 1.5)
                {
                    size = IN.q1.yz; l = uv; float2 m = l * size, f = fw0 * size; float2 c = size * .5;
                    float top = size.y;
                    frame = max(max(bar(m.x, 0, .13, f.x), bar(m.x, size.x, .13, f.x)), max(bar(m.y, 0, .15, f.y), bar(m.y, size.y, .13, f.y)));
                    float thin = saturate(1.3 - f.x * 14);                    // ince çıtalar uzakta erir
                    if (type < .5) frame = max(frame, bar(m.y, c.y, .07, f.y));                                                     // 1/1 sürme
                    else if (type < 1.5)
                    {   // 6/6 Georgian sürme
                        frame = max(frame, bar(m.y, c.y, .07, f.y));
                        float2 g = float2(l.x * 3, l.y * 4), fg = fw0 * float2(3, 4);
                        frame = max(frame, max(bar(frac(g.x + .5), .5, .028 * 3 / size.x, fg.x) * step(.4, g.x) * step(g.x, 2.6), bar(frac(g.y + .5), .5, .028 * 4 / size.y, fg.y)) * thin);
                    }
                    else if (type < 2.5) { frame = max(frame, bar(m.y, c.y, .07, f.y)); frame = max(frame, bar(m.x, c.x, .035, f.x) * thin); } // 2/2 Viktorya
                    else if (type < 3.5) { frame = max(frame, bar(m.x, c.x, .09, f.x) * step(m.y, top - .5)); frame = max(frame, bar(m.y, top - .5, .08, f.y)); } // kanatlı + vasistas
                    else if (type < 4.5)
                    {   // çelik depo doğraması
                        float2 k = max(1, round(size / float2(.42, .5))), g = l * k, fg = fw0 * k;
                        frame = max(frame, max(bar(frac(g.x + .5), .5, .03 * k.x / size.x, fg.x), bar(frac(g.y + .5), .5, .03 * k.y / size.y, fg.y)) * saturate(1.5 - fg.x * 3));
                    }
                    else if (type < 5.5) frame = max(frame, bar(m.x, size.x * .32, .06, f.x));                                        // çağdaş: dar açılır + sabit
                    else if (type < 6.5) { frame = max(frame, bar(m.x, c.x, .1, f.x)); frame = max(frame, bar(m.y, .05, .22, f.y)); }   // Fransız balkon kapısı
                    else if (type < 8.5)
                    {   // kapı kanadı: tablalı ahşap; 7 üstü camlı, 8 düz + üst cam
                        float d = 2.15; float2 pn = float2(abs(m.x - c.x) - c.x * .5, 0); float inP = step(abs(pn.x), c.x * .5 - .17);
                        float py = m.y < .95 ? step(abs(m.y - .52), .3) : step(abs(m.y - 1.52), .42);
                        solid = step(m.y, d); fc = lerp(fc, fc * .72, inP * py * solid);
                        fc = lerp(fc, fc * 1.18, inP * (m.y < .95 ? bar(m.y, .22, .035, f.y) : bar(m.y, 1.1, .035, f.y)) * solid);
                        fc = lerp(fc, float3(.72, .6, .3), solid * step(length(m - float2(size.x - .2, 1.02)), .045));                 // tokmak
                        fc = lerp(fc, float3(.7, .58, .3), solid * step(abs(m.x - c.x), .13) * step(abs(m.y - 1.03), .03));            // mektup ağzı
                        if (type > 7.5) solid = 0 + solid; else solid *= 1 - inP * step(1.1, m.y);
                        frame = max(frame, bar(m.y, d + .03, .09, f.y)); frame = max(frame, bar(m.x, c.x, .03, f.x) * step(d, m.y) * thin);
                        if (frame > .5) fc = lerp(base, float3(.85, .83, .78), step(.02, frame));
                    }
                    else if (type < 9.5) { solid = 1; float g = frac(m.y / .11); fc *= .8 + .25 * smoothstep(.1, .5, g) * (1 - smoothstep(.8, 1, g) * .6); }    // kepenk
                    else { frame = max(frame, bar(m.x, c.x, .06, f.x)); }                                                              // lobi
                }
                else
                {
                    size = float2(IN.q1.y, IN.q1.z); float2 g = uv / size, f = fw0 / size; float2 id = floor(g); l = frac(g); wid = frac(seed + h12(id + seed * 9.1) * 7.31);
                    float sr = IN.q1.w, cw = floor(type + .5), ct = floor(cw / 8); cwp = cw - 8 * ct;
                    if (cwp > .5)
                    {   // giydirme cephe desenleri (ChunkManager.Curtain.cs): cwp 1 ızgara, 2 dikey, 3 yatay, 4 panel; ct cam tonu
                        tint = ct < .5 ? float3(.93, .96, .94) : ct < 1.5 ? float3(.7, .81, .89) : ct < 2.5 ? float3(.52, .55, .58) : float3(.78, .86, .81); cf0 = ct < .5 ? .07 : ct < 1.5 ? .12 : ct < 2.5 ? .13 : .085;
                        if (cwp > 3.5)
                        {   // satır satır yarım kayan paneller: kapalı, yarım parapetli ya da boydan cam
                            g.x += .5 * step(.5, frac(floor(g.y) * .5)); id = floor(g); l = frac(g); wid = frac(seed + h12(id + seed * 9.1) * 7.31); float r = h12(id + seed * 5.3), av = saturate(max(f.x, f.y) * 2.4 - .5);
                            sr = r < .24 ? .995 : r < .5 ? .46 : .06; spand = lerp(smoothstep(sr + f.y, sr - f.y, l.y), .38, av); frame = max(ln(g.x, .045 / size.x, f.x), ln(g.y, .06 / size.y, f.y)); sr = min(sr, .9);
                        }
                        else
                        {
                            spand = smoothstep(sr + f.y, sr - f.y, l.y); float mx = cwp < 1.5 ? .075 : cwp < 2.5 ? .1 : .03, my = cwp < 1.5 ? .09 : cwp < 2.5 ? .02 : .05;
                            frame = max(ln(g.x, mx / size.x, f.x) * (cwp > 2.5 ? saturate(1.4 - f.x * 4) : 1), max(ln(g.y, my / size.y, f.y), bar(l.y, sr, my * .8 / size.y, f.y)));
                        }
                    }
                    else
                    {
                    spand = smoothstep(sr + f.y, sr - f.y, l.y);
                    frame = max(ln(g.x, .07 / size.x * 1.2, f.x), max(ln(g.y, .08 / size.y, f.y), bar(l.y, sr, .06 / size.y, f.y))) * .9;
                    }
                    size.y *= 1 - sr; l.y = saturate((l.y - sr) / (1 - sr));
                }
                float hw = h12(float2(wid * 91.7, 3)), hl = h12(float2(wid * 57.3, 41)), pick = h12(float2(wid * 33.1, 9));
                // teğet uzayı: x duvar boyunca, y yukarı, z içeri
                float3 T = normalize(float3(-wn.z, 0, wn.x)); float3 r = float3(dot(-V, T), -V.y, max(.02, dot(V, wn)));
                float2 lp = l; if (dot(ddx(wp), T) * ddx(uv.x) + dot(ddy(wp), T) * ddy(uv.x) < 0) { r.x = -r.x; }
                float lampy; float3 inside = Room(lp, size, r, wid * 37, lampy) * .42;
                // perde, tül, stor
                float fold = .82 + .18 * sin(l.x * size.x * 34 + wid * 40) * saturate(1.2 - fw0.x * size.x * 30); float3 cloth = lerp(float3(.72, .68, .6), lerp(float3(.45, .5, .55), float3(.62, .42, .34), pick), step(.55, hl));
                float cur = 0;
                if (cwp > .5) { inside *= tint; if (hw < .4) { float cut = .35 + .6 * h12(float2(wid, 3)); cur = step(cut, l.y); inside = lerp(inside, float3(.5, .505, .5) * lerp(1, tint, .5), cur * .85); } }   // ofis storu
                else if (hw < .34) { float open = .12 + .2 * h12(float2(wid, 19)); cur = max(step(l.x, open), step(1 - open * .9, l.x)); inside = lerp(inside, cloth * fold * .62, cur); }
                else if (hw < .5) { inside = lerp(inside, float3(.7, .7, .68) * fold, .55 * step(l.y, .97)); cur = .55; }
                else if (hw < .68) { float cut = .3 + .55 * h12(float2(wid, 3)); cur = step(cut, l.y); inside = lerp(inside, cloth * (.75 + .1 * step(frac(l.y * size.y * 18), .5) * saturate(1.3 - fw0.y * size.y * 40)), cur); }
                // yansıma: gerçek gök + karşı binalar (CityEnv); cam tam düz değil, pencereden pencereye hafif eğik
                float2 wob = (float2(h12(float2(wid, 21)), h12(float2(wid, 22))) - .5) * .045;
                float refl = saturate(.05 + .95 * pow(1 - saturate(dot(wn, V)), 5));
                float dirt = .06 * vn(l * size * 6 + wid * 9) + .1 * smoothstep(.18, 0, min(l.y, min(l.x, 1 - l.x)));
                float on = step(hl, .42) * smoothstep(hl / .42 * .7, hl / .42 * .7 + .12, _CityNight);
                float3 lit = pick < .25 ? float3(1, .84, .54) : pick < .5 ? float3(1, .95, .79) : pick < .75 ? float3(1, .91, .66) : float3(.81, .89, 1);
                if (cwp > .5) lit = pick < .7 ? float3(1, .96, .87) : float3(.88, .94, 1);
                float gls = (1 - saturate(frame)) * (1 - solid) * (1 - spand);
                float3 spc = fc * (.55 + .2 * h12(float2(wid, 31))); float ff = saturate(frame);
                if (cwp > .5) { float pv = h12(float2(wid, 31)); spc = cwp < 1.5 ? lerp(tint * .3, fc, .22) * (.92 + .16 * pv) : cwp < 2.5 ? tint * (.2 + .04 * pv) : cwp < 3.5 ? fc : fc * (.7 + .38 * pv); }
                fc *= .9 + .12 * vn(uv * 7 + wid * 11);                                                                       // boya eskimesi
                float pane = gls * (1 - saturate(ff));
                al = lerp(lerp(dirt * float3(.5, .48, .44), spc, spand), fc, saturate(ff + solid));
                // oda: gündüz göğün camdan giren payı, gece kendi lambası
                em = gls * (1 - refl) * (ToLin(inside * 1.5) * _AmbCube[2].rgb * .85 * (1 - on) + on * ToLin(saturate(inside * 2.1 + .1)) * ToLin(lit) * lampy * 1.1 * _CityUnl * (1 + _EmK.z));
                bool gp = gls + spand > .5 && !(cwp > 2.5 && spand > .5); rough = gp ? .045 : cwp > .5 ? .38 : solid > .5 ? .5 : .55; f0 = gp ? cf0 : .04; tr = gp;
                if (gp) sn = normalize(wn + T * wob.x + float3(0, wob.y, 0));
            }
            o.Emission = em;
            if (!tr && IN.q1.x < .5) { float3 T2 = normalize(float3(-wn.z, 1e-4, wn.x)); sn = normalize(wn + (T2 * o.Normal.x + float3(0, o.Normal.y, 0)) * .8); }
            o.N2 = sn; CityShade(o, wp, sn, al, rough, f0, met, tr);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
