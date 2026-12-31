using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir.EditorTools
{
    /// <summary>
    /// Thames tekne yarışı testi ("tekne"): iskele, altı açık köprüler, baştan sona bir yarış. Girdi gerçek oyuncu yolundan geçer (GameInput.ForceMove);
    /// her karede kameranın tabliye, ayak ya da su içinde kalıp kalmadığı ve tekneyi tabliyenin örtüp örtmediği sayılır.
    /// </summary>
    public static partial class AutoShot
    {
        static void Boat_()
        {
            void Cap(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png"));
            var k = Thames.Kiosk; var pier = Thames.At(Thames.PierS, -30);
            Do(() => { Teleport(k.x, k.y, 2.6f, .25f, 9); Log($"kulübe ({k.x:F1},{k.y:F1}) kuru {!City.Water(k.x, k.y)} istem: {Pl.Interaction().text}"); }, 3);
            Shot("tekne00_kulube");
            Do(() => { var c = Thames.At(Thames.PierS - 14, -14); var t = Thames.At(Thames.PierS, -38); FreeCam(c.x, 2.5f, c.y, t.x, -1, t.y); }, 1); Shot("tekne01_iskele");
            Do(() => { var c = Thames.At(Thames.PierS + 9, -27); var t = Thames.At(Thames.PierS + 4, -33); FreeCam(c.x, -.6f, c.y, t.x, -2, t.y); }, 1); Shot("tekne02_tekne");
            for (int n = 0; n < Thames.OPEN.Length; n++)
            {
                var b = Thames.OPEN[n]; int q = n; float m = (b.a + b.b) / 2;
                Do(() => { var c = b.P(-34, m - 8); var t = b.P(0, m + 4); Teleport(c.x, c.y, 0, .3f, 8); FreeCam(c.x, -1.2f, c.y, t.x, -1, t.y); }, 1.5f); Shot($"tekne1{q}_{b.name.Replace(" ", "")}");
            }
            Do(() => { Teleport(505, 520, 0, .3f, 8); FreeCam(470, 6, 548, 512, 2, 575); }, 1.5f); Shot("tekne17_kule_temeli");
            Do(() => { Teleport(-192, 456, 0, .4f, 9); Rig.enabled = true; Pl.hero.Place(Pl.x, Pl.y, Pl.z, 0); }, 1.5f); Shot("tekne18_westminster_ust");

            // yarış
            float cash = 0; int frame = -1, frames = 0, inDeck = 0, hid = 0, low = 0, inCol = 0, shots = 0, tw = 0; float maxV = 0; System.Collections.Generic.List<Vector2> L = null; float[] at = { 30, 75, 330, 640, 905, 1130, 1330, 1500, 1575 };
            Do(() => { Clock.tod = .15f; Teleport(k.x, k.y, 0, .3f, 9); var it = Pl.Interaction(); cash = Save.m; tw = Save.tw; it.fn?.Invoke(); Log($"kayıt: durum {Pl.ms}, ücret {cash - Save.m}, istem {Pl.Interaction().text}"); L = Course.Line(2, 3.5f); }, 1.2f);
            Shot("tekne20_baslangic");
            Until("yarış bitti", () =>
            {
                if (Pl.ms != "boat") return true; if (Time.frameCount == frame) return false; frame = Time.frameCount; frames++;
                var me = BoatRace.Me; var p = new Vector2(me.x, me.z); int bi = 0; float bd = 1e9f; for (int i = 0; i < L.Count; i++) { float d = (L[i] - p).sqrMagnitude; if (d < bd) { bd = d; bi = i; } }
                var to = L[Mathf.Min(L.Count - 1, bi + Mathf.RoundToInt((7 + me.Speed * .55f) / 3))] - p; float e = Mathf.Atan2(to.x, to.y) - me.h; e = Mathf.Atan2(Mathf.Sin(e), Mathf.Cos(e));
                GameInput.ForceMove = new Vector2(Mathf.Clamp(-e * 2.6f, -1, 1), 1); GameInput.ForceSprint = BoatRace.nitro > .4f || BoatRace.boosting; maxV = Mathf.Max(maxV, me.Speed);
                var c = Camera.main.transform.position; float cx = c.x, cy = c.y, cz = -c.z; if (cy < City.WY + .3f) low++;
                if (cy > Thames.UNDER - .1f && cy < 1.3f && Thames.OpenAt(cx, cz)) inDeck++;
                foreach (var q in Thames.Cols) if (cy < q.h && q.Contains(cx, cz, 0)) { inCol++; break; }
                bool h = false; for (float t = .02f; t < 1; t += .02f) { float x = Mathf.Lerp(me.x, cx, t), z = Mathf.Lerp(me.z, cz, t), y = Mathf.Lerp(City.WY + .8f, cy, t); if (y > Thames.UNDER && y < 1.2f && Thames.OpenAt(x, z)) { h = true; break; } }
                if (h) hid++;
                if (shots < at.Length && me.s - Course.StartS > at[shots]) Cap($"tekne3{shots++}_yaris");
                return false;
            }, 130);
            Do(() => { GameInput.ForceMove = null; GameInput.ForceSprint = false; Log($"yarış: {BoatRace.place}. sıra, süre {BoatRace.total:F1}, kaçan kapı {BoatRace.missed}, en hızlı {maxV * 3.6f:F0} km/h, para {Save.m - cash}, rekor {Save.tb:F1}, birincilik {Save.tw - tw}");
                Log($"kamera: {frames} kare, tabliye içinde {inDeck}, ayak içinde {inCol}, su altında {low}, tekneyi köprü örttü {hid}"); }, .5f);
            Shot("tekne40_sonuc");
            Until("perde kapandı", () => !Hud.OverlayOn, 10);
            Do(() => Log($"dönüş: durum {Pl.ms}, ({Pl.x:F1},{Pl.z:F1}), istem {Pl.Interaction().text}"), 1); Shot("tekne41_donus");

            // gündüz yakından: köpük, kaptan, rakipler (oyuncu nitrosuz, geriden)
            Do(() => { Clock.tod = .2f; Save.m = 100; Pl.Interaction().fn?.Invoke(); GameInput.ForceMove = new Vector2(0, 1); }, 7.2f); Shot("tekne43_kopuk", .1f);
            Do(() => { var b = BoatRace.Me; float s = Mathf.Sin(b.h), c = Mathf.Cos(b.h); FreeCam(b.x + s * 14 + c * 4, 0, b.z + c * 14 - s * 4, b.x + s * 5, -1.8f, b.z + c * 5); }, .12f); Shot("tekne44_yandan", .05f);
            Do(() => { Rig.enabled = true; GameInput.ForceMove = null; BoatRace.Leave(Pl); }, 1);

            // yarıda bırakma ve harita
            Do(() => { Save.m = 100; Pl.Interaction().fn?.Invoke(); GameInput.ForceMove = new Vector2(0, 0); }, 8);
            Do(() => Object.FindAnyObjectByType<CityMap>().OpenMap(), 1); Shot("tekne42_harita"); Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap(), .5f);
            Do(() => { var it = Pl.Interaction(); Log("dururken istem: " + it.text); it.fn?.Invoke(); GameInput.ForceMove = null; Log($"bırakınca: durum {Pl.ms}, yarış {BoatRace.On}, kahraman {Pl.hero.g.activeSelf}"); }, 1);
            Do(() => { Save.m = 5; Pl.Interaction().fn?.Invoke(); Log($"parasız kayıt: durum {Pl.ms} (none olmalı)"); });
            // gece
            Do(() => { Clock.tod = .7f; Save.m = 100; Pl.Interaction().fn?.Invoke(); }, 5); Do(() => GameInput.ForceMove = new Vector2(.1f, 1), 2.5f); Shot("tekne50_gece", .1f);
            Do(() => { GameInput.ForceMove = null; BoatRace.Leave(Pl); });
        }
    }
}
