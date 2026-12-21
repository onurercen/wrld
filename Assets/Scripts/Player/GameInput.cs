using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Klavye/fare + dokunmatik girdisi (JS: keys{}, joy, tJump/tHold/tNos, inputs(), look()). Proje eski Input Manager'ı kullanıyor.
    /// Dokunmatik durum TouchControls'ta.
    /// </summary>
    public static class GameInput
    {
        /// <summary>Otomatik testler için zorla girdi (null = gerçek klavye).</summary>
        public static Vector2? ForceMove; public static bool ForceSprint, ForceJump;

        /// <summary>JS'deki [ix, iy, l]: ix sağ/sol, iy ileri/geri (normalize).</summary>
        public static Vector2 Move(out float len)
        {
            if (ForceMove.HasValue) { len = ForceMove.Value.magnitude; return ForceMove.Value; }
            float ix = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            float iy = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            ix += TouchControls.Joy.x; iy += TouchControls.Joy.y;   // JS: +joy.x, +joy.y
            len = Mathf.Sqrt(ix * ix + iy * iy);
            if (len > 1) { ix /= len; iy /= len; }
            return new Vector2(ix, iy);
        }
        /// <summary>Koşu / nitro. Dokunmatikte arabada Nitro düğmesi (tNos), yayayken tam itilmiş joystick (isTouch &amp;&amp; il &gt; .95).</summary>
        public static bool Sprint => ForceSprint || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
            || TouchControls.Nos || (TouchControls.Active && TouchControls.OnFoot && TouchControls.Joy.magnitude > .95f);
        /// <summary>Zıpla / el freni (dokunmatik: Zıpla düğmesi basılıyken; kısa dokunuş da bir kez zıplatır).</summary>
        public static bool Jump => ForceJump || Input.GetKey(KeyCode.Space) || TouchControls.JumpHeld || TouchControls.JumpPulse;
        public static bool ForceHorn;
        public static bool Horn => ForceHorn || Input.GetKey(KeyCode.H);

        /// <summary>Fare hareketi, piksel cinsinden yaklaşık (JS movementX/Y). y aşağı pozitif.</summary>
        public static Vector2 LookDelta()
        {
            if (TouchControls.Active) return TouchControls.Look;
            if (Cursor.lockState != CursorLockMode.Locked) return Vector2.zero;
            return new Vector2(Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * 10f;
        }
        /// <summary>Tekerlek: aşağı çevirince pozitif (JS deltaY yönü, bir çentik ≈ 1).</summary>
        public static float Wheel => -Input.mouseScrollDelta.y;
    }
}
