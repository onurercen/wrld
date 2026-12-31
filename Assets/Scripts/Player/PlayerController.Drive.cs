using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>Hat otobüsü sürüşü (Unity'ye özel; Game/Shift.cs): ağır, uzun gövde. Dört daireyle çarpışır, dönüş yarıçapı ≈7,5 m.</summary>
    public partial class PlayerController
    {
        /// <summary>Direksiyonda mı (araba, otobüs, tramvay ya da tekne).</summary>
        public bool Driving => inCar || Shift.On || BoatRace.On;
        public void Look(float yaw, float pitch) { if (rig) { rig.yaw = yaw; rig.pitch = pitch; } }

        static readonly float[] BUSC = { 4.2f, 1.4f, -1.4f, -4.2f };
        void UpdateBusDrive(float dt)
        {
            var c = pcar; var inp = GameInput.Move(out _); float ix = inp.x, iy = inp.y;
            if (Shift.doorT > 0) { c.v = 0; ix = iy = 0; }
            if (iy > .1f) c.v += (c.v < 0 ? 12 : Mathf.Lerp(5.5f, 2.5f, c.v / 18)) * iy * dt;
            else if (iy < -.1f) c.v += (c.v > .4f ? -11 : -3) * -iy * dt;
            else c.v -= Mathf.Sign(c.v) * Mathf.Min(Mathf.Abs(c.v), 1.5f * dt);
            if (GameInput.Jump) c.v -= Mathf.Sign(c.v) * Mathf.Min(Mathf.Abs(c.v), 16 * dt);
            c.v = Clamp(c.v, -4, 18);
            float av = Mathf.Abs(c.v); c.h -= ix * Mathf.Sign(c.v) * Mathf.Min(av / 7.5f, 9 / Mathf.Max(av, .1f)) * dt;

            float ox = c.x, oz = c.z, oh = c.h; c.x += Mathf.Sin(c.h) * c.v * dt; c.z += Mathf.Cos(c.h) * c.v * dt; bool hit = false;
            float e = 5.5f * (c.v < 0 ? -1 : 1), nx = c.x + Mathf.Sin(c.h) * e, nz = c.z + Mathf.Cos(c.h) * e;
            if (Water(nx, nz) || c.x < LX0 || c.x > LX1 || c.z < LZ0 || c.z > LZ1) { c.x = ox; c.z = oz; hit = true; }
            foreach (var o in Cars.all) if (o.bike && o.RunOver(c.x, c.z, c.h, 5.5f, 1.28f, c.v)) { Sfx.Crash(av * .4f); shake = Mathf.Max(shake, .15f); c.v *= .94f; Shift.Bump("Bisikletliye çarptın!"); }
            var cols = ChunkManager.I.NearCols(c.x, c.z);
            foreach (float k in BUSC)
            {
                float s = Mathf.Sin(c.h), q = Mathf.Cos(c.h), bx = c.x + s * k, bz = c.z + q * k, px = bx, pz = bz; bool any = false;
                foreach (var col in cols) any |= col.PushOut(ref px, ref pz, 1.25f);
                foreach (var o in Cars.all)
                {
                    if (o == c || o.bike || o.ghost > 0) continue;   // takılıp "hayalet" geçen trafik otobüsü itmesin
                    if (o.bl) { any |= Traffic.BusPush(o, ref px, ref pz, 1.25f); continue; }
                    float dx = px - o.x, dz = pz - o.z, d = Hypot(dx, dz);
                    if (d < 2.4f && d > 1e-4f) { px = o.x + dx / d * 2.4f; pz = o.z + dz / d * 2.4f; any = true; }
                }
                if (!any) continue;
                hit = true; float mx = px - bx, mz = pz - bz; c.x += mx; c.z += mz;
                c.h += (mx * q - mz * s) * k / (k * k + 8) * .6f;   // uçtan itilince gövde döner, direğe takılıp kalmaz
            }
            if (hit && av > 5) { Sfx.Crash(av); shake = .4f; c.v *= -.15f; Shift.Bump("Dikkat! Yolcular sarsıldı"); }
            else if (hit) c.v *= .85f;
            c.sp = Mathf.Abs(c.v); c.dx = Mathf.Sin(c.h); c.dz = Mathf.Cos(c.h);
            x = c.x; z = c.z; y = GY(c.x, c.z); Hud.Speed = c.sp * 3.6f; Hud.Nitro = -1;
        }
    }
}
