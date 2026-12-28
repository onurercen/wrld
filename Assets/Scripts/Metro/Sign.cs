using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Yazılı tabela (JS: label() canvas dokusu + PlaneGeometry). Zemin renginde ışıksız dörtgen + üstünde TextMesh.
    /// Unity Quad'ı yerel -z'ye bakar; Ct.Yaw(ry) ile Three'deki plane.rotation.y = ry karşılığı olur.
    /// </summary>
    public static class Sign
    {
        static Font font, tflFont;
        static readonly Dictionary<(Font, bool), Material> textMats = new Dictionary<(Font, bool), Material>();
        static readonly Dictionary<Color, Material> bgMats = new Dictionary<Color, Material>();
        static Mesh quad;

        /// <summary>Yazı tipi: varsayılan kalın; tfl = metro tabelaları için Johnston benzeri Hammersmith One (SIL OFL,
        /// Resources/Fonts; bake'teki TfL tabelalarıyla aynı, Tools/unity_patches.js 'johnston'), normal kalınlık.</summary>
        static Font FontOf(bool tfl)
        {
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (tfl && !tflFont)
            {
                tflFont = Resources.Load<Font>("Fonts/HammersmithOne-Regular");
                // fontta ok işaretleri (↑ ↓ → ←) yok: eksik karakter işletim sistemi fontundan gelsin (meta'daki Font Names ile aynı)
                if (tflFont) tflFont.fontNames = new[] { "Hammersmith One", "Segoe UI Symbol", "Arial" };
            }
            return tfl && tflFont ? tflFont : font;
        }
        /// <summary>lit: gece aydınlatmalı tabela yazısı (Emissive.Letter).</summary>
        static Material TextMat(Font f, bool lit = false)
        {
            if (!textMats.TryGetValue((f, lit), out var m) || !m)
            {
                textMats[(f, lit)] = m = new Material(Shader.Find("AsfaltSehir/SignText")); m.SetFloat("_Lit", lit ? 1 : 0);
                Font.textureRebuilt += r => { if (r == f && m) m.mainTexture = r.material.mainTexture; };
            }
            m.mainTexture = f.material.mainTexture;
            return m;
        }

        /// <summary>Blok silinirken mesh'i yok edilmemesi gerekenler: ortak dörtgen ve TextMesh'in kendi mesh'i.</summary>
        public static bool Shared(MeshFilter mf) => mf.sharedMesh == quad || mf.GetComponent<TextMesh>();

        public static Material Unlit(Color c)
        {
            if (!bgMats.TryGetValue(c, out var m)) bgMats[c] = m = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { color = c };
            return m;
        }

        /// <summary>(x, y, z) şehir koordinatında merkez; ry tabela yüzünün baktığı yön (Three rotation.y).</summary>
        public static Transform Make(Transform parent, string text, Color bg, Color fg, float x, float y, float z, float ry, float w, float h, int layer, bool tfl = false)
        {
            var fnt = FontOf(tfl);
            if (!quad) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); quad = q.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(q); }
            var root = new GameObject("tabela " + text).transform; root.SetParent(parent, false);
            var p = new GameObject("zemin"); p.transform.SetParent(root, false); p.transform.localScale = new Vector3(w, h, 1);
            p.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = p.AddComponent<MeshRenderer>(); mr.sharedMaterial = Unlit(bg); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;

            var t = new GameObject("yazi"); t.transform.SetParent(root, false); t.transform.localPosition = new Vector3(0, 0, -.01f);
            var tm = t.AddComponent<TextMesh>(); tm.font = fnt; tm.fontSize = 64; tm.characterSize = .1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontStyle = fnt == font ? FontStyle.Bold : FontStyle.Normal; tm.color = fg; tm.text = text;
            var tr = t.GetComponent<MeshRenderer>(); tr.sharedMaterial = TextMat(fnt, layer == 0 && fg.grayscale > bg.grayscale); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // yazıyı tabelaya sığdır (JS: font boyu yükseklikle, gerekirse genişlikle sınırlı)
            var b = tr.bounds.size; float k = Mathf.Min(h * .62f / Mathf.Max(b.y, 1e-3f), w * .92f / Mathf.Max(b.x, 1e-3f));
            t.transform.localScale = Vector3.one * k;

            root.SetPositionAndRotation(Ct.W(x, y, z), Ct.Yaw(ry));
            foreach (var o in root.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = layer;
            return root;
        }

        /// <summary>Zeminsiz yazı (yerel konum lp, büyük harf yüksekliği capH metre); metin sonradan değiştirilebilir.</summary>
        public static TextMesh Text(Transform parent, string text, Color fg, Vector3 lp, float capH)
        {
            var fnt = FontOf(false);
            var t = new GameObject("yazi"); t.transform.SetParent(parent, false); t.transform.localPosition = lp;
            var tm = t.AddComponent<TextMesh>(); tm.font = fnt; tm.fontSize = 64; tm.characterSize = .1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold; tm.color = fg; tm.text = "H";
            var tr = t.GetComponent<MeshRenderer>(); tr.sharedMaterial = TextMat(fnt); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // "H" yüksekliği kabaca satır yüksekliğinin %70'i; tuvaldeki px yazı boyu da satır boyu
            float hb = tr.bounds.size.y; t.transform.localScale = Vector3.one * (capH / Mathf.Max(hb, 1e-3f));
            tm.text = text;
            return tm;
        }
    }
}
