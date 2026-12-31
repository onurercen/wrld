using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Metro kullanımı (JS: metro{state,a,train,paid,ovPaid,reg,seat,rx,rz}, wellAt, ovAt, ovRamp, streetStairCheck, stairToOver,
    /// overToStair, enterHall, hallToStreet, hallToPlatform, updateHall, toStreet, trainHere, openTrainHere, boardTrain, alight,
    /// clampPlatform, updateRide, freeSeat, sitDown, standUp). Durumlar: none (sokak), hall (salon), platform (peron), ride (trende).
    /// </summary>
    public partial class PlayerController
    {
        public const float TICKET = Metro.TICKET;
        public string ms = "none";
        public int acc = -1;                 // içinde bulunulan giriş (JS: metro.a)
        public Metro.Train train;            // binilen tren
        public bool paid; public int ovPaid = -1;
        public Hall hall; Hall.Reg reg;
        public Vector2? seat; public float rx, rz, bob;

        static string Fmt(float v) => Mission.Fmt(v);
        /// <summary>Yer üstü (Overground/DLR) peron ya da tren: sokak kamerası. JS: overNow.</summary>
        public bool OverNow => ms == "platform" ? Metro.ACC[acc].over : ms == "ride" ? Metro.LINES[train.li].over : ms == "bus" || ms == "cable" || ms == "tram" || ms == "boat";

        void InitMetro()
        {
            Metro.I.OnArrive = (t, ni) =>
            {
                var A = ms == "platform" ? Metro.ACC[acc] : null;
                if ((A != null && A.st == ni && Metro.ServesSide(t, A)) || (ms == "ride" && train == t)) Hud.Toast(Metro.STN[ni].name + " · doors opening · mind the gap");
            };
        }

        // ---------- sokaktaki merdivenler ----------
        public struct Well { public int i; public Metro.Acc A; public float u, v, h, y; }
        public static bool WellAt(float x, float z, out Well w)
        {
            var ACC = Metro.ACC;
            for (int i = 0; i < ACC.Length; i++)
            {
                var A = ACC[i]; if (A.over || Mathf.Abs(A.kx - x) > 12 || Mathf.Abs(A.kz - z) > 12) continue;
                var D = Metro.STN[A.st].dir; float dx = x - A.kx, dz = z - A.kz, u = dx * D.x + dz * D.z, v = dx * A.sv.x + dz * A.sv.z;
                if (Mathf.Abs(v) < 1.25f && u < 2.1f && u > (A.bld ? -8.1f : -2.1f)) { w = new Well { i = i, A = A, u = u, v = v }; return true; }
            }
            w = default; return false;
        }
        public static bool OvAt(float x, float z, out Well o)
        {
            var ACC = Metro.ACC;
            for (int i = 0; i < ACC.Length; i++)
            {
                var A = ACC[i]; if (!A.over || Mathf.Abs(A.kx - x) > 12 || Mathf.Abs(A.kz - z) > 12) continue;
                var st = Metro.STN[A.st]; var D = st.dir; float dx = x - A.kx, dz = z - A.kz, u = dx * D.x + dz * D.z, v = dx * A.sv.x + dz * A.sv.z;
                if (Mathf.Abs(v) < 1.3f && u > -A.oh - 1.5f && u < A.oh + .3f) { o = new Well { i = i, A = A, u = u, v = v, h = A.oh, y = Metro.LINES[st.line].y }; return true; }
            }
            o = default; return false;
        }
        public static float OvRamp(float u, float y, float h) => u >= h ? .25f : u <= -h ? y : .25f + (h - u) / (2 * h) * (y - .25f);

        /// <summary>Sokakta yürürken merdivene girildi mi. JS: streetStairCheck.</summary>
        bool StreetStairCheck()
        {
            if (inCar) return false;
            if (OvAt(x, z, out var o)) { if (o.u < -o.h - .2f) return StairToOver(o); if (o.u > o.h - .4f) ovPaid = -1; return false; }
            if (WellAt(x, z, out var w) && w.u < (w.A.bld ? -6 : -1.3f)) { EnterHall(w.i, false); return true; }
            return false;
        }
        bool StairToOver(Well o)
        {
            var A = o.A; var st = Metro.STN[A.st]; var D = st.dir;
            if (ovPaid != o.i)
            {
                if (!Save.Spend(TICKET)) { x += D.x * .9f; z += D.z * .9f; return false; }
                ovPaid = o.i; Hud.Toast("Fare " + Fmt(TICKET) + " · " + st.name + " · " + Metro.LINES[st.line].name + (string.IsNullOrEmpty(A.lbl) ? "" : " · " + A.lbl));
            }
            ms = "platform"; acc = o.i; train = null; float al = A.al + o.u;
            x = st.x + D.x * al + A.sv.x * (st.pc + 1.2f); z = st.z + D.z * al + A.sv.z * (st.pc + 1.2f); y = st.y; vy = 0; return true;
        }
        void OverToStair(int a)
        {
            var A = Metro.ACC[a]; var st = Metro.STN[A.st]; var D = st.dir; ms = "none"; train = null; float u = -A.oh + .7f;
            x = A.kx + D.x * u; z = A.kz + D.z * u; y = OvRamp(u, st.y, A.oh); vy = 0; ground = true;
            if (rig) { rig.yaw = Mathf.Atan2(-D.x, -D.z); rig.pitch = .35f; }
        }

        // ---------- salon ----------
        void EnterHall(int a, bool fromPlat)
        {
            if (hall == null || hall.a != a) { hall?.Dispose(); hall = Hall.Build(a); }
            var F = hall.F; ms = "hall"; acc = a; train = null; hero.g.SetActive(true);
            if (fromPlat) { var p = F.ToW(0, .8f); x = p.x; z = p.y; y = F.Py; paid = true; }
            else { paid = false; var l = F.ToLoc(x, z); var p = F.ToW(Mathf.Min(l.x, 2), Clamp(l.y, F.v0 - 1, F.v0 + 1)); x = p.x; z = p.y; y = Hall.StairY(Mathf.Min(l.x, 2)); }
            vy = 0; var q = F.ToLoc(x, z); reg = hall.At(q.x, q.y, y);
        }
        void DisposeHall() { hall?.Dispose(); hall = null; }
        void HallToStreet() { var u = hall.F.ToLoc(x, z).x; ms = "none"; paid = false; y = Hall.StairY(u); vy = 0; ground = true; DisposeHall(); }
        void HallToPlatform()
        {
            var F = hall.F; var st = F.st; var A = F.A; ms = "platform";
            x = st.x + st.dir.x * A.al + A.sv.x * (st.pc + 1.15f); z = st.z + st.dir.z * A.al + A.sv.z * (st.pc + 1.15f); y = st.y; vy = 0;
            Hud.Toast($"{st.name} · {Metro.LINES[st.line].name} line{(string.IsNullOrEmpty(A.lbl) ? "" : " · " + A.lbl)}");
        }

        void UpdateHall(float dt)
        {
            var H = hall; var F = H.F; float yaw = rig ? rig.yaw : 0;
            var inp = GameInput.Move(out float il);
            float fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), rxx = Mathf.Cos(yaw), rzz = -Mathf.Sin(yaw), mx = fx * inp.y + rxx * inp.x, mz = fz * inp.y + rzz * inp.x;
            bool moving = il > .1f; float spd = GameInput.Sprint ? 9 : 5;
            var l = F.ToLoc(x, z); float u = l.x, v = l.y; var cur = H.At(u, v, y) ?? reg;
            float du = (mx * F.D.x + mz * F.D.y) * spd * dt, dv = (mx * F.S.x + mz * F.S.y) * spd * dt; if (cur != null && cur.belt != 0) du += cur.belt * dt;
            Hall.Reg Ok(float nu, float nv)
            {
                var r = H.At(nu, nv, y); if (r == null) return null;
                if (r.kind == "gate" && !paid && nu < u - 1e-4f) { if (!Save.Spend(TICKET)) return null; paid = true; Hud.Toast("Fare " + Fmt(TICKET) + " · gate open"); }
                if (r.lift && Mathf.Abs(H.lift.y - H.lift.tgt) > .01f) return null;
                if (cur != null && cur.lift && r != cur && Mathf.Abs(H.lift.y - H.lift.tgt) > .01f) return null;
                return r;
            }
            Hall.Reg rr;
            if ((rr = Ok(u + du, v + dv)) != null) { u += du; v += dv; }
            else if ((rr = Ok(u + du, v)) != null) u += du;
            else if ((rr = Ok(u, v + dv)) != null) v += dv;
            else rr = cur;
            if (rr != null && rr.kind == "hallA" && cur != null && cur.kind == "gate" && paid && du > 0) paid = false;
            reg = rr;
            // asansör
            if (H.lift != null)
            {
                var Lf = H.lift; bool inCab = rr != null && rr.lift, mov = Mathf.Abs(Lf.y - Lf.tgt) > .01f;
                if (mov)
                {
                    float d = Lf.tgt - Lf.y, rem = Mathf.Abs(d), done = Mathf.Abs(Lf.y - (Lf.tgt == Lf.bot ? Lf.top : Lf.bot)), s = Mathf.Min(rem, Mathf.Min(8, 1.2f + Mathf.Min(rem, done) * 1.5f) * dt);
                    Lf.y += Mathf.Sign(d) * s; Lf.wait = 0; if (Mathf.Abs(Lf.y - Lf.tgt) <= .01f) Lf.y = Lf.tgt;
                }
                else if (inCab) { if ((Lf.wait += dt) > 1.3f) { Lf.tgt = Lf.y > (Lf.top + Lf.bot) / 2 ? Lf.bot : Lf.top; Hud.Toast(Lf.tgt == Lf.bot ? "Lift going down · mind the doors" : "Lift going up"); } }
                else { Lf.wait = 0; float lvl = Mathf.Abs(y - Lf.top) < Mathf.Abs(y - Lf.bot) ? Lf.top : Lf.bot; if (u < -25 && u > -36 && Mathf.Abs(Lf.y - lvl) > .01f) Lf.tgt = lvl; }
                var cp = Lf.cab.localPosition; cp.y = Lf.y; Lf.cab.localPosition = cp;
                foreach (var (m, dy) in Lf.doors) m.SetActive(Mathf.Abs(Lf.y - dy) > .05f);
            }
            var w = F.ToW(u, v); x = w.x; z = w.y;
            if (rr != null) y = H.FloorOf(rr, u);
            // turnike kanatları
            float rot = Mathf.Atan2(-F.D.y, F.D.x);
            foreach (var p in H.pads)
            {
                bool near = Mathf.Abs(u - Hall.GU) < 1.6f && Mathf.Abs(v - p.c) < .7f && (paid || u > Hall.GU);
                p.o += Clamp((near ? 1 : 0) - p.o, -dt * 4, dt * 4);
                var q = F.ToW(Hall.GU, p.c + p.q * (.22f + .3f * p.o));
                p.m.SetPositionAndRotation(Ct.W(q.x, Hall.Y + .62f, q.y), Ct.Yaw(rot)); var sc = p.m.localScale; sc.z = .44f * (1 - .7f * p.o); p.m.localScale = sc;
            }
            // salondaki yolcular
            foreach (var q in H.ppl)
            {
                float lo = q.side == 0 ? -15 : q.side == 1 ? -29.5f : H.uc0 + .5f, hi = q.side == 0 ? -8.6f : q.side == 1 ? -17 : 1;
                q.u += q.dir * q.sp * dt; if (q.u < lo || q.u > hi) { q.dir *= -1; q.u = Clamp(q.u, lo, hi); }
                var qp = F.ToW(q.u, q.v); q.p.Place(qp.x, q.side == 2 ? F.Py : Hall.Y, qp.y, Mathf.Atan2(F.D.x * q.dir, F.D.y * q.dir)); q.ph += dt * q.sp * 2.2f; q.p.Animate(q.ph, .6f);
            }
            if (moving) { float tf = Mathf.Atan2(mx, mz); face += Mathf.Atan2(Mathf.Sin(tf - face), Mathf.Cos(tf - face)) * Mathf.Min(1, dt * 12); ph += dt * spd * 1.5f; }
            hero.Animate(ph, moving ? .75f : 0); hero.Place(x, y, z, face);
            if (rr != null && rr.kind == "stair" && u > (F.A.bld ? -5.5f : -.8f)) HallToStreet();
            else if (rr != null && rr.kind == "pass" && v < .5f && Mathf.Abs(u) < 1.1f) HallToPlatform();
        }

        // ---------- peron ve tren ----------
        void ToStreet(int a)
        {
            DisposeHall(); var A = Metro.ACC[a]; var st = Metro.STN[A.st]; float du = A.over ? A.oh + 1.7f : 2.6f;
            x = A.kx + st.dir.x * du; z = A.kz + st.dir.z * du; y = GY(x, z); vy = 0; hero.g.SetActive(true); ms = "none"; train = null;
        }
        Metro.Train TrainHere()
        {
            var A = Metro.ACC[acc];
            foreach (var t in Metro.I.trains) if (t.dwell && t.st == A.st && Metro.ServesSide(t, A)) return t;
            return null;
        }
        Metro.Train OpenTrainHere()
        {
            if (ms != "platform") return null; var t = TrainHere(); if (t == null || t.door <= .7f) return null;
            foreach (var g in t.cars) { var p = g.position; if (Hypot(p.x - x, -p.z - z) < 9) return t; }
            return null;
        }
        public void BoardTrain(Metro.Train t)
        {
            ms = "ride"; train = t; seat = null; rx = 0; rz = 3; hero.g.SetActive(false); Metro.I.AttachInterior(t);
            if (rig) { rig.yaw = Mathf.PI; rig.pitch = .06f; }
            Hud.Toast("The next station is " + Metro.STN[Metro.NextStation(t).Item1].name);
        }
        public void Alight()
        {
            seat = null; var t = train; var st = Metro.STN[t.st]; var L = Metro.LINES[t.li]; int side = L.off != 0 ? (int)Mathf.Sign(t.lat) : 1;
            Metro.I.DetachInterior(t);
            int a = System.Array.FindIndex(Metro.ACC, A => A.st == t.st && A.side == side); if (a < 0) a = System.Array.FindIndex(Metro.ACC, A => A.st == t.st);
            var Ac = Metro.ACC[a]; var gp = t.cars[1].position; float al = Clamp((gp.x - st.x) * st.dir.x + (-gp.z - st.z) * st.dir.z, -12, 12);
            ms = "platform"; acc = a; train = null; x = st.x + st.dir.x * al + Ac.sv.x * st.pc; z = st.z + st.dir.z * al + Ac.sv.z * st.pc; y = st.y; vy = 0; hero.g.SetActive(true);
            Hud.Toast(st.name + (Ac.over ? " · way out: stairs to the street" : " · way out: yellow door"));
        }
        void ClampPlatform()
        {
            var A = Metro.ACC[acc]; var st = Metro.STN[A.st]; float ddx = x - st.x, ddz = z - st.z;
            float al = Clamp(ddx * st.dir.x + ddz * st.dir.z, -22.5f, 22.5f), pe = Clamp(ddx * A.sv.x + ddz * A.sv.z, st.pc - 1.5f, st.pc + 1.5f);
            x = st.x + st.dir.x * al + A.sv.x * pe; z = st.z + st.dir.z * al + A.sv.z * pe;
        }

        /// <summary>Vagonda yürüme: koridorda ve kapı önünde serbest, direklere ve ayaktaki yolculara çarpar. JS: updateRide.</summary>
        void UpdateRide(float dt)
        {
            if (seat.HasValue) return;
            float yaw = rig ? rig.yaw : 0; var inp = GameInput.Move(out float il);
            float fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), rxx = Mathf.Cos(yaw), rzz = -Mathf.Sin(yaw), sp = GameInput.Sprint ? 3.2f : 1.8f;
            float nx = rx + (fx * inp.y + rxx * inp.x) * sp * dt, nz = Clamp(rz + (fz * inp.y + rzz * inp.x) * sp * dt, -5.6f, 5.6f);
            bool door = Mathf.Abs(nz + 3) < .8f || Mathf.Abs(nz - 3) < .8f; nx = Clamp(nx, door ? -1.12f : -.6f, door ? 1.12f : .6f);
            void Push(float ox, float oz, float r) { float dx = nx - ox, dz = nz - oz, d = Hypot(dx, dz); if (d < r && d > 1e-4f) { nx = ox + dx / d * r; nz = oz + dz / d * r; } }
            foreach (int sx in new[] { -1, 1 }) foreach (float zz in new[] { -4f, -2f, 2f, 4f }) Push(sx * .78f, zz, .28f);
            foreach (var q in Metro.I.stand) Push(q.x, q.y, .42f);
            rx = nx; rz = Clamp(nz, -5.6f, 5.6f); if (il > .1f) bob += dt * sp * 5;
        }
        Vector2? FreeSeat()
        {
            Vector2? b = null; float bd = 1;
            foreach (var s in Metro.I.seats) { float d = Hypot(s.x * .55f - rx, s.y - rz); if (d < bd) { bd = d; b = s; } }
            return b;
        }
        void SitDown(Vector2 s) { seat = s; if (rig) { rig.yaw = s.x > 0 ? Mathf.PI / 2 : -Mathf.PI / 2; rig.pitch = .05f; } Hud.Toast("Oturdun · kalkmak için E"); }
        void StandUp() { var s = seat.Value; seat = null; rx = s.x * .5f; rz = s.y; }

        /// <summary>Metro durumlarında E tuşunun işi. JS: interaction (hall/platform/ride dalları).</summary>
        Act MetroInteraction()
        {
            if (ms == "hall" && hall != null)
            {
                var F = hall.F; var L = Metro.LINES[F.st.line]; float u = F.ToLoc(x, z).x;
                if (reg != null && reg.lift) return new Act { text = Mathf.Abs(hall.lift.y - hall.lift.tgt) > .01f ? "Lift moving…" : "Lift · doors closing…" };
                if (!paid && u > -21 && u < -8) return new Act { text = $"Ticket gates · walk through to pay {Fmt(TICKET)}" };
                if (reg != null && reg.kind == "esc") return new Act { text = (reg.belt < 0 ? "Escalator ↓" : "Escalator ↑") + " · stand on the right" };
                if (reg != null && reg.kind == "stair") return new Act { text = "Stairs · " + F.st.name + " station" };
                return new Act { text = $"{L.name} line · {F.st.name}{(string.IsNullOrEmpty(F.A.lbl) ? "" : " · " + F.A.lbl)}" };
            }
            if (ms == "platform")
            {
                var A = Metro.ACC[acc]; int a = acc;
                if (Hypot(A.ex - x, A.ez - z) < 2.2f) return new Act { text = (A.over ? "Way out → take the stairs down" : "Way out → walk through the yellow door") + " · E quick exit", fn = () => ToStreet(a) };
                var t = OpenTrainHere(); if (t != null) return new Act { text = "Doors open · E board the train", fn = () => BoardTrain(t) };
                var h = TrainHere();
                if (h != null && h.door <= .7f && h.t > 2) return new Act { text = "Train arriving · doors opening…" };
                if (h != null && h.door > .7f) return new Act { text = "Doors open · step closer to the train" };
                return new Act { text = $"Next train ~{Metro.I.Eta(acc)} s{(string.IsNullOrEmpty(A.lbl) ? "" : " · " + A.lbl)} · way out: {(A.over ? "stairs" : "yellow door")}" };
            }
            if (ms == "ride")
            {
                var t = train; bool open = t.dwell && t.door > .7f; string nx = "Next station: " + Metro.STN[Metro.NextStation(t).Item1].name;
                if (seat.HasValue) return new Act { text = (open ? Metro.STN[t.st].name : nx) + " · E ayağa kalk", fn = StandUp };
                if (open && (Mathf.Abs(rz + 3) < 1.3f || Mathf.Abs(rz - 3) < 1.3f)) return new Act { text = "E  Alight at " + Metro.STN[t.st].name, fn = Alight };
                var s = FreeSeat(); if (s.HasValue) { var sv = s.Value; return new Act { text = "E boş koltuğa otur · " + (open ? Metro.STN[t.st].name : nx), fn = () => SitDown(sv) }; }
                return new Act { text = open ? Metro.STN[t.st].name + " · doors open · inmek için kapıya yürü" : nx };
            }
            return default;
        }
    }
}
