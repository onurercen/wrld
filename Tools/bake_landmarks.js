// sehir.html'deki sabit dünya geometrisini (Thames rıhtımları/köprüleri ve tüm simge yapılar) gerçek three.js r128
// ile Node'da çalıştırıp Unity için ikili bir dosyaya döker. DOM ve WebGL sahte nesnelerle taklit edilir.
// Kullanım: node Tools/bake_landmarks.js <sehir.html> <çıktı klasörü (Assets/Resources/Landmarks)>
// Çıktı: Landmarks.bytes (geometri), LandmarkInfo.json (çarpışma kutuları, etiketler, köprüler), tex_N.png (dokular), diag_N.png (hat şemaları)
const fs = require('fs'), path = require('path');
const THREE = require('three');
const { createCanvas, GlobalFonts } = require('@napi-rs/canvas');
// TfL tabelaları için Johnston benzeri açık lisanslı yazı tipi (SIL OFL, Tools/fonts/OFL.txt; unity_patches.js 'johnston')
if (!GlobalFonts.registerFromPath(path.join(__dirname, 'fonts', 'HammersmithOne-Regular.ttf'), 'Hammersmith One')) throw new Error('Hammersmith One yüklenemedi');

const html = fs.readFileSync(process.argv[2], 'utf8').split(/\r?\n/);
const outDir = process.argv[3]; fs.mkdirSync(outDir, { recursive: true });
const find = (re, from = 1) => { for (let k = from - 1; k < html.length; k++) if (re.test(html[k])) return k + 1; throw new Error('bulunamadı: ' + re); };
const sStart = find(/^<script>$/, 139) + 1;
const sLM = find(/^\/\* ---------- simge yapılar ---------- \*\//);
const sEnd = find(/^\/\* ---------- insanlar ---------- \*\//);
const sBus = find(/^\/\* ---------- otobüs hatları/), sPeds = find(/^\/\* ---------- yayalar ---------- \*\//);
const sCine = find(/^\/\* ---------- West Norwood Picturehouse içi/), sCars = find(/^\/\* ---------- arabalar ---------- \*\//);

// ---- sahte tarayıcı ----
const deep = () => new Proxy(function () {}, { get: (t, k) => k === Symbol.toPrimitive ? () => 0 : k === 'length' ? 0 : deep(), apply: () => deep(), construct: () => deep(), set: () => true });
// Arial'de olmayan işaretler (↻, ⟷ …) tarayıcıdaki gibi başka yazı tipinden gelsin: her font listesine Segoe UI Symbol eklenir
{ const P = Object.getPrototypeOf(createCanvas(1, 1).getContext('2d')), d = Object.getOwnPropertyDescriptor(P, 'font');
  Object.defineProperty(P, 'font', { get() { return d.get.call(this); }, set(v) { d.set.call(this, /Segoe UI Symbol/.test(v) ? v : v + ', "Segoe UI Symbol"'); }, configurable: true }); }
const mkCanvas = () => { const c = createCanvas(1, 1); c.style = {}; c.addEventListener = () => {}; return c; };
global.window = global; global.THREE = THREE;
global.document = { getElementById: () => deep(), createElement: t => t === 'canvas' ? mkCanvas() : deep(), addEventListener() {}, querySelector: () => deep(), querySelectorAll: () => [], body: deep(), documentElement: deep() };
global.localStorage = { getItem: () => null, setItem() {} };
global.addEventListener = () => {}; global.innerWidth = 1280; global.innerHeight = 720; global.devicePixelRatio = 1;
global.requestAnimationFrame = () => {}; global.performance = global.performance || { now: Date.now };
global.matchMedia = () => ({ matches: false, addEventListener() {} });
global.AudioContext = global.webkitAudioContext = function () { return deep(); };
Object.defineProperty(global, 'navigator', { value: { userAgent: 'node', maxTouchPoints: 0 }, configurable: true });
global.Image = function () { return deep(); };
THREE.WebGLRenderer = function () { return { setPixelRatio() {}, setSize() {}, shadowMap: {}, capabilities: { getMaxAnisotropy: () => 1 }, render() {}, domElement: mkCanvas(), info: deep() }; };
// CanvasTexture'ın image'ı napi canvas; three bunu umursamıyor (yüklenmiyor)

// Math.random sayfada yalnızca doku çiziminde kullanılıyor; sabit tohumla tekrar üretilebilir olsun
{ let s = 12345; Math.random = () => { s = (s + 0x6D2B79F5) | 0; let t = Math.imul(s ^ (s >>> 15), 1 | s); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }

const sMetro = find(/^\/\* ---------- metro: yeraltı/), sCrowd = find(/^\/\* ---------- peronda bekleyen yolcular/);
const pre = html.slice(sStart - 1, sMetro - 1).join('\n'), metro = html.slice(sMetro - 1, sCrowd - 1).join('\n'), post = html.slice(sCrowd - 1, sLM - 1).join('\n');
const lm = html.slice(sLM - 1, sEnd - 1).join('\n'), mid = html.slice(sEnd - 1, sCine - 1).join('\n'), cine = html.slice(sCine - 1, sCars - 1).join('\n'), cars = html.slice(sCars - 1, sBus - 1).join('\n'), bus = html.slice(sBus - 1, sPeds - 1).join('\n');
const MK = k => '\n;globalThis.__mark.' + k + '={n:scene.children.length,cols:metroCols.length};\n';
// simge yapılar + otobüs hatları (durak sundurmaları dahil) dışa aktarılır; aradaki sinema vb. (aşama 6) atlanır
// istasyon girişleri (stationChunk) JS'de blok kurulurken eklenir; burada hepsi bir kez kurulup sabit geometriye katılır
const STC = '\n;const HALLY=-5;const stairY=u=>u>=2.1?.25:HALLY+(Math.max(u,-8)+8)/10.1*(.25-HALLY);' +
  'for(const key of SBK.keys()){const g=new THREE.Group(),cs=[];stationChunk(g,cs,key);scene.add(g);for(const c of cs)metroCols.push(c)}\n';
let src = pre + '\n;globalThis.__mark={};' + '\n;globalThis.__mark.metro={n:scene.children.length,cols:0};\n' + metro + MK('crowd') + post + MK('lm') + lm + MK('mid') + mid + MK('cine') + cine + MK('cars') + cars + MK('bus') + bus + MK('end') + STC + MK('stc') +
  '\n;module.exports={scene,metroCols,LMLAB,BRIDGES,eyeWheel,cwLight,M,BLINES,BSTOPS,buses,label,LINES,STN,ACC,SCUT,SBK,PIERS,trains,DWELL:10,mark:globalThis.__mark,lineDiagramMat,LDYOU,ldx1,hero,scTex,homeCols,cineCols,cineWalls,CSEATS,BARSEATS,BARIN,FILMS,SNACKS,PH,HY,HR,HDO,HDI,HBED,CY,CBX,CFX,CFY,CDI,CDESK,CTX,CTW,CTN};}';
// ---- hat şeması yaması (Unity'ye özel; sehir.html değişmez) ----
// JS'te çizgi hep LDX1 = LDW-70'te bitiyor; -45° yazılan son durak adları (ör. Paddington) panonun sağından taşıyordu.
// ldx1(li): o hattın tüm adları sığacak şekilde çizginin sağ ucu (en çok LDX1). lineDiagramMat ve lineBoard bunu kullanır.
const LDX1_FN = "const __X1={};function ldx1(li){if(__X1[li]!=null)return __X1[li];const ids=lineIds(li),n=ids.length,L=LINES[li];if(n<2)return __X1[li]=LDX1;" +
  "const g=document.createElement('canvas').getContext('2d');g.font='700 21px Arial';const lim=LDW-16-(L.loop?60:0);let x1=LDX1;" +
  "ids.forEach((id,k)=>{if(!k)return;const need=4+(g.measureText(STN[id].name).width+8)*Math.SQRT1_2;x1=Math.min(x1,LDX0+(lim-need-LDX0)*(n-1)/k)});return __X1[li]=Math.round(x1)}\n";
{ const n0 = (src.match(/\bLDX1\b(?!=)/g) || []).length; if (n0 !== 4) throw new Error('LDX1 yaması: 4 kullanım bekleniyordu, ' + n0 + ' bulundu');
  if (!src.includes('function lineDiagramMat(')) throw new Error('LDX1 yaması: lineDiagramMat bulunamadı');
  src = src.replace(/\bLDX1\b(?!=)/g, 'ldx1(li)').replace('function lineDiagramMat(', LDX1_FN + 'function lineDiagramMat('); }
// ---- Unity'ye özel hatlar (Waterloo & City, LNER · East Coast) ve LNER köprüleri: unity_patches.js ----
src = require('./unity_patches')(src, false);
// ---- roundel yaması (Unity'ye özel): sprite roundel'ler Unity'de katı 3B tabela olur; yön (şehir x,z) ve tür (k: 'nr' dolu disk,
// yoksa halka + çubuk) userData'ya yazılır, sprites[].f / .k olarak dışa aktarılır ----
{ const rr = (a, b) => { const n = src.split(a).length - 1; if (n !== 1) throw new Error('roundel yaması: ' + (n ? 'tekil değil' : 'bulunamadı') + ': ' + a.slice(0, 70)); src = src.replace(a, () => b); };
  // istasyon binası önündeki direk: bina cephesi -S'ye bakar
  rr("const ro=new THREE.Sprite(M.roundel),[x,z]=W(pu,pv);ro.scale.set(1.9,1.9,1);ro.position.set(x,4.1,z);grp.add(ro)}",
     "const ro=new THREE.Sprite(M.roundel),[x,z]=W(pu,pv);ro.scale.set(1.9,1.9,1);ro.position.set(x,4.1,z);ro.userData.face=[-S.x,-S.z];grp.add(ro)}");
  // sokak merdiveni ağzı: merdiven D boyunca iner, tabela merdivene yaklaşan yayaya (D) bakar
  rr("ro.position.set(px,4.1,pz);street.add(ro);", "ro.position.set(px,4.1,pz);ro.userData.face=[D.x,D.z];street.add(ro);");
  // Overground / DLR / National Rail perona çıkan merdiven dibi
  rr("ro.scale.set(1.9,1.9,1);ro.position.set(x,4.1,z);grp.add(ro);",
     "ro.scale.set(1.9,1.9,1);ro.position.set(x,4.1,z);ro.userData.face=[D.x,D.z];if(!L.dlr&&L.nr)ro.userData.kind='nr';grp.add(ro);");
  // roundel'in üstündeki hat · durak adı şeritleri (7 × 1,5 m) de katı panel olur, roundel ile aynı yöne bakar
  rr("spr.position.set(px,5.6,pz);street.add(spr);", "spr.position.set(px,5.6,pz);spr.userData.face=[D.x,D.z];spr.userData.kind='panel';street.add(spr);");
  rr("sp.position.set(x,5.6,z);grp.add(sp)", "sp.position.set(x,5.6,z);sp.userData.face=[D.x,D.z];sp.userData.kind='panel';grp.add(sp)");
  // panel yazıları keskin olsun: aynı yerleşim 4 kat çözünürlükte (512×110 → 2048×440); label()'in kenar payı/yazı küçültme adımı da ×4
  const LBL4 = "function label4(text,bg,fg){const w=2048,h=440;return tex(cvs(w,h,g=>{g.fillStyle=bg;g.fillRect(0,0,w,h);g.fillStyle=fg;let sz=216;" +
    "g.font=`800 ${sz}px Rubik,Arial,sans-serif`;while(g.measureText(text).width>w-112&&sz>56){sz-=8;g.font=`800 ${sz}px Rubik,Arial,sans-serif`}" +
    "g.textAlign='center';g.textBaseline='middle';g.fillText(text,w/2,h/2+8)}))}\n";
  rr("function label(text,", LBL4 + "function label(text,");
  rr("label(L.name+' · '+st.name,L.css,'#fff',512,110,54)", "label4(L.name+' · '+st.name,L.css,'#fff')");
  rr("label((L.dlr?'DLR · ':L.nr?'National Rail · ':'Overground · ')+st.name,L.css,'#fff',512,110,54)",
     "label4((L.dlr?'DLR · ':L.nr?'National Rail · ':'Overground · ')+st.name,L.css,'#fff')"); }
const tmp = path.join(require('os').tmpdir(), 'asfalt_lm_' + process.pid + '.js');
fs.writeFileSync(tmp, src);
let R; try { R = require(tmp); } finally { fs.unlinkSync(tmp); }

// ---- dışa aktarma ----
// malzeme kovaları: anahtar = tür|renk|doku|saydamlık. Renk köşe rengine gömülür (malzeme rengi x köşe rengi).
const texIds = new Map(); const texList = [];
const texOf = m => {
  const t = m.map; if (!t || !t.image) return -1;
  if (texIds.has(t)) return texIds.get(t);
  const id = texList.length; texIds.set(t, id); texList.push(t);
  fs.writeFileSync(path.join(outDir, 'tex_' + id + '.png'), t.image.toBuffer('image/png'));
  return id;
};
const buckets = new Map(); // anahtar -> {info, cells: Map(cellKey -> arrays)}
const CELL = 256;
const SKIP = new Set(); // atlanan malzemeler (Unity'nin kendi nehir düzlemi var)
let triCount = 0, skipped = 0;
const v3 = new THREE.Vector3(), n3 = new THREE.Vector3(), nm = new THREE.Matrix3();

function matKey(m) {
  const basic = m.type === 'MeshBasicMaterial';
  const tex = texOf(m);
  const tr = m.transparent ? Math.round((m.opacity ?? 1) * 100) / 100 : 1;
  // ışıma (Unity'ye özel ayrım): gece yanan malzemeler adla ('nwall' cephe, 'nlamp' lamba, 'nclock' saat kadranı, 'ntband' tren
  // pencere bandı — JS'te updateSky emissiveIntensity'yi gece/gündüze göre değiştirir; pişirme anında gündüz olduğundan 0'dı),
  // sürekli yananlar ışıma×yoğunluk rengiyle (onaltılı), yoksa 0
  let em = 0;
  if (!basic && m.emissiveMap) em = 'nwall';
  else if (m === R.M.lamp) em = 'nlamp'; else if (m === R.M.clock) em = 'nclock'; else if (m === R.M.tband) em = 'ntband';
  else if (!basic && m.emissive && m.emissiveIntensity > 0 && m.emissive.getHex() !== 0) em = m.emissive.clone().multiplyScalar(Math.min(m.emissiveIntensity, 1)).getHexString();
  const shiny = (!basic && m.shininess > 30) ? 1 : 0;
  return [basic ? 'U' : 'L', tex, tr, em, shiny, m.side === THREE.DoubleSide ? 2 : m.side === THREE.BackSide ? 1 : 0, (m.polygonOffset ? 1 : 0)].join('|');
}
function bucketFor(key, cellKey) {
  let b = buckets.get(key); if (!b) { b = { key, cells: new Map() }; buckets.set(key, b); }
  let c = b.cells.get(cellKey); if (!c) { c = { p: [], n: [], c: [], uv: [] }; b.cells.set(cellKey, c); }
  return c;
}
function emitMesh(mesh, rootInv, dyn) {
  const mats = Array.isArray(mesh.material) ? mesh.material : [mesh.material];
  if (mats.some(m => !m || m.visible === false)) return;
  if (!mesh.visible) return;
  let g = mesh.geometry; if (!g || !g.attributes.position) return;
  if (g.index) g = g.toNonIndexed();
  mesh.updateWorldMatrix(true, false);
  const mw = dyn ? new THREE.Matrix4().multiplyMatrices(rootInv, mesh.matrixWorld) : mesh.matrixWorld;
  nm.getNormalMatrix(mw);
  const det = mw.determinant();
  const P = g.attributes.position, C = g.attributes.color, U = g.attributes.uv;
  const groups = g.groups.length ? g.groups : [{ start: 0, count: P.count, materialIndex: 0 }];
  for (const gr of groups) {
    const m = mats[gr.materialIndex || 0] || mats[0];
    if (SKIP.has(m)) { skipped += gr.count / 3; continue; }
    const key = matKey(m) + '|' + ((mesh.layers.mask & 1) ? 'S' : 'U');
    const col = m.color || new THREE.Color(1, 1, 1);
    const useVC = m.vertexColors && C;
    const um = m.map ? (m.map.updateMatrix(), m.map.matrix) : null; const uv3 = new THREE.Vector3();
    const flip = det < 0;
    for (let t = gr.start; t + 2 < gr.start + gr.count; t += 3) {
      const idx = flip ? [t, t + 2, t + 1] : [t, t + 1, t + 2];
      const pts = idx.map(i => v3.fromBufferAttribute(P, i).applyMatrix4(mw).clone());
      // yüz normali (düz gölgelendirme; three'de P() malzemeleri flatShading)
      const fn = new THREE.Vector3().subVectors(pts[1], pts[0]).cross(new THREE.Vector3().subVectors(pts[2], pts[0]));
      if (fn.lengthSq() < 1e-12) continue; fn.normalize();
      const cx = (pts[0].x + pts[1].x + pts[2].x) / 3, cz = (pts[0].z + pts[1].z + pts[2].z) / 3;
      const cellKey = dyn ? dyn : Math.floor(cx / CELL) + ',' + Math.floor(cz / CELL);
      const B = bucketFor(key, cellKey);
      for (let q = 0; q < 3; q++) {
        const i = idx[q], p = pts[q];
        B.p.push(p.x, p.y, p.z);
        let nx = fn.x, ny = fn.y, nz = fn.z;
        if (!m.flatShading && g.attributes.normal) { n3.fromBufferAttribute(g.attributes.normal, i).applyMatrix3(nm).normalize(); nx = n3.x; ny = n3.y; nz = n3.z; }
        B.n.push(nx, ny, nz);
        let r = col.r, gg = col.g, bb = col.b;
        if (useVC) { r *= C.getX(i); gg *= C.getY(i); bb *= C.getZ(i); }
        B.c.push(r, gg, bb);
        if (U) { uv3.set(U.getX(i), U.getY(i), 1); if (um) uv3.applyMatrix3(um); B.uv.push(uv3.x, uv3.y); } else B.uv.push(0, 0);
      }
      triCount++;
    }
  }
}

SKIP.add(R.M.riverD); // su yüzeyi: Unity'nin kendi nehir düzlemi var
let screen = null; // sinema perdesi Unity'de canlı çizilir
const Mk = R.mark, busG = new Set(R.buses.map(c => c.g));
const trainG = new Set(R.trains.flatMap(t => t.cars));
const roots = R.scene.children.slice(Mk.metro.n, Mk.crowd.n).filter(o => !trainG.has(o))
  .concat(R.scene.children.slice(Mk.crowd.n, Mk.lm.n), R.scene.children.slice(Mk.mid.n, Mk.cine.n).filter(o => o !== R.hero.g), R.scene.children.slice(Mk.cine.n, Mk.cars.n),
  R.scene.children.slice(Mk.lm.n, Mk.mid.n), R.scene.children.slice(Mk.bus.n, Mk.end.n).filter(o => !busG.has(o)), R.scene.children.slice(Mk.end.n, Mk.stc.n));
const colsAll = R.metroCols.slice(Mk.metro.cols, Mk.crowd.cols).concat(R.metroCols.slice(Mk.lm.cols, Mk.mid.cols), R.metroCols.slice(Mk.bus.cols, Mk.end.cols), R.metroCols.slice(Mk.end.cols, Mk.stc.cols));
const sprites = [];
const dynRoots = new Map([[R.eyeWheel, 'eye'], [R.cwLight, 'cwlight']].filter(e => e[0]));
const rootTris = [];
const trees = [];
const isLeafG = g => g.type === 'IcosahedronGeometry' && g.parameters && g.parameters.radius === 1.8 && g.parameters.detail === 0;
const isTrunkG = g => g.type === 'CylinderGeometry' && g.parameters && g.parameters.radiusTop === .2 && g.parameters.radiusBottom === .3 && g.parameters.height === 2 && g.parameters.radialSegments === 5;
for (const root of roots) {
  const t0 = triCount;
  root.updateMatrixWorld(true);
  root.traverse(o => {
    if (o.isSprite) { if (o.visible) { o.updateWorldMatrix(true, false); const p = new THREE.Vector3().setFromMatrixPosition(o.matrixWorld), sc = new THREE.Vector3().setFromMatrixScale(o.matrixWorld);
      sprites.push({ x: +p.x.toFixed(3), y: +p.y.toFixed(3), z: +p.z.toFixed(3), w: +sc.x.toFixed(3), h: +sc.y.toFixed(3), tex: texOf(o.material), u: (o.layers.mask & 1) ? 0 : 1,
        f: o.userData.face ? o.userData.face.map(v => +v.toFixed(4)) : [], k: o.userData.kind || '' }); } return; }
    if (!o.isMesh) return;
    if (o.material && o.material.map === R.scTex) { o.updateWorldMatrix(true, false); const p = new THREE.Vector3().setFromMatrixPosition(o.matrixWorld); screen = { x: p.x, y: p.y, z: p.z, w: 30, h: 12.5 }; return; }
    // dinamik nesnenin altındaysa yerel koordinatta ayrı kovaya
    let d = null, a = o; while (a) { if (dynRoots.has(a)) { d = a; break; } a = a.parent; }
    if (d) { emitMesh(o, new THREE.Matrix4().copy(d.matrixWorld).invert(), dynRoots.get(d)); return; }
    // ağaçlar (Unity'ye özel): G.leaf / G.trunk örnekleri mesh olarak pişirilmez; yaprak örneklerinin konumu, ölçeği ve
    // rengi trees[]'e yazılır, Unity Geo.Tree ile kendi ağacını kurar (Landmarks.BuildTrees). Gövde ayrıca gerekmez.
    if (o.isInstancedMesh && (o.layers.mask & 1) && (isLeafG(o.geometry) || isTrunkG(o.geometry))) {
      if (isLeafG(o.geometry)) {
        const im = new THREE.Matrix4(), mw = new THREE.Matrix4(), pp = new THREE.Vector3(), qq = new THREE.Quaternion(), ss = new THREE.Vector3();
        for (let k = 0; k < o.count; k++) {
          o.getMatrixAt(k, im); mw.multiplyMatrices(o.matrixWorld, im); mw.decompose(pp, qq, ss);
          trees.push(+pp.x.toFixed(2), +pp.y.toFixed(3), +pp.z.toFixed(2), +ss.x.toFixed(3), o.material.color.getHex());
        }
      }
      return;
    }
    if (o.isInstancedMesh) {
      const im = new THREE.Matrix4();
      for (let k = 0; k < o.count; k++) {
        o.getMatrixAt(k, im);
        const proxy = new THREE.Mesh(o.geometry, o.material); proxy.layers.mask = o.layers.mask;
        proxy.matrixAutoUpdate = false; proxy.matrixWorld.multiplyMatrices(o.matrixWorld, im);
        proxy.updateWorldMatrix = () => {}; emitMesh(proxy);
      }
      return;
    }
    emitMesh(o);
  });
  rootTris.push([R.scene.children.indexOf(root), triCount - t0, root.children.length, root.layers.mask]);
}
if (process.env.BAKE_DEBUG) { const r9 = R.scene.children[+process.env.BAKE_DEBUG]; const agg = {}; r9.traverse(o => { if (!o.isMesh) return; const g = o.geometry; const n = (g.index ? g.index.count : g.attributes.position.count) / 3 * (o.isInstancedMesh ? o.count : 1); const k = g.type + "/" + (o.material.type || "") + (o.isInstancedMesh ? "/inst" : ""); agg[k] = (agg[k] || 0) + n; }); console.log("kök", process.env.BAKE_DEBUG, JSON.stringify(agg)); }
if (process.env.BAKE_DEBUG) console.log("en ağır kökler (sahne sırası, üçgen, çocuk, katman):", JSON.stringify(rootTris.sort((a, b) => b[1] - a[1]).slice(0, 12)), JSON.stringify(Mk));

// ikili yazım (küçük uçlu, gzip'li): 'ASLM' sürüm 2, kova sayısı; her kova: anahtar(str), hücre sayısı;
// her hücre: ad(str), köşe sayısı n, pos f32*3n, nrm i8*3n, col u8*3n, [uv f32*2n], indeks sayısı m, indeks u32*m.
// Köşeler hücre içinde tekilleştirilir. Yüzey (S) Landmarks.bytes'a, yalnız yer altı (U) Underground.bytes'a yazılır.
const zlib = require('zlib');
let vtot = 0;
function writeFile(name, layer) {
  const chunks = [];
  const wstr = s => { const b = Buffer.from(s, 'utf8'); const h = Buffer.alloc(2); h.writeUInt16LE(b.length); chunks.push(h, b); };
  const wu32 = v => { const b = Buffer.alloc(4); b.writeUInt32LE(v); chunks.push(b); };
  const mine = [...buckets.values()].filter(b => b.key.split('|')[7] === layer);
  chunks.push(Buffer.from('ASLM')); wu32(2); wu32(mine.length);
  for (const b of mine) {
    wstr(b.key); wu32(b.cells.size);
    const textured = +b.key.split('|')[1] >= 0;
    for (const [ck, c] of b.cells) {
      const n0 = c.p.length / 3, map = new Map(), P = [], N = [], C = [], U = [], I = [];
      for (let k = 0; k < n0; k++) {
        const nx = Math.round(c.n[k * 3] * 127), ny = Math.round(c.n[k * 3 + 1] * 127), nz = Math.round(c.n[k * 3 + 2] * 127);
        const cr = Math.max(0, Math.min(255, Math.round(c.c[k * 3] * 255))), cg = Math.max(0, Math.min(255, Math.round(c.c[k * 3 + 1] * 255))), cb = Math.max(0, Math.min(255, Math.round(c.c[k * 3 + 2] * 255)));
        const px = Math.fround(c.p[k * 3]), py = Math.fround(c.p[k * 3 + 1]), pz = Math.fround(c.p[k * 3 + 2]);
        const key = px + ',' + py + ',' + pz + ',' + nx + ',' + ny + ',' + nz + ',' + cr + ',' + cg + ',' + cb + (textured ? ',' + Math.fround(c.uv[k * 2]) + ',' + Math.fround(c.uv[k * 2 + 1]) : '');
        let id = map.get(key);
        if (id === undefined) { id = P.length / 3; map.set(key, id); P.push(px, py, pz); N.push(nx, ny, nz); C.push(cr, cg, cb); if (textured) U.push(c.uv[k * 2], c.uv[k * 2 + 1]); }
        I.push(id);
      }
      const n = P.length / 3; vtot += n;
      wstr(ck); wu32(n);
      chunks.push(Buffer.from(new Float32Array(P).buffer), Buffer.from(Int8Array.from(N).buffer), Buffer.from(Uint8Array.from(C).buffer));
      if (textured) chunks.push(Buffer.from(new Float32Array(U).buffer));
      wu32(I.length); chunks.push(Buffer.from(new Uint32Array(I).buffer));
    }
  }
  const raw = Buffer.concat(chunks), gz = zlib.gzipSync(raw, { level: 9 });
  fs.writeFileSync(path.join(outDir, name), gz);
  return (raw.length / 1e6).toFixed(1) + ' MB ham, ' + (gz.length / 1e6).toFixed(1) + ' MB gzip';
}
console.log('Landmarks.bytes:', writeFile('Landmarks.bytes', 'S'), '· Underground.bytes:', writeFile('Underground.bytes', 'U'));


const cols = colsAll.map(c => {
  const o = {};
  for (const k of ['x0', 'x1', 'z0', 'z1', 'h', 'y0', 'cx', 'cz', 'r', 'a', 'hw', 'hd']) if (typeof c[k] === 'number') o[k] = +c[k].toFixed(3);
  return o;
});
const v = x => x ? { x: +x.position.x.toFixed(3), y: +x.position.y.toFixed(3), z: +x.position.z.toFixed(3) } : null;
const info = {
  cols,
  labels: R.LMLAB.map(l => ({ name: l[0], x: l[1], z: l[2] })),
  bridges: R.BRIDGES.map(b => ({ o: b.o, c: b.c, a: b.a, b: b.b, name: b.name })),
  eye: v(R.eyeWheel), cwlight: v(R.cwLight), sprites, trees
};
console.log('ağaç:', trees.length / 5);
fs.writeFileSync(path.join(outDir, 'LandmarkInfo.json'), JSON.stringify(info));
const colKeys = {}; for (const c of colsAll) for (const k of Object.keys(c)) colKeys[k] = (colKeys[k] || 0) + 1;
const r3 = v => +v.toFixed(3);
// ---- iç mekanlar (aşama 6c): ev, sinema, bar koltukları ----
const rc = c => ({ x0: r3(c.x0), x1: r3(c.x1), z0: r3(c.z0), z1: r3(c.z1), h: r3(c.h ?? 0) });
const seatOut = S => ({ x: r3(S.x), z: r3(S.z), y: r3(S.y), face: r3(S.face), bar: S.bar, taken: !!S.taken, cine: !!S.cine });
const interiors = {
  home: { y: R.HY, r: R.HR, door: R.HDO, din: R.HDI, bed: R.HBED, cols: R.homeCols.map(rc) },
  cine: { y: R.CY, box: R.CBX, fx: R.CFX, fy: R.CFY, din: R.CDI, desk: R.CDESK, tx: R.CTX, tw: R.CTW, tn: R.CTN, door: { x: R.PH.x, z: R.PH.z }, cols: R.cineCols.map(rc), walls: R.cineWalls.map(rc), screen,
    seats: R.CSEATS.map(seatOut), films: R.FILMS.map(F => ({ name: F[0], genre: F[1], price: F[2], min: F[3], bg: F[4], fg: F[5] })), snacks: R.SNACKS.map(q => ({ name: q[0], price: q[1], full: q[2], caf: q[3] })) },
  bars: R.BARSEATS.map(seatOut), barIn: R.BARIN.map(b => ({ x0: r3(b.x0), x1: r3(b.x1), z0: r3(b.z0), z1: r3(b.z1), h: 0 }))
};
fs.writeFileSync(path.join(outDir, 'Interiors.json'), JSON.stringify(interiors));
console.log('iç mekan: ev çarpışma', interiors.home.cols.length, 'sinema çarpışma', interiors.cine.cols.length, 'sinema koltuk', interiors.cine.seats.length, 'bar koltuk', interiors.bars.length, 'bar içi', interiors.barIn.length, 'perde', !!screen);
// ---- otobüs hatları (aşama 5) ----
const stopIdx = new Map(R.BSTOPS.map((S, k) => [S, k]));
const busOut = {
  lines: R.BLINES.map((Ln, li) => {
    const Rt = Ln.R; if (!Rt) return { no: Ln.no, dest: Ln.dest, ok: false };
    fs.writeFileSync(path.join(outDir, 'bus_' + li + '.png'), R.label(Ln.no + '  ' + Ln.dest, '#111', '#ffb21c', 512, 80, 46).image.toBuffer('image/png'));
    return { no: Ln.no, dest: Ln.dest, ok: true, pts: Rt.pts.flat().map(r3), cum: Rt.cum.map(r3), sl: Rt.sl.map(r3), L: Rt.L,
      slow: Rt.slow.flat().map(r3), stopS: Rt.stops.map(q => q.s), stopI: Rt.stops.map(q => stopIdx.get(q.S)),
      busS: R.buses.filter(c => c.li === li).map(c => c.s), busSi: R.buses.filter(c => c.li === li).map(c => c.si) };
  }),
  stops: R.BSTOPS.map(S => ({ x: r3(S.x), z: r3(S.z), dx: S.d.x, dz: S.d.z, px: r3(S.px), pz: r3(S.pz), name: S.name,
    li: S.lines.map(q => q.li), s: S.lines.map(q => q.s) }))
};
fs.writeFileSync(path.join(outDir, 'BusData.json'), JSON.stringify(busOut));
console.log('otobüs hattı', busOut.lines.filter(l => l.ok).length, 'durak', busOut.stops.length, 'otobüs', R.buses.length);
// ---- metro (aşama 6) ----
const r4 = v => +(+v).toFixed(4);
const xz = o => o ? { x: o.x, z: o.z } : null;
const metroOut = {
  dwell: R.DWELL,
  lines: R.LINES.map(L => ({ name: L.name, css: L.css, col: L.col, body: L.body ?? -1, y: L.y, r: L.r, loop: !!L.loop, off: L.off || 0, over: !!L.over, ground: !!L.ground,
    nr: !!L.nr, dlr: !!L.dlr, poly: !!L.poly, dir: xz(L.dir), perp: xz(L.perp), len: L.len, pts: L.pts.flat().map(r4) })),
  stations: R.STN.map(s => ({ name: s.name, line: s.line, s: s.s, x: s.x, z: s.z, dir: xz(s.dir), inw: xz(s.inw), y: s.y, pc: s.pc })),
  acc: R.ACC.map(A => ({ st: A.st, side: A.side, sv: xz(A.sv), dn: A.dn, lbl: A.lbl, kx: A.kx, kz: A.kz, ex: A.ex, ez: A.ez, al: A.al, lat: A.lat,
    pu: A.pu ?? 0, oh: A.oh ?? 0, over: !!A.over, bld: !!A.bld, fac: A.fac ?? 0 })),
  cuts: [...R.SCUT.entries()].map(([k, rs]) => ({ k, r: rs.flatMap(r => [r.x0, r.z0, r.x1, r.z1].map(r4)) })),
  piers: [...R.PIERS.values()].flat().flat().map(r4),
  trains: R.trains.map(t => ({ li: t.li, st: t.st, dn: t.dn, lat: t.lat, t: t.t }))
};
fs.writeFileSync(path.join(outDir, 'MetroData.json'), JSON.stringify(metroOut));
// istasyon salonu panosu için hat şemaları (JS: lineDiagramMat, LDYOU) — Hall.cs LineBoard kullanır
R.LINES.forEach((L, li) => fs.writeFileSync(path.join(outDir, 'diag_' + li + '.png'), R.lineDiagramMat(li).map.image.toBuffer('image/png')));
fs.writeFileSync(path.join(outDir, 'diag_you.png'), R.LDYOU.map.image.toBuffer('image/png'));
fs.writeFileSync(path.join(outDir, 'Diagrams.json'), JSON.stringify({ x1: R.LINES.map((L, li) => R.ldx1(li)) }));
console.log('metro: hat', metroOut.lines.length, 'istasyon', metroOut.stations.length, 'giriş', metroOut.acc.length, 'kesik blok', metroOut.cuts.length, 'ayak', metroOut.piers.length / 3, 'tren', metroOut.trains.length, 'sprite', sprites.length);
console.log('kök', roots.length, 'kova', buckets.size, 'üçgen', triCount, 'köşe', vtot, 'doku', texList.length,
  'çarpışma', cols.length, 'etiket', info.labels.length, 'köprü', info.bridges.length, 'atlanan', skipped);
console.log('çarpışma alanları', JSON.stringify(colKeys));
