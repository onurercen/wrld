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
  // ---- Metropolitan (hat 15), Hammersmith & City (hat 16), South Western Railway (hat 17) ----
  // Metropolitan: Aldgate'ten kuzeye (x=384), Liverpool St/Moorgate (z=-128), Farringdon–King's Cross (x=192), Euston Rd'ye
  // paralel z=-576 boyunca Baker Street'e, oradan kuzeybatıya Finchley Road, Neasden ve Wembley Park. Derinlik -114 (boş kat).
  // Hammersmith & City: Hammersmith'ten kuzeye (x=-1600), z=-448 boyunca Ladbroke Grove–Paddington, z=-640 boyunca Baker St–
  // King's Cross (Metropolitan'ın bir sokak kuzeyi: iki hat ayrı istasyonlarla aktarma), x=320'den güneye, z=-384 boyunca doğuya
  // Aldgate East–Whitechapel–West Ham. Derinlik -138.
  // South Western Railway: Waterloo'dan güneybatıya viyadük üstünde (Windrush gibi, y 9): z=768, x=-128, nehrin güneyinden
  // z=832 boyunca Vauxhall'a (Victoria hattının üstü), Battersea Power Station'ın batısından güneye Queenstown Road, z=1088
  // boyunca batıya ve x=-1024'ten güneye Clapham Junction.
  rep("[192,-470],[192,-1160]]}];", "[192,-470],[192,-1160]]},\n" +
    "  {name:'Metropolitan',css:'#9b0056',col:0x9b0056,y:-114,r:4.8,loop:false,off:1.8,poly:true,pts:roundPts([[384,96],[384,-128],[192,-128],[192,-576],[-320,-576],[-320,-832],[-1280,-832],[-1280,-992]],40)},\n" +
    "  {name:'Hammersmith & City',css:'#f4a9be',col:0xf4a9be,y:-138,r:4.8,loop:false,off:1.8,poly:true,pts:roundPts([[-1600,96],[-1600,-448],[-448,-448],[-448,-640],[320,-640],[320,-384],[1344,-384]],40)},\n" +
    "  {name:'South Western Railway',css:'#2d5f8b',col:0x2d5f8b,body:0xdfe3e8,y:9,over:true,nr:true,r:4.8,loop:false,off:1.8,poly:true,pts:roundPts([[128,768],[-128,768],[-128,832],[-640,832],[-640,1088],[-1024,1088],[-1024,1440]],40)}];", 'yeni hatlar');
  rep("['Alexandra Palace',192,-1000]].forEach(([n,x,z])=>addStation(14,n,projS(LINES[14],x,z)));", "['Alexandra Palace',192,-1000]].forEach(([n,x,z])=>addStation(14,n,projS(LINES[14],x,z)));\n" +
    "[['Aldgate',384,64],['Liverpool Street',384,-90],['Moorgate',288,-128],['Farringdon',192,-230],[\"King's Cross St Pancras\",192,-400],['Euston Square',48,-576],['Great Portland Street',-112,-576],['Baker Street',-256,-576],['Finchley Road',-320,-740],['Neasden',-800,-832],['Wembley Park',-1280,-960]].forEach(([n,x,z])=>addStation(15,n,projS(LINES[15],x,z)));\n" +
    "[['Hammersmith',-1600,64],[\"Shepherd's Bush Market\",-1600,-200],['Ladbroke Grove',-1300,-448],['Westbourne Park',-1000,-448],['Paddington',-640,-448],['Edgware Road',-448,-552],['Baker Street',-256,-640],['Great Portland Street',-112,-640],['Euston Square',48,-640],[\"King's Cross St Pancras\",192,-640],['Barbican',320,-520],['Aldgate East',560,-384],['Whitechapel',736,-384],['Stepney Green',900,-384],['Bow Road',1060,-384],['West Ham',1300,-384]].forEach(([n,x,z])=>addStation(16,n,projS(LINES[16],x,z)));\n" +
    "[['Waterloo',96,768],['Vauxhall',-384,832],['Queenstown Road',-640,960],['Clapham Junction',-1024,1380]].forEach(([n,x,z])=>addStation(17,n,projS(LINES[17],x,z)));", 'yeni duraklar');
  // Vauxhall (South Western Railway) peronları: fotoğraftaki gibi beyaz, beşik çatılı Viktorya kanopisi; altında kafes makaslar,
  // konsollu beyaz kolonlar, saçaklarda testere dişli kenar süsü (valance), sırt altında ışık şeridi. Diğer istasyonlar aynı kalır.
  rep("for(let al=-16;al<=16;al+=8)o(G,al,sd*(pw+1.1),.22,.22,y,y+3.6,CAN);o(G,0,sd*(pw+.1),36,3.9,y+3.6,y+3.8,CAN);o(Gl,0,sd*(pw+.1),34,.3,y+3.54,y+3.6,'#fff6dc');o(Gl,0,sd*(pw-1.86),36,.06,y+3.45,y+3.8,L.css);", "if(st.name==='Vauxhall'&&L.nr&&!L.ground){const WH='#ffffff',WH2='#eef1ee',lc=sd*(pw+.25),hs=2,ye=y+3.45,yr=y+4.45,hAt=t=>yr-Math.abs(t)/hs*(yr-ye);for(let k=0;k<16;k++){const t0=-hs+k*hs/8,t1=t0+hs/8,tm=(t0+t1)/2,h=hAt(tm);o(G,0,lc+sd*tm,37,hs/8+.03,h-.1,h+.04,k%2?WH:'#f7f8f6')}o(G,0,lc,37.2,.24,yr,yr+.1,WH2);o(Gl,0,lc,35,.22,yr-.36,yr-.3,'#fff3d6');for(const e of[-1,1]){o(G,0,lc+sd*e*(hs+.02),37,.05,ye-.32,ye-.02,WH);for(let al=-18.3;al<18.4;al+=.6)o(G,al,lc+sd*e*(hs+.02),.36,.05,ye-.46,ye-.32,WH)}for(let al=-18;al<=18.01;al+=4.5){o(G,al,sd*pw,.24,.24,y,ye-.15,WH);o(G,al,sd*pw,.42,.42,y,y+.35,WH2);o(G,al,sd*pw,.34,.34,ye-.45,ye-.15,WH2);for(const e of[-1,1])for(let q=0;q<4;q++){const t=.25+q*.32;o(G,al,sd*pw+sd*e*t,.1,.3,ye-.5-(3-q)*.14,ye-.5-(3-q)*.14+.1,WH)}o(G,al,lc,.12,2*hs,ye-.12,ye,WH);o(G,al,lc,.12,.12,ye,yr,WH);for(const e of[-1,1])for(let q=1;q<6;q++){const t=e*q*hs/6;o(G,al,lc+sd*t,.1,.14,ye+(hAt(t)-ye)*.5-.05,ye+(hAt(t)-ye)*.5+.05,WH)}}for(const ae of[-18.55,18.55])for(let k=0;k<10;k++){const t=-hs+(k+.5)*hs/5,h=hAt(t);o(G,ae,lc+sd*t,.08,hs/5+.02,ye-.02,h,WH)}o(Gl,0,lc-sd*(hs-.05),36,.05,ye-.62,ye-.48,L.css);for(const al of[-12.8,-11.2,11.2,12.8,1.4,6.6,-4,20])o(G,al,sd*(pw+1.56),.05,.05,y+2.75,hAt(1.31)-.05,'#2b2f36');for(const al of[-12,12])o(G,al,sd*(pw+1.63),4.24,.06,y+1.98,y+3.02,'#2b2f36');o(G,4,sd*(pw+1.63),5.5,.06,y+1.5,y+3.1,'#2b2f36')}else{for(let al=-16;al<=16;al+=8)o(G,al,sd*(pw+1.1),.22,.22,y,y+3.6,CAN);o(G,0,sd*(pw+.1),36,3.9,y+3.6,y+3.8,CAN);o(Gl,0,sd*(pw+.1),34,.3,y+3.54,y+3.6,'#fff6dc');o(Gl,0,sd*(pw-1.86),36,.06,y+3.45,y+3.8,L.css);}", 'vauxhall kanopi', city);
  // Vauxhall: peronun dış yanı fotoğraftaki gibi açık: 3,6 m'lik perde duvar yerine alçak duvar ve korkuluk
  rep("o(G,m,sd*(pw+1.7),l,.22,y,y+3.6,L.dlr?'#c9cdd0':'#d6cfc2');o(G,m,sd*(pw+1.7),l+.02,.26,y,y+.35,'#5d5a55');o(G,m,sd*(pw+1.7),l+.02,.28,y+3.5,y+3.62,'#4b5058')", "if(st.name==='Vauxhall'&&L.nr&&!L.ground){o(G,m,sd*(pw+1.7),l,.22,y,y+.55,'#cfd3cf');o(G,m,sd*(pw+1.7),l+.02,.26,y,y+.2,'#5d5a55');o(G,m,sd*(pw+1.7),l+.02,.1,y+1.12,y+1.2,'#ffffff');for(let q=-l/2+.2;q<l/2;q+=1.2)o(G,m+q,sd*(pw+1.7),.06,.06,y+.55,y+1.12,'#ffffff')}else{o(G,m,sd*(pw+1.7),l,.22,y,y+3.6,L.dlr?'#c9cdd0':'#d6cfc2');o(G,m,sd*(pw+1.7),l+.02,.26,y,y+.35,'#5d5a55');o(G,m,sd*(pw+1.7),l+.02,.28,y+3.5,y+3.62,'#4b5058')}", 'vauxhall korkuluk', city);
  // LNER hattının geçtiği doğu-batı sokaklarından ikisi rayın üstünden köprüyle geçer (JS RXB; Unity'de RoadNet.cs'de de aynısı)
  rep("const RXB=[{x:640,z:1024,hz:true},", "const RXB=[{x:192,z:-640,hz:true},{x:192,z:-832,hz:true},{x:640,z:1024,hz:true},", 'köprü');
  // İki duraklı hatta JS'in "orta" trenleri son durakta yanlış yönde başlıyor: durak sayısı 2 ise yalnız uç trenler kurulur.
  rep("mkTrain(li,b,-1,sideFor(L,1),6),mkTrain(li,mid,1,sideFor(L,1),1),mkTrain(li,mid,-1,sideFor(L,-1),8))",
      "mkTrain(li,b,-1,sideFor(L,1),6));if(ids.length>2)trains.push(mkTrain(li,mid,1,sideFor(L,1),1),mkTrain(li,mid,-1,sideFor(L,-1),8))", 'tren', city);
  // ---- yükseltilmiş istasyonların sokak merdivenleri yolu kapatmasın ----
  // JS merdiveni yalnız al ∈ {±4, ±10, 0, ±14} dener; istasyon bir kavşağın üstündeyse (Queenstown Road, Vauxhall, Brockley,
  // Honor Oak Park, Forest Hill, Crystal Palace, West Croydon, Canary Wharf DLR) hepsi kesişen yola düşer ve merdiven
  // {al:4, lat:RW+1.5} ile yolun ortasına konur. Peron ±HL (24 m) uzunluğunda: merdivenin üst ucu (pu = al-h-.7) peronda
  // kaldıkça 18–30 m'ye kadar kaydırılabilir.
  rep("for(const al of[4,-4,10,-10,0,14,-14]){", "for(const al of[4,-4,10,-10,0,14,-14,18,22,26,30].filter(al=>Math.abs(al-h-.7)<=HL-2)){", 'merdiven yeri', city);
  // Limehouse (DLR) açılı caddenin kavşağında: kuzey peronun merdivenine kaldırımda hiçbir yerde yer yok. İstasyon 40 m batıya
  // (Shadwell'e 56 m: peronlar çakışmaz) alınınca iki merdiven de kaldırıma oturuyor.
  rep("['Limehouse',720,320]", "['Limehouse',680,320]", 'limehouse');
  // ---- futbol stadları Unity'de, gerçek ölçüde (World/ChunkManager.StadiumBuild.cs, yerleri City.SITES) ----
  // Kase (Emirates, London Stadium, Tottenham, Wembley) ve dikdörtgen stadların tek blokluk gövdeleri, tabelaları, süsleri ve
  // etiketleri pişirilmez. Yalnız Wembley kemeri pişer (ufuktan görünsün): yeni alana taşınıp gerçek ölçüye büyütülür.
  rep("const stadium=(cx,cz,r,sz,outer,seat,roof)=>{", "const stadium=(cx,cz,r,sz,outer,seat,roof)=>{return;", 'kase stad', city);
  rep("const rectStad=(cx,cz,o)=>{const{lx,lz,dx,dz,H,T,seat,seat2,wall,roof,cwall}=o;", "const rectStad=(cx,cz,o)=>{return;const{lx,lz,dx,dz,H,T,seat,seat2,wall,roof,cwall}=o;", 'dikdörtgen stad', city);
  if (!city) {
    // [baş, son): baş metninden son metnine kadar olan kısım kalkar
    const cut = (a, b, tag) => { const i = src.indexOf(a), j = src.indexOf(b, i + 1); if (i < 0 || j < 0 || src.indexOf(a, i + 1) >= 0) throw new Error(tag + ' yaması'); src = src.slice(0, i) + src.slice(j); };
    // harita etiketleri (otobüs durağı adları da buradan seçilir): yerler CityLayout.cs SITES listesinden
    const cs = require('fs').readFileSync(require('path').join(__dirname, '../Assets/Scripts/Core/CityLayout.cs'), 'utf8');
    const lab = [...cs.matchAll(/new Site\("\w+", (-?\d+), (-?\d+), (\d+), (\d+), "([^"]+)"/g)].map(m => [m[5], (+m[1] + m[3] / 2) * 64, (+m[2] + m[4] / 2) * 64]);
    if (lab.length !== 12) throw new Error('stad listesi okunamadı');
    rep("LMLAB.push(['Emirates Stadium',224,-928]);", 'LMLAB.push(...' + JSON.stringify(lab) + ');', 'stad etiketleri');
    cut("{for(const[y,h,c]of[[14.1,1.5,0x7a263a]", "const cx=1184,cz=-544,rd=P(0xc4232b", 'london stadium süsleri');
    cut("  // Stamford Bridge (-16,10)", "  // Crystal Palace Park (5..8, 28..30)", 'dikdörtgen stad süsleri');
    cut("  // Selhurst Park (0,32)", "  // No. 1 Croydon (2,35)", 'selhurst, brentford süsleri');
    cut("  // Tottenham Hotspur Stadium (6,-16)", "  // Brixton Academy (-4,25)", 'tottenham süsleri');
    rep("{const cx=-1312,cz=-992,am=", "{const cx=-1440,cz=-896,am=", 'wembley yeri');
    rep("const s=4*t*(1-t);return[cx-21.5+43*t,.25+56*s+dy,cz-15-9*s+o]},N=32;", "const s=4*t*(1-t);return[cx-128+256*t,.25+128*s+dy*3,cz-74-25*s+o*3]},N=56;", 'wembley kemeri');
    rep(",ap(b,-.7),.32);beam(am,ap(a,.7),ap(b,.7),.32);beam(am,ap(a,0,1),ap(b,0,1),.32);", ",ap(b,-.7),.8);beam(am,ap(a,.7),ap(b,.7),.8);beam(am,ap(a,0,1),ap(b,0,1),.8);", 'kemer boruları');
    rep("beam(am,ap(a,-.7),ap(b,.7),.1);beam(am,ap(a,.7),ap(b,0,1),.1)}", "beam(am,ap(a,-.7),ap(b,.7),.28);beam(am,ap(a,.7),ap(b,0,1),.28)}", 'kemer kafesi');
    cut("for(const x of[cx-21.5,cx+21.5]){cylM(P(0xcfd3d6)", "LMLAB.push(['Wembley Stadium',cx,cz])}", 'wembley süsleri');
    rep("LMLAB.push(['Wembley Stadium',cx,cz])}", "for(const x of[cx-128,cx+128]){cylM(P(0xcfd3d6),x,.25,cz-74,4,3,4);circ(x,cz-74,4,3)}}", 'wembley ayakları');
  }
  // ---- TfL tabelaları: Johnston benzeri yazı tipi ----
  // Gerçek istasyon tabelalarındaki Johnston (TfL'nin tescilli yazı tipi) yerine ondan esinlenen açık lisanslı Hammersmith One
  // (SIL OFL, Tools/fonts; bake_landmarks.js kaydeder). Normal kalınlık, geniş harf aralığı (harf harf çizilir: canvas
  // letterSpacing'e güvenilmez). Yalnız metro: istasyon cephe yazısı (… STATION), UNDERGROUND bandı, roundel bantları.
  rep("function label(text,bg,fg,w=512,h=96,size=54){",
    "const JF='\"Hammersmith One\",Arial,sans-serif';\n" +
    "function jText(g,t,cx,cy,maxW,sz,tr){let w=0;const m=()=>{g.font=`400 ${sz}px ${JF}`;w=0;for(const ch of t)w+=g.measureText(ch).width;w+=sz*tr*(t.length-1)};m();while(w>maxW&&sz>10){sz-=1;m()}g.textAlign='left';g.textBaseline='middle';let x=cx-w/2;for(const ch of t){g.fillText(ch,x,cy);x+=g.measureText(ch).width+sz*tr}}\n" +
    "function jlabel(text,bg,fg,w,h,size){return tex(cvs(w,h,g=>{g.fillStyle=bg;g.fillRect(0,0,w,h);g.fillStyle=fg;jText(g,text,w/2,h/2+2,w-40,size,.1)}))}\n" +
    "function label(text,bg,fg,w=512,h=96,size=54){", 'johnston yazı', city);
  rep("const SGM={},sgMat=", "const SGMJ={},sgMatJ=(t,bg,fg,w,h,sz)=>SGMJ[t+bg+fg]||(SGMJ[t+bg+fg]=new THREE.MeshBasicMaterial({map:jlabel(t,bg,fg,w,h,sz)}));const SGM={},sgMat=", 'johnston tabela', city);
  rep("sgMat(st.name.toUpperCase()+' STATION'", "sgMatJ(st.name.toUpperCase()+' STATION'", 'johnston cephe', city);
  rep("sgMat('UNDERGROUND'", "sgMatJ('UNDERGROUND'", 'johnston underground', city);
  for (const [t, sz] of [['UNDERGROUND', 31], ['OVERGROUND', 31], ['DLR', 40]])
    rep(`g.font='800 ${sz}px Rubik,Arial,sans-serif';g.textAlign='center';g.textBaseline='middle';g.fillText('${t}',128,130)`,
      `jText(g,'${t}',128,129,226,${sz},.06)`, 'johnston roundel ' + t, city);
  // ---- Queen's Walk kıyı yürüyüş yolu: kavisli cadde kenarında basamaklar ----
  // JS'te köşelerinden biri caddeye (ya da köprüye, simge bloğuna...) değen ~3×3 m'lik döşeme dörtgeni bütünüyle atılıyordu:
  // kıyıyı izleyen kavisli caddelerin kenarında taş şerit dörtgen dörtgen basamaklanıyordu. Şimdi tam uygun dörtgen yine tek
  // parça; değen dörtgen 4×4 hücreye bölünür, her hücre okP sınırından kırpılır (kenarda ikiye bölmeyle kesişim noktası).
  rep("if(!okP(m[0],m[1])||!c.every(p=>okP(p[0],p[1])))continue;Pv.quad(...c.map(p=>[p[0],.28,p[1]]),up,0,0,b===1?stc2:stc,0)",
    "if(okP(m[0],m[1])&&c.every(p=>okP(p[0],p[1]))){Pv.quad(...c.map(p=>[p[0],.28,p[1]]),up,0,0,b===1?stc2:stc,0);continue}\n" +
    "        {const col=b===1?stc2:stc,N=4;\n" +
    "          for(let iu=0;iu<N;iu++)for(let iv=0;iv<N;iv++){\n" +
    "            const fa=f0+(f1-f0)*iu/N,fb=f0+(f1-f0)*(iu+1)/N,oa=o0+(o1-o0)*iv/N,ob=o0+(o1-o0)*(iv+1)/N;\n" +
    "            const K=[[fa,oa],[fb,oa],[fb,ob],[fa,ob]],ok=K.map(q=>{const p=L(q[0],q[1]);return okP(p[0],p[1])});\n" +
    "            if(!ok.some(Boolean))continue;const poly=[];\n" +
    "            for(let e=0;e<4;e++){const A=K[e],Q=K[(e+1)%4];if(ok[e])poly.push(L(A[0],A[1]));\n" +
    "              if(ok[e]!==ok[(e+1)%4]){let lo=0,hi=1;for(let it=0;it<7;it++){const t=(lo+hi)/2,pp=L(A[0]+(Q[0]-A[0])*t,A[1]+(Q[1]-A[1])*t);if(okP(pp[0],pp[1])===ok[e])lo=t;else hi=t}\n" +
    "                const t=(lo+hi)/2;poly.push(L(A[0]+(Q[0]-A[0])*t,A[1]+(Q[1]-A[1])*t))}}\n" +
    "            if(poly.length<3)continue;const P3=poly.map(p=>[p[0],.28,p[1]]);\n" +
    "            for(let s=1;s+1<P3.length;s+=2)Pv.quad(P3[0],P3[s],P3[s+1],P3[Math.min(s+2,P3.length-1)],up,0,0,col,0)}}",
    'kıyı yürüyüş kırpma', city);
  return src;
};
