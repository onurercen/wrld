// Unity sürümüne özel hat eklemeleri (sehir.html değişmez). bake_landmarks.js ve bake_city.js pişirmeden önce kaynağa uygular;
// iki araç aynı hat listesini görsün diye tek yerde. city=true: bake_city'nin kısa kaynağı (tren/istasyon girişi kodu yok).
module.exports = function unityPatches(src, city) {
  const rep = (a, b, tag, optional) => {
    const n = src.split(a).length - 1;
    if (n === 0 && optional) return;
    if (n !== 1) throw new Error(tag + ' yaması: ' + (n ? 'tekil değil' : 'bulunamadı') + ': ' + a.slice(0, 60));
    src = src.replace(a, () => b);
  };
  // ---- Waterloo & City (hat 13) ----
  // Waterloo ↔ Bank, ara durak yok; x=128 sokağının altından nehri geçer, z=192'de doğuya döner. Derinlik -102 (boş kat).
  // ---- LNER · East Coast (hat 14) ----
  // King's Cross'tan kuzeye: zemin seviyesinde (Southern gibi) çitli ray koridoru, x=192 sokağı boyunca şehrin kuzey ucuna ve
  // ötesine. King's Cross terminali (istasyon binası Unity'de: ChunkManager.KingsCross.cs), Finsbury Park, Alexandra Palace.
  rep("[320,2024]],40)}];", "[320,2024]],40)},\n" +
    "  {name:'Waterloo & City',css:'#6bc3b0',col:0x6bc3b0,y:-102,r:4.8,loop:false,off:1.8,poly:true,pts:roundPts([[128,736],[128,192],[416,192]],40)},\n" +
    "  {name:'LNER · East Coast',css:'#ce0e2d',col:0xce0e2d,body:0xeef0f2,y:1.25,over:true,ground:true,nr:true,r:4.8,loop:false,off:1.8,poly:true,pts:[[192,-470],[192,-1160]]}];", 'hat');
  rep("addStation(11,n,projS(LINES[11],x,z)));", "addStation(11,n,projS(LINES[11],x,z)));\n" +
    "[['Waterloo',128,672],['Bank',352,192]].forEach(([n,x,z])=>addStation(13,n,projS(LINES[13],x,z)));\n" +
    "[[\"King's Cross\",192,-496],['Finsbury Park',192,-872],['Alexandra Palace',192,-1000]].forEach(([n,x,z])=>addStation(14,n,projS(LINES[14],x,z)));", 'durak');
  // LNER hattının geçtiği doğu-batı sokaklarından ikisi rayın üstünden köprüyle geçer (JS RXB; Unity'de RoadNet.cs'de de aynısı)
  rep("const RXB=[{x:640,z:1024,hz:true},", "const RXB=[{x:192,z:-640,hz:true},{x:192,z:-832,hz:true},{x:640,z:1024,hz:true},", 'köprü');
  // İki duraklı hatta JS'in "orta" trenleri son durakta yanlış yönde başlıyor: durak sayısı 2 ise yalnız uç trenler kurulur.
  rep("mkTrain(li,b,-1,sideFor(L,1),6),mkTrain(li,mid,1,sideFor(L,1),1),mkTrain(li,mid,-1,sideFor(L,-1),8))",
      "mkTrain(li,b,-1,sideFor(L,1),6));if(ids.length>2)trains.push(mkTrain(li,mid,1,sideFor(L,1),1),mkTrain(li,mid,-1,sideFor(L,-1),8))", 'tren', city);
  return src;
};
