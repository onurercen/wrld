// Düz çapraz caddeleri gerçek Londra sokaklarının kıvrımlarıyla büker (Unity'ye özel; sehir.html'e dokunmaz).
// Biçimler OpenStreetMap'ten (© OpenStreetMap katkıcıları, ODbL): oyundaki adla aynı ana cadde kendi gerçek eğrisini, uydurma
// adlı ara sokaklar gerçek Londra sokaklarından alınmış parçaları kullanır (Tools/london_shapes.json).
//
// Kullanım (bake_city.js'ten SONRA; giriş her zaman düz caddeli dosya olmalı):
//   node Tools/curve_avenues.js shapes <overpass.json> Tools/london_shapes.json      (yalnız biçimler yenilenecekse)
//   node Tools/curve_avenues.js bend <CityData düz.json> <engeller.json> <CityData çıkış.json>
// engeller.json: -asfaltShot <klasör> kivrimveri (düz caddeli şehirde çalıştırılmalı).
// Uçlar ve başka caddenin bağlandığı düğümler yerinde kalır. Eğri simge yapı, istasyon, park, dükkan, ray, göbek, su, durak ya da
// yaya meydanına düzünden fazla yaklaşırsa küçültülür ya da öbür yana bükülür; hiçbiri olmazsa cadde düz kalır.
const fs = require('fs'), path = require('path');
const B = 64, RW = 7, SW = 3, HWR = 42, STEP = 12;
const hyp = Math.hypot, clamp = (v, a, b) => Math.max(a, Math.min(b, v)), rd = f => JSON.parse(fs.readFileSync(f, 'utf8'));

// ---------- biçimler ----------
// Her ad için yolların uçları birleştirilip en uzun zincir bulunur; zincirden kirişe göre yanal sapma eğrileri çıkarılır.
function shapes(src, dst) {
  const by = {}; for (const e of rd(src).elements) if (e.geometry) (by[e.tags.name] ||= []).push(e);
  const out = {};
  for (const name in by) {
    const kx = 111320 * Math.cos(51.5 * Math.PI / 180), pt = g => [g.lon * kx, -g.lat * 111320];   // z güneye artar
    const nodes = new Map(), pos = new Map();
    const link = (a, b, l) => { (nodes.get(a) || nodes.set(a, []).get(a)).push([b, l]); };
    for (const e of by[name]) for (let k = 0; k < e.nodes.length; k++) {
      pos.set(e.nodes[k], pt(e.geometry[k])); if (!k) continue;
      const a = e.nodes[k - 1], b = e.nodes[k], p = pos.get(a), q = pos.get(b), l = hyp(p[0] - q[0], p[1] - q[1]); link(a, b, l); link(b, a, l);
    }
    const far = (s, to) => { // s'den to düğümüne en kısa yol
      const d = new Map([[s, 0]]), pr = new Map(), done = new Set(), q = [[0, s]];
      while (q.length) { let m = 0; for (let i = 1; i < q.length; i++) if (q[i][0] < q[m][0]) m = i; const [c, u] = q.splice(m, 1)[0]; if (done.has(u)) continue; done.add(u);
        for (const [v, l] of nodes.get(u)) if (!d.has(v) || c + l < d.get(v)) { d.set(v, c + l); pr.set(v, u); q.push([c + l, v]); } }
      const e = to, r = [e]; while (pr.has(r[r.length - 1])) r.push(pr.get(r[r.length - 1])); return { e, L: d.get(e), r };
    };
    let best = null; const left = new Set(nodes.keys());
    while (left.size) { const s = left.values().next().value, seen = [s]; left.delete(s); for (let h = 0; h < seen.length; h++) for (const [v] of nodes.get(seen[h])) if (left.delete(v)) seen.push(v);
      // uçlar kuş uçuşu en uzak iki düğüm (bölünmüş yolda en uzun yol gidiş-dönüş olurdu)
      const fr = o => seen.reduce((m, n) => { const p = pos.get(n), q = pos.get(o), d = hyp(p[0] - q[0], p[1] - q[1]); return d > m[1] ? [n, d] : m; }, [o, 0])[0], u = fr(s), b = far(u, fr(u)); if (!best || b.L > best.L) best = b; }
    if (best && best.L > 150) out[name] = { len: Math.round(best.L), pts: resample(best.r.map(n => pos.get(n)), 10).flatMap(p => [+(p[0] - pos.get(best.r[0])[0]).toFixed(1), +(p[1] - pos.get(best.r[0])[1]).toFixed(1)]) };
  }
  fs.writeFileSync(dst, JSON.stringify({ source: '© OpenStreetMap contributors, ODbL (openstreetmap.org/copyright)', streets: out }));
  for (const n in out) { const d = profile(out[n].pts, 0, 1, 40); console.log(n, out[n].len + ' m', 'sapma %' + (100 * Math.max(...d.map(Math.abs))).toFixed(1)); }
}
function lens(p) { const s = [0]; for (let k = 1; k < p.length; k++) s.push(s[k - 1] + hyp(p[k][0] - p[k - 1][0], p[k][1] - p[k - 1][1])); return s; }
function at(p, s, t) { let k = 1; while (k < p.length - 1 && s[k] < t) k++; const u = clamp((t - s[k - 1]) / (s[k] - s[k - 1] || 1), 0, 1); return [p[k - 1][0] + (p[k][0] - p[k - 1][0]) * u, p[k - 1][1] + (p[k][1] - p[k - 1][1]) * u]; }
function resample(p, step) { const s = lens(p), L = s[s.length - 1], n = Math.max(2, Math.round(L / step)); return Array.from({ length: n + 1 }, (_, k) => at(p, s, L * k / n)); }
/** Sokağın [a,b] (0..1) kısmının kirişe göre yanal sapması / kiriş boyu, n+1 örnek. */
function profile(flat, a, b, n) {
  const p = []; for (let k = 0; k < flat.length; k += 2) p.push([flat[k], flat[k + 1]]);
  const s = lens(p), L = s[s.length - 1], q = Array.from({ length: n + 1 }, (_, k) => at(p, s, L * (a + (b - a) * k / n)));
  const c = hyp(q[n][0] - q[0][0], q[n][1] - q[0][1]) || 1, ux = (q[n][0] - q[0][0]) / c, uz = (q[n][1] - q[0][1]) / c;
  let d = q.map(v => (-(v[0] - q[0][0]) * uz + (v[1] - q[0][1]) * ux) / c);
  for (let it = 0; it < 3; it++) d = d.map((v, k) => k && k < n ? (d[k - 1] + 2 * v + d[k + 1]) / 4 : v);   // OSM köşelerini yumuşat
  return d;
}

// ---------- bükme ----------
function bend(src, obsF, dst) {
  const city = rd(src), O = rd(obsF), SH = rd(path.join(__dirname, 'london_shapes.json')).streets, LMD = path.join(__dirname, '../Assets/Resources/Landmarks/');
  const info = rd(LMD + 'LandmarkInfo.json'), metro = rd(LMD + 'MetroData.json');
  const blk = new Map(O.blocks.map(b => [b[0] + ',' + b[1], b])), clH = new Map(O.closedH.map(b => [b[0] + ',' + b[1], b[2]])), clV = new Map(O.closedV.map(b => [b[0] + ',' + b[1], b[2]]));
  if (city.ave.filter(a => !a.curvy).length < 200) throw new Error('giriş zaten bükülmüş: düz caddeli CityData gerekli (bake_city.js çıktısı)');
  // engel noktaları 32 m'lik ızgarada: çarpışma kutuları, girişler, viyadük ayakları, duraklar → (x0,z0,x1,z1, pay)
  const hash = new Map(), G = 32, put = (x0, z0, x1, z1, m) => { const r = [x0, z0, x1, z1, m]; for (let i = Math.floor((x0 - 20) / G); i <= Math.floor((x1 + 20) / G); i++) for (let j = Math.floor((z0 - 20) / G); j <= Math.floor((z1 + 20) / G); j++) { const k = i + ',' + j; (hash.get(k) || hash.set(k, []).get(k)).push(r); } };
  for (const c of info.cols) c.r > 0 ? put(c.cx - c.r, c.cz - c.r, c.cx + c.r, c.cz + c.r, 1) : put(c.x0, c.z0, c.x1, c.z1, 1);
  for (const a of metro.acc) put(a.kx - 2, a.kz - 2, a.kx + 2, a.kz + 2, 3), put(a.ex - 2, a.ez - 2, a.ex + 2, a.ez + 2, 3);
  for (let k = 0; k < metro.piers.length; k += 3) put(metro.piers[k] - 1, metro.piers[k + 1] - 1, metro.piers[k] + 1, metro.piers[k + 1] + 1, 1);
  for (const c of metro.cuts) for (let k = 0; k < c.r.length; k += 4) put(Math.min(c.r[k], c.r[k + 2]), Math.min(c.r[k + 1], c.r[k + 3]), Math.max(c.r[k], c.r[k + 2]), Math.max(c.r[k + 1], c.r[k + 3]), 1);   // istasyon binaları
  for (const s of O.stops) put(s[0] - 3, s[1] - 3, s[0] + 3, s[1] + 3, 1);
  const RB = [[1, 13], [-7, 2], [-7, -4], [-3, 4], [4, -9]].map(r => [r[0] * B, r[1] * B]);
  const RXB = [[192, -640, 1], [192, -832, 1], [640, 1024, 1], [448, 1344, 0], [320, 1600, 1], [320, 1728, 1]];
  const river = riverPts(), DOCK = [[790, 530, 1082, 560], [790, 724, 1082, 756]];
  const rails = city.lines.filter(l => l.ground).map(l => { const p = []; for (let k = 0; k < l.pts.length; k += 2) p.push([l.pts[k], l.pts[k + 1]]); return p; });
  const segD = (x, z, a, b) => { const ex = b[0] - a[0], ez = b[1] - a[1], t = clamp(((x - a[0]) * ex + (z - a[1]) * ez) / (ex * ex + ez * ez || 1), 0, 1); return hyp(x - a[0] - ex * t, z - a[1] - ez * t); };
  const polyD = (x, z, p) => { let d = 1e9; for (let k = 1; k < p.length; k++) d = Math.min(d, segD(x, z, p[k - 1], p[k])); return d; };
  const boxD = (x, z, r) => hyp(Math.max(r[0] - x, 0, x - r[2]), Math.max(r[1] - z, 0, z - r[3]));
  const free = (i, j) => { const b = blk.get(i + ',' + j); return b && (b[2] === 'Ave' || b[2] === 'Normal') && !b[3] && !b[4] && !b[5] && !b[6]; };
  /** Yol merkezinin (x,z) engele göre açığı: <0 ise ihlal miktarı (m). */
  function clear(x, z) {
    let c = 1e9; const t = (d, need) => { c = Math.min(c, d - need); };
    for (const r of hash.get(Math.floor(x / G) + ',' + Math.floor(z / G)) || []) t(boxD(x, z, r), RW + r[4]);
    for (const r of RB) t(hyp(x - r[0], z - r[1]), 19 + RW + 4);
    for (const r of RXB) t(boxD(x, z, r[2] ? [r[0] - 48, r[1] - 8, r[0] + 48, r[1] + 8] : [r[0] - 8, r[1] - 48, r[0] + 8, r[1] + 48]), RW + 2);
    t(polyD(x, z, river), HWR + RW + SW + 3); for (const d of DOCK) t(boxD(x, z, d), RW + SW + 3);
    for (const p of rails) t(polyD(x, z, p), RW + 9);
    const ci = Math.floor(x / B), cj = Math.floor(z / B);
    for (let i = ci - 1; i <= ci + 1; i++) for (let j = cj - 1; j <= cj + 1; j++) {
      // 19,5 m: oyunun cadde bloğu eşiği (RW+SW+9). Bu yakınlıkta yeni blok "cadde bloğu" olur, uygunsuzsa yaklaşılmaz
      if (!free(i, j)) t(boxD(x, z, [i * B + RW, j * B + RW, (i + 1) * B - RW, (j + 1) * B - RW]), 19.5);
      if (clH.get(i + ',' + j) === 1) t(boxD(x, z, [i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW]), RW + 1);
      if (clV.get(i + ',' + j) === 1) t(boxD(x, z, [i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW]), RW + 1);
    }
    return c;
  }
  const A = city.ave.map(a => { const p = []; for (let k = 0; k < a.pts.length; k += 2) p.push([a.pts[k], a.pts[k + 1]]); return { ...a, p, old: p }; });
  const ends = A.flatMap((a, k) => [[k, a.p[0]], [k, a.p[a.p.length - 1]]]);
  const names = Object.keys(SH), rng = (() => { let s = 20261226; return () => (s = (s * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff; })();
  const stat = { bent: 0, straight: [], amp: 0, max: 0, own: 0 }, grid = c => Math.abs(c - Math.round(c / B) * B);
  // uzun caddeler önce; ara sokaklar onlara göre yer arar
  for (const k of A.map((_, k) => k).filter(k => !A[k].curvy).sort((a, b) => lens(A[b].p).at(-1) - lens(A[a].p).at(-1))) {
    const a = A[k], s = lens(a.old), L = s.at(-1), own = SH[a.name];
    // sabit düğümler: uçlar + üstünden geçtiği, başka caddenin bağlandığı düğümler
    const pins = [0, L]; for (const [q, e] of ends) if (q !== k) { let bt = 0, bd = 1e9; for (let t = 0; t <= L; t += 2) { const p = at(a.old, s, t), d = hyp(p[0] - e[0], p[1] - e[1]); if (d < bd) { bd = d; bt = t; } } if (bd < 3 && bt > 20 && bt < L - 20) pins.push(bt); }
    // tek açık kollu düğümden geçen cadde o sokağın tek bağlantısı: orada kalır (yoksa çıkmaz sokak doğar)
    for (let t = 24; t < L - 20; t += 2) { const p = at(a.old, s, t), I = Math.round(p[0] / B), J = Math.round(p[1] / B); if (hyp(p[0] - I * B, p[1] - J * B) > 3) continue;
      const arms = !clH.has(I + ',' + J) + !clH.has((I - 1) + ',' + J) + !clV.has(I + ',' + J) + !clV.has(I + ',' + (J - 1)); if (arms === 1) pins.push(t); }
    pins.sort((x, y) => x - y); const P = pins.filter((v, i) => !i || v - pins[i - 1] > 20);
    const N = Math.max(4, Math.round(L / 4)), base = Array.from({ length: N + 1 }, (_, i) => at(a.old, s, L * i / N));
    const nrm = (p, i) => { const u = p[Math.max(0, i - 1)], v = p[Math.min(N, i + 1)], l = hyp(v[0] - u[0], v[1] - u[1]) || 1; return [-(v[1] - u[1]) / l, (v[0] - u[0]) / l]; };
    // katı engel: kutu asfalta girmesin; düz cadde zaten değiyorsa daha da yaklaşılmasın
    const boxOld = new Map(), solid = p => { for (const r of hash.get(Math.floor(p[0] / G) + ',' + Math.floor(p[1] / G)) || []) { const d = boxD(p[0], p[1], r); if (d >= RW) continue;
      if (!boxOld.has(r)) boxOld.set(r, Math.min(...base.map(q => boxD(q[0], q[1], r)))); if (d < Math.min(RW, boxOld.get(r)) - .05) return true; } return false; };
    const oldBad = base.map(p => Math.min(0, clear(p[0], p[1]))), others = A.filter((_, q) => q !== k);
    const crowd = p => { let n = 0; for (const v of p) for (const o of others) { let near = false; for (let q = 1; q < o.p.length && !near; q++) near = segD(v[0], v[1], o.p[q - 1], o.p[q]) < 2 * RW + 6; if (near) { n++; break; } } return n * L / N; };
    // açık ızgara yoluyla neredeyse paralel üst üste binen boy (yan yana iki asfalt)
    const para = p => { let n = 0; for (let i = 1; i <= N; i++) { const dx = Math.abs(p[i][0] - p[i - 1][0]), dz = Math.abs(p[i][1] - p[i - 1][1]), l = hyp(dx, dz) || 1, x = p[i][0], z = p[i][1];
      if (dx / l > .95 && grid(z) < 2 * RW + 2 && !clH.has(Math.floor(x / B) + ',' + Math.round(z / B))) n++; else if (dz / l > .95 && grid(x) < 2 * RW + 2 && !clV.has(Math.round(x / B) + ',' + Math.floor(z / B))) n++; } return n * L / N; };
    const crowd0 = crowd(base), para0 = para(base);
    // aday biçimler: kendi gerçek eğrisi; ara sokakta Londra'dan parçalar
    const cand = []; const cut = (n, f0, f1) => cand.push(P.slice(1).map((e, i) => profile(SH[n].pts, f0 + (f1 - f0) * P[i] / L, f0 + (f1 - f0) * e / L, 24)));
    // kendi eğrisi: gerçekteki yön oyundakine uyacak uçtan başlar, böylece kıvrım doğru yana düşer
    if (own) { const o = own.pts, vx = o.at(-2) - o[0], vz = o.at(-1) - o[1]; if (vx * (a.old.at(-1)[0] - a.old[0][0]) + vz * (a.old.at(-1)[1] - a.old[0][1]) >= 0) cut(a.name, 0, 1); else cut(a.name, 1, 0); }
    for (let t = 0; t < (own ? 6 : 14); t++) { const n = names[Math.floor(rng() * names.length)], w = clamp(L * 1.6 / SH[n].len, .12, 1), f = rng() * (1 - w); cut(n, f, f + w); }
    let best = null;
    cand.forEach((pr, ci) => { for (const sg of [1, -1]) for (const g of [1, .8, .62, .46, .32]) {
      const d = new Array(N + 1).fill(0);
      for (let i = 0; i + 1 < P.length; i++) { const l = P[i + 1] - P[i], m = Math.max(...pr[i].map(Math.abs)); if (m < .004) continue;
        // hedef sapma: gerçek oran, oyunda okunacak kadar (kirişin %7–13'ü), en çok 30 m
        const amp = Math.min(30, clamp(m, .07, .13) * l) * g;
        for (let q = 0; q <= N; q++) { const u = (L * q / N - P[i]) / l; if (u <= 0 || u >= 1) continue; const f = u * 24, h = Math.min(23, Math.floor(f)); d[q] = sg * amp / m * (pr[i][h] + (pr[i][h + 1] - pr[i][h]) * (f - h)); } }
      let p = base.map((v, i) => { const n = nrm(base, i); return [v[0] + n[0] * d[i], v[1] + n[1] * d[i]]; });
      const pinI = P.map(t => Math.round(t / L * N)), keep = pinI.map(i => base[i]);
      for (let it = 0; it < 14; it++) { p = p.map((v, i) => i && i < N ? [(p[i - 1][0] + 2 * v[0] + p[i + 1][0]) / 4, (p[i - 1][1] + 2 * v[1] + p[i + 1][1]) / 4] : v);
        pinI.forEach((c, i) => { const ex = keep[i][0] - p[c][0], ez = keep[i][1] - p[c][1]; for (let q = Math.max(1, c - 5); q <= Math.min(N - 1, c + 5); q++) { const w = .5 + .5 * Math.cos(Math.PI * (q - c) / 6); p[q] = [p[q][0] + ex * w, p[q][1] + ez * w]; } }); }
      // en küçük dönüş yarıçapı 24 m (otobüs/araba şeridi iç kenarda kırılmasın)
      let ok = true, dev = 0; for (let i = 3; i <= N - 3 && ok; i += 1) { const u = p[i - 3], v = p[i], w = p[i + 3], t1 = Math.atan2(v[1] - u[1], v[0] - u[0]), t2 = Math.atan2(w[1] - v[1], w[0] - v[0]); if (Math.abs(Math.atan2(Math.sin(t2 - t1), Math.cos(t2 - t1))) / hyp(w[0] - v[0], w[1] - v[1]) > 1 / 24) ok = false; }
      if (!ok) continue;
      for (let i = 0; i <= N; i++) dev += polyD(p[i][0], p[i][1], a.old) / (N + 1);
      const score = dev * (own && ci === 0 && sg > 0 ? 1.8 : 1); if (best && score <= best.score) continue;
      if (para(p) > para0 + 8 || crowd(p) > crowd0 + 8) continue;
      for (let i = 0; i <= N && ok; i++) if (solid(p[i]) || clear(p[i][0], p[i][1]) < Math.min(oldBad[i], oldBad[Math.max(0, i - 2)], oldBad[Math.min(N, i + 2)]) - .3) ok = false;
      if (ok && dev > .8) best = { score, p, dev, own: own && ci === 0 && sg > 0, max: Math.max(...p.map(v => polyD(v[0], v[1], a.old))) };
    } });
    if (!best) { stat.straight.push(a.name); continue; }
    a.p = resample(best.p, STEP).map(v => [+v[0].toFixed(2), +v[1].toFixed(2)]); a.p[0] = a.old[0]; a.p[a.p.length - 1] = a.old.at(-1); a.curvy = true;
    stat.bent++; stat.amp += best.max; stat.max = Math.max(stat.max, best.max); if (best.own) stat.own++;
  }
  // caddeler olduğu sırada kalır (indeksler ve adlar değişmez)
  city.ave = A.map(a => ({ name: a.name, minor: a.minor, curvy: a.curvy, pts: a.p.flat() }));
  fs.writeFileSync(dst, JSON.stringify(city));
  console.log(`bükülen ${stat.bent}/${A.filter(a => !rd(src).ave.find(b => b.name === a.name).curvy).length}, kendi gerçek eğrisiyle ${stat.own}, ortalama en çok sapma ${(stat.amp / stat.bent).toFixed(1)} m, en büyük ${stat.max.toFixed(1)} m, parça ${A.reduce((n, a) => n + a.p.length - 1, 0)}`);
  console.log('düz kalan:', stat.straight.length, stat.straight.join(', '));
}
/** Thames ekseni: CityLayout.cs'teki RCP denetim noktaları (Catmull-Rom). */
function riverPts() {
  const m = fs.readFileSync(path.join(__dirname, '../Assets/Scripts/Core/CityLayout.cs'), 'utf8').match(/RCP = \{([^}]*)\}/)[1].split(',').map(Number), c = []; for (let k = 0; k < m.length; k += 2) c.push([m[k], m[k + 1]]);
  const r = []; for (let k = 0; k < c.length - 1; k++) { const p = [c[Math.max(0, k - 1)], c[k], c[k + 1], c[Math.min(c.length - 1, k + 2)]];
    for (let q = 0; q < 10; q++) { const t = q / 10; r.push([0, 1].map(e => .5 * (2 * p[1][e] + (p[2][e] - p[0][e]) * t + (2 * p[0][e] - 5 * p[1][e] + 4 * p[2][e] - p[3][e]) * t * t + (3 * p[1][e] - p[0][e] - 3 * p[2][e] + p[3][e]) * t * t * t))); } }
  r.push(c.at(-1)); return r;
}
const [, , cmd, ...arg] = process.argv;
if (cmd === 'shapes') shapes(...arg); else if (cmd === 'bend') bend(...arg); else console.log('kullanım: shapes | bend (dosyanın başına bak)');
