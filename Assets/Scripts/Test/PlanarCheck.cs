using System;
using System.Collections;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Düzlemsel yansımanın sayısal denetimi (PbrTour -denetim). Yansıma dokusu okunur: ayna konumu, kırpma, yüz yönü, iç içe çizim, geri yüklenen ayarlar.
    /// Her satır "DENETİM görünüş madde GEÇTİ/KALDI" yazar.
    /// </summary>
    static class PlanarCheck
    {
        static GameObject Mark(PrimitiveType t, Vector3 at, float size, Quaternion r)
        {
            var g = GameObject.CreatePrimitive(t); UnityEngine.Object.Destroy(g.GetComponent<Collider>()); g.transform.SetPositionAndRotation(at, r); g.transform.localScale = Vector3.one * size;
            var m = CityAssets.Mat(Color.black); m.SetVector("_Emission", new Vector4(4, 0, 4, 1)); g.GetComponent<MeshRenderer>().sharedMaterial = m; return g;
        }
        /// <summary>Yansıma dokusunda, düzlemin altındaki v noktasına (cismin aynadaki yeri) düşen piksel mor mu.</summary>
        static bool Pink(Texture2D t, Matrix4x4 m, Vector3 v)
        {
            var p = m * new Vector4(v.x, v.y, v.z, 1); if (p.w <= 0) return false; var c = t.GetPixelBilinear(p.x / p.w, p.y / p.w); return c.r > .5f && c.b > .5f && c.g < c.r * .5f;
        }

        public static IEnumerator Run(string ad, Camera cam, Action<string> log)
        {
            void Say(string what, bool ok, string more = "") => log($"DENETİM {ad} {what}: {(ok ? "GEÇTİ" : "KALDI")} {more}");
            var P = Shader.GetGlobalVector("_PlanarPG"); float y = P.y; Say("zemin yansıması açık", P.x > 0, $"düzlem {y:F2}, su {(Shader.GetGlobalVector("_PlanarP").x > 0 ? "açık" : "kapalı")}"); if (P.x <= 0) yield break;

            // ---- bilinen cisimler: üstte küre, altta küre, yukarı ve aşağı bakan levha ----
            var f = cam.transform.forward; f.y = 0; f.Normalize(); var r = Vector3.Cross(Vector3.up, f); var o = cam.transform.position + f * 7; o.y = y;
            Vector3 up = o + Vector3.up * 1.5f, down = o - Vector3.up * 1.5f, left = up - r * 1.6f, right = up + r * 1.6f;
            var G = new[] { Mark(PrimitiveType.Sphere, up, .6f, Quaternion.identity), Mark(PrimitiveType.Sphere, down, .6f, Quaternion.identity), Mark(PrimitiveType.Quad, left, .8f, Quaternion.Euler(-90, 0, 0)), Mark(PrimitiveType.Quad, right, .8f, Quaternion.Euler(90, 0, 0)) };

            // ---- çizim sırasında: yuvalar kapalı mı, kaç yansıma çiziliyor ----
            int n = 0, open = 0; float det = 0, err = 0; var mir = PlanarReflection.Cam;
            void Pre(Camera c)
            {
                if (c != mir) return; n++; if (Shader.GetGlobalVector("_PlanarP").x > 0 || Shader.GetGlobalVector("_PlanarPG").x > 0) open++;
                float h = Shader.GetGlobalVector("_PlanarMir").y; det = c.worldToCameraMatrix.determinant;
                foreach (var g in new[] { up, left, right }) err = Mathf.Max(err, (c.worldToCameraMatrix.MultiplyPoint3x4(g) - cam.worldToCameraMatrix.MultiplyPoint3x4(new Vector3(g.x, 2 * h - g.y, g.z))).magnitude);
                var e = cam.transform.position; e.y = 2 * h - e.y; err = Mathf.Max(err, (c.transform.position - e).magnitude);
            }
            float sd = QualitySettings.shadowDistance, lb = QualitySettings.lodBias, ao = Shader.GetGlobalFloat("_CityAOn"), sh = Shader.GetGlobalFloat("_ShFar"); float hz = PlanarReflection.L.hz; PlanarReflection.L.hz = 0; yield return null; yield return null;
            int slots = (Shader.GetGlobalVector("_PlanarP").x > 0 ? 1 : 0) + 1; Camera.onPreRender += Pre; yield return new WaitForEndOfFrame(); Camera.onPreRender -= Pre;
            Say("ayna konumu ve yönü", n > 0 && err < .01f, $"en büyük sapma {err * 1000:F2} mm"); Say("ayna el yönü (det < 0'a göre ters)", det * cam.worldToCameraMatrix.determinant < 0, $"{det:F2}");
            Say("iç içe yansıma yok", n == slots && open == 0, $"kare başına {n} çizim, {slots} düzlem, açık yuva {open}");
            Say("ayarlar geri yüklendi", !GL.invertCulling && QualitySettings.shadowDistance == sd && QualitySettings.lodBias == lb && Shader.GetGlobalFloat("_CityAOn") == ao && Shader.GetGlobalFloat("_ShFar") == sh && Shader.GetGlobalVector("_PlanarMir").x == 0);

            var rt = (RenderTexture)Shader.GetGlobalTexture("_PlanarTexG"); var M = Shader.GetGlobalMatrix("_PlanarMG"); var old = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBAHalf, false, true); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = old;
            Vector3 V(Vector3 g) => new Vector3(g.x, 2 * y - g.y, g.z);
            Say("düzlemin üstündeki cisim yansıyor", Pink(t, M, V(up) - Vector3.up * .1f)); Say("düzlemin altındaki cisim kırpılıyor", !Pink(t, M, V(down)));
            Say("aşağı bakan yüz yansıyor", Pink(t, M, V(left))); Say("yukarı bakan yüz elenmiş", !Pink(t, M, V(right)));
            int bad = 0; foreach (var c in t.GetPixels()) if (float.IsNaN(c.r + c.g + c.b + c.a) || float.IsInfinity(c.r + c.g + c.b) || c.r < 0 || c.g < 0 || c.b < 0) bad++; Say("dokuda bozuk piksel yok", bad == 0, $"{bad}");

            UnityEngine.Object.Destroy(t); foreach (var g in G) { UnityEngine.Object.Destroy(g.GetComponent<MeshRenderer>().sharedMaterial); UnityEngine.Object.Destroy(g); } PlanarReflection.L.hz = hz; yield return null;
        }
    }
}
