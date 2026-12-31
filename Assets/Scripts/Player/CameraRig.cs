using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Üçüncü şahıs kamera (JS: look + updateCam'ın 'none' durumu): yaw/pitch ile oyuncunun etrafında döner,
    /// binalara çarpınca yaklaşır. Tıkla → fare kilitlenir, Esc → serbest.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public float yaw = 0, pitch = .3f, dist = 8, sens = 1;
        float lastLook = -9;
        PlayerController pl;
        Camera cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = 62; cam.nearClipPlane = .1f; cam.farClipPlane = 1500;
        }

        void Start() => pl = FindAnyObjectByType<PlayerController>();

        void Update()
        {
            if (Hud.Busy) return;   // menü/perde açık: fare menünün
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked && !TouchControls.Active
                && !(UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))   // Duraklat düğmesine tıklamak fareyi kilitlemesin
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            var d = GameInput.LookDelta();
            if (d.sqrMagnitude > 0) lastLook = Time.time;
            float k = .0032f * sens * Save.sens;   // ayarlardaki fare hassasiyeti (JS: save.set.sens)
            yaw -= d.x * k;
            pitch = Mathf.Clamp(pitch + d.y * k, -.1f, 1.3f);
            dist = Mathf.Clamp(dist + GameInput.Wheel, 4, 22);
        }

        static readonly System.Collections.Generic.List<Col> NoCols = new System.Collections.Generic.List<Col>();
        void LateUpdate()
        {
            using var _perf = Perf.Cam.Auto();
            if (!pl) return;
            string ms = pl.ms;
            if (Metro.I)
            {
                int env = ms == "none" || pl.OverNow ? Metro.ENV_STREET : ms == "home" ? Metro.ENV_HOME : ms == "cine" ? Metro.ENV_CINE : ms == "mus" ? Metro.ENV_MUS : Metro.ENV_UG;
                float amb = ms == "cine" ? (Cinema.Showing && pl.x < Interiors.Cine.fx ? .3f : .7f) : ms == "home" ? .75f : ms == "mus" ? .8f : 1;
                Metro.I.ApplyEnv(cam, env, amb);
            }
            Vector3 U(Vector3 v) => new Vector3(v.x, v.y, -v.z);
            if (ms == "bus")
            {
                // otobüsün içinden birinci şahıs (JS: updateCam bus)
                var g = pl.bus.g.transform; float cpb = Mathf.Cos(pitch), F = pl.deck == 1 ? 2.45f : .45f; var bs = pl.bseat;
                Vector3 lp = bs != null ? new Vector3(bs.x, bs.y + .62f, bs.z + .05f) : new Vector3(pl.rx, F + (pl.deck == 1 ? 1.3f : 1.45f) + Mathf.Sin(pl.bob) * .025f, pl.rz);
                Vector3 ld = new Vector3(-Mathf.Sin(yaw) * cpb, -Mathf.Sin(pitch), -Mathf.Cos(yaw) * cpb);
                transform.position = g.TransformPoint(U(lp)); transform.LookAt(g.TransformPoint(U(lp + ld)), g.up);
                return;
            }
            if (ms == "cine")
            {
                // koltukta birinci şahıs (JS: updateCam cine)
                bool fp = pl.sit != null; pl.hero.g.SetActive(!fp);
                if (fp) { float cps = Mathf.Cos(pitch), yy = pl.y + 1.95f; transform.position = Ct.W(pl.x, yy, pl.z); transform.LookAt(Ct.W(pl.x - Mathf.Sin(yaw) * cps, yy - Mathf.Sin(pitch), pl.z - Mathf.Cos(yaw) * cps)); return; }
            }
            if (ms == "ride")
            {
                // vagonun içinden birinci şahıs (JS: updateCam ride): konum ve bakış vagona göre
                var g = pl.train.cars[1]; float cpr = Mathf.Cos(pitch);
                Vector3 lp = pl.seat.HasValue ? new Vector3(pl.seat.Value.x * .86f, .05f, pl.seat.Value.y) : new Vector3(pl.rx, .3f + Mathf.Sin(pl.bob) * .025f, pl.rz);
                Vector3 ld = new Vector3(-Mathf.Sin(yaw) * cpr, -Mathf.Sin(pitch), -Mathf.Cos(yaw) * cpr);
                transform.position = g.TransformPoint(U(lp)); transform.LookAt(g.TransformPoint(U(lp + ld)), g.up);
                return;
            }
            float dt = Time.deltaTime, tx, ty, tz, dd; float? auto = null;
            if (pl.inCar)
            {
                var c = pl.pcar; tx = c.x; ty = 1.4f + Net.GY(c.x, c.z); tz = c.z; dd = dist + 3; if (Shift.BusOn) { ty += 1.8f; dd += 6; }
                if (Mathf.Abs(c.v) > 1) auto = c.h + Mathf.PI;
            }
            else { tx = pl.x; ty = pl.y + 1.6f; tz = pl.z; dd = ms == "none" ? dist : ms == "cable" ? dist + 8 : ms == "tram" ? dist + 10 : Mathf.Min(dist, ms == "home" ? 5 : ms == "cine" ? 6 : 7); }
            bool boat = ms == "boat" && BoatRace.On; if (boat) { var b = BoatRace.Me; ty = WY_ + 1.35f; dd = dist + 1; if (b.Speed > 1.5f) auto = b.h + Mathf.PI; }
            if (Shift.TramOn) { var c = pl.tram.Lead; tx = c.x; tz = c.z; ty += .8f; if (pl.tram.sp > 1) auto = c.h + Mathf.PI; }
            if (auto.HasValue && Time.time - lastLook > 1.6f) yaw += Mathf.Atan2(Mathf.Sin(auto.Value - yaw), Mathf.Cos(auto.Value - yaw)) * Mathf.Min(1, dt * 2.5f);
            float cp = Mathf.Cos(pitch), dx = Mathf.Sin(yaw) * cp, dy = Mathf.Sin(pitch), dz = Mathf.Cos(yaw) * cp;
            float L = dd;
            bool inSB = ms == "none" && !pl.inCar && Interiors.InBar(tx, tz);   // kemer altı barın içinde (JS: inSB; istasyon binaları TODO)
            bool mus = ms == "mus" && pl.museum != null; float cy = mus ? ChunkManager.MUS_Y : 0;   // müzede çarpışma yükseklikleri yerel
            var cols = mus ? pl.museum.cols : ms == "none" ? ChunkManager.I.NearCols(tx, tz) : ms == "cine" ? Interiors.cineWalls : NoCols;
            for (int s = 1; s <= 24 && (ms == "none" || ms == "cine" || mus); s++)
            {
                float t = dd * s / 24, x = tx + dx * t, y = ty + dy * t, z = tz + dz * t;
                bool hit = false;
                foreach (var c in cols) if (y - cy < c.h + (mus ? .2f : .5f) && (c.lo <= 0 || y > c.lo - .25f) && c.Contains(x, z, mus ? .25f : .4f)) { hit = true; break; }
                // otobüs gövdesi de kamerayı durdursun (JS'de yoktu: otobüsten inince kamera otobüsün öbür yanına geçiyordu)
                if (!hit && ms == "none" && y < 4.9f)
                    foreach (var b in Traffic.buses)
                    {
                        if (b == pl.pcar) continue;
                        float bs = Mathf.Sin(b.h), bk = Mathf.Cos(b.h), ex = x - b.x, ez = z - b.z;
                        if (Mathf.Abs(ex * bs + ez * bk) < 5.9f && Mathf.Abs(ex * bk - ez * bs) < 1.7f) { hit = true; break; }
                    }
                if (!hit && ms == "none" && y < 3.7f && Tramlink.I != null && Tramlink.I.Ready)   // tramvay gövdeleri de
                    foreach (var u in Tramlink.I.units) foreach (var c in u.cars)
                        {
                            float bs = Mathf.Sin(c.h), bk = Mathf.Cos(c.h), ex = x - c.x, ez = z - c.z;
                            if (Mathf.Abs(ex * bs + ez * bk) < 5.7f && Mathf.Abs(ex * bk - ez * bs) < 1.6f) { hit = true; break; }
                        }
                if (hit) { L = Mathf.Max(inSB || mus || ms == "cine" ? .5f : 1.5f, t - dd / 24); break; }
            }
            if (boat) BoatCam(tx, ty, tz, dx, dy, dz, dt, ref L);
            float sh = pl.shake > 0 ? (pl.shake -= dt) : 0; if (sh < 0) sh = 0;
            float px = tx + dx * L + (Random.value - .5f) * sh, py = ty + dy * L, pz = tz + dz * L + (Random.value - .5f) * sh;
            if (boat) py = Mathf.Clamp(py, WY_ + .5f, boatTop);
            if (ms == "none") { py = Mathf.Max(.6f, py); if (inSB) py = Mathf.Min(py, 4.9f); }
            else if (mus)
            {   // duvara dayanınca yükseklik de kısalsın: kamera ışın üzerinde kalsın, tepeden bakmasın
                float w0 = Mathf.Sqrt((px - tx) * (px - tx) + (pz - tz) * (pz - tz)); pl.museum.Clamp(ref px, ref pz, .35f);
                float w1 = Mathf.Sqrt((px - tx) * (px - tx) + (pz - tz) * (pz - tz)); if (w0 > .01f) py = ty + (py - ty) * w1 / w0;
                py = Mathf.Clamp(py, cy + .6f, cy + pl.museum.H - .9f); }
            else if (ms == "cine")
            {
                var C = Interiors.Cine;
                px = Mathf.Clamp(px, C.box.x0 + .3f, C.box.x1 - .3f); pz = Mathf.Clamp(pz, C.box.z0 + .3f, C.box.z1 - .3f);
                py = Mathf.Clamp(py, Mathf.Max(Interiors.CineY(px, pz), Interiors.CineY(tx, tz) - .6f) + .4f, px > C.fx ? C.fy + 4.3f : C.y + 13.6f);
            }
            else if (ms == "home")
            {
                var r = Interiors.Home.r; float hy = Interiors.Home.y;
                px = Mathf.Clamp(px, r.x0 + .3f, r.x1 - .3f); pz = Mathf.Clamp(pz, r.z0 + .3f, r.z1 - .3f); py = Mathf.Clamp(py, hy + .4f, hy + 2.9f);
            }
            else if (ms == "hall" && pl.hall != null) HallCam(tx, ty, tz, dx, dy, dz, Mathf.Min(L, 4.5f), out px, out py, out pz);
            else if (ms == "platform")
            {
                // istasyon kutusunun içinde kal (JS: updateCam son dalı)
                var st = Metro.STN[Metro.ACC[pl.acc].st]; float rx = px - st.x, rz = pz - st.z;
                float al = Mathf.Clamp(rx * st.dir.x + rz * st.dir.z, -23.3f, 23.3f), la = Mathf.Clamp(rx * st.inw.x + rz * st.inw.z, -(st.pc + 2), st.pc + 2);
                // Unity'ye özel: gelen / duran trenin gövdesine girme (kamera raya sarkınca vagon ekranı kaplıyordu)
                float sd = Mathf.Sign((pl.x - st.x) * st.inw.x + (pl.z - st.z) * st.inw.z), lo = -(st.pc + 2);
                foreach (var t in Metro.I.trains)
                {
                    if (t.li != st.line) continue; float ahead = t.dwell ? 0 : 12;
                    foreach (var car in t.cars)
                    {
                        var wp = car.position; float cx = wp.x - st.x, cz = -wp.z - st.z;
                        float cal = cx * st.dir.x + cz * st.dir.z, cla = cx * st.inw.x + cz * st.inw.z;
                        if (Mathf.Abs(cal - al) < 6.8f + ahead && Mathf.Abs(wp.y - st.y - 1.6f) < 4) lo = Mathf.Max(lo, sd * cla + 1.8f);
                    }
                }
                platLo = Mathf.Max(platLo, -(st.pc + 2));
                platLo = lo > platLo ? Mathf.MoveTowards(platLo, lo, dt * 30) : Mathf.MoveTowards(platLo, lo, dt * 5);
                if (sd * la < platLo) la = sd * Mathf.Min(platLo, st.pc + 2);
                px = st.x + st.dir.x * al + st.inw.x * la; pz = st.z + st.dir.z * al + st.inw.z * la; py = Mathf.Clamp(py, st.y + .4f, st.y + 5.2f);
            }
            transform.position = Ct.W(px, py, pz);
            transform.LookAt(Ct.W(tx, ty, tz));
        }

        // ---------- tekne ----------
        const float WY_ = City.WY; float boatTop = 40;
        /// <summary>Köprüye yaklaşırken kamera tabliyenin altına iner, geçince yükselir; rıhtım duvarına, ayaklara ve kule temellerine girmez.</summary>
        void BoatCam(float tx, float ty, float tz, float dx, float dy, float dz, float dt, ref float L)
        {
            var b = BoatRace.Me; float v = Mathf.Max(1, b.Speed), ux = b.vx / v, uz = b.vz / v, lead = 3 + v * .4f, want = 40;
            for (float t = -lead; t <= L + 2; t += 1.5f)
            {   // teknenin önünden kameranın arkasına
                float x = t < 0 ? tx - ux * t : tx + dx * t, z = t < 0 ? tz - uz * t : tz + dz * t;
                if (Thames.OpenAt(x, z, 1)) { want = Thames.UNDER - .4f; break; }
                if (x > 566 && x < 586 && z > 515 && z < 612) want = 3.4f;   // demiryolu viyadüğünün kemeri
            }
            float cur = Mathf.Min(boatTop, ty + dy * L + .05f);   // inişe kameranın bulunduğu yükseklikten başla
            boatTop = want < cur ? Mathf.MoveTowards(cur, want, dt * 13) : want < 39 ? want : Mathf.MoveTowards(boatTop, want, dt * 6);
            for (int s = 1; s <= 24; s++)
            {
                float t = L * s / 24, x = tx + dx * t, z = tz + dz * t, y = Mathf.Min(ty + dy * t, boatTop); bool hit = y < 1.5f && City.RiverD(x, z) > City.HWR - .9f;
                if (!hit) foreach (var c in Thames.Cols) if (y < c.h + .3f && c.Contains(x, z, .35f)) { hit = true; break; }
                if (hit) { L = Mathf.Max(2.5f, t - L / 24); break; }
            }
        }

        /// <summary>Salonda kamera duvardan geçmesin: bölge dışına ya da 3 m'den farklı kata düşmeden önce dur. JS: hallCam.</summary>
        float platLo = -99;   // peronda kameranın raya doğru sınırı (yumuşatılmış)

        void HallCam(float tx, float ty, float tz, float dx, float dy, float dz, float dd, out float px, out float py, out float pz)
        {
            var H = pl.hall; var F = H.F; float Lc = dd;
            for (int k = 1; k <= 12; k++)
            {
                float t = dd * k / 12; var q = F.ToLoc(tx + dx * t, tz + dz * t); var r = H.At(q.x, q.y, pl.y, true);
                if (r == null || Mathf.Abs(H.FloorOf(r, q.x) - pl.y) > 3) { Lc = Mathf.Max(.8f, t - dd / 12); break; }
            }
            px = tx + dx * Lc; pz = tz + dz * Lc; py = ty + dy * Lc;
            var l = F.ToLoc(px, pz); var rr = H.At(l.x, l.y, pl.y, true); float f = rr != null ? H.FloorOf(rr, l.x) : pl.y;
            py = Mathf.Clamp(py, f + .5f, f + 3.1f);
        }
    }
}
