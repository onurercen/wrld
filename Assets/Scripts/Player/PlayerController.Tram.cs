using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Tramlink'e binme (Unity'ye özel; Vehicles/Tramlink.cs): peronda kapısı açık tramvay varken E (₺3, otobüs bileti),
    /// yolculukta kamera tramvayı dışarıdan izler (teleferik gibi), durakta E ile in. Durum: tram.
    /// </summary>
    public partial class PlayerController
    {
        /// <summary>Binilen tramvay ya da null.</summary>
        public Tramlink.Unit tram;

        Act? TramInteraction()
        {
            var T = Tramlink.I; if (T == null || !T.Ready) return null;
            if (ms == "tram")
            {
                if (tram == null) return null;
                bool open = tram.dw > 0 && tram.door > .6f; var here = T.StopOf(tram, false); var nx = T.StopOf(tram, true);
                if (open) return new Act { text = $"E  in · {here.name}", fn = AlightTram };
                return new Act { text = $"E  vatman ol, tramvayı sür · {nx.dest} yönü · Sonraki durak: {nx.name}", fn = () => Shift.StartTram(this, tram) };
            }
            if (ms != "none" || inCar || sit != null) return null;
            var st = T.StopAt(x, z); if (st == null) return null;
            var u = T.BoardableAt(st);
            if (u != null) return new Act { text = $"E  tramvaya bin · {T.StopOf(u, false).dest} yönü · {Fmt(BUSFARE)} · F vatman ol", fn = () => BoardTram(u) };
            return new Act { text = $"Tramvay durağı · {st.name} · {st.dest} yönü · {T.Eta(st)}" };
        }

        void BoardTram(Tramlink.Unit u)
        {
            if (!Save.Spend(BUSFARE)) return;
            ms = "tram"; tram = u; vy = 0; ground = true; sit = null;
            hero.g.SetActive(false);
            if (rig) { rig.pitch = .28f; rig.yaw = u.Mid.h + Mathf.PI + .6f; }
            var T = Tramlink.I;
            Hud.Toast($"Tramlink · {T.StopOf(u, false).dest} yönü · Sonraki durak: {T.stops[(u.cur + 1) % T.stops.Count].name}");
        }

        void AlightTram()
        {
            var u = tram; var st = Tramlink.I.StopOf(u, false);
            // orta gövdenin kapısından kaldırıma (peron yanı = şeridin sağı)
            var m = new Vector2(u.Mid.x, u.Mid.z) + st.side * (RW + 1.4f - LANE);
            ms = "none"; tram = null; x = m.x; z = m.y; y = GY(x, z); vy = 0; ground = true; face = Mathf.Atan2(st.side.x, st.side.y);
            hero.g.SetActive(true); hero.Animate(0, 0); hero.Place(x, y, z, face);
            if (rig) { rig.yaw = face + Mathf.PI / 2; rig.pitch = .25f; }   // peron boyunca yandan: oyuncu ve tramvay birlikte görünsün
            Hud.Toast("Tramlink · " + st.name);
        }

        /// <summary>Yolculukta oyuncu (görünmez) orta gövdeyle gider; kamera onu izler.</summary>
        void UpdateTramRide()
        {
            if (tram == null) { ms = "none"; hero.g.SetActive(true); return; }
            x = tram.Mid.x; z = tram.Mid.z; y = 1.6f; vy = 0;
        }
    }
}
