using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Canvas 2D benzeri küçük çizici (GL + IMGUI). sehir.html'deki harita kodu (drawView, drawBlip) canvas API'siyle
    /// yazıldığından birebir taşınabilsin diye: save/restore, translate/rotate, beginPath/moveTo/lineTo/arc/quadraticCurveTo,
    /// fill (kulak kırpma ile içbükey çokgenler) ve stroke (kalın çizgi, yuvarlak uç/birleşim).
    /// Koordinatlar ekran pikseli, sol üst köşe (0,0), y aşağı — canvas gibi. Ekrana (OnGUI Repaint) ya da Target ile dokuya çizer; yazılar Collect listesine toplanır.
    /// </summary>
    public class Painter
    {
        struct Mx { public float a, b, c, d, e, f; }   // x' = a x + c y + e,  y' = b x + d y + f
        static Material mat;
        Mx m = new Mx { a = 1, d = 1 };
        readonly Stack<Mx> stack = new Stack<Mx>();
        readonly List<Vector2> pts = new List<Vector2>();
        readonly List<int> subs = new List<int>();
        readonly List<bool> closed = new List<bool>();

        public Color Fill = Color.white, Stroke = Color.black;
        public float LineWidth = 1;
        public bool Round = true;   // lineCap/lineJoin: round ya da butt/miter yerine düz

        public static Color Hex(string s) => Ct.Hex(s);
        public static Color Rgba(float r, float g, float b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);

        // ---------- dönüşüm ----------
        public void Save() => stack.Push(m);
        public void Restore() { if (stack.Count > 0) m = stack.Pop(); }
        public void Reset() { m = new Mx { a = 1, d = 1 }; stack.Clear(); }
        public void Translate(float x, float y) { m.e += m.a * x + m.c * y; m.f += m.b * x + m.d * y; }
        public void Rotate(float r)
        {
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            var n = m;
            n.a = m.a * cs + m.c * sn; n.b = m.b * cs + m.d * sn;
            n.c = -m.a * sn + m.c * cs; n.d = -m.b * sn + m.d * cs;
            m = n;
        }
        public Vector2 T(float x, float y) => new Vector2(m.a * x + m.c * y + m.e, m.b * x + m.d * y + m.f);
        float Scale => Mathf.Sqrt(Mathf.Abs(m.a * m.d - m.b * m.c));

        // ---------- yol ----------
        public void BeginPath() { pts.Clear(); subs.Clear(); closed.Clear(); }
        public void MoveTo(float x, float y) { subs.Add(pts.Count); closed.Add(false); pts.Add(T(x, y)); cur = new Vector2(x, y); }
        public void LineTo(float x, float y) { if (subs.Count == 0) MoveTo(x, y); else { pts.Add(T(x, y)); cur = new Vector2(x, y); } }
        public void ClosePath() { if (closed.Count > 0) closed[closed.Count - 1] = true; }
        Vector2 cur;   // son nokta (yerel), eğriler için
        public void Arc(float cx, float cy, float r, float a0, float a1, bool ccw = false)
        {
            const float TAU = Mathf.PI * 2;
            if (!ccw) { if (a1 - a0 >= TAU) a1 = a0 + TAU; else while (a1 < a0) a1 += TAU; }
            else { if (a0 - a1 >= TAU) a1 = a0 - TAU; else while (a1 > a0) a1 -= TAU; }
            float span = Mathf.Abs(a1 - a0);
            int n = Mathf.Clamp(Mathf.CeilToInt(span * r * Scale / 2.5f), 6, 96);
            for (int k = 0; k <= n; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / n);
                LineTo(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
        }
        public void QuadTo(float qx, float qy, float x, float y)
        {
            var p0 = cur;
            for (int k = 1; k <= 10; k++)
            {
                float t = k / 10f, u = 1 - t;
                LineTo(u * u * p0.x + 2 * u * t * qx + t * t * x, u * u * p0.y + 2 * u * t * qy + t * t * y);
            }
        }

        // ---------- çizim ----------
        static void Pass()
        {
            if (!mat)
            {
                // Hidden/Internal-Colored'ın eşi (alfa karışımı, çift yüz, derinlik yok); Resources'ta olduğu için build'e kesin girer
                mat = new Material(Shader.Find("AsfaltSehir/GLColored")) { hideFlags = HideFlags.HideAndDontSave };
            }
            mat.SetPass(0);
        }
        /// <summary>Dokuya çizerken hedef boyutu (null: ekran).</summary>
        public static Vector2? Target;
        static bool batching;
        /// <summary>Tek GL.Begin içinde topla (arada IMGUI yazısı çizilmeyecekse; ör. dokuya çizerken).</summary>
        public static void BeginBatch() { Open(); batching = true; }
        public static void EndBatch() { if (!batching) return; batching = false; GL.End(); GL.PopMatrix(); }
        static void Open()
        {
            var t = Target ?? new Vector2(Screen.width, Screen.height);
            Pass(); GL.PushMatrix(); GL.LoadPixelMatrix(0, t.x, t.y, 0);
            GL.Begin(GL.TRIANGLES);
        }
        static void BeginTris(Color c) { if (!batching) Open(); GL.Color(c); }
        static void EndTris() { if (batching) return; GL.End(); GL.PopMatrix(); }
        static void V(Vector2 p) => GL.Vertex3(p.x, p.y, 0);

        public void FillPath()
        {
            if (pts.Count < 3) return;
            BeginTris(Fill);
            for (int s = 0; s < subs.Count; s++)
            {
                int a = subs[s], b = s + 1 < subs.Count ? subs[s + 1] : pts.Count;
                if (b - a >= 3) Triangulate(a, b);
            }
            EndTris();
        }

        readonly List<int> idx = new List<int>();
        void Triangulate(int a, int b)
        {
            idx.Clear();
            if (Convex(a, b)) { for (int k = a + 1; k + 1 < b; k++) { V(pts[a]); V(pts[k]); V(pts[k + 1]); } return; }
            float area = 0;
            for (int i = a; i < b; i++) { var p = pts[i]; var q = pts[i + 1 < b ? i + 1 : a]; area += p.x * q.y - q.x * p.y; }
            if (area >= 0) for (int i = a; i < b; i++) idx.Add(i); else for (int i = b - 1; i >= a; i--) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 4000)
            {
                bool cut = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int i0 = idx[(k + idx.Count - 1) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                    Vector2 p0 = pts[i0], p1 = pts[i1], p2 = pts[i2];
                    float cr = (p1.x - p0.x) * (p2.y - p0.y) - (p1.y - p0.y) * (p2.x - p0.x);
                    if (cr <= 1e-6f) continue;   // içbükey köşe
                    bool inside = false;
                    for (int q = 0; q < idx.Count && !inside; q++)
                    {
                        int iq = idx[q]; if (iq == i0 || iq == i1 || iq == i2) continue;
                        if (InTri(pts[iq], p0, p1, p2)) inside = true;
                    }
                    if (inside) continue;
                    V(p0); V(p1); V(p2); idx.RemoveAt(k); cut = true; break;
                }
                if (!cut) break;
            }
            for (int k = 1; k + 1 < idx.Count; k++) { V(pts[idx[0]]); V(pts[idx[k]]); V(pts[idx[k + 1]]); }
        }
        bool Convex(int a, int b)
        {
            int sign = 0;
            for (int i = a; i < b; i++)
            {
                Vector2 p0 = pts[i], p1 = pts[i + 1 < b ? i + 1 : a], p2 = pts[i + 2 < b ? i + 2 : a + (i + 2 - b)];
                float cr = (p1.x - p0.x) * (p2.y - p0.y) - (p1.y - p0.y) * (p2.x - p0.x);
                if (Mathf.Abs(cr) < 1e-5f) continue;
                int sg = cr > 0 ? 1 : -1; if (sign == 0) sign = sg; else if (sg != sign) return false;
            }
            return true;
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        public void StrokePath()
        {
            float hw = LineWidth * Scale / 2;
            if (hw <= 0 || pts.Count < 2) return;
            BeginTris(Stroke);
            for (int s = 0; s < subs.Count; s++)
            {
                int a = subs[s], b = s + 1 < subs.Count ? subs[s + 1] : pts.Count;
                for (int i = a; i < b - 1; i++) Seg(pts[i], pts[i + 1], hw);
                if (closed[s] && b - a > 2) Seg(pts[b - 1], pts[a], hw);
                if (Round && hw > .9f)
                    for (int i = a; i < b; i++)
                    {   // yuvarlak uç/birleşim: yalnızca uçlarda ve belirgin dönüşlerde (çember gibi düzgün yollarda gerek yok)
                        bool end = !closed[s] && (i == a || i == b - 1);
                        if (!end)
                        {
                            var p0 = pts[i == a ? b - 1 : i - 1]; var p1 = pts[i]; var p2 = pts[i == b - 1 ? a : i + 1];
                            var u = p1 - p0; var v = p2 - p1; float lu = u.magnitude, lv = v.magnitude;
                            if (lu > 1e-4f && lv > 1e-4f && Vector2.Dot(u, v) / (lu * lv) > .96f)
                            {   // hafif dönüş: iki yandaki kamayı pah üçgenleriyle kapat (disk yerine, ucuz)
                                var nu = new Vector2(-u.y, u.x) / lu * hw; var nv = new Vector2(-v.y, v.x) / lv * hw;
                                V(p1); V(p1 + nu); V(p1 + nv); V(p1); V(p1 - nu); V(p1 - nv);
                                continue;
                            }
                        }
                        Disc(pts[i], hw);
                    }
            }
            EndTris();
        }
        static void Seg(Vector2 p, Vector2 q, float hw)
        {
            var d = q - p; float l = d.magnitude; if (l < 1e-4f) return;
            var n = new Vector2(-d.y, d.x) / l * hw;
            V(p + n); V(q + n); V(q - n); V(p + n); V(q - n); V(p - n);
        }
        static void Disc(Vector2 c, float r)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(r * 1.2f), 8, 40);
            for (int k = 0; k < n; k++)
            {
                float a0 = k * Mathf.PI * 2 / n, a1 = (k + 1) * Mathf.PI * 2 / n;
                V(c); V(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r); V(c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r);
            }
        }

        public void FillRect(float x, float y, float w, float h)
        {
            BeginPath(); MoveTo(x, y); LineTo(x + w, y); LineTo(x + w, y + h); LineTo(x, y + h); ClosePath(); FillPath();
        }

        /// <summary>Kesik çizgi (setLineDash).</summary>
        public void DashLine(float x0, float y0, float x1, float y1, float on, float off)
        {
            float l = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); if (l < 1) return;
            float dx = (x1 - x0) / l, dy = (y1 - y0) / l; bool r = Round; Round = false;
            for (float t = 0; t < l; t += on + off)
            {
                float e = Mathf.Min(l, t + on);
                BeginPath(); MoveTo(x0 + dx * t, y0 + dy * t); LineTo(x0 + dx * e, y0 + dy * e); StrokePath();
            }
            Round = r;
        }

        // ---------- yazı (toplanır; MapUI uGUI metni olarak gösterir) ----------
        /// <summary>Toplanan bir yazı: (x, y) hedef pikselinde; center değilse x sol kenar; dikeyde ortalı; angle derece (saat yönü).</summary>
        public struct Label { public string t; public float x, y, angle; public int size; public FontStyle fs; public Color col; public bool center; public Color? outline; }
        /// <summary>Yazılar buraya toplanır (dokuya çizerken GL ile yazı yok). null iken yazı atlanır.</summary>
        public static List<Label> Collect;
        /// <summary>Sonraki yazıların dönüşü (derece, saat yönü; JS ctx.rotate).</summary>
        public static float Angle;

        /// <summary>Konturlu yazı (strokeText + fillText). (x, y) dönüşüm uygulanmış noktada; dikey hizalama ortada.</summary>
        public void Text(string t, float x, float y, int size, FontStyle fs, Color col, bool center, Color? outline = null)
        {
            var p = T(x, y); TextAbs(t, p.x, p.y, size, fs, col, center, outline);
        }
        public static void TextAbs(string t, float x, float y, int size, FontStyle fs, Color col, bool center, Color? outline = null)
        {
            Collect?.Add(new Label { t = t, x = x, y = y, size = size, fs = fs, col = col, center = center, outline = outline, angle = Angle });
        }
        static TextGenerator tg;
        /// <summary>Yazı boyutu (px), uGUI Text ile aynı yazı tipi.</summary>
        public static Vector2 Measure(string t, int size, FontStyle fs)
        {
            tg ??= new TextGenerator();
            var st = new TextGenerationSettings { font = UiKit.Font, fontSize = size, fontStyle = fs, scaleFactor = 1, richText = false, horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = Vector2.zero, pivot = Vector2.zero, textAnchor = TextAnchor.UpperLeft, color = Color.white, lineSpacing = 1, generateOutOfBounds = true, updateBounds = false };
            return new Vector2(tg.GetPreferredWidth(t, st), tg.GetPreferredHeight(t, st));
        }
    }
}
