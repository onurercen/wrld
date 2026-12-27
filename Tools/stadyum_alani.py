# Gerçek ölçülü futbol stadları için yol verisini hazırlar (Unity'ye özel; sehir.html'e dokunmaz).
# Alanlar Assets/Scripts/Core/CityLayout.cs içindeki SITES listesinden okunur. CityData.json üstünde:
#  1) alandan geçen caddeler kesilir: dışarıda kalan uzun parça alanın çevre kavşağına bağlanır, kısa parça ve küçük sokak kalkar;
#  2) alanı çevreleyen sokaklar açılır (kaldırılan sokak listesinden çıkar);
#  3) bu yüzden tek kollu kalan kavşaklara komşu bir kapalı parça geri açılır.
# Kullanım (curve_avenues.js'ten SONRA, proje kökünde): python Tools/stadyum_alani.py     — ikinci çalıştırma dosyayı değiştirmez.
import json, math, re, sys
sys.stdout.reconfigure(encoding='utf-8')
B, F = 64, 'Assets/Resources/CityData.json'
raw = open(F, encoding='utf-8').read(); D = json.loads(raw)
cl = open('Assets/Scripts/Core/CityLayout.cs', encoding='utf-8').read(); rn = open('Assets/Scripts/Core/RoadNet.cs', encoding='utf-8').read()
S = [(k, int(i), int(j), int(w), int(h)) for k, i, j, w, h in re.findall(r'new Site\("(\w+)",\s*(-?\d+),\s*(-?\d+),\s*(\d+),\s*(\d+)', cl)]
assert len(S) == 12, len(S)
PAD = 2   # çevre sokağının ekseninden bu kadar içerisi "alan içi"
inside = lambda p, s, m=PAD: s[1] * B + m < p[0] < (s[1] + s[3]) * B - m and s[2] * B + m < p[1] < (s[2] + s[4]) * B - m
hyp = lambda a, b: math.hypot(a[0] - b[0], a[1] - b[1])
length = lambda P: sum(hyp(a, b) for a, b in zip(P, P[1:]))
def hits(a, b, s):
    n = max(1, int(hyp(a, b) / 2)); return any(inside((a[0] + (b[0] - a[0]) * q / n, a[1] + (b[1] - a[1]) * q / n), s) for q in range(n + 1))
def anyhit(P): return next((s for s in S if any(hits(a, b, s) for a, b in zip(P, P[1:]))), None)
def rim(s): return [(i, j) for i in range(s[1], s[1] + s[3] + 1) for j in range(s[2], s[2] + s[4] + 1) if i in (s[1], s[1] + s[3]) or j in (s[2], s[2] + s[4])]
def lead(P):   # baştan alana kadar olan parça, en uygun çevre kavşağına bağlanmış
    s = None; k = 0
    while k < len(P) - 1 and not s: s = next((t for t in S if hits(P[k], P[k + 1], t)), None); k += 1
    head = P[:k]; best = None
    for n in rim(s):
        N = (n[0] * B, n[1] * B)
        for q in range(len(head), 0, -1):
            a = head[q - 1]; d = hyp(a, N)
            if not 24 <= d <= 110 or anyhit([a, N]): continue
            if q > 1: u = (a[0] - head[q - 2][0], a[1] - head[q - 2][1])
            else: u = (N[0] - a[0], N[1] - a[1])
            cos = (u[0] * (N[0] - a[0]) + u[1] * (N[1] - a[1])) / (math.hypot(*u) * d or 1)
            cost = (1 - cos) * 200 + sum(hyp(x, y) for x, y in zip(head[q - 1:], head[q:])) * .6 + d * .2
            if cos > .5 and (best is None or cost < best[0]): best = (cost, head[:q] + [N])
    return best[1] if best else None
ave = []
for a in D['ave']:
    P = list(zip(a['pts'][::2], a['pts'][1::2]))
    if not anyhit(P): ave.append(a); continue
    out = []
    for q, rev in ((P, 0), (P[::-1], 1)):
        r = lead(q) if not any(inside(q[0], s) for s in S) else None
        if r and length(r) > (260 if a['minor'] else 150): out.append(r[::-1] if rev else r)
    print(f"{a['name']}{' (küçük)' if a['minor'] else ''}: {length(P):.0f} m → " + (' + '.join(f"{length(r):.0f} m ({r[0][0]/B:.1f},{r[0][1]/B:.1f})→({r[-1][0]/B:.1f},{r[-1][1]/B:.1f})" for r in out) or 'kalktı'))
    for r in out:
        n = dict(a); n['pts'] = [round(v, 2) if v % 1 else int(v) for p in r for v in p]; ave.append(n)
D['ave'] = ave
key = lambda s: tuple(int(v) for v in s.split(','))
rem = {'H': {key(k) for k in D['remH']}, 'V': {key(k) for k in D['remV']}}
op = {t: {(int(a), int(b)) for a, b in re.findall(r'\((-?\d+), (-?\d+)\)', re.search(r'OPEN' + t + r' = \{(.*?)\};', rn, re.S).group(1))} for t in 'HV'}
opened = {'H': set(), 'V': set()}
for k, i, j, w, h in S:
    for q in range(i, i + w):
        for r in (j, j + h): opened['H'].add((q, r))
    for q in range(j, j + h):
        for r in (i, i + w): opened['V'].add((r, q))
for t in 'HV': print('açılan çevre sokağı', t, sorted(opened[t] & rem[t] - op[t])); rem[t] -= opened[t]
# çıkmaz onarımı (stad çevresinde 4 blok)
AVP = set(); AVN = {}
for a in ave:
    P = list(zip(a['pts'][::2], a['pts'][1::2]))
    for e in (P[0], P[-1]): n = (round(e[0] / B), round(e[1] / B)); AVN[n] = AVN.get(n, 0) + 1
    for p, q in zip(P, P[1:]):
        m = max(1, int(hyp(p, q)))
        for z in range(m + 1):
            x, y = p[0] + (q[0] - p[0]) * z / m, p[1] + (q[1] - p[1]) * z / m; I, J = round(x / B), round(y / B)
            if math.hypot(x - I * B, y - J * B) < 7: AVP.add((I, J))
siteAt = lambda i, j: next((s[0] for s in S if s[1] <= i < s[1] + s[3] and s[2] <= j < s[2] + s[4]), None)
rail = {t: {key(k) for k in D['rail' + t] + D['railC' + t]} for t in 'HV'}
def inner(t, i, j): a = siteAt(i, j); return a is not None and a == (siteAt(i, j - 1) if t == 'H' else siteAt(i - 1, j))
def isopen(t, i, j):
    if t == 'H' and not (-16 <= j <= 38 and -28 <= i < 24) or t == 'V' and not (-28 <= i <= 24 and -16 <= j < 38): return False
    return not inner(t, i, j) and (i, j) not in rail[t] and ((i, j) not in rem[t] or (i, j) in op[t] or (t == 'H' and j in (-16, 38)) or (t == 'V' and i in (-28, 24)))
arms = lambda I, J: [('H', I, J), ('H', I - 1, J), ('V', I, J), ('V', I, J - 1)]
deg = lambda I, J: sum(isopen(*a) for a in arms(I, J)) + (AVN.get((I, J), 0) or (2 if (I, J) in AVP else 0))
ends = lambda t, i, j: [(i, j), (i + 1, j) if t == 'H' else (i, j + 1)]
lm = {(int(a), int(b)) for a, b in re.findall(r'\{\((-?\d+),(-?\d+)\),"\w+"\}', cl)}
for it in range(3):
    for k, i, j, w, h in S:
        for I in range(max(-28, i - 4), min(24, i + w + 4) + 1):
            for J in range(max(-16, j - 4), min(38, j + h + 4) + 1):
                if deg(I, J) != 1: continue
                C = []
                for a in arms(I, J):
                    if a[1:] in rem[a[0]] and not isopen(*a) and not inner(*a) and a[1:] not in rail[a[0]]:
                        nb = [a[1:], (a[1], a[2] - 1) if a[0] == 'H' else (a[1] - 1, a[2])]
                        if any(b in lm for b in nb): continue
                        o = [n for n in ends(*a) if n != (I, J)][0]; C.append((deg(*o) < 1, a))
                if C: a = min(C)[1]; rem[a[0]].discard(a[1:]); print('çıkmaz', (I, J), 'açıldı', a)
                elif it == 2: print('ÇIKMAZ KALDI', k, (I, J))
for t in 'HV': D['rem' + t] = [k for k in D['rem' + t] if key(k) in rem[t]]
new = json.dumps(D, ensure_ascii=False, separators=(',', ':'))
if json.loads(raw) != D and '--deneme' not in sys.argv: open(F, 'w', encoding='utf-8', newline='').write(new); print('yazıldı')
