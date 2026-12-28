using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Yansıma kamerası, dokuları ve çizimi. Ne zaman çizileceğine PlanarReflection.cs (Plan) karar verir.
    /// </summary>
    public sealed partial class PlanarReflection
    {
        Camera rc; Material copy; bool busy; Level set; readonly float[] cull = new float[32];
        static readonly int AO = Shader.PropertyToID("_CityAOn"), SH = Shader.PropertyToID("_ShFar"), MIR = Shader.PropertyToID("_PlanarMir");
        /// <summary>Doku ekrandan biraz geniş görüşle çizilir: dalganın kaydırdığı ya da dönüşte bekleyen örnek ekran kenarında da yansıma bulur.</summary>
        const float OVER = .93f;

        void MakeCam()
        {
            var g = new GameObject("Yansıma kamerası"); g.transform.SetParent(transform.parent, false); rc = g.AddComponent<Camera>(); rc.enabled = false; rc.allowMSAA = true; rc.allowHDR = true;
            rc.renderingPath = RenderingPath.Forward; rc.depthTextureMode = DepthTextureMode.None; rc.useOcclusionCulling = false; rc.clearFlags = CameraClearFlags.SolidColor; rc.backgroundColor = Color.clear; rc.layerCullSpherical = true;
            copy = new Material(Shader.Find("Hidden/AsfaltSehir/CityPost"));
        }
        void Setup(Slot s, Level lv)
        {
            if (set != lv) { set = lv; cull[SMALL] = lv.ufak; rc.layerCullDistances = cull; }
            if (s.rt && Fits(s.rt, lv)) { if (!s.rt.IsCreated()) s.rt.Create(); return; }
            s.Free(); s.rt = new RenderTexture(Size(cam.pixelWidth, lv), Size(cam.pixelHeight, lv), 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "Düzlemsel yansıma", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; s.rt.Create();
        }
        bool Fits(RenderTexture r, Level lv) => r.width == Size(cam.pixelWidth, lv) && r.height == Size(cam.pixelHeight, lv);
        static int Size(int px, Level lv) => Mathf.Max(64, Mathf.RoundToInt(px * lv.coz));

        /// <summary>y = h düzlemine göre ayna.</summary>
        public static Matrix4x4 Mirror(float h) { var m = Matrix4x4.identity; m.m11 = -1; m.m13 = 2 * h; return m; }

        void OnPreCull()
        {
            if (busy || !Active) return; var lv = L; if (lv.coz <= 0) return;
            if (Due)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); float ao = Shader.GetGlobalFloat(AO), sh = Shader.GetGlobalFloat(SH), sd = QualitySettings.shadowDistance, lb = QualitySettings.lodBias; bool inv = GL.invertCulling;
                busy = true; Shader.SetGlobalFloat(AO, 0); if (sh < 9e4f) Shader.SetGlobalFloat(SH, 0); QualitySettings.shadowDistance = 0; QualitySettings.lodBias = lb * lv.lod; GL.invertCulling = !inv; foreach (var s in slots) s.Clear();
                try { foreach (var s in slots) if (s.on && s.due) Draw(s, lv); }
                finally { GL.invertCulling = inv; QualitySettings.shadowDistance = sd; QualitySettings.lodBias = lb; Shader.SetGlobalFloat(SH, sh); Shader.SetGlobalFloat(AO, ao); Shader.SetGlobalVector(MIR, Vector4.zero); busy = false; }
                Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            }
            foreach (var s in slots) if (s.on && s.ok) Shader.SetGlobalVector(s.p, new Vector4(s.k, s.py, s.rt.height, cam.projectionMatrix.m11 * OVER));
        }
        void Draw(Slot s, Level lv)
        {
            Setup(s, lv); float y = s.y;
            // ayna göz: konum ve yön (gölgelendiricilerin _WorldSpaceCameraPos'u, sıralama), sonra kesin görüş matrisi
            var t = cam.transform; Vector3 o = t.position, f = t.forward, u = t.up; s.pos = o; s.fwd = f; s.up = u; s.fov = cam.fieldOfView; s.at = Time.unscaledTime; s.py = y; s.ok = true; Renders++;
            var pr = cam.projectionMatrix; pr.m00 *= OVER; pr.m11 *= OVER; Shader.SetGlobalVector(MIR, new Vector4(1, y, 0, 0));
            Shader.SetGlobalMatrix(s.m, ToUv(pr * cam.worldToCameraMatrix)); o.y = 2 * y - o.y; f.y = -f.y; u.y = -u.y; rc.transform.SetPositionAndRotation(o, Quaternion.LookRotation(f, u));
            rc.fieldOfView = cam.fieldOfView; rc.aspect = cam.aspect; rc.nearClipPlane = cam.nearClipPlane; rc.farClipPlane = lv.uzak; rc.ResetProjectionMatrix(); pr = rc.projectionMatrix; pr.m00 *= OVER; pr.m11 *= OVER; rc.projectionMatrix = pr;
            rc.worldToCameraMatrix = cam.worldToCameraMatrix * Mirror(y); rc.cullingMatrix = rc.projectionMatrix * rc.worldToCameraMatrix;   // eleme, yatırılmamış izdüşümle
            var v = rc.worldToCameraMatrix; Vector3 cn = v.MultiplyVector(Vector3.up).normalized, cp = v.MultiplyPoint(new Vector3(0, y - (s == water ? .06f : -.015f), 0)); rc.projectionMatrix = rc.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));   // zeminde düzlemin kendisi de kesilir
            rc.cullingMask = cam.cullingMask & ~(1 << NOREFL) & (props ? ~0 : ~(1 << Instancing.UNLITL)); 
            // kenar yumuşatmalı doku kendi mip'lerini üretemez (bulanıklık kaybolur): ortak geçici dokuya çizilip aktarılır
            var ms = RenderTexture.GetTemporary(s.rt.width, s.rt.height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, Mathf.Max(1, lv.aa));
            rc.targetTexture = ms; rc.Render(); Graphics.Blit(ms, s.rt, copy, 6); rc.targetTexture = null; RenderTexture.ReleaseTemporary(ms);
            s.rt.GenerateMips(); Shader.SetGlobalTexture(s.tex, s.rt);
        }
        /// <summary>Kırpma uzayını 0–1 doku konumuna çevirir (x/w, y/w bölmesinden sonra).</summary>
        static Matrix4x4 ToUv(Matrix4x4 m) { for (int c = 0; c < 4; c++) { m[0, c] = (m[0, c] + m[3, c]) * .5f; m[1, c] = (m[1, c] + m[3, c]) * .5f; } return m; }
    }
}
