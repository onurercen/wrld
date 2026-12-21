using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Teleferik (Unity'ye özel; World/CableCar.cs): terminalde E ile kalkış peronundaki kabine bin, kabin varış peronuna
    /// gelince otomatik in. Durum: cable (kabinde oturuyor; konumu CableCar.Ride taşır).
    /// </summary>
    public partial class PlayerController
    {
        /// <summary>Binilen kabin (CableCar içindeki sıra) ya da −1.</summary>
        public int cab = -1;

        Act? CableInteraction()
        {
            var C = CableCar.I; if (C == null || !C.enabled) return null;
            if (ms == "cable")
            {
                if (cab < 0) return null;
                string to = CableCar.NAMES[1 - C.RideFrom];
                return new Act { text = $"Teleferik · {to} ~{C.Eta(cab)} sn · yükseklik {C.Height(cab):F0} m" };
            }
            if (ms != "none" || inCar || sit != null) return null;
            int t = CableCar.TerminalAt(x, z); if (t < 0) return null;
            string dest = CableCar.NAMES[1 - t]; int k = C.Boardable(t);
            if (k >= 0) return new Act { text = $"E  teleferiğe bin · {dest} · {Fmt(CableCar.FARE)}", fn = () => BoardCable(k, t) };
            return new Act { text = $"Teleferik · {dest} yönü · sonraki kabin ~{C.NextIn(t)} sn" };
        }

        void BoardCable(int k, int t)
        {
            if (!Save.Spend(CableCar.FARE)) return;
            ms = "cable"; cab = k; vy = 0; ground = true; CableCar.I.Board(k, t);
            // kamera kalkış peronunun dış yanından, hafif arkadan (arkası terminalin duvarı)
            if (rig) { rig.pitch = .22f; float sd = t == 0 ? 1 : -1; rig.yaw = Mathf.Atan2(CableCar.N.x * sd, CableCar.N.y * sd) + sd * .5f; }
            Hud.Toast($"Teleferik · {CableCar.NAMES[1 - t]} · yolculuk ~{CableCar.I.Eta(k)} sn");
        }

        /// <summary>Varış peronunda in (CableCar.Ride çağırır).</summary>
        public void AlightCable(float px, float pz, float f, string at)
        {
            ms = "none"; cab = -1; x = px; z = pz; y = GY(x, z); vy = 0; ground = true; face = f;
            hero.Animate(0, 0); hero.Place(x, y, z, face);
            if (rig) { rig.yaw = face + Mathf.PI; rig.pitch = .3f; }
            Hud.Toast("Teleferik · " + at);
        }
    }
}
