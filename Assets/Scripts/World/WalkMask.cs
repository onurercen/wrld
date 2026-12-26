using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: kavisli cadde ve kıyı bloklarında kaldırım maskesi. Bu bloklarda kaldırım "cadde ve sudan uzak" koşuluyla
    /// satır satır örneklenir (Geo.SlabPred); ızgara yolu ile kavisli cadde arasında dar kamalar ve kavşağın içinde küçük adacıklar
    /// kalıyordu. Blok karesi CELL'lik hücrelere bölünür, koşul hücre merkezlerinde bir kez hesaplanır ve morfolojik açma yapılır:
    /// R yarıçaplı bir dairenin sığmadığı (genişliği 2R'den dar) yerler ve MINA'dan küçük bağlı parçalar maskeden çıkar.
    /// Açık yola bakan kenarlarda karenin dışı yol sayılır (blok kenarı bordürdür), yani dik köşeler hafifçe pahlanır; asıl kenarlar koşulun kendisinden gelir.
    /// </summary>
    public sealed class WalkMask
    {
        public const float CELL = .5f, R = 1f, MINA = 12;
        readonly float x0, z0; readonly int n; readonly bool[] keep, inside; readonly bool[] road;
        public int Islands { get; private set; }      // atılan küçük parça sayısı
        public float Trimmed { get; private set; }    // açmayla atılan alan (m², adacıklar hariç)
        /// <summary>Atılan bölgeler (merkez, m²): yalnız test senaryosu için (AutoShot "kavis").</summary>
        public readonly List<(Vector2 c, float a)> Spots = new List<(Vector2, float)>();

        /// <param name="road">karenin kenarları yol mu (güney, kuzey, batı, doğu); kapalı/döşeli sokağa bakan kenar yol sayılmaz,
        /// yoksa o kenardaki ince ama komşu döşemeye bitişik şerit silinip arada asfalt kalır. null: hepsi yol.</param>
        public WalkMask(float x0, float z0, float w, System.Func<float, float, bool> pred, bool[] road = null)
        {
            this.road = road ?? new[] { true, true, true, true }; this.x0 = x0; this.z0 = z0; n = Mathf.Max(1, Mathf.CeilToInt(w / CELL)); int N = n * n;
            var ins = new bool[N];
            for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) ins[b * n + a] = pred(x0 + (a + .5f) * CELL, z0 + (b + .5f) * CELL);
            inside = ins;
            // 1) içerideki her hücrenin dışarıya (yol/su/kare dışı) uzaklığı; 2) iç çekirdek = uzaklık ≥ R
            var dOut = Dist(i => !ins[i], true);
            // 3) çekirdeğe uzaklık ≤ R olan iç hücreler kalır (açma = aşındır + genişlet)
            var dCore = Dist(i => ins[i] && dOut[i] >= R, false);
            keep = new bool[N]; int trimmed = 0;
            for (int i = 0; i < N; i++) { keep[i] = ins[i] && dCore[i] <= R + CELL * .75f; if (ins[i] && !keep[i]) trimmed++; }
            Trimmed = trimmed * CELL * CELL;
            // 4) küçük bağlı parçalar
            var seen = new bool[N]; var q = new List<int>(); int minCells = Mathf.CeilToInt(MINA / (CELL * CELL));
            for (int s = 0; s < N; s++)
            {
                if (!keep[s] || seen[s]) continue;
                q.Clear(); q.Add(s); seen[s] = true;
                for (int h = 0; h < q.Count; h++)
                {
                    int c = q[h], a = c % n, b = c / n;
                    void Go(int aa, int bb) { if (aa < 0 || bb < 0 || aa >= n || bb >= n) return; int k = bb * n + aa; if (keep[k] && !seen[k]) { seen[k] = true; q.Add(k); } }
                    Go(a + 1, b); Go(a - 1, b); Go(a, b + 1); Go(a, b - 1);
                }
                if (q.Count < minCells) { foreach (int c in q) keep[c] = false; Islands++; }
            }
            // 5) atılan bölgelerin kümeleri (ins && !keep)
            var seen2 = new bool[N];
            for (int s = 0; s < N; s++)
            {
                if (!ins[s] || keep[s] || seen2[s]) continue;
                q.Clear(); q.Add(s); seen2[s] = true; Vector2 sum = Vector2.zero;
                for (int h = 0; h < q.Count; h++)
                {
                    int c = q[h], a = c % n, b = c / n; sum += new Vector2(x0 + (a + .5f) * CELL, z0 + (b + .5f) * CELL);
                    void Go(int aa, int bb) { if (aa < 0 || bb < 0 || aa >= n || bb >= n) return; int k = bb * n + aa; if (ins[k] && !keep[k] && !seen2[k]) { seen2[k] = true; q.Add(k); } }
                    Go(a + 1, b); Go(a - 1, b); Go(a, b + 1); Go(a, b - 1);
                }
                Spots.Add((sum / q.Count, q.Count * CELL * CELL));
            }
        }

        /// <summary>Kaynak hücrelere yaklaşık Öklid uzaklığı (iki geçişli 3-4 pah dönüşümü, metre). edgeSrc: karenin dışı da kaynak.</summary>
        float[] Dist(System.Func<int, bool> src, bool edgeSrc)
        {
            const float INF = 1e6f, D1 = CELL, D2 = CELL * 1.41421f;
            var d = new float[n * n];
            for (int i = 0; i < d.Length; i++) d[i] = src(i) ? 0 : INF;
            float Get(int a, int b) => (uint)a < (uint)n && (uint)b < (uint)n ? d[b * n + a] : edgeSrc && Road(a, b) ? -CELL / 2 : INF;
            for (int b = 0; b < n; b++) for (int a = 0; a < n; a++)
                {
                    int i = b * n + a; if (d[i] == 0) continue;
                    float m = d[i];
                    m = Mathf.Min(m, Get(a - 1, b) + D1); m = Mathf.Min(m, Get(a, b - 1) + D1);
                    m = Mathf.Min(m, Get(a - 1, b - 1) + D2); m = Mathf.Min(m, Get(a + 1, b - 1) + D2);
                    d[i] = m;
                }
            for (int b = n - 1; b >= 0; b--) for (int a = n - 1; a >= 0; a--)
                {
                    int i = b * n + a; if (d[i] == 0) continue;
                    float m = d[i];
                    m = Mathf.Min(m, Get(a + 1, b) + D1); m = Mathf.Min(m, Get(a, b + 1) + D1);
                    m = Mathf.Min(m, Get(a + 1, b + 1) + D2); m = Mathf.Min(m, Get(a - 1, b + 1) + D2);
                    d[i] = m;
                }
            return d;
        }

        bool Road(int a, int b) => (b < 0 && road[0]) || (b >= n && road[1]) || (a < 0 && road[2]) || (a >= n && road[3]);

        /// <summary>(x, z) maskede mi; m > 0 ise çevresindeki dört nokta da (lamba/ağaç için kenar payı).</summary>
        public bool Keep(float x, float z, float m = 0)
        {
            if (!Cell(x, z)) return false;
            return m <= 0 || (Cell(x + m, z) && Cell(x - m, z) && Cell(x, z + m) && Cell(x, z - m));
        }

        /// <summary>Döşeme sınırı için: maskedeki hücre ya da ona komşu, koşul dışı (yol/su) hücre. Asıl kenarı koşul verdiğinden bordür
        /// hücre basamağı değil düzgün eğri olur; atılan kama ve adacıklar yine dışarıda kalır.</summary>
        public bool Edge(float x, float z)
        {
            int a = Mathf.Clamp(Mathf.FloorToInt((x - x0) / CELL), 0, n - 1), b = Mathf.Clamp(Mathf.FloorToInt((z - z0) / CELL), 0, n - 1), i = b * n + a;
            if (keep[i]) return true;
            if (inside[i]) return false;
            for (int v = Mathf.Max(0, b - 1); v <= Mathf.Min(n - 1, b + 1); v++) for (int u = Mathf.Max(0, a - 1); u <= Mathf.Min(n - 1, a + 1); u++) if (keep[v * n + u]) return true;
            return false;
        }

        bool Cell(float x, float z)
        {
            float u = (x - x0) / CELL, v = (z - z0) / CELL;
            if (u < -.1f || v < -.1f || u > n + .1f || v > n + .1f) return false;   // tam kare kenarı (SlabPred uçları) son hücreye düşer
            int a = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 1), b = Mathf.Clamp(Mathf.FloorToInt(v), 0, n - 1);
            return keep[b * n + a];
        }
    }
}
