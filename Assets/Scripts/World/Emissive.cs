using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Işık kaynaklarının parlaklık çarpanları: tek ayar yeri. Renkler eskisi gibi malzemede ve köşededir; burada yalnız doğrusal HDR şiddeti çarpılır.
    /// 1 = eski parlaklık. Pozlanmış değer 1'i (Bloom eşiği) geçen yüzey hale verir. Malzeme: CityLit._EmGain (DayNight.Register türüne göre);
    /// köşe renginden ışıyanlar ve pencereler: _EmK (CityLight.cginc) = çarpan − 1, yani hiç yazılmazsa eski görünüş.
    /// </summary>
    public static class Emissive
    {
        // gece çarpanları
        public static float Lamp = 5, Head = 2.2f, Tail = 1.8f, Clock = 1.4f, Carriage = 1.3f, Neon = 2;
        public static float Signal = 2.2f, SignalDay = 1.5f;   // trafik ışığı, Belisha küresi: gündüz de yanar
        public static float Board = 2, Letter = 2, Window = 1.4f, Shop = 1.5f;   // ışıklı levha/afiş, tabela yazısı, pencere, vitrin

        static readonly int GAIN = Shader.PropertyToID("_EmGain"), EMK = Shader.PropertyToID("_EmK"), EML = Shader.PropertyToID("_EmL");

        /// <summary>DayNight türünün (nlamp, nhead…) çarpanını malzemeye yazar.</summary>
        public static void Apply(Material m, string kind)
        {
            float g = kind switch { "nlamp" => Lamp, "nhead" => Head, "ntail" => Tail, "nclock" => Clock, "ntband" => Carriage, "nbus" => Carriage, "nneon" => Neon, _ => 1 };
            m.SetFloat(GAIN, Bloom.On ? Mathf.Lerp(1, g, DayNight.Night) : 1);
        }

        /// <summary>Her kare (DayNight). street false: yer altı / iç mekân, eski parlaklık.</summary>
        public static void Push(bool street)
        {
            if (!Bloom.On || !street) { Shader.SetGlobalVector(EMK, Vector4.zero); Shader.SetGlobalFloat(EML, 0); return; }
            float n = DayNight.Night; Shader.SetGlobalVector(EMK, new Vector4(Mathf.Lerp(SignalDay, Signal, n) - 1, (Board - 1) * n, (Window - 1) * n, (Shop - 1) * n)); Shader.SetGlobalFloat(EML, (Letter - 1) * n);
        }
    }
}
