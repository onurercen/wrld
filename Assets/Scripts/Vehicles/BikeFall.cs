using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Bisikletlinin düşüşü (Unity'ye özel): oyuncunun arabası ya da otobüsü çarpınca bisiklet yana devrilir, sürücü savrulup yere serilir,
    /// biraz yatar, oturur, kalkar, bisikletini kaldırıp yoluna devam eder. Bu sürede kutu gibi itmez; trafik arkasında bekler.
    /// </summary>
    public partial class Car
    {
        const float LIE = 4.2f, SIT = 5.4f, UP = 6.5f, END = 7.3f, SIDE = 1.05f;
        float fallT = -1, fvx, fvz, slx, slz, side; Vector3 flung;
        /// <summary>Yerde mi (düşmüş, daha yoluna dönmemiş bisikletli).</summary>
        public bool Down => fallT >= 0;
        /// <summary>Bisikletin çizildiği yer: şerit ortasının 1,05 m sağı.</summary>
        public Vector2 BikeAt => new Vector2(x + ox + Mathf.Cos(h) * SIDE + slx, z + oz - Mathf.Sin(h) * SIDE + slz);

        /// <summary>Bir taşıt (konum, yön, yarı boy, yarı en, hız) bisikletliye değdi mi; değdiyse ve hareketliyse düşürür. Taşıt hiç itilmez.</summary>
        public bool RunOver(float cx, float cz, float ch, float halfL, float halfW, float v)
        {
            if (Down || Mathf.Abs(v) < 1) return false; var p = BikeAt; float s = Mathf.Sin(ch), k = Mathf.Cos(ch), dx = p.x - cx, dz = p.y - cz, u = dx * s + dz * k, w = dx * k - dz * s;
            if (Mathf.Abs(u) > halfL + .35f || Mathf.Abs(w) > halfW + .3f) return false;
            float f = Mathf.Clamp(v * .6f, -8, 8), o = (w < 0 ? -1 : 1) * (1.2f + Mathf.Abs(f) * .25f); fvx = s * f + k * o; fvz = k * f - s * o;
            var d = new Vector3(fvx, 0, -fvz); side = Vector3.Dot(g.transform.right, d) < 0 ? -1 : 1; flung = g.transform.InverseTransformDirection(d.normalized) * Mathf.Min(1.5f, .5f + Mathf.Abs(v) * .07f); fallT = 0; sp = 0; wait = 0; ghost = 0; return true;
        }

        void FallStep(float dt)
        {
            fallT += dt; float e = Mathf.Exp(-dt * 3.2f); var a = BikeAt; float nx = a.x + fvx * dt, nz = a.y + fvz * dt; fvx *= e; fvz *= e;
            if (fallT < 2) { foreach (var c in ChunkManager.I.NearCols(nx, nz)) c.PushOut(ref nx, ref nz, .6f); slx += nx - a.x; slz += nz - a.y; }   // duvara, direğe girmez
            float S01(float t0, float len) => Mathf.SmoothStep(0, 1, Mathf.Clamp01((fallT - t0) / len));
            float fl = S01(0, .45f) * (1 - S01(LIE, .6f)), tip = S01(0, .35f) * (1 - S01(SIT + .1f, .8f)), ride = S01(UP, .6f), arc = fallT < .5f ? Mathf.Sin(fallT / .5f * Mathf.PI) * .45f * flung.magnitude : 0;
            body.localRotation = Quaternion.Euler(0, 0, -side * 84 * tip); body.localPosition = new Vector3(0, .1f * tip, 0);
            rider.Toward(1 - Mathf.Exp(-dt * 9), fallT < LIE ? 0 : fallT < SIT ? 1 : fallT < UP ? 2 : 3, Time.time, x);
            // kök, kalçanın olması gereken yerden geriye hesaplanır: poz değişince ayak yerden kopmaz
            var hip = rider.Hip; var stand = Vector3.right * side * .55f; float y = Mathf.Lerp(hip.y, .17f, S01(0, .45f) * (1 - S01(SIT, .7f))) + arc; var at = Vector3.Lerp(Vector3.Lerp(Vector3.zero, flung, S01(0, .5f)), stand, S01(SIT, .9f)); at = Vector3.Lerp(at, new Vector3(0, 0, hip.z), ride); at.y = y;
            var q = Quaternion.Euler(86 * fl, 0, 0); rider.g.transform.localPosition = at - q * hip; rider.g.transform.localRotation = q;
            if (fallT < END) return;
            fallT = -1; ox += slx; oz += slz; slx = slz = 0; body.localRotation = Quaternion.identity; body.localPosition = Vector3.zero; rider.g.transform.localPosition = Vector3.zero; rider.g.transform.localRotation = Quaternion.identity;   // kayma payı ox/oz'dan yumuşakça söner
        }
    }
}
