using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Mesh içine yazı (Unity'ye özel). Sign.Make tabela başına iki çizici açar; sokakta yüzlerce yazı (sokak adı, dükkân adı, plaka, reklam)
    /// olunca bu pahalı. Burada Hammersmith One'ın harfleri bir kez kendi dokumuza kopyalanır (dinamik font dokusu sonradan yeniden
    /// dizilince UV'ler bozulmasın diye), harfler bloğun tek "yazi" mesh'ine dörtgen olarak eklenir → blok başına bir çizim.
    /// </summary>
    public static class SignAtlas
    {
        const int SIZE = 56;
        const string CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 &'.,-!?%/:+()£";
        static Texture2D tex; static readonly Dictionary<char, CharacterInfo> chars = new Dictionary<char, CharacterInfo>();
        static float capTop = SIZE * .7f;

        public static Texture2D Texture { get { if (!tex) Bake(); return tex; } }

        static void Bake()
        {
            var f = Resources.Load<Font>("Fonts/HammersmithOne-Regular"); if (!f) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            f.RequestCharactersInTexture(CHARS, SIZE);
            chars.Clear();
            foreach (char ch in CHARS) if (f.GetCharacterInfo(ch, out var ci, SIZE)) chars[ch] = ci;
            if (chars.TryGetValue('H', out var H)) capTop = H.maxY;
            var src = f.material.mainTexture; var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32); var old = RenderTexture.active;
            Graphics.Blit(src, rt); RenderTexture.active = rt;
            tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = "SignAtlas", filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); tex.Apply(true);
            RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>Düşey düzlemde ortalı yazı: o merkez, (nx, nz) yazının baktığı yön, en çok w × büyük harf yüksekliği h.</summary>
        public static void Text(Geo g, string s, Vector3 o, float nx, float nz, float w, float h, Color col)
        {
            if (!tex) Bake();
            float adv = 0; foreach (char ch in s) if (chars.TryGetValue(ch, out var ci)) adv += ci.advance;
            if (adv <= 0) return;
            float k = Mathf.Min(h / capTop, w / adv); var r = new Vector3(nz, 0, -nx); var n = new Vector3(nx, 0, nz);
            float px = -adv * k / 2, by = o.y - capTop * k / 2;
            foreach (char ch in s)
            {
                if (!chars.TryGetValue(ch, out var ci)) continue;
                if (ch != ' ')
                {
                    Vector3 P(float x, float y) { var q = o + r * (px + x * k); q.y = by + y * k; return q; }
                    g.QuadTex(P(ci.minX, ci.minY), P(ci.maxX, ci.minY), P(ci.maxX, ci.maxY), P(ci.minX, ci.maxY), n, col, ci.uvBottomLeft, ci.uvBottomRight, ci.uvTopRight, ci.uvTopLeft);
                }
                px += ci.advance * k;
            }
        }
    }
}
