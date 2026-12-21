// sehir.html'deki tek seferlik şehir üretimini (ara sokak zincirleri, kaldırılan sokaklar, ray kümeleri,
// metro hatları ve istasyon noktaları) çalıştırıp Unity için JSON'a döker.
// Kullanım: node Tools/bake_city.js <sehir.html yolu> Assets/Resources/CityData.json
const fs = require('fs');
const lines = fs.readFileSync(process.argv[2], 'utf8').split(/\r?\n/);
const L = (a, b) => lines.slice(a - 1, b).join('\n');
const find = (re, from = 1) => { for (let k = from - 1; k < lines.length; k++) if (re.test(lines[k])) return k + 1; throw new Error('bulunamadı: ' + re); };
const s0 = find(/^const warpD=/), s1 = find(/^const unwarp=/);
const a0 = find(/^const B=64,RW=7/), a1 = find(/^const hex=n=>/);
const shops = find(/^const SHOPS=\{/), fix = find(/^const SHOPK=/), shopAt = find(/^function shopAt/), spot = find(/^const shopSpot=/);
const m0 = find(/^const MB=5\*B/), m1 = find(/^function latOff/);
let src = [
  'const THREE={};const P=()=>null;',
  L(s0, s1), L(a0, a1), L(shops, shops + 1), lines[fix - 1], L(shopAt, spot), L(m0, m1 - 1),
  `const out={
     ave:AVE.map(A=>({name:A.name,minor:!!A.minor,curvy:!!A.curvy,pts:A.pts.flat()})),
     remH:[...REM().h],remV:[...REM().v],
     railH:[...railSets().h],railV:[...railSets().v],railCH:[...railSets().ch],railCV:[...railSets().cv],
     lines:LINES.map(l=>({name:l.name,y:l.y,over:!!l.over,ground:!!l.ground,loop:!!l.loop,pts:l.pts.flat()})),
     stations:STN.map(s=>({name:s.name,line:s.line,s:s.s,x:s.x,z:s.z}))};
   module.exports=out;`].join('\n');
src = require('./unity_patches')(src, true);   // Unity'ye özel hatlar: ray kümeleri ve köprüler buna göre
const tmp = require('path').join(require('os').tmpdir(), 'asfalt_bake_' + process.pid + '.js');
fs.writeFileSync(tmp, src);
const out = require(tmp); fs.unlinkSync(tmp);
fs.writeFileSync(process.argv[3], JSON.stringify(out));
console.log('caddeler', out.ave.length, '(ara sokak', out.ave.filter(a => a.minor).length + ')', 'REM', out.remH.length, out.remV.length,
  'ray', out.railH.length, out.railV.length, out.railCH.length, out.railCV.length, 'hat', out.lines.length, 'istasyon', out.stations.length);
