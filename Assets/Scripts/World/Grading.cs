using System;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Sinema renk düzeni: CityPost'un son geçişinde, film eğrisinden sonra (ayrı tam ekran geçişi yoktur). Dört görünüş (gündüz, gün batımı, gece, iç mekân)
    /// güneşin yüksekliğine göre karışır; ıslak hava rengi biraz soğutur ve söndürür. On = false: eski görüntünün aynısı.
    /// Malzemelere ve ışıklara dokunmaz; ayarlar oynarken Kamera → Atmosphere → Grading altında değiştirilebilir.
    /// </summary>
    [Serializable]
    public class Grading
    {
        public static bool On = true;

        [Serializable]
        public struct Look
        {
            [Tooltip("Siyah yerinde kalırken karanlıktaki ayrıntının açılması")] [Range(0, .3f)] public float toe;
            [Tooltip("Orta tonlarda yumuşak S eğrisi")] [Range(0, 1)] public float contrast;
            [Tooltip("Beyaza yaklaşan tonların sıkıştırılması")] [Range(0, 1)] public float shoulder;
            [Tooltip("Canlılık: soluk renklere çok, doygun renklere az etki eder")] [Range(-1, 1)] public float vibrance;
            [Tooltip("Gölgelerin mavi–sarı ekseni (artı: soğuk)")] [Range(-.3f, .3f)] public float coolShadow;
            [Tooltip("Parlak yerlerin sarı–mavi ekseni (artı: sıcak)")] [Range(-.3f, .3f)] public float warmLight;
            public static Look Lerp(Look a, Look b, float t) => new Look { toe = Mathf.Lerp(a.toe, b.toe, t), contrast = Mathf.Lerp(a.contrast, b.contrast, t), shoulder = Mathf.Lerp(a.shoulder, b.shoulder, t), vibrance = Mathf.Lerp(a.vibrance, b.vibrance, t), coolShadow = Mathf.Lerp(a.coolShadow, b.coolShadow, t), warmLight = Mathf.Lerp(a.warmLight, b.warmLight, t) };
        }
        public Look day = new Look { toe = .08f, contrast = .3f, shoulder = .3f, vibrance = .1f, coolShadow = .05f, warmLight = .03f };
        public Look sunset = new Look { toe = .1f, contrast = .22f, shoulder = .4f, vibrance = .04f, coolShadow = .07f, warmLight = .03f };
        public Look night = new Look { toe = .08f, contrast = .12f, shoulder = .35f, vibrance = .05f, coolShadow = .045f, warmLight = .02f };
        public Look indoor = new Look { toe = .06f, contrast = .15f, shoulder = .3f, vibrance = .05f, coolShadow = .02f, warmLight = .01f };

        static readonly int A = Shader.PropertyToID("_GrA"), P = Shader.PropertyToID("_GrB");
        Look cur; bool ready;

        /// <summary>Her kare (Atmosphere). sunY güneş yönünün yüksekliği; wet 0–1 ıslaklık; jump: saat atladı, geçiş beklenmez.</summary>
        public void Push(Material post, float sunY, float wet, bool inside, bool jump)
        {
            if (!On) { post.SetVector(A, Vector4.zero); post.SetVector(P, Vector4.zero); ready = false; return; }
            Look t = indoor;
            if (!inside)
            {
                t = Look.Lerp(Look.Lerp(night, sunset, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.16f, .02f, sunY))), day, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .4f, sunY)));
                t.vibrance -= .08f * wet; t.coolShadow += .02f * wet; t.warmLight *= 1 - .4f * wet;
            }
            cur = !ready || jump ? t : Look.Lerp(cur, t, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 2)); ready = true;
            post.SetVector(A, new Vector4(cur.toe, cur.contrast, cur.shoulder, 1)); post.SetVector(P, new Vector4(cur.vibrance, cur.coolShadow, cur.warmLight, 0));
        }
    }
}
