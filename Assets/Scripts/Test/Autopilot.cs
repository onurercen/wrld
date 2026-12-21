using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Otomatik testler (Editor/AutoShot) için oyuncuyu yol noktalarından yürütür (yalnız editör testleri): kamerayı hedefe çevirip "ileri" girdisi verir.
    /// Noktalar şehir koordinatında; Func ile salon yerel koordinatından o anda hesaplanabilir.
    /// </summary>
    public class Autopilot : MonoBehaviour
    {
        public readonly Queue<System.Func<Vector2>> pts = new Queue<System.Func<Vector2>>();
        public float reach = .35f;
        public bool Done => pts.Count == 0;
        PlayerController pl; CameraRig rig; string lastMs;

        void Start() { pl = GetComponent<PlayerController>(); rig = FindAnyObjectByType<CameraRig>(); }

        void Update()
        {
            // durum değişince (salona girdi, perona çıktı...) kalan noktalar geçersiz: dur
            if (lastMs != null && pl.ms != lastMs && pts.Count > 0) { pts.Clear(); GameInput.ForceMove = null; }
            lastMs = pl.ms;
            if (pts.Count == 0) { if (GameInput.ForceMove.HasValue && enabled) GameInput.ForceMove = null; return; }
            var t = pts.Peek()(); float dx = t.x - pl.x, dz = t.y - pl.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < reach) { pts.Dequeue(); if (pts.Count == 0) GameInput.ForceMove = null; return; }
            // ileri = (-sin yaw, -cos yaw)
            rig.yaw = Mathf.Atan2(-dx, -dz); GameInput.ForceMove = new Vector2(0, 1);
        }
    }
}
