# Asfalt Şehir → Unity taşıma planı

Kaynak: `C:\Users\ercen\OneDrive\Desktop\oyun\sehir.html` (Three.js r128, tek dosya).
Unity 6000.6.7f1 (2026-12-19'de 6000.0.40f1'den yükseltildi — güvenlik açığı; eski sürümün yedeği ../AsfaltSehir_yedek_6000.0.40f1), Built-in RP, Gamma renk uzayı, eski Input Manager.
Test aracı editörün "Error Pause" ile duraklatmasını kaldırıp oyun döngüsünü zorla ilerletir (6000.6 ilk açılışta kendi arama indeksinde hata atıyor).

## Kurallar
- Oyun mantığı JS'deki **şehir koordinatlarında** (x, z) çalışır. Unity'ye geçiş yalnızca
  `Ct.W(x,y,z) = (x, y, -z)`, `Ct.Yaw(a) = eulerY(-a)` ve `Geo.ToMesh()` (z çevir + üçgen sırası ters) ile.
- `hash / noise / rng` JS ile bit düzeyinde aynı (Asfalt Şehir → Deterministik Test menüsü ile kontrol).
- Fizik JS'deki gibi elle (Col.PushOut); Unity Physics kullanılmıyor.
- Sahne koddan kurulur (`Bootstrap`): `Assets/Scenes/Sehir.unity` açıp Play.
- Blok içi üretimde `Rng` tüketim sırası JS ile aynı tutulur → binalar birebir aynı çıkar. Kod taşırken `r()` çağrı sırasını bozma.
- Tek seferlik ağır üretim (ara sokak zincirleri, REM, ray kümeleri, metro hatları/istasyon noktaları) `sehir.html`'den pişirilir:
  `node Tools/bake_city.js <sehir.html> Assets/Resources/CityData.json` (sehir.html değişirse yeniden çalıştır).
- Duman testi: `Unity.exe -projectPath . -asfaltShot <klasör> [yerler|surus]` → senaryoyu oynatır, görüntü alır, kapanır.
  Testler girdiyi `GameInput.ForceMove/ForceSprint/ForceJump` ile verir.
  Çıkış kodu: 0 tamamlandı (günlükteki değerlere yine bakılır), 2 zaman aşımı, 3 GEÇERSİZ (oyun 20 sn kare üretmedi, yeniden çalıştır).
  Donma: projede `runInBackground` kapalı; editör penceresi odağı kaybedince kareler durup adımlar boşa akıyordu. AutoShot artık test
  boyunca `Application.runInBackground` açar, kare gelmezken adım saatini durdurur ve her beklemede en az 3 kare ister. Günlükte
  `DONMA` ve `KOŞU BİTTİ: kod …, … kare, donma … sn` satırlarına bak.

## Aşamalar
1. ✅ Çekirdek: ızgara, Thames, rıhtımlar, köprüler, blok türleri, sıra evler / kuleler, ağaçlar,
   chunk akışı, yaya oyuncu, 3. şahıs kamera, sis + güneş.
2. ✅ Yol ağı: çapraz caddeler + 215 ara sokak, göbekli kavşaklar ve anıtları, kaldırılan sokaklar (meydan/mews/cep parkı),
   yaya meydanları, ray koridoru zemini, sokak lambaları, kıyı blokları, ev dışı, dükkan/kafe binaları, parklar, gy() (rampalar dahil).
   Eksik (sonraki aşamalara): istasyon alanı kırpması (CUTS) ve istasyon merdivenleri, raylar/çitler (dükkan tabelalarının yazısı aşama 8'de eklendi).
3. ✅ Arabalar: 6 araç türü (KINDS) ve modelleri, sürüş fiziği (updateCar birebir), binme/inme (E), arabanı çağırma (C, 25 ₺),
   çarpışma (bina/su/araç), el freni, nitro (yükseltme varsa), takip kamerası + sarsıntı, geçici IMGUI göstergesi.
   Başlangıçta evin önünde park etmiş taksi var. Sahip olunan araba galeriden alınınca gelir (galeri aşama 7).
4. ✅ Simge yapılar: sehir.html'in "simge yapılar" bölümü (Thames rıhtım duvarları/köprü tabliyeleri, kıyı yürüyüşü ve bankları,
   Big Ben, Parlamento, London Eye, Shard, Gherkin, Tower Bridge, Canary Wharf, stadyumlar, Wembley, Regent's/Richmond Park ve geyikler…)
   elle çevrilmedi; `Tools/bake_landmarks.js` sayfanın betiğini Node'da gerçek three.js r128 ile çalıştırıp sahneye eklenen
   her şeyi `Assets/Resources/Landmarks/` altına pişiriyor (Landmarks.bytes ≈180 bin üçgen, 111 doku PNG, LandmarkInfo.json:
   913 çarpışma, 150 harita etiketi, 22 köprü). `World/Landmarks.cs` yükler; London Eye döner, One Canada Square ışığı yanıp söner.
   sehir.html'deki simge yapılar değişirse: `cd Tools && npm install` (ilk sefer), sonra
   `node Tools/bake_landmarks.js <sehir.html> Assets/Resources/Landmarks`. Test: `-asfaltShot <klasör> simge`.
   Eksik (sonraki aşamalara): gece ışımaları (saat kadranı vb., aşama 8), harita etiketleri (aşama 7).
5. ✅ Trafik (`Vehicles/Traffic.cs`): planNext/updateAI birebir — sağ şerit, kavşakta düz/sağ/sol, göbekte dönme, caddelere
   girip çıkma, öndekine yavaşlama, 3,5 sn takılınca "hayalet" geçiş; oyuncunun 70–260 m çevresinde 26 araba, 290 m ötede silinir.
   Hat otobüsleri: 6 hat, 40 durak, 24 iki katlı otobüs (tabelalı); duraklarda 8 sn bekler, virajda yavaşlar; busPush ile itme.
   Güzergahlar/duraklar metro girişlerine bağlı olduğundan bake_landmarks.js otobüs bölümünü de çalıştırıp
   `Resources/Landmarks/BusData.json` + `bus_N.png` üretir; durak sundurmaları ve tabelaları simge geometrisine dahil.
   Yayalar (`Vehicles/Peds.cs`): blok çevresinde kaldırımda ve yaya meydanlarında 92 kişi; araba yaklaşınca kenara çekilir, çarpınca düşer.
   Test: `-asfaltShot <klasör> trafik`; performans: `olcum` (editör odaksızken ~30 fps'e kısıldığından duvar saati değil
   PlayerLoop/Camera.Render süresi ölçülür; yayalar ~1,7 ms, trafik ~1,7 ms çizim).
   Eksik (aşama 6): otobüse binme ve içinde gezme (boardBus, busInterior), durakta varış süreleri, yayaların Overground
   merdivenleri ve viyadük ayaklarından kaçınması.
6. ✅ Metro ve iç mekanlar (6a ✅, 6b ✅, 6c ✅)
   - 6a ✅ Sabit metro dünyası: bake_landmarks.js metro bölümünü ve istasyon salonlarını da pişiriyor (v2 biçim: gzip, indeksli; yüzey Landmarks.bytes, yer altı Underground.bytes — metroya inince Landmarks.LoadUnderground ile yüklenir, katman 8 = Metro.UL, sokak kamerası çizmez). Hat/istasyon/giriş/kesik/ayak/tren verisi MetroData.json. Tabelalar CitySprite shader'ıyla kameraya dönük. Blok kurulurken istasyon alanları kırpılıyor (Geo.Cuts / ClipRect / ClipCols = JS CUTS, clipRect, clipCols). Zemin ve yol CityGround shader'ı ile en yakın 12 merdiven ağzında deliniyor (JS HOLE). Metro.cs: 51 tren (mkTrain, updateTrains, nextStation, lpos, latOff, sideFor, kapılar). Yayalar Overground merdivenleri, kaldırım merdivenleri ve viyadük ayaklarından kaçıyor. Test: -asfaltShot <klasör> metro.
   - 6b ✅ Metroya binme: Hall.cs (buildHall: merdiven/salon/turnike/yürüyen merdiven ≤28 m, daha derinse asansör/koridor, tabelalar, salonda yürüyen yolcular), Crowd.cs (peron kalabalığı: bekle/bin/in), Sign.cs (TextMesh + SignText shader'ı, derinlik testli), Metro.Interior (tren içi: koltuk, direk, kapı, oturan yolcular; binilen vagonun kapı boşluğu/şerit gizlenir), PlayerController.Metro.cs (sokak merdiveni → salon → turnike ₺5 → peron → E bin/otur/in → sarı kapı → sokak; Overground merdivenden ₺5), CameraRig yer altı ortamı (Metro.ApplyEnv: ugBg, sis 22–170, katman maskesi) ve tren içinde birinci şahıs. Testler: -asfaltShot <klasör> binis | asansor | vagon (Test/Autopilot.cs oyuncuyu yürütür). Not: salonun tohumlu rnd'si long olmalı (int taşması → negatif indeks).
   - 6c ✅ İç mekanlar ve otobüs: bake_landmarks.js artık ev içini (Unterschlupf, y=-70) ve West Norwood Picturehouse içini (y=-110) Underground.bytes'a, barlarda oturan müşterileri Landmarks.bytes'a pişiriyor; koltuklar (bar 499, sinema 364), ev/sinema çarpışmaları, bar içi alanları, filmler ve büfe Interiors.json'da. Places/Interiors.cs (veri, cineY, en yakın boş koltuk; Cinema: bilet, seans, perde 512×214 dokuya canlı çizilir + TextMesh yazılar, "sonuna kadar izle" saati ilerletir; Clock: günün saati, uyku 08:00), Places/BusInterior.cs (iki katlı otobüs içi, koltuklar, direkler, oturan yolcular; binilen otobüsün dışı gizlenir), PlayerController.Places.cs (durumlar home/cine/bus, bar/sinema koltuğunda oturma, durakta varış süreleri, ₺3 otobüs bileti, durak anonsları). Hud: saat, sinema menüsü (IMGUI), film perdesi kaplaması; menü açıkken oyun durur. Metro.ApplyEnv ev/sinema ortamı (arka plan, sis 60–200, ışık). Trafik yalnızca oyuncu sokaktayken ona durur (JS gibi). JS'ten farklı düzeltmeler: otobüs alt/üst kat tavanı alttan görünür, kamera otobüs gövdesinden geçmez. Testler: -asfaltShot <klasör> ev | sinema | bar | otobus.
     Eksik (aşama 7): büfe/kafe yiyeceklerinin tokluk/kafein etkisi, diğer dükkan menüleri; zil sesi (aşama 8).
   - Ek 2 (Unity'ye özel): ChunkManager.Extra2.cs — boş bloklara 12 simge yapı: Barbican, Imperial War Museum, Peckham Library, Horniman Museum, Eltham Palace, Kenwood House,
     Walthamstow Stadium, Croydon Airport, BBC Television Centre, Chiswick House, Twickenham, Hampton Court. EXTRAS'ta STAY: blok uygun değilse taşınmaz, atlanır. Ön cephe açık sokağa döner (LandmarkFront). Test: ek2 (gündüz, önden ve tepeden), ek2yol (çarpışma/geometri uyumu, yürüme, sürüş), ek2perf.
     Ağaç çarpışması: bloklardaki ağaçlar SolidTree ile dikilir (gövdede ±0,4 m kutu; istasyon kesiğinde dikilmez). Test: agaccarp (bütün şehirdeki gövdeler + simge bloklarında yürüme/çarpma).
     Merdivenler: Col.step = üstüne çıkılabilen yüzey (yaya için ≤ 0,5 m basamak zemin, daha yükseği duvar; araba/kamera için hep katı); ChunkManager.StepFloor zemini verir, R4.Step çizer + kaydeder.
     Portico (IWM, Kenwood, Chiswick), UCL, Senate House, Queen's Tower, Neasden (pişirilmiş kaide çarpışması atlanır, NeasdenSteps kurar), British Museum (BritishSteps; ChunkManager.BakedStep listesi). Test: merdiven.
     Girilebilen müzeler (Unity'ye özel, 2026-12-26): British Museum, Natural History Museum, Imperial War Museum, Horniman, Kenwood, Chiswick House, UCL.
     ChunkManager.Museums.cs: MusDoors kapı listesi, BuildMuseum girişte iç mekânı MUS_Y = -170'te kurar (katman UL), çıkışta DropMuseum siler. ms = "mus", Metro.ENV_MUS.
     Çarpışma Museum.cols (yükseklikler yerel, Col.step çalışır), eserler Mu.Ex, gezen ziyaretçiler Mu.Loop. Yeni müze: MusDoors'a satır + In... kurucusu. Test: muze (-muze id1,id2).
   - Ek (Unity'ye özel): ChunkManager.Extra.cs — boş kenar bölgelerde 5 yeni simge yapı (Abbey Mills, Olympia, Hoover Building, Wimbledon Windmill, Shooters Hill Water Tower). Test: -asfaltShot <klasör> ek.
   - Kiliseler (Unity'ye özel, ChunkManager.Churches.cs): Westminster Cathedral (−9..−8,3), Southwark Cathedral (3..4,10), Christ Church Spitalfields (9..10,−4), St Luke's Chelsea
     (Sydney Street, organik bölge). Ölçüler kodda gerçek metre (plan: OpenStreetMap izi); dördü de aynı CHK = 0,92 oranıyla küçülür. İlk üçü iki bloğa yayılır: çizim batı bloğunda,
     çarpışma iki bloğa bölünür; aradaki sokak zaten kapalıydı (ChurchV: mews kurulmaz), yayalar dış kaldırımda (Peds PEDSEG). Test: -asfaltShot <klasör> kilise.
7. ✅ Ekonomi ve arayüz: taksi görevleri, para, galeri/atölye/butik/emlak, HUD, mini harita, M haritası, duraklatma menüsü, kayıt.
   - ✅ Duraklatma ve ayarlar (Game/PauseMenu.cs; JS: #pause, openPause/closePause, applySettings, #reset): Esc/P — önce açık dükkan
     menüsünü, sonra büyük haritayı kapatır, yoksa duraklatmayı açar/kapatır (Esc'in tek sahibi; Hud/CameraRig/CityMap'teki Esc
     kaldırıldı; harita M ile de kapanır). Pencere odağı gidince kendiliğinden duraklar (testte değil: Save.Testing). Açıkken
     Time.timeScale 0, Hud.Busy. Devam et, Haritayı aç, fare hassasiyeti 0,3–2,5 (CameraRig: .0032·sens·Save.sens), Sesler
     (AudioListener.volume; ses henüz yok), Gölgeler (güneş Soft/None), kontroller, ilerleme özeti, iki tıklamalı "İlerlemeyi sıfırla"
     (ayarlar korunur, sahip olunan araba kalkar). HUD'da fare serbestken saatin altında "Duraklat" düğmesi. Unity'ye özel: derlenmiş
     oyunda "Oyundan çık". Test: -asfaltShot <klasör> duraklat.
   - ✅ M haritası (Game/CityMap.cs): drawView(big)/drawBlip/lejant birebir; Game/Painter.cs canvas 2D benzeri GL+IMGUI çizici
     (yol, yay, eğri, içbükey dolgu, kalın çizgi, konturlu yazı). Tekerlek/+− yakınlaştır, sürükle, tıkla → waypoint, L lejant, M/Esc kapat;
     açıkken Time.timeScale = 0 (JS paused()). Game/Waypoint.cs: pembe sütun + halka, göstergede mesafe, 14 m'de kalkar.
     Test: -asfaltShot <klasör> harita.
   - ✅ Mini harita (CityMap.RenderMini/DrawMini, JS drawMini): sağ üstte 150 px, kameranın baktığı yön yukarıda, 0,08 sn'de bir
     2x çözünürlüklü RenderTexture'a tek GL toplu çizimiyle çizilir (~2 ms), Resources/Shaders/MiniMap.shader daire + sarı çerçeve.
     Saat ve waypoint mesafesi altında. Test: -asfaltShot <klasör> mini (çizim süresini de yazar).
   - ✅ Taksi görevleri (Game/Mission.cs, JS: mission/updateMission/curbPoint/mkMarker/fare): arabaya binince 1,2 sn sonra yolcu
     (sarı işaret, el sallayan kişi), yanında <4 km/h → biner, yeşil işarete götür; ücret round(40 + 0,35·m) + süre bonusu 3 ₺/sn;
     inersen iptal, sonraki yolcu 4 sn sonra. HUD'da üstte görev kutusu + hedefe dönen ok; büyük/mini haritada sarı/yeşil ikon.
     Test: -asfaltShot <klasör> taksi. Tok şoför bahşişi (+%25) Economy.full ile.
   - ✅ Galeri ve atölye menüleri (Game/ShopMenus.cs, JS: renderMenu 'galeri'/'atolye' + data-a işlemleri): dükkan önünde E
     (yaya 3,5 m, arabayla 5,5 m ve <3 m/s; ChunkManager.NearShop). Galeri: araba al (buy), Collect / Bring it here (take: galerinin
     önüne park edip biner). Atölye: motor 0–3 (700/1800/4000), nitro 2500, yarış lastiği 900, boya 150 (arabadayken; sahip olunan
     arabanın rengi Save.col'a). Menü kapanınca fare kilitlenir; bildirimler menünün üstünde. Test: -asfaltShot <klasör> galeri.
   - ✅ Butik, emlak, kafe ve restoran (Game/Economy.cs + ShopMenus.cs; JS: renderMenu 'butik'/'emlak'/eat, buff, updBuffs, rent,
     PROPS, CAFE_MENU, RESTOS, eatInfo, dressHero). Butik: tişört rengi ₺80 (aynı renk ücretsiz), kasket ₺250 (saçı gizler), gözlük ₺200,
     sonra Wear/Take off; Person.hair/hat/glasses, ShopMenus.Dress açılışta kayıttan giydirir. Emlak: 4 mülk, kira dakikada bir
     (Economy.Tick, menü/film açıkken durur). Kafe/restoran: blok hash'iyle isim ve menü (CityMap.EatName de buradan); tokluk en çok
     15 dk → taksi bahşişi %25, kafein en çok 5 dk → yürüme/koşma ×1,35; sinema büfesi de aynı etkiyi verir. Tokluk/kafein kaydedilmez
     (JS gibi). HUD'da para/yolculuk yanında "Kafein m:ss · Tok m:ss". Kafe/restoran blokları artık dükkan olarak kayıtlı (önceden E
     çalışmıyordu). Dükkan girişlerinde JS'teki halka (ve kafe/restoran dışında 14 m toplamalı ışık sütunu): ChunkManager.ShopMarker,
     Resources/Shaders/CityGlow.shader. Test: -asfaltShot <klasör> dukkan.
   - ✅ Kalıcı kayıt (Game/SaveData.cs, JS: save/DEF/persist, localStorage 'asfalt-v1'): Application.persistentDataPath/asfalt-v1.json
     (Windows: %USERPROFILE%\AppData\LocalLow\<şirket>\AsfaltSehir). Alanlar JS DEF ile aynı (para, yolculuk, arabalar, seçili, renkler,
     yükseltmeler, tişört/şapka/gözlük, mülkler, ayarlar) + ver. Çağıranlar Save alanlarını doğrudan değiştirir; SaveKeeper (Bootstrap kurar)
     saniyede bir JSON'u son yazılanla karşılaştırıp değiştiyse yazar, çıkışta/odak kaybında/Play bitince hemen. Yazım önce .tmp'ye, sonra
     File.Replace (yarıda kesilirse eski kayıt sağlam; yalnız .tmp kaldıysa açılışta ondan kurtarılır). Bozuk dosya → .bozuk yedeği + varsayılan.
     Eksik alanlar varsayılan kalır (Object.assign gibi); bilinmeyen araba türleri atılır. Domain reload kapalı olduğundan Load önce Reset eder.
     Duman testinde (-asfaltShot) dosyaya dokunulmaz → testler varsayılan kayıtla başlar. Açılışta "Tekrar hoş geldin · ₺…" bildirimi.
     Konum, saat ve görev JS'teki gibi kaydedilmez. Test: -asfaltShot <klasör> kayit (geçici dosyayla yaz/oku/bozuk/.tmp senaryoları).
   - ✅ İstasyon salonu hat şeması (Hall.LineBoard, JS: lineBoard/lineDiagramMat/LDYOU): eski yazılı pano yerine TfL tarzı şerit
     harita. bake_landmarks.js her hat için Resources/Landmarks/diag_N.png ve diag_you.png yazıyor; tuval yazılarına "Segoe UI Symbol"
     yedeği eklendi (↻, ⟷ artık kutu çıkmıyor — peronlardaki pişmiş şemalar da düzeldi). "BURADASINIZ": halka durağın üstünde,
     etiket çizginin altında (JS'te halka aşağı kayıyor, etiket durak adını örtüyordu). Son durak adı (ör. Paddington) sağdan taşıyordu:
     araç pişirirken lineDiagramMat/lineBoard'daki LDX1'i hatta göre ldx1(li) ile değiştiriyor (adlar sığana dek çizgi kısalır);
     değerler Diagrams.json'a yazılıyor, Hall.DiagX1 bunu okuyor. Peron şemaları da aynı yamayla düzeldi. Test: -asfaltShot <klasör> pano.
   - ✅ Waterloo & City hattı (Unity'ye özel): bake_landmarks.js pişirmeden önce sehir.html'nin LINES dizisine 14. hattı
     (Waterloo ↔ Bank, x=128 sokağının altından nehri geçer, z=192'de doğuya döner, derinlik −102, asansörlü) ve iki durağını ekler;
     tünel, peron, bina girişleri, tren ve şemalar mevcut kodla üretilir. İki duraklı hatta "orta" trenler kurulmaz (2 tren).
     Pişirmede doku numaraları kaydığı için tüm Landmarks çıktısı birlikte kopyalanmalı. Test: -asfaltShot <klasör> wc.
   - ✅ Thames teleferiği (Unity'ye özel, World/CableCar.cs + PlayerController.Cable.cs): Greenwich Peninsula (blok 20,9) ↔
     Royal Docks (blok 22,6), 245 m, nehrin ortasında 46 m kule. Terminaller ChunkManager.Extra.cs'deki ek yapı bloklarında
     ("xcable0/1", yerleri sabit; uygun değilse teleferik kurulmaz). 14 kabin tek döngüde; istasyonda 1,2 m/sn, hatta 7 m/sn,
     tur 128 sn. Kalkış peronunda kabin varken E (₺8), varış peronunda otomatik iniş. Haritada kesikli çizgi. Test: teleferik.
   - ✅ Clapham Common (Unity'ye özel, World/ChunkManager.Common.cs): Clapham semtinin batısında üçgen park, 10 blok
     (i −16..−13, j 24..27; caddeler korunur, caddeli bloklarda yalnız iç kısım park). Holy Trinity kilisesi (KD köşe), Cock Pond,
     bandstand, Mount Pond (adalı), Long Pond, Eagle Pond, çakıl patikalar, ağaçlar, banklar. Haritada yeşil. Test: clapham.
   - ✅ King's Cross + LNER · East Coast (Unity'ye özel). Hat ve köprüler Tools/unity_patches.js'te; bu yamayı hem bake_landmarks.js
     hem bake_city.js uygular (W&C yaması da oraya taşındı) → yama değişince İKİ aracı da çalıştır, Landmarks çıktısını tümüyle kopyala.
     Hat 14: zemin seviyesinde (Southern gibi) çitli ray koridoru, x=192 sokağı boyunca King's Cross (z −470) → şehrin kuzey ucu
     ve ötesi (z −1160); duraklar King's Cross, Finsbury Park, Alexandra Palace; 4 tren. z −640 ve −832'deki doğu-batı sokakları
     rayın üstünden köprüyle geçer (RXB; RoadNet.cs'deki dizi de güncellendi), diğer kesişen sokaklar kapanır.
     İstasyon binası World/ChunkManager.KingsCross.cs, bloklar (2,−8) "xkx0" ve (3,−8) "xkx1": ikiz kemerli hangar (64 m), sarı tuğla
     cephe ve saat kulesi, yarı saydam camlı Western Concourse (huni sütunlu diagrid çatı), kalkış panosu, Platform 9¾, büfeler,
     Pancras Road üstünden St Pancras'a cam saçak, doğu yarıda ada peron ve bekleyen iki tren (dekor). Gerçek perona concourse'taki
     merdivenden (girişi kuzey ucunda) çıkılır. St Pancras'ın kendisi bake'ten (içine girilmez). Test: kx.
8. ✅ Gün/gece, ses, performans (ilk tur), su shader'ı (CityWater, aşağıda "Görüntü iyileştirmeleri"), dokunmatik kontroller, dükkan tabelaları.
   - ✅ Dokunmatik kontroller (Game/TouchControls.cs; JS: isTouch, #joy/#knob, .tb düğmeleri, joyMove, tJump/tHold/tNos, canvas sürükleme):
     sol altta joystick (120 px, topuz en çok 45 px → Joy −1..1), sağ altta Zıpla (basılıyken el freni; arabada etiketi "Fren" — Unity'ye
     özel), E (parmak düğmede kalkınca Interaction), Harita, arabada nitro yükseltmesi varsa Nitro; yerleşim JS CSS'iyle aynı, ölçek
     Screen.dpi/160. Ekranın geri kalanında sürükleme kamerayı çevirir (JS look ile aynı .0032·sens; mini harita ve "Duraklat" düğmesi
     bölgesi hariç → IMGUI'ye kalır). Yayayken joystick > .95 itilince koşu. Girdi GameInput'tan geçer (Move'a joystick eklenir,
     Sprint/Jump/LookDelta dokunmatiği de okur); TouchControls DefaultExecutionOrder(−100) ile oyuncudan önce çalışır.
     Açılma: mobil platformda hep; masaüstünde ilk dokunuşta açılır, dokunmadan tuş/fare basılınca kapanır. Açıkken fare kilitlenmez
     (JS lock() isTouch'ta döner), klavye ipucu gizlenir, hız göstergesi 270 px yukarı çıkar (JS .touch #drive). Menü/harita/
     duraklatma açıkken dokunuşlar IMGUI'ye (simüle fare) bırakılır. Testte Input.touches yerine TouchControls.SimDown/SimMove/SimUp.
     Test: -asfaltShot <klasör> dokunmatik (yürü/koş mesafesi, sürükleme yaw'ı, E ile binme, gaz, nitro, el freni, harita düğmesi).
   - ✅ Dükkan tabelaları (JS: SHOPS[k].sign = label(ad büyük harf), eatSign(isim), 'UNTERSCHLUPF'): Sign.Make ile ışıksız zemin +
     TextMesh, arkasında ince renkli levha. Dükkan 16×3 m y 7,4; kafe/restoran 12,8×2,4 m y 5,6, isim Economy.EatInfo'dan; ev kapısının
     üstünde 3,4×0,62 m. Kafe/restoran tentesinde gece yanan ışık zinciri (JS G.fairy, 1,1 m arayla; x.bulb → CityAssets.Bulb). Rng
     tüketmez. Blok silinirken Sign.Shared ortak dörtgeni ve TextMesh mesh'ini yok etmez. Test: -asfaltShot <klasör> tabela.
   - ✅ Gece-gündüz (World/DayNight.cs; JS: updateSky, sunDisc/moonDisc/stars, emissiveIntensity'ler): Clock.tod (480 sn'lik gün) →
     güneş yönü (cos a, sin a, .4); gök/sis gündüz a7bfd3 → alacakaranlık e99a6b → gece 10142a; ortam ışığı (.3+.4·gün);
     güneş (gece ters yönde ay: .17, 9fb6ff; gün batımında ffc890). Gece çarpanı = 1 − clamp((sy+.05)·6).
     Işıyanlar: cephe pencereleri (CityWall, global _CityNight: JS litTex gibi %42'si, pencere pencere farklı anda yanar, 4 renk,
     perdeliler loş), sokak lambaları (Bulb ×1,4), farlar/stoplar (.3+gece / .3+gece·.8), tren pencere bandı (yer altında hep .9),
     saat kadranları (Big Ben vb. ×.8). Simge yapılar: bake_landmarks.js matKey ışımayı ayırıyor — 'nwall' (JS wallMat → Unity
     CityAssets.Wall; simge binalar da gece yanar), 'nlamp'/'nclock'/'ntband' (DayNight.Register), sürekli ışıyanlar onaltılık
     ışıma×yoğunluk (neonlar, ampuller; önceden Unity'de hiç parlamıyordu). Landmarks.MatFor anahtara k[3]'ü ekledi.
     Unity'ye özel: CitySky'da güneş (ufkun altında söner), karşısında ay diski + halesi, gece yıldızlar (küp izdüşümlü, titrek);
     camlarda/suda gök tepe rengi gün saatine göre (_Zenith); kameraya en yakın 8 sokak lambasında gerçek nokta ışık (havuz,
     0,2 sn'de bir seçilir; Chunk.lamps), oyuncunun arabasında gece far ışığı (spot). pixelLightCount 10.
     Yer altı/ev/sinemada (Metro.EnvMode > 0) gök/ışık Metro.ApplyEnv'de; DayNight yalnız malzemeleri günceller.
     Ölçüm (gece testi): gündüz ≈3,9–4,3 ms, gece ≈5,0 ms Camera.Render (lamba ışıkları). Test: -asfaltShot <klasör> gece.
   - ✅ Ses (Game/Sfx.cs; JS'de yalnız chime vardı): bütün sesler açılışta koddan sentezlenir (~200 ms, ses dosyası yok).
     Tek seferlik: zil (JS chime birebir), kasa (Save.Spend başarılı olunca, taksi ücreti), kapı (bin/in), çarpma (|v|>6,
     hızla), adım (Person ph her π'de; koşu daha yüksek; iniş; kaldırım/taş zeminde sert topuk-taban sesi, ChunkManager.OnPavement), kuş (gündüz, dışarıda, yayayken; 3B rastgele yer), uzak siren
     (gece, 70–160 sn'de bir). Döngüler: motor (50 Hz ateşleme darbeleri, 5 vitesli sahte devir → pitch; tür: otobüs .55,
     SUV .78, spor 1.18), rüzgâr/yol (hız), lastik (el freni ya da hızlı dönüş), nitro, korna (H; GameInput.Horn), şehir
     uğultusu (dışarıda, gece kısık, arabada yarı), yer altı vınlaması (ENV_UG), tren (binince 2B; değilse en yakın trene
     3B, sokaktan yer altı hattı ×.1), otobüs içi motor, teleferikte rüzgâr. Trafik: en yakın 4 YZ arabasına 3B motor (45 m).
     Yankı: dinleyicide AudioReverbFilter (yer altı StoneCorridor, ev Livingroom, sinema Auditorium, dışarı/araba kapalı).
     Duraklatınca AudioListener.pause (zil kaynağı hariç); menü/harita açıkken döngüler susar. Ayar: Save.snd.
     Test: -asfaltShot <klasör> ses → klipleri WAV'a döker, dinleyici çıktısını kayit.wav'a kaydeder (SfxRec), tepe/kırpma günlükte.
   - ✅ Görev türleri (Game/Mission.cs, Unity'ye özel): sade taksinin yanında simge yapıya yolculuk (Place), süreli kurye (Parcel; süre
     dolarsa ücret yok) ve VIP (konfor yüzdesi: çarpma, basılı tutulan fren, sert viraj, 90 km/h üstü düşürür; bahşiş konfora bağlı, %20
     altında yolcu iner). İlk iş hep sade taksi; özel türler art arda gelmez. Ücret/süre yol uzunluğuyla (Gps.RoadLength). Bırakma
     aşamasında haritalarda yeşil GPS rotası (waypoint konmuşsa o öncelikli). Test: -asfaltShot <klasör> gorev.
   - ✅ Otobüs/tramvay şoförlüğü (Game/Shift.cs, Unity'ye özel): duraktaki araçta F; otobüsün içinde önde ya da giden tramvayda E. Otobüs serbest
     sürülür (PlayerController.Drive.cs), tramvay rayda gaz/fren (Tramlink.Drive; virajda 25 km/h üstü ceza). Durakta durunca yolcular iner/biner;
     durak ücreti 30 + 8/binen, tarifeye uyunca +30, sarsıntı −15, kaçırılan durak −40, tam tur durak başına +40. Haritada hat güzergahı yeşil.
     Vardiya bitince araç hattına döner. Test: -asfaltShot <klasör> vardiyabus | vardiyabus2 | vardiyaviraj | vardiyatram (otomatik sürücü gerçekten sürer).
   - ✅ Araba radyosu (Game/Radio.cs, Unity'ye özel): 4 istasyon (pop, oryantal, lo-fi, garage), müzik dosyası yok. RadioSynth her şarkıyı
     tohumdan besteler (arka planda, tek iş), biten şarkının yerine yenisi gelir. R / dokunmatik "Radyo" / duraklatma menüsü; Save.rad, Save.rvol.
     Test: -asfaltShot <klasör> radyo → şarkıları WAV'a döker.
   - ✅ Performans (ölçüm: -asfaltShot <klasör> perf [-deney]; Game/Perf.cs "AS.*" profiler işaretleri, Profiler penceresinde de görünür):
     · Simge yapılar: sis bitiminin (≈251 m) ötesindeki alçak (< 45 m) parçalar çizilmez (Landmarks.FarCull, 0,25 sn'de bir;
       JS'de gök düz sis rengiydi, oralar zaten görünmezdi). Yüksek silüetler (Shard vb.) gradyanlı gökte kalır.
       Sokak 1,39 M → 0,54 M üçgen, Big Ben görünümü 1,47 M → 0,48 M; Camera.Render gece ≈5,0 → 4,3 ms.
     · Nehir uzaklığı (City.RiverD): 64 m hücre başına 8×8 ince dizin, yalnız en yakın olabilecek parçalar (alt/üst sınır
       budaması; sonuç birebir aynı — perf testi 200 bin noktada RiverDSlow ile karşılaştırır). 4 kat hızlı; kıyı blokları
       12–26 ms → 9–18 ms (editör, hata ayıklama derlemesi; geri kalan çoğu kaldırım SlabPred geometrisi).
     · Çöp: NearCols paylaşılan tampon döndürür (her kare yeni liste yoktu → oyuncu 3–5 KB/kare → ~0,1); blok kurulumu
       Geo'ları havuzdan alır (Geo.Clear) ve ToMesh ortak tamponla Set* kullanır: blok başına ~900 KB → 13 KB. Hızlı geçişte
       kare başına çöp 110–138 KB → ~21 KB (en kötü kare 4,5 MB → 110 KB). Havuzun durum taşımadığı perf testinde
       RebuildHash ile doğrulanır (aynı blok başka bloklardan sonra birebir aynı).
     · 70 m/s geçiş: en uzun kare 22–30 ms → 13–20 ms. Kalan: HUD (IMGUI, ~2 KB/çağrı; uGUI'ye geçişte çözülür), gölgeler
       (en büyük çizim kalemi: kapatınca 4,3 → 2,1 ms; ayar şimdilik aynı), kıyı bloklarının SlabPred'i.
   - ✅ Görüntü iyileştirmeleri (Unity'ye özel, 2026-12-20; JS'in düz renkli görünümünden bilinçli sapma):
     Resources/Shaders/CityWater.shader — Thames: dünya x/z'de kayan 3 katman gradyan gürültüsünden dalga normali, Fresnel'li gök
     yansıması (ufuk = sis rengi), güneş parıltısı (gölgede söner), akıntı, uzakta düzleşen normal; ShadowCaster için VertexLit yedeği.
     CitySky.shader — gradyan gök + güneş diski/halesi (ufuk = sis rengi); kamera Skybox, yer altı/iç mekânda Metro.ApplyEnv düz renge çevirir.
     CityWall.shader + yeni 512 px cephe dokusu (CityAssets.MakeWinTex: kat silmesi, lento gölgesi, denizlik, çerçeve, kayıt, vasistas;
     alfa = cam maskesi) — cam: pencere başına karanlık/perde/stor, gök yansıması, güneş parıltısı; duvar: leke, yağmur izi, taban kiri.
     Bina tohumu köşe renginden, 0–255'e yuvarlanarak (yuvarlamasız interpolasyon hash'i piksel piksel bozup karıncalanma yapıyordu).
     CityGround.shader _Mode 1 (yol): asfalt tanesi, onarım yamaları, tekerlek izleri, aşınmış çizgiler; _Mode 0: kaldırım/meydanda
     0,9 m taş plaka, çimde alacalı ton, koyu gri caddelerde asfalt. Bootstrap: MSAA 4x, gölge çözünürlüğü VeryHigh.
     Test: -asfaltShot <klasör> grafik. Ölçüm (olcum): hepsi açıkken Camera.Render ≈5,9 ms.
     Katı roundel'ler (Unity'ye özel): JS'teki sprite roundel'ler (Underground, Overground, DLR, National Rail; 242 adet) Landmarks.MkRoundel
     ile kalın, ışık alan, gölge düşüren 3B tabela: halka + öne taşan çubuk ya da NR için dolu disk; yüzler sprite'ın kendi dokusundan
     düzlemsel UV, arka yüz aynalanmaz. Yön ve tür bake_landmarks.js'in roundel yamasından (userData.face/kind → sprites[].f/.k):
     bina önündeki direk -S'ye, sokak merdiveni ve Overground merdiveni D'ye bakar. Roundel üstündeki hat · durak adı şeritleri (114 adet, 7×1,5 m) de Landmarks.MkPanel ile 8 cm kalın, koyu gri çerçeveli,
     iki yüzü okunur panel (yama: userData.kind='panel'); roundel'in tepesi panelin alt kenarına 10 cm girer. Bake'te sprite kalmadı.
     Panel yazıları 2048×440 px: yama label() yerine label4() koyar (aynı yerleşim ×4; içe aktarmada 2048×512'ye ölçeklenir, aniso 8). Test: roundel.
     AutoShot: 6000.6'da SessionState yeni sürece taşınabiliyor → "bitti" bayrağı süreç kimliğine bağlandı (test hemen kapanıyordu).
     Şerit işaretleri (Unity'ye özel, World/ChunkManager.Marks.cs): JS'in tüm şehre döşenen yol dokusundaki çizgiler kaldırıldı
     (CityAssets.MakeRoadTex artık düz asfalt); işaretler yol ağına göre geometri (CityAssets.Marks = CityGround _Mode 1, beyaz doku →
     aşınma, metro ağızlarında delinir). Düğüm türü (KindOf): göbek/yaya → yok; 3+ kol ya da cadde düğümü → kavşak (geçit, orta çizgi
     geçitten önce biter); 2 kol karşılıklı → düz (çizgiler kesintisiz); 2 kol köşe → L; 1 kol → çıkmaz (geçit yok). T/L'de kapalı kolun
     önüne kenar çizgisi. Çapraz cadde (ızgaraya paralel olmayan AVB parçası), göbek ve su üstüne düşen parçalar atlanır; geçidin bir
     şeridi bile düşüyorsa geçit hiç çizilmez. Rng tüketmez. ≈0,37 ms/blok. Test: kavsak (her türden 3 düğüm yukarıdan).
     Yaya caddeleri (Unity'ye özel; Net.PEDAVE, World/ChunkManager.PedAve.cs): Tooley Street (cadde 50, London Bridge istasyonu ile
     Thames arası, 496 m) trafiğe kapalı; nehre uzanan iskele şeritleri onu çıkmaz parçalara bölüyordu. Cadde verisi (AVB/AVS) aynen
     kalır → bina yerleşimi/Rng değişmez. Net.PedK: OnAveRoad yaya caddesini saymaz, GY0 koridorda .25, Traffic girmez/doğurmaz,
     harita kaldırım renginde, AveBlock şerit çizgisi çizmez. PedAveLayer: koridor taş döşeme (araç yolu kalan ızgara hariç, OnOpenGrid),
     orta koyu bant, uçlarda bollard, her 12 m'de nehre bakan bank + kara tarafında saksılı ağaç, her 60 m'de gölgelikli bekleme yeri
     (bank, arka panel, çöp kutusu); yerler yay uzunluğuna göre sabit, çarpışmalı. Test: lbr.
     2026-12-21: yalnız batı kısmı yaya (Net.PEDAVE değeri segment aralığı; Tooley 0–6, x ≤ 480). Tower Bridge'in güney ucu
     (x=512, z≈621) Tooley'e iner ve köprünün güneyindeki ızgara sokağı ray koridoruna kapalı; tümü yaya iken köprü taş plazada,
     bank/ağaç/bollard arasında bitiyordu. Yaya bilgisi artık Seg.ped (OnAveRoad/OnPedAve/şerit çizgisi buna bakar); harita
     Ave.roadRuns/pedRuns ile çizer; döşeme/bollard/bank Ave.pedS0–pedS1 aralığında. Bollard sırası x≈480'de. Test: kopru.
     Trafik Tooley'nin araç kısmını kullanır: kavşaktan yalnız yaya olmayan uçtan girer (Ave.PedS), yaya kısmında doğmaz,
     sınıra 6 m kala (bollard + araç boyu) çıkmaz uçtaki gibi geri döner. Test: kopru (sınıra giden araba s≥pedS1+6'da döner).
     Tower Bridge trafiği (Traffic.LINKS, Unity'ye özel): ızgarada köprü (8,8) parçasında biter, (8,9) ray geçişi (railCV)
     yüzünden kapalı → arabalar köprünün ortasında geri dönüyordu. Bağlantı: (8,9) düğümüne güneye gelen araba düz devam edip
     z≈621'de Tooley'e s≈285'ten katılır (doğu %70, batıdaki kısa kısım %30); Tooley'de bu noktadan geçen araba %40 köprüye,
     kuzeye döner. Koridor OnPlaza sayıldığı için UpdateAI'nin silme kuralından muaf (OnLink). Test: kopru (14 araba: köprüden
     Tooley'e 5, Tooley'den köprüye 5).
     Ağaç ve çim (Unity'ye özel, 2026-12-20): Geo.Tree artık JS'in tek ikosahedronu yerine 5 pürüzlü topaklı taç + 6 kenarlı konik
     gövde (≈110 üçgen; ölçüler JS ile aynı: gövde 2s, taç merkezi 3,2s, yarıçap 1,8s), yumuşak normaller (topak + taç merkezi),
     köşe UV'sinde AO (alt/iç koyu) ve rüzgâr ağırlığı; ağaç başına ton/şekil konumdan (Geo.TH) — Rng TÜKETMEZ. Geo.Lod'a tek topaklı
     sade ağaç; ToObjectLod iki seviyeli LODGroup kurar (grup merkezinden ≈130 m). Resources/Shaders/CityTree.shader: köşede salınım +
     hamle + yaprak titremesi (gölge de sallanır), 3B gürültüyle yaprak kümeleri, tepede sıcak/altta serin ton, sarmalı ışık, güneşe
     karşı yapraktan sızan ışık (tacın kendi gölgesi geçirgenliği tümden söndürmez), gövdede kabuk çizgisi + yosun.
     Simge yapı ağaçları: bake_landmarks.js G.leaf/G.trunk örneklerini (radius 1.8 ikosahedron / .2-.3-2-5 silindir) mesh olarak pişirmez,
     yaprak örneklerini LandmarkInfo.json trees[] (x,y,z,ölçek,renk ×5; 398 ağaç) olarak yazar; Landmarks.BuildTrees 64 m hücrelerde kurar.
     Çim (CityGround _Mode 0 yeşil): geniş sarı-yeşil/mavi-yeşil bölgeler, zeytine çekilmiş ton, yonca kümeleri, 4 m biçme şeritleri
     (bakış yönüyle açık/koyu), iki yöne uzamış yumuşak ot lifi (fwidth ile söner), yakında papatya/düğün çiçeği, yatık bakışta soluk uçlar.
     Simge yapıların düz renkli yüzeyleri CityAssets.LmGround (CityGround, _Holes 0, _MaxY 1,2) ile çizilir → park çimi ve meydan taşı
     bloklarla aynı. Ölçüm: ağaçlar Camera.Render'a ölçülemeyecek kadar az ekliyor (101 grup, yakın 74 bin / uzak 20 bin üçgen). Test: agac.
     Sonraki adaylar: Linear renk uzayı + post-process (bloom/AO).
9. ✅ Build ve uGUI göstergesi (2026-12-21)
   - Build: menü "Asfalt Şehir/Build (Windows)" ya da
     `Unity.exe -batchmode -quit -projectPath . -executeMethod AsfaltSehir.EditorTools.BuildGame.Windows [-buildOut <klasör>]`
     → Builds/Windows/AsfaltSehir.exe (≈219 MB). Editor/BuildGame.cs build'den önce grafik ayarlarını düzeltir: sis ayıklaması
     Custom (doğrusal korunur; malzemeler koddan kurulduğu için otomatik ayıklama sisi build'den atardı), Sprites/Default ve
     UI/Default "her zaman dahil". DİKKAT: Hidden/Internal-Colored o listeye eklenince 6000.6 build'i unity_builtin_extra'yı
     yazamıyor ("m_LockCount == 0") → Painter artık Resources/Shaders/GLColored.shader kullanıyor.
     Build duman testi: `AsfaltSehir.exe -asfaltBuildShot <klasör> -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
     -logFile <klasör>/player.log` (Test/BuildShot.cs: sokak fps'i, taksiye binip sürüş, duraklatma, harita, gece görüntüleri;
     kayda dokunmaz). İlk ölçüm (RTX 4060 Laptop, D3D11): 144 fps.
   - uGUI göstergesi (Game/HudUI.cs; paket com.unity.ugui 2.6.0): para/yolculuk/etkiler, görev kutusu + dönen ok (svg'den
     üretilen sprite), klavye ipucu, mini harita (RawImage + MiniMap shader, "K" harfi), saat, waypoint, Duraklat düğmesi
     (uGUI Button + EventSystem/StandaloneInputModule; CameraRig düğmenin üstündeyken fareyi kilitlemez), etkileşim ipucu,
     hız + nitro çubuğu, bildirim, film perdesi, dokunmatik joystick/düğmeler. Yuvarlak köşeli kutular koddan 9 dilimli sprite.
     Yazılar yalnız değişince yenilenir. Ölçek HudUI.Scale = dpi/160 (en az 1; CanvasScaler ConstantPixelSize) — CityMap.MiniRect
     ve TouchControls bununla hesaplar.
   - Menüler de uGUI (2026-12-21) → oyunda IMGUI kalmadı. Game/UiKit.cs: renkler, 9 dilimli sprite'lar, Btn (Normal/Primary/
     Ghost), MakeWindow (başlık + para + ✕, ScrollRect + RectMask2D), Row (başlık/alt yazı/çubuk/düğme), Swatches, Slide, Check.
     Game/MenuUI.cs (sıra 10): dükkanlar (ShopMenus.Title/Build), sinema, duraklatma (PauseMenu.Build, karartma). Durum değişince
     MenuUI.Dirty() → LateUpdate'te yeniden kurulur, kaydırma yeri korunur. Pencere içeriğe göre kısalır (önce kök layout, sonra
     içerik ölçülür; yoksa viewport genişliği 0 sayılır, metinler sarılıp yükseklik şişer). Bildirim kendi Canvas'ında (sıra 20),
     menü açıkken pencerenin üstüne (MenuUI.WinTop) taşınır. Game/MapUI.cs (sıra 15): büyük harita ekran boyutunda bir RT'ye
     CityMap.RenderBig ile çizilir (yalnız görünüm/waypoint/boyut değişince); Painter metinleri Painter.Collect listesine toplar,
     havuzdaki uGUI Text'lerle (Outline, Painter.Angle ile döndürme) gösterilir; lejant ayrı RT; sürükleme/tekerlek/iki parmak
     yakınlaştırma, 6 px'den az hareket = tıklama → waypoint. Test: menuler (düğmelere onClick ile basar).
   - Grafik ayarları (2026-12-21, Game/Gfx.cs; duraklatma penceresinde "GÖRÜNTÜ"): Kalite Düşük/Orta/Yüksek/Çok yüksek →
     MSAA 0/2/4/8, gölge çözünürlüğü Medium/High/VeryHigh/VeryHigh, mesafe 70/110/140/200 m, kademe 1/2/2/4, Düşük'te sert
     gölge ("Yüksek" eski sabit ayar; Bootstrap artık bunları kendisi koymaz). Kare sınırı 30/60/120/Sınırsız/VSync
     (targetFrameRate / vSyncCount). İkisi kayıtta (Save.gq = 2, Save.fps = 4 varsayılan; sıfırlamada korunur). Ekran (Tam
     ekran = FullScreenWindow / Pencere) ve çözünürlük adımı (Screen.resolutions, yenileme hızı farkı atılır) yalnız derlenmiş
     oyunda (testte de görünür); bunları Unity kendisi saklar. UiKit.Choice / UiKit.Stepper. Test: menuler (Düşük + 60 → MSAA 0,
     70 m sert gölge, 60 fps; geri), build testi (çözünürlük ◀ ▶).
     DİKKAT: build testi -screen-fullscreen 0 ile çalışır ve Unity çıkışta ekran modunu kayıt defterine yazar
     (HKCU\Software\DefaultCompany\AsfaltSehir, "Screenmanager Fullscreen mode_h3630240806" = 3 pencere) → testten sonra 1'e
     (tam ekran pencere) geri al, yoksa oyun sonraki açılışta pencerede açılır.
   - Banliyö ikiz evleri ve Sainsbury's (Unity'ye özel, 2026-12-21; World/ChunkManager.Suburb.cs). Banliyö = j ≥ 27
     (Brixton/Dulwich'in güneyi: Streatham, Norwood, Thornton Heath, Selhurst, Norbury, Croydon merkezi dahil) ve Fulham
     (i -24..-13, j 7..16: Craven Cottage ve Stamford Bridge çevresi); Putney/Roehampton/Wimbledon (i ≤ -15, j 17..26); Clapham (i -14..-9, j 20..26); Brixton/Streatham Hill (i -8..-2, j 22..26); simge yapılar ve Thames kıyı blokları aynı kalır. Göbek
     halkası binaları ve mews kavşak binaları da orada iki katlı. Orada sıradan bloklar (NormalBlock → SemiBlock: sırt sırta iki sıra, 3'er ikiz ev),
     cadde blokları (AveBlock → SemiAve: önce açılı caddeye, sonra ızgara sokaklarına bakan ikiz evler, sığmazsa bahçesiz arsa),
     göbek blokları (RbBlock, halka cephesi aynı kalır) ve mews sıraları iki katlı kırma çatılı evlere döner. İkiz ev: alt kat
     tuğla / üst kat sıva (bazen tamamen tuğla ya da sıva, sağ ev bazen başka renk), iki katlı cumba + küçük kırma çatı, dışta
     saçaklı kapı ve yol, ortak kırma çatı ve ortadaki baca, ön bahçe duvarı ya da çit, yan araba yolu, arka bahçe çitleri,
     kulübe/ağaç. Geo.Hip / Geo.OHip: kırma çatı. Frame: (u sokak boyunca, v içeri) yerel çerçeve, açılı caddelerde de çalışır.
     Sainsbury's Selhurst: Selhurst Park'ın (0,32) Whitehorse Lane (kuzey) tarafındaki blok (0,31); EXTRAS'ta alt listesiyle
     yalnız stada komşu bloklara konur. Otopark caddeye, mağaza stada bakar (SainsburysDir). Test: -asfaltShot <klasör> banliyo.
   - Futbol stadları gerçek ölçüde (Unity'ye özel, 2026-12-27; Core/CityLayout.cs SITES, World/ChunkManager.StadiumBuild.cs).
     12 stadın her biri 3×2 ile 5×4 blokluk bir alan (Site) kaplar; alanın içinden sokak geçmez, saha 105×68 m'dir. Stad
     ~7 m'lik dilimlere bölünür, her dilimi ortasının düştüğü blok kurar (Own): yük ve çarpışma bloklara dağılır.
     Stad taşımak ya da büyütmek: SITES satırını değiştir → python Tools/stadyum_alani.py (caddeleri alanda keser, çevre
     sokakları açar, çıkmazları onarır; CityData.json'a yazar, Tools/curve_avenues.js'ten SONRA çalışır, yinelenebilir) →
     node Tools/bake_landmarks.js ../sehir.html <klasör> → çıktıyı Assets/Resources/Landmarks'a kopyala (harita etiketleri ve
     durak adları SITES'tan okunur; Wembley kemerinin yeri unity_patches.js'te elle yazılıdır).
     RoadNet SiteH/SiteV/SiteNode: iç sokaklar kapalı. Peds: yayalar alanın çevresinde yürür, içine girmez.
     Her tribünün ortasında zemin seviyesinde tünel; tünel duvarları OBB. Yürünebilir zemin RectFloor / BowlFloor →
     ChunkManager.StadiumFloor(x,z,y); PlayerController yürürken GY yerine bunu kullanır, 0.8 m'den yüksek basamağa çıkmaz.
     Saha çimi doygun yeşildir (g ≥ 2.1·r): CityGround kuru leke/çiçek çizmez, Foliage öbek dikmez.
     Test: -asfaltShot <klasör> stadyurur [-stad k1,k2] (kaldırım → tünel → saha → tribün, duvar denemesi).
   - Otobüs şeritleri (Unity'ye özel, 2026-12-22; World/ChunkManager.Marks.cs, Traffic.BusLane). Hat güzergahlarının (BusData
     pts) düz, eksene hizalı parçalarından hangi ızgara parçasının hangi yanından otobüs geçtiği çıkarılır; o yana Londra usulü
     kırmızı asfalt (eksenden 2 m'den kenar çizgisine), iç kenarda kalın beyaz çizgi (kavşağa son 9 m kesik) ve şerit başında
     sürücüye doğru okunan "BUS LANE" yazısı (3×5 piksel yazı, 0,13 × 0,5 m). Trafik ekranda soldan akar: yazı sütunları
     kaldırımdan eksene doğru. Test: -asfaltShot <klasör> buslane / kampus.
   - University of London kampüsü (Unity'ye özel, 2026-12-22; World/ChunkManager.Campus.cs). British Museum'un kuzeyi:
     (0,-7) Senate House (kademeli Art Deco kule, ön cephe güneye), (-1,-8) UCL Wilkins (portik, kubbe, U avlu; doğuya),
     (-1,-7) SOAS ve Birkbeck, (1,-7) Gordon Square bahçesi ve Institute of Education. Bloklar LM'e "xuol_*" olarak
     RegisterExtras'ta eklenir; Russell Square kesikleri otomatik kırpılır. R4: 90°'lik dönüşlü yerel çerçeve.
   - Yeni hatlar (Unity'ye özel, 2026-12-22; Tools/unity_patches.js, yeniden pişirme: bake_city + bake_landmarks):
     hat 15 Metropolitan (derinlik -114; Aldgate → Liverpool St → King's Cross → z=-576 → Baker St → Finchley Rd → Neasden →
     Wembley Park), hat 16 Hammersmith & City (-138; Hammersmith → z=-448 Paddington → z=-640 Baker St/King's Cross (Met'in bir
     sokak kuzeyi) → Barbican → z=-384 Aldgate East → Whitechapel → West Ham), hat 17 South Western Railway (National Rail
     viyadüğü, y 9; Waterloo → Vauxhall (Victoria'nın üstü) → Queenstown Road (Battersea PS'nin batısı) → Clapham Junction).
     Güzergahlar nehir kıyısından (HWR 42) en az ~14 m uzakta; eski hatlarla aynı sokaktaki istasyonlardan kaçınır.
     Test: -asfaltShot <klasör> hatlar.
   - Vauxhall (SWR) peronları (unity_patches.js 'vauxhall kanopi' / 'vauxhall korkuluk'): beyaz beşik çatılı Viktorya kanopisi
     (ince şeritlerle eğim, sırt başlığı ve ışık şeridi, kafes makaslar, konsollu kolonlar, saçakta testere dişli valance,
     alın üçgenleri), dış yanda perde duvar yerine alçak duvar + beyaz korkuluk; tabelalar kanopiden askıyla sarkar, arkaları
     koyu panel. Test: -asfaltShot <klasör> vauxhall.
   - Waterloo terminali (Unity'ye özel, 2026-12-22; World/ChunkManager.Waterloo.cs, (1,12) bloğuyla kurulur). Çevre bloklar dolu
     (Old Kent Road, St George's göbeği, Underground girişleri) olduğundan sokak koridorunda: x 22–115 arası 4 açıklıklı dişli cam
     tren holü (kaldırım kenarında çelik kolonlar, kafes makaslar, ışık şeritleri; güney kaldırımındaki perona çıkış merdiveni
     x 83–101 boş bırakılır), x 115–140 arası sokağın üstüne köprü gibi oturan Portland taşı baş bina (kaldırım köşelerinde 4
     kolon, yaya geçitlerinin dışında), doğu cephesinde Victory Arch (kemer + yelpaze cam, çift sütunlar, attika yazısı,
     Britannia), perona bakan batı yüzünde kalkış panosu. Test: -asfaltShot <klasör> waterloo.
   - Yükseltilmiş istasyon merdivenleri yolu kapatmıyor (Unity'ye özel, 2026-12-22; unity_patches.js 'merdiven yeri', 'limehouse').
     JS merdiveni yalnız al ∈ {±4, ±10, 0, ±14} dener; kavşak üstündeki istasyonlarda hepsi kesişen yola düşüyor ve merdiven
     {al:4, lat:RW+1.5} ile yolun ortasına konuyordu (Queenstown Road, Vauxhall, Brockley, Honor Oak Park, Forest Hill, Crystal
     Palace, West Croydon, Canary Wharf DLR). Aday listesine 18–30 eklendi (üst uç pu = al-h-.7 peronda, |pu| ≤ HL-2). Limehouse
     (DLR) açılı caddenin kavşağında hiç yer bulamıyordu → istasyon x 720 → 680. Rotherhithe ve Norwood Junction hâlâ yedek
     konumda ama orası yolu kaldırılmış yaya alanı (yol değil). Bu yamayla bake_city.js'teki kırık da düzeldi: Vauxhall yamaları
     kısa kaynakta yoktu, artık bake_city için isteğe bağlı (city).
     Rotherhithe/Canada Water (V9,10–11) ve Norwood Junction (H4–5,31) altındaki sokak RAILC (ray kümesi: Norwood'da Southern'in
     zemin rayları viyadüğün altından geçer): taş döşeli yaya alanı, kemer altı barlar, çitli ray koridoru — görsel olarak tutarlı,
     değişiklik gerekmedi. Test: -asfaltShot <klasör> kavsakist (havadan ve yerden görüntüler).
   - GPS rotası (Unity'ye özel, 2026-12-22; Game/Gps.cs). Waypoint konunca araç yolu ağında en kısa rota: açık ızgara parçaları
     (!HClosed/!VClosed, trafiğin SegOpen'ı), açılı caddeler (uçları ızgara düğümü, yaya kısmı ±6 m hariç), Tower Bridge → Tooley
     Street bağlantısı (Traffic.LINKS). Kenar tabanlı Dijkstra: dönüş başına 24 m ceza (ızgarada eşit rotalardan az dönüşlüsü,
     yeniden hesapta titremez), kavşakta U dönüşü yok, arabadayken ilk kenarda arkaya gitmek +90 m. Başlangıç/hedef en yakın yol
     noktasına oturur. Oyuncu rotadan 22 m saparsa yeniden hesaplanır (en çok 0,6 sn'de bir); geçilen kısım atılır. Büyük ve mini
     haritada koyu kenarlı pembe çizgi (rota yoksa eski kesikli kuş uçuşu çizgi), göstergede ve harita etiketinde yol boyu kalan
     mesafe (Waypoint.DistText). MapUI rota değişince (Gps.Version) yeniden çizer. ~7650 yönlü kenar, hesap ~2,7 ms.
     Test: -asfaltShot <klasör> gps (300 rastgele rota yol dışına çıkıyor mu, harita/sapma görüntüleri, düzeltilen istasyonlar).

### Ray altı yaya şeritlerine bollard (Unity'ye özel)
- Viyadük altındaki kapalı ama RailAH olmayan (düz kaldırım) H/V segmentleri açık bir kavşağa çıkıyorsa, ağızlarına 1,55 m aralıklı siyah bollard dizisi konur (`ChunkManager.EndBollards`, `NodeOpen`). Yol artık kaldırıma "akıp bitmiyor". Zebra çizgileri T kavşağının öbür kollarında olduğu için doğru yerdeler. Rng kullanılmaz, determinizm korunur. Örnek: Norwood Junction'ın batısı (H4,31).

### Tramlink: Wimbledon ↔ West Croydon (Unity'ye özel)
- `Vehicles/Tramlink.cs`: güzergah Wimbledon (-19,28) ile Croydon (3,36) arasındaki ızgara düğümleri üzerinde Dijkstra ile bulunur. İki uçta blok döngüsü vardır. Hat ~4 km, 16 peron (her yönde 7 ara durak ve 2 uç), uzunluğa göre 3–9 tramvay (şu an 6).
- Tramvay 3 gövdeli bir `Car`'dır (`bl=true`, `tram=true`). Traffic onu sürmez (`if (!c.tram) BusStep`), Tramlink.Step sürer: durakta 12 sn (uçta 20 sn) bekler, virajlarda yavaşlar, önündeki aracı bekler.
- Raylar şeridin ortasındaki iki bant ve oluktan oluşur. Durak: hissedilebilir şerit, sundurma, TRAM ve ad tabelaları.
- Oyuncu (`PlayerController.Tram.cs`): peronda kapısı açık tramvay varken E ile biner (₺3), yolculukta kamera dışarıdan izler (ms="tram"), durakta E ile iner. Ses: elektrik motoru uğultusu. Harita: yeşil hat, T simgeli duraklar, lejant girişi.
- Test: `-asfaltShot <dir> tramvay` (hat yol dışı 0/2016 örnek, binme/inme, ücret, uç döngüleri, Norwood bollardları).

### Metro vagonu: açık kapıdan içerisi, peron kamerası (Unity'ye özel)
- Eskiden gövde dolu bir kutuydu ve kapı boşluğunda düz bir ışık paneli vardı; kapılar açılınca içerisi yerine bej bir yüzey görünüyordu. Artık gövde içi boş bir kabuk: yan yüzler yalnız dışa bakıyor, kapı boşlukları (z ±3 ± .92, y -1.4….9) gerçekten açık (`Metro.CarSegs`, `Side`).
- Kapı boşluğundan görünen hafif vagon içi (`LiteInterior`) hat başına tek bir mesh: zemin, tavan, unlit tavan lambaları, iç duvar ve karanlık pencereler, koltuklar, sarı direkler, uç duvarlar. Hat rengi şerit de tam genişlik kutu yerine iki yan şeride döndü. Bu nesne binilen vagonda gizlenir ve yerine tam iç (`Interior`) gelir.
- Peron kamerası (`CameraRig`, platform dalı): oyuncunun bulunduğu yanda gelen ya da duran vagonların gövdesine girmez (`platLo`, yumuşatılmış sınır, hareketli trende 12 m önden). Eskiden raydan yana dönük durunca tren kamerayı içine alıyor, ekranı gövde kaplıyordu.
- Test: `-asfaltShot <dir> kapi`.

### Tramvay kapıları ve içi (Unity'ye özel)
- `Tramlink.SectionMesh`: gövde metro vagonundaki gibi içi boş. Duvarlar ince levha, kapı boşlukları (z ±2.3 ± .7, y .78…2.8) açık. İçeride zemin, tavan, iç duvar ve pencereler, koltuklar, yeşil direkler ve tutamak borusu, sarı eşik var. Tavan lambaları ışıksız malzemeyle ayrı bir nesne.
- Kapı kanatları ayrı nesne (`Unit.leaves`, gövde başına 8 kanat). `Doors()`: durduktan .6 sn sonra yalnız peron yanındaki kanatlar kayarak açılır, kalkıştan 1.6 sn önce kapanır (`Unit.door`, `dwT`). Binme ve inme ancak kapılar açıkken mümkün (`door > .6`).
- Kamera çarpışması tramvay gövdelerini de tanır (`CameraRig`, otobüs denetiminin yanında). İnişte kamera peron boyunca yandan bakar.

### Imperial College London, South Kensington (Unity'ye özel)
- `World/ChunkManager.Imperial.cs`: Royal Albert Hall (-10,1) ile Natural History Museum (-9,2) arasındaki aday bloklardan (`IMPERIAL_AT`) ilk uygun olana kurulur. Uygunluk: sıradan blok, dükkânsız, istasyon kesiksiz, başka simge yok. Şu an blok (-10,2) seçiliyor.
- Queen's Tower (~89 m): taş gövde, köşe payeleri, kat silmeleri, kemerli çan katı, köşe kuleleri, bakır kubbe ve fener. Queen's Lawn (çim, yollar, ağaçlar, banklar). Arkada Sherfield Building (beton ve cam, pilotili). Doğuda camlı, beyaz kanatlı ana giriş ve IMPERIAL tabelası. Haritada "Imperial College London" etiketi var.
- `RegisterExtras` → `RegisterImperial`, `BuildExtra` → `ImperialExtra`. Rng kullanılmaz. Test: `-asfaltShot <dir> imperial`.

### Kıvrımlı caddeler (Unity'ye özel, 2026-12-26)
- Çapraz cadde ve ara sokakların 247'si (264 düz caddeden) gerçek Londra sokaklarının kıvrımıyla büküldü; 17'si engel yüzünden düz kaldı. 64 m'lik ızgara sokakları, otobüs/tramvay hatları ve simge yapılar yerinde.
- Kaynak: OpenStreetMap (© OpenStreetMap katkıcıları, ODbL; oyun yayımlanırsa atıf gerekir). Biçimler `Tools/london_shapes.json`, üreteç `Tools/curve_avenues.js`. Aynı adlı ana cadde önce kendi gerçek eğrisini dener, ara sokaklar Londra'dan parçalar alır. Sapma sokak boyunun %7–13'üne ölçeklenir, en çok 30 m.
- **bake_city.js caddeleri yeniden düz yazar.** Ardından: düz veriyle `-asfaltShot <klasör> kivrimveri` (engeller.json), sonra `node Tools/curve_avenues.js bend <düz CityData> <klasör>/engeller.json Assets/Resources/CityData.json`.
- Uçlar, başka caddenin bağlandığı düğümler ve tek kollu düğümler sabit. İstasyon, simge yapı, park, dükkan, ray, göbek, su ve durak alanlarına girilmez.
- Kurulum: `AveBlock` cadde uzaklığını `SegField` ile hesaplar (blok başına ~20 parça); caddenin kesmediği blok düz kareyle kurulur. Bordür `WalkMask.Edge` ile hücre basamağı olmadan çizilir.
- Test: `-asfaltShot <klasör> kivrim` (asfalta düşen engel, kurulum süresi, görüntüler). Düz halde de 3 engelli nokta vardı, sayı değişmedi.

### Sokak düzeyi yenilemesi (Unity'ye özel, 2026-12-26)
- **Zemin** (`CityGround.shader`): asfaltta agrega kabartması, dikdörtgen kazı yamaları ve zift derzi, çatlak, yağ lekesi, tekerlek izi, sıyırma açısında gök yansıması; kaldırımda şaşırtmalı 90×60 cm taş (kırık/değiştirilmiş taş, sakız, yosunlu derz); boyada aşınma. `uv.y` işaretleri: 3000 granit bordür, 4000 hissedilir zemin, 5000 kirli oluk (`Geo.KerbQuad`, `KerbPiece`). Mesh'lerde teğet olmadığından kabartma ışık fonksiyonuna `Bump` ile girer. `_Mode` 2 = şerit işaretleri.
- **Eşya** (`CityProp.shader`, köşe alfası = yüzey türü): modeller `ChunkManager.StreetProps.cs`, yol kenarı ve park cepleri `ChunkManager.Kerb.cs`, kaldırım yuvaları `ChunkManager.Street.cs`. Blok başına üç mesh: `esya`, `ufak esya` (125 m'den sonra çizilmez), `yazi` (90 m; `SignAtlas` harf dokusu). Yerleşim `Geo.TH` ile konumdan türer, blok `Rng`'si tüketilmez. Marka ve ızgara sokağı adları uydurma; caddeler kendi adını taşır.
- **Metal** (`CityProp.shader`, 2026-12-27): çelik, galvaniz, krom, altın ve jant renkleri `Met(...)` ile tanımlanır; `Geo.ToMesh` bu köşe renklerini tanıyıp `uv1 = (−100 − tür, ton)` yazar, gölgelendirici F0'ı `METAL` tablosundan alır (köşe düzeni 60 bayt kaldı). Mesh uv1 taşımıyorsa Unity 0 değil uv0 verir: −100 kaydırması bunun için. `CityOut.F0` renklidir; `EnvGround`/`EnvSoft` ve `LampEnv` yalnız metalde etkilidir, metal olmayan yüzeylerin hesabı değişmedi. Yeni metal eklerken `Hx` yerine `Met` kullan; `Mul2` ile türetilen renk ayrıca kaydedilmeli.
- Malzeme testi (build): `-asfaltBuildShot <klasör> -asfaltMalzeme` (sabit adımlı görüntüler, sürümler piksel piksel karşılaştırılabilir), `-olc` ile kare/işlemci/ekran kartı süresi (`enableFrameTimingStats` 1 olmalı; projede 0, yalnız test kopyasında aç).
- **Taranmış malzeme kütüphanesi** (`Pbr.cs`, `CityPbr.cginc`, 2026-12-27): CC0 taramalar (Poly Haven, ambientCG; `Resources/Pbr/LISANS.txt`) üç `Texture2DArray`'dedir: renk (BC7), normal (BC5), maske (BC7: pürüz, AO, yükseklik, 1−metallik). 13 katman yüklenir (52 MB); 9 malzeme `Assets/PbrYedek`'te bekler, build'e girmez. Bütün şehirde (`Pbr.Zone` sınama için daraltılabilir), Düşük kalitede kapalı. Doku kendi ortalamasına bölünüp çarpan olur, bina renkleri değişmez. Tekrar: tuğlada her 8 sıra (`PbrBrick`; dokuların alt kenarı derze hizalı), her taş/plaka/bordür dokunun başka yerinden alınır, desensiz yüzeyde `PbrFree` gürültüyle yer değiştirir. Örnekleyici `_DetTex` ile ortaktır (sınır 16, en çok 13 kullanılıyor); yeni doku eklerken aynı örnekleyiciyi kullan. Malzeme eklemek: `Tools/pbr_kutuphane.py` listesi + `Pbr.Order` + `P_*`.
- Malzeme karşılaştırması (build): `-asfaltBuildShot <klasör> -asfaltPbr <görüşler.txt> [-olc]` (`PbrTour.cs`: aynı karede kapalı/açık görüntü ya da dönüşümlü ölçüm). `-pbrKapali`: dokular hiç yüklenmez.
- **İşaretler** (`ChunkManager.Marks.cs`): sarı orta çizgi yerine kesik beyaz; bordürde çift sarı; `Signalled` kavşakta noktalı geçit + dur çizgisi, ötekinde zebra + zikzak + Belisha küresi. Trafik sağdan akmaya devam eder.
- **Park etmiş arabalar** durağan geometridir (`Col.car`), `Cars.all`'da değildir: trafik onlar için durmaz, oyuncu çarpar, binilemez. `BayOn`/`AveBay` hat güzergahı, durak, istasyon girişi, viyadük, köprü, dükkân ve kavşak yakınına cep koymaz.
- **Trafik ışıkları** sürekli sarı yanar: yapay zekâ ışığa uymuyor, kırmızıda geçen araba görünmesin diye faz döngüsü yok.
- Eşya konurken boş kalması gereken yaya çizgisi: blok kenarından 1,5 m içeride (`Peds.PE`).
- Test: `-asfaltShot <klasör> esya` (bütün şehirde şerit, otobüs hattı, yaya çizgisi üstünde çarpışma kutusu; kurulum süresi), `esyafoto` (gündüz/gece görüntüler). `kivrim` yol kenarındaki park etmiş arabaları engel saymaz.

### Bina mimarisi (Unity'ye özel, 2026-12-26)
- Blok kurucuları (`Terrace`, `AveBlock`, `RbBlock`, `Mews`, `NormalBlock`, `Downtown`) yalnız arsa verir (`AddB`); `Arch()` blok sonunda üslup, kat yükseklikleri, cephe geri çekmesi ve çatı seçer. Seçimler `Geo.TH` ile konumdan türer, blok `Rng`'sinin tüketim sırası korunur (JS'in 1–2 dev kulelik merkez blokları hariç: onların yerine `Downtown`).
- **Üsluplar** (`ChunkManager.Arch.cs`, `STY` ölçü tablosu): Georgian, sıvalı (Belgravia), Viktorya, tuğla apartman, Portland taşı, depo, savaş sonrası, çağdaş, ofis; kulelerde cam, prekast, konut. `Zone` semt karakterini, ~18 m'lik gruplar komşu evlerin üslubunu belirler; altıda biri araya girmiş farklı yapı. Dar arsada kat sayısı sınırlı.
- **Cephe türleri**: sokak / avlu / komşuya yaslı (`BFace.kind`). Sokak cepheleri iki kez üretilir (`Chunk.det` kapanışları, `Dt.near`): uzak hali blokla, yakın hali (gerçek pencere boşluğu, denizlik, söve, cumba, balkon, kapı, ön bahçe) blok `NEARM` = 78 m'den yakınken kurulur, `FARM` = 100 m'de sökülür (`UpdateDetail`, karede en çok bir blok).
- **Malzeme** `CityFacade.shader` (`FacGeo` mesh'i): duvar (köşe alfası = tuğla/sıva/taş/beton/metal/derzli sıva), pencere (doğrama tipi + camın arkasında derinlikli oda), giydirme cephe. `CityRail.shader`: parmaklık (clip). Pencere tohumu gölgelendiricide yuvarlanır, yoksa karıncalanır.
- Çarpışma kutusu arsanın tamamıdır: geri çekilmiş cephenin önündeki bahçeye/avluya girilmez. `Col.h` üslubun gerçek yüksekliğine düzeltilir.
- Simge yapılar, kampüsler ve ek yapılar hâlâ eski `CityWall` dokusunu kullanır.
- Test: `-asfaltShot <klasör> mimari0` / `mimari1` (semt türlerine göre görüntüler, iki yarı aynı anda koşabilir).

### Semte göre kütle düzeni (Unity'ye özel, 2026-12-30)
- `ChunkManager.Massing.cs`: `Arch()`'ın üslup, kat sayısı, çatı ve üst kat kararlarına semt kuralı uygular. Kurallar `RULE` tablosunda, sınırlar `Quarter(i, j)`'de (City, Soho, Westminster, Chelsea, nehir kıyısı). Arsalar, yollar ve `Rng` sırası değişmez; seçimler `Geo.TH` tuzları 1101–1120. Kuralı olmayan bloklar eskisiyle birebir aynıdır; `MassingOn = false` bütün şehri eski haline döndürür (blok kurulmadan önce).
- **City**: Viktorya evlerinin bir bölümü ~18 m'lik gruplarla taş/ofis/çağdaş yapıya döner (tarihî yapılar kalır); uygun çağdaşta 1–3 kademe, camlı kulelerde 2–4 (`TierTower`). **Nehir**: uygun çağdaşların ~%35'i kademeli, derin teras nehre bakar. **Westminster / Chelsea**: ortak saçak ve daha çok mansart, kademe yok. **Soho**: ±1 kat, bitişik evlerde tek tük dar arka kanat (`RearWing`).
- Sınırlar: geri çekme derinliğin %8–18'i, en az 1,5 m; üst hacim en az 6,5 m; ortak duvarda çekme yok. Komşusuz dar bina yükselmez (yoksa meydanda ince kule gibi durur). St Paul's ve Tower of London'ın 130 m çevresinde yükseltme 6 katla sınırlı.
- Kademe: `Split` binayı alt gövde ve üst hacimlere (`Bld.upper`) ayırır; hepsi bloğun birleşik mesh'lerine girer, her hacmin kendi `Col` kutusu vardır. Cephe dört yüzlü dikdörtgene bağlı olduğundan L/U plan desteklenmez.
- Ölçüm (RTX 4060 Laptop, 1600×900, kalite 2, 22 kamera, dönüşümlü üçer koşu): ortalama 8,94 → 9,05 ms, çizim 1664 → 1687, üçgen 1,53 → 1,56 M. `west_orta` görünümü her koşuda ~0,75 ms yavaş, nedeni bulunmadı.
- Test: `AsfaltSehir.exe -asfaltBuildShot <klasör> -asfaltKutle` (`-gorselsiz`: yalnız ölçüm; `Test/MassTour.cs`).

### Semte göre çatılar (Unity'ye özel, 2026-12-31)
- `ChunkManager.Roofs.cs`: ortak duvarla bitişen uyumlu evler bir `RoofRow` olur; çatı tipi, eğim, mahya sayısı ve kaplama sıra başına bir kez seçilir. `EaveFit` aynı kattaki komşuların saçağını eşitler, mahya sıranın ortak derinliğinden (`dn`) gelir. Seçimler `Geo.TH` ile yapılır, blok `Rng` sırası değişmez.
- Hedef dağılım (mansart/beşik/diğer; kota değil, uygunlukla dengelenir): Westminster 55/25/20, Soho 35/50/15, Chelsea 30/60/10, City 25/20/55. Modern bina, depo ve kuleler tarihî çatı almaz.
- Mansart altı ~69°, üstü 16–19,5°; beşik 30–37,5°, derin evde çift mahya. Bacalar bütün mahyalar bilindikten sonra konur (`PartyStacks`): alçak komşunun tarafına geçer ya da en çok 3,2 m uzar.
- Geri dönüş: `ChunkManager.RoofsOn = false` ya da `-eskicati`; 1229 blokta eski kodla bit bit aynı.
- Bilinen kalanlar: aynı sıradaki 961 çiftin 16'sında 30–63 cm mahya basamağı, 3800 bacanın 40'ı yüksek komşunun mahyasına göre alçak.
- Ölçüm (RTX 4060 Laptop, 1600×900, kalite 2, 20 kamera, dönüşümlü üçer koşu): 8,78 → 8,84 ms, çizim 1857 → 1843, üçgen 1,553 → 1,569 M.
- Test: `cati_sayim` (sayım ve geometri denetimi), `cati_ozet` (mesh özeti), `AsfaltSehir.exe -asfaltBuildShot <klasör> -asfaltCati <kamera dosyası>` (`-gorselsiz`: yalnız ölçüm).

### Işık ve atmosfer (Unity'ye özel, 2026-12-26)
- Proje **Gamma** uzayında ve Built-in RP'de kalır (arayüz ve köşe renkleri değişmesin diye); dünya ise doğrusal ve HDR hesaplanır. Şehir gölgelendiricileri renkleri gamma'da karıştırır, en sonda `CityShade` (`CityLight.cginc`) doğrusala çevirip ortamı ve yansımayı ekler, güneşi/lambaları `LightingCity` (GGX) hesaplar. Ekrana `CityPost` çevirir (pozlama → AgX → hafif renk düzeni). Yeni gölgelendirici `CityLight.cginc`'i kullanmalı; doğrusal HDR yerine gamma renk yazarsa soluk görünür. Işıksız yüzeyler `ToLin(renk) * _CityUnl`.
- `Atmosphere.cs` (kamerada; sokakta `Street`, içeride `Indoor`, ikisini de `DayNight` çağırır): güneş rengi, altı yönlü ortam ve pozlama tek saçılma formülünden. Formül C# (`SkyRad`) ve `CityAtmo.shader`'da (`Sky`) iki kez yazılıdır, birlikte değişmeli.
- **Dolaylı ışık**: blokların ve simge yapıların çarpışma kutularından 640 m / 512² yükseklik haritası → güneş gölgesi yüksekliği, göğün görünen payı, duvardan/zeminden seken güneş (1, 7, 16, 34 m dilimleri). Camlar ve arabalar binaları aynı haritada ışın yürüterek yansıtır. Yükseklik haritası bloklar değişince, ışık haritaları güneş 0,5° kayınca yenilenir.
- **Gölge**: `CityShadow.shader` yerleşik ScreenSpaceShadows'un yerine çalışma anında takılır (PCSS + temas gölgesi), çıkışta geri alınır. Gölge mesafesinin ötesinde yükseklik haritası gölgesi.
- **Bulutlar** 1024² kubbeye karede bir karo (32 karede bir tur) çizilir; saat 4°'den fazla sıçrarsa hepsi o karede. Bulut gölgesi `_CloudP.w`.
- Lamba ve far şiddetleri `Atmosphere.Exposure`'a bölünür. Düşük kalitede kovuk karartması, PCSS ve temas gölgesi kapalıdır.
- Test: `isik0` / `isik1` (altı yer, farklı saatler), `isikhiz` (dört kalitede kare süresi).

### Şehir yaşamı (Unity'ye özel, 2026-12-26)
- **İnsan modeli**: `Player/Look.cs` görünüş ve kombin (roller: any, biz, work, cour, keep, tour, kid, jog, old), `Player/PersonMesh.cs` 11 kemikli tek mesh (iki ayrıntı düzeyi), `CityPerson.shader` kumaş/deri/ten. Mesh'ler ortak havuzdan gelir. `Person.Tier(uzaklık)` 26 / 42 / 135 m'de sadeleşir. Pozlar: `Phone`, `Drink`, `Talk`, `Photo`, `Work`, `Busk`, `Ground`, `SitLive`, `Ride`.
- **Araçlar** (`ChunkManager.CarModel.cs`): park eden, trafikteki ve oyuncunun arabaları aynı `CarGeo` üreticisini kullanır (11 tür, `CARS`). Hareketli araçta boya, ayrıntı, far, stop ayrı mesh'tir; tekerlekler `Car.Sync`'te yola göre döner. Çarpışma ölçüleri ve sürüş değişmedi. Firma adları uydurmadır.
- **Yerler** (`ChunkManager.Life.cs`): blok kurulurken eşya ile o eşyayı kullanan kişinin yeri (`Spot`: poz, rol, saat aralığı, doluluk) birlikte bırakılır. Dükkân önündeki mal tabeladaki addan çıkar (`ShopGoods`); park cebi sahneleri `BayScene` (yol çalışması, kiralık bisiklet, motosiklet, moloz, nakliye, teslimat); pazar `Stall`; park `ParkDetail`; sokak ağacı `TreeStreet`; kaldırım hikâyeleri `Stories`. Yerleşim `Geo.TH` ile konumdan türer, blok `Rng`'si tüketilmez, bordürden 1,5 m'deki yaya çizgisi boş kalır. Yaya sokağında tezgâh ve bank dışında ±1,5–2,5 m yürüyüş şerididir.
- **Çalışma zamanı** (`Vehicles/Life.cs`): 70 m içindeki yerler saate göre dolar (en çok 64 kişi). Kimse ekranda belirmez: değişiklik görüş dışında olur, ışınlanınca hepsi birden dolar. Durakta bekleyenler otobüse biner, inenler `Peds.Adopt` ile yayalara katılır, durak yoldan geçenlerle yeniden dolar (`Peds.Take`).
- **Yayalar** (`Vehicles/Peds.cs`): en çok 150 (`Busy` saat eğrisi), çiftler, çocuklu, köpekli, koşucu. Köşede çizili geçitten karşı bloğa geçerler (`ChunkManager.PedCross`); asfalttaki yayalar `Peds.Crossers`'tadır, araçlar onlara durur ve "hayalet" geçişi onlar için çalışmaz. Trafik ışığı hâlâ yok sayılır.
- **Bisikletliler** `Car.bike`: trafiğin rota sistemini kullanır, şerit ortasından 1,05 m kenarda çizilir; arabalar arkasında yavaşlar, ~3,5 sn sonra sollar. Binilemez.
- Test: `yasam0` (yer denetimi + görüntüler), `yasam1` (geçit, durak, bisiklet davranışı), `yasam2` (akşam/gece ve genel sokak), `insan`, `arac`.

### Görsel kalite turu (Unity'ye özel, 2026-12-26)
- **Bitki** (`World/Foliage.cs`, `Geo.cs`, `CityTree.shader`): yaprak dokusu (1024², dört hücre) açılışta hesaplanır; ağaç, çalı ve çit bu dokudan yaprak kartlarıyla kurulur (`Geo.Crown/Leaves/Hedge/Bush`), üç ayrıntı düzeyi (`ToObjectLod`). Oyuncunun çevresinde dikili çim öbekleri: 16 m karolar, 46 m'ye kadar; kalite 1'de 26 m, kalite 0'da kapalı. Öbek yalnız blokların üst yüzey haritasında çim olan yerde çıkar (`Mask`). Çim tonu `CityLawn.cginc`'te zeminle ortaktır.
- **Yüzey dokuları** (`World/Surface.cs`): `_DetTex` (taş yüksekliği, ince tane, taş parlaklığı, yumuşak gürültü) ve `_DetN` (iki normal) açılışta hesaplanır, mip'li ve eğik süzmelidir. Asfalt, boya aşınması, granit bordür, kaldırım taşı, tuğla ve taş cephe kullanır. Yeni ince ayrıntıyı `hash12` ile piksel piksel değil bu dokulardan alın.
- **Simge yapılar** (`ChunkManager.Monuments.cs`): Parlamento, Big Ben, Victoria Kulesi, Westminster Abbey ve St Paul's'ün pişirilmiş kutularının 5 cm önüne gerçek cephe geometrisi (`x.det`: uzak/yakın). Çarpışma kutuları değişmedi. Öteki simge yapıların düz duvarlarına `CityGround.shader` renge göre malzeme verir: kesme taş, tuğla, yansıtan giydirme cam. `CityOut.N2` ışığın kullanacağı dünya normalidir; teğetsiz mesh'te `o.Normal` yazmayın.
- `LmGround` derinlikte geriye itilir (`_Off`): rıhtım yolu blok kaldırımıyla aynı düzlemdedir, titreşiyordu.
- **Düzlemsel yansıma** (`PlanarReflection.cs` karar + `.Quality` ayarlar, `.Planes` görünen düzlem, `.Render` kamera/doku/çizim; `CityPlanar.cginc`, 2026-12-27): ana kameranın `OnPreCull`'ında aynalanmış ikinci kamera sahneyi doğrusal HDR dokuya çizer (yatırılmış yakın düzlem, `GL.invertCulling`, gök boş/alfa 0). İki yuva: **su** (`_PlanarTex`, Thames ve doklar, y = WY) ve **zemin** (`_PlanarTexG`; öncelik müze zemini > ıslak sokak y = 0 > görünen en yakın gölet). Su düzlemi `NOREFL` (4) katmanında olmalı. Aynı yükseklikteki yüzeyler tek çizimi paylaşır; düzlem görünmüyorsa çizilmez.
  - *Kalite* (`PlanarReflection.Levels`; `Save.yan`, duraklatma penceresinde "Yansımalar"; 0 = oyun kalitesine göre, Düşük oyunda kapalı): çözünürlük payı, saniyede en çok yenileme (Düşük 20, Orta 30, Yüksek 60, Çok yüksek her kare), görüş, ufak eşya ve ortak model uzaklıkları, düzlem sayısı.
  - *Yenileme* (`Plan`): beklenen karelerde doku, çizildiği anın kamera matrisiyle (`_PlanarM/_PlanarMG`) okunur; kamera 2,5° ya da 0,5 m oynadıysa beklenmez. İki yuva aynı kareye denk gelirse biri bir kare bekler.
  - *Katmanlar*: `NOREFL` (4) yansımaya girmez (su, dikili çim, yol ve şerit: yalnız yukarıdan görünürler); `SMALL` (10) yalnız `Level.ufak` metreye kadar (yazı, ufak eşya, parmaklık, yaya). Yeni küçük nesne eklenirse `SMALL` verilmeli.
  - *Ortak modeller*: `Instancing` yansıma için ayrı ve daha sade bir liste seçer, yalnız yansıma kamerasına çizer; aynada ~3 pikselden küçük olanlar atlanır.
  - *Doku ömrü*: "Kapalı"da hemen, 10 sn kullanılmayınca kendiliğinden bırakılır; boyut değişince yeniden kurulur.
  - *Tutarlılık*: yansıma çizilirken `_PlanarMir` (1, düzlem) açıktır; `CityHaze` yalnız yüzey–cisim arasının pusunu ekler (göz–yüzey arasını yüzey ekler), yaprak kenarı alfayla çarpılır. Yansıma dokusunda alfa "gök buradan görünmez" demektir: yarı saydam gölgelendirici alfayı ayrı karıştırmalı (`Blend …, One OneMinusSrcAlpha`). Doku ekrandan geniş çizilir (`OVER`) ve `Level.aa` ile yumuşatılır. Güç ayarı yansımayı kaynağından parlak yapamaz.
  - *Yüzey ayarları*: `PlanarReflection.Surfaces` (güç, pürüz, bulanıklık, karışım) → `_PlanarS`; sıra `PS_` sabitleriyle aynı. Malzeme `PlanarGround(...)` çağırır, sonuç `PlC/PlW/PlK` ile `CityIndirect`'in ayna terimine çevre olarak girer: F0, Fresnel, pürüz ve AO malzemenin kendisinindir. Pürüz > .62 yansıtmaz.
  - *Islak zemin* (`Save.wet`, `_CityWet`, duraklatma penceresinde "Zemin": Kuru/Nemli/Islak; varsayılan Kuru, hiçbir şeyi değiştirmez): `CityGround` sonunda koyulaşma + su filmi + birikinti; `CityProp` yere gömülü kapaklar. Köprüde düzlem tutmaz, yalnız gök yansır.
  - *Gölet*: `CityGround` su mavisi yatay yüzeyi köşe renginden tanır; `PlanarReflection.Blue` aynı kuraldır, birlikte değişmeli.
  - *Cilalı zemin*: `CityLit._Planar` (6 mermer, 7 ahşap); müze zemini ayrı mesh ("zemin"). Bina camları bilerek dışarıda: her cephe ayrı düzlemdir, `CityEnv` sürer.
  - Test (build): `-asfaltBuildShot <klasör> -asfaltPbr <görüşler.txt> -yansima [-olc] [-kalite n] [-ykalite n] [-hz x] [-bayat derece metre] [-titre] [-denetim] [-omur] [-dalga x]`; dosyada `islak 0–2`, `yansi yüzey güç pürüz bulanıklık karışım`. `-dalga 0`: durgun su, geometri denetimi.
- **Su** (`CityWater.shader`): altı katman dalga; piksele sığmayan katman pürüze geçer. Kıyı ve köprü yan yüzleri su çizgisine doğru yosunlu taş.
- **Işık**: gündüz güneşi ×1,22, gündüz pozlaması artırıldı, görüş 560 → 820 m, bulutlarda çoklu saçılma payı yükseltildi.
- Test: `gorsel0` / `gorsel1` (sabit görüş noktaları; `ASFALT_KARE=su,bigben` ortam değişkeni yalnız o kareleri çeker).
- **Oyun işaretleri**: dükkân ışık sütunu kaldırıldı, giriş halkası ince ve 22 m'den yakında görünür; cephede dükkân rengi `Trade()` ile solgunlaşır (arayüz ve harita parlak rengi kullanmaya devam eder). Evin kapısı, posta kutusu ve levhası gerçek ölçüde. Tuş yardımı 10 sn sonra kaybolur, liste Duraklat menüsündedir.
- **Asfalt**: `_DetTex` ölçeği 1,9 (~5 mm tane); 23–31 m'lik yeniden serim boyları ve zift dikişi; kırmızı otobüs şeridi tekerlek izinde griye aşınır.
- **Ağaç taçları** daha çok ve küçük topaktan, ışık tacın bütününe göre; çatal alçakta, dallar görünür. `agaccarp` gövdeyi taban köşesinin UV.x = 2,5 işaretinden bulur: `Geo.Trunk` taban AO'su değişirse test de değişmeli.

### Bisikletliye çarpma (Unity'ye özel, 2026-12-26)
- `Vehicles/BikeFall.cs`: bisikletli oyuncunun arabasını ve sürdüğü otobüsü itmez (`Car.RunOver`); 1 m/sn'nin üstünde çarpınca düşer, ~7 sn'de kalkıp yoluna döner. Çarpışma, bisikletin çizildiği yere (şerit ortasının 1,05 m sağı, `BikeAt`) göredir. Trafik düşenin arkasında bekler (`Traffic.FallenAhead`). Test: `bisiklet0` / `bisiklet1`.

## Kurallı yerleştirme ve GPU instancing (Unity'ye özel)

**Neden:** eşya zaten kuralla konuyordu ama her blok aynı bankı, ağacı, arabayı yeniden üretip kendi mesh'ine gömüyordu. Artık model bir kez üretilir, blok yalnız yerini tutar.

- `Instancing.cs`: model kitaplığı + blok yerleşimleri (`Chunk.ins`). Blok → 16 m hücre → örnek sırasıyla görüş alanı elemesi, uzaklığa göre ayrıntı düzeyi, kaliteye göre menzil/yoğunluk. Görüş dışındaki eşyanın gölgesi hesaba katılır.
- `CityInst.cginc`: bütün modeller 32 üçgenlik parçalar halinde tek GPU tamponunda; malzeme başına en çok iki çağrı. **Yeni model eklemek çizim çağrısı eklemez.** `RenderMeshInstanced` denendi, çeşit × geçiş kadar çağrı yüzünden kareyi 3–4 ms uzattı.
- Unity ek ışık geçişini bu çizimlere uygulamaz: sokak lambası ve oyuncunun farı `CityLight.cginc → CityLamps` ile taban geçişinde toplanır, veriyi `DayNight.ShareLights` yollar. Bu örnekler 29. katmandadır.
- `ChunkManager.Share.cs`: `Share(x, anahtar, çeşit, çerçeve, üretici)`; model işlevinin başında durur, ilk çağrıda modeli boş çerçevede üretir, sonra yalnız konum ve çarpışma kutusu ekler. Aynalı çerçevenin modeli ayrıdır (yazılar ters dönmesin). Yer rastgelesi (`Geo.TH(F.ox…)`) kullanan ayrıntı `çeşit` ile seçilir.
- `ChunkManager.Scatter.cs`: ayrıntı modelleri (`Defs`) ve kuralları. Hepsi `Geo.TH`'den türer, `Rng` tüketmez.

**Yerleşim kuralları** (`SidewalkDetail` → `Pick` ağırlıkları): çöp kutusu park/çarşı/durakta; bank park, durak, çarşıda, banliyöde yok; reklam panosu çarşı ve durakta, kavşak ağzında yok (görüş); baba yalnız köşede; hız levhası sokağın girişinde; park ödeme/şarj yalnız cepte; tekerlekli kova konut önünde; motosiklet boş park cebinde; korkuluk ışıklı kavşakta; kum kutusu banliyöde; yaprak ağaç altında ve olukta; ot duvar dibinde ve bordür derzinde; klima, sayaç, boru, çanak yalnız avlu cephesinde.

**Çeşitlilik iki ölçekte:** 3×3 blokluk semt aynı bank/kutu/baba tarzını paylaşır (`Style`), bakımlılık semtten semte yumuşak değişir (`Unkempt`: yaprak, ot, çöp yoğunluğu). Tek tek eşyada dönüş, konum kayması, boy, renk, kir ve yıpranma ayrıdır (`jit`, `Wear`).

**Test:** `yogun0/1` (altı semtte bellek, köşe, çağrı, süre), `ornek0/1` (her ayrıntı türünün en yakın örneği), `insthiz` (parçaları kapatarak süre dökümü).

### Örtme elemesi (Unity'ye özel, 2026-12-27)
- **Varsayılan kapalı** (`Occlusion.On = false`): build'de hesabı 0,7–1 ms, kazancı bundan az; oyun işlemciye bağlı. Kalite 3 / 1080p'de de zararlı çıktı. Önceki kazanç yalnız editörde görülüyordu.
- `Occlusion.cs`: binaların arkasında kalan blok mesh'leri, simge yapı parçaları ve ortak modeller çizilmez. Şehir çalışırken kurulduğu için Unity'nin pişirilmiş occlusion verisi kullanılamaz; kameranın çevresi 2048 açı dilimine bölünür, her dilimde uzaklığa göre en yüksek bina eğimi tutulur (ufuk haritası).
- Örten kutular `Chunk.solid`: `Arch` → `Solid` (bina gövdesi), kulelerde `TBox`. Çatı, cumba, balkon sayılmaz. **Yeni bina türü içi dolu değilse (geçit, kemer) `Solid` çağırmamalı.**
- Gölgesi görünen yere düşebilecek mesh `ShadowsOnly` olur. Göz 45 m'den yüksekteyse eleme kapanır. Kamera dışında bir gözle bakılacaksa (Scene penceresi, ikinci kamera) eksik mesh görülür: `Occlusion.On = false`.
- Burst denendi: editörde hesabı ~0,2 ms'ye indirdi, build'de kütüphane üretilmedi ve Burst'süz `NativeArray` oyunu yavaşlattı. Bu yüzden düz dizi. **Başarım kararı build'de ölçülmeli**, editör yanıltıyor.
- Test: `ortme0/1` (aynı kare eleme kapalı/açık/kapalı; piksel karşılaştırması), `ortmehiz` (dönüşümlü süre), build'de `-asfaltBuildShot` günlüğündeki "ÖLÇÜM örtme".

### Para birimi: sterlin (Unity'ye özel, 2026-12-27)
- Bütün tutarlar £; biçim tek yerde: `Mission.Fmt`. Fiyat ve ücretlerin sayısı değişmedi (yukarıdaki bölümlerde geçen ₺ tutarları £ okunur).
- Kayıt sürümü 2. Sürüm 1'in TL bakiyesi ilk açılışta `Save.TRY_PER_GBP` (66,09) ile bir kez çevrilir; araba, mülk, yükseltme ve kıyafet kalır. Eski dosyanın yedeği `asfalt-v1.json.tl`. Test: `kayit`.

### Geçitlerde LOOK RIGHT / LOOK LEFT (Unity'ye özel, 2026-12-27)
- `ChunkManager.Marks.cs` → `LookWords`: kaldırımdan inene LOOK RIGHT, orta çizgiyi geçene LOOK LEFT (ekranda trafik soldan akar). Işıklı geçitte noktaların arasında, zebrada şeritlerin kavşak yanında.
- İki ortak model (`Share`), 125 m'ye kadar çizilir; caddeye, göbeğe ya da suya taşan yazı hiç konmaz. Test: `bakyazi`.

### Yerleşim ve başarım doğrulaması (Unity'ye özel, 2026-12-27)
- `denetim` (editör, ~1,5 dk): bütün şehirdeki ~321 bin örnekte iç içe geçme, dayanaksız/havada durma, gömülme, şeritte kutusuz engel. Sonda en sık sorunların görüntüsü. Kalan kayıtlar zararsız: 8 ağacın dalı duvara değiyor, 2 ağaç saksıda.
- Düzeltilenler: köprü rampasının istinat duvarına gömülen levha/torba/ağaç (`Free`), yolun üstünde havada kalan yaprak (`Put`), istasyona komşu 90° dönük binanın silinen çarpışma kutusu (`ClipCols`).
- Build'de: `-asfaltBuildShot <klasör> -asfaltTur` (on semt + sürüş; dosya eski commit'e konup önce/sonra ölçülebilir; `-surus` yalnız sürüş), `-asfaltDokum` (parçaları aynı koşuda dönüşümlü kapatan maliyet dökümü). Laptop ısındıkça süre kayar: sürümler dönüşümlü koşulmalı.
- `Instancing.Reuse`: örnek seçimi 3° geniş görüş alanıyla yapılır; kamera 0,35 m / ~1,1° kıpırdayana, blok değişene ya da 8 kare geçene kadar yeniden kullanılır (kare başına ~0,4 ms kazanç). Örnek verisini çalışırken değiştiren kod `Instancing.Dirty = true` yapmalı.
- Sonuç (RTX 4060 Laptop, 1600×900, kalite 2; `fed28d1` → bu sürüm): ortalama 5,64 → 5,76 ms; fark ölçüm oynamasının içinde.

### Thames tekne yarışı (Unity'ye özel, 2026-12-31)
- Westminster iskelesindeki kulübede E (£25). Üç rakip, dokuz şamandıra kapısı, bitiş Greenwich; 1,6 km, ~65–75 sn. W/S, A/D, Shift nitro (araba yükseltmesinden bağımsız). Kaçan kapı +3 sn. Ödül £300/140/60, kendi rekorunu kırınca +£100 (`Save.tb`, `Save.tw`). Dururken E: bırak.
- `Core/Thames.cs`: altı açık altı köprü (Westminster, Waterloo, Blackfriars, Tower, Rotherhithe, Greenwich), nehir boyunca konum, su çarpışmaları. Pişirilmiş tabliyenin altı yüklenirken yükseltilir (`Lift`, −1,3 → −0,55), blok dolgusu bu köprülerde konmaz (`RoadLayer`). Yol yüksekliği değişmedi; su ile tabliye arası 2,05 m. Öteki köprüler dolu.
- `Vehicles/BoatSim.cs`: hareket, parkur (`Course`), rakip kaptan. `Game/BoatRace.cs`: akış (`ms = "boat"`). `World/RiverWorld.cs`: iskele, Tower Bridge temelleri, tekne modeli, köpük, şamandıralar. Kamera: `CameraRig.BoatCam` köprüden önce tabliyenin altına iner.
- Test: `tekne`.

### Giydirme cephe, avlu, Gotik (Unity'ye özel, 2026-12-31)
- Her birinin geri dönüş anahtarı var: `-eskicam` (`CurtainOn`), `-eskiavlu` (`CourtsOn`), `-eskigotik` (`GothicOn`). Üçü kapalıyken bütün blokların mesh ve çarpışma özeti önceki sürümle bit düzeyinde aynı. Kararlar `Geo.TH` konum özetinden gelir; blok `Rng` akışına dokunulmaz.
- **Giydirme cephe** (`ChunkManager.Curtain.cs`, `CityFacade.shader`): yalnız modern üsluplar (`st >= CONT`), 80 bina.
- **Avlu** (`ChunkManager.Court.cs`): 42 kapalı avlu; dikdörtgen, bölünmüş, U, L. Kemerli geçit bina kütlesinden `Geo.Cut.cs` ile oyulur; oyuncu yürür, araba giremez. Geçidin üstündeki kütlenin kutusunda `Col.lo > 0`: `PushOut` onu yok sayar, ışık haritası saymaya devam eder. Geçit önündeki küçük sokak eşyası kaldırılır, sokak ağacı kalır.
- **Chelsea avluları** (`ChunkManager.CourtChelsea.cs`): elle çizilmiş 7 düzensiz sınır (`ORG`). Sokak ağı değişirse yeniden çizilmeli.
- **Gotik** (`ChunkManager.Gothic.cs`): dönem `Period()` ile seçilir. Erken: Southwark gövdesi. Süslü: Abbey nef ve transeptleri. Dikey: kuleler (eski `Gothic()`). Neo-Gotik: Kraliyet Mahkemeleri, St Pancras ve Westminster/City'de 19 köşe kurum binası (`GothLot`). Sıradan sıra evlere uygulanmaz.
- Ölçüm (RTX 4060 Laptop, 1600×900, 16 kamera, kapalı → açık): kare 5,47 → 5,32 ms (oynama içinde), çizim 1533 → 1538, bellek 672 → 706 MB, kurulum 678 → 738 ms.
- Bilinen: Gotik payandaların ayrı çarpışma testi yapılmadı; (−1,−2) geçidinin önünde bir sokak ağacı duruyor.
- Test: `mim_sayim` (sayım ve hata listesi), `mim_gecit` (gerçek oyuncu geçitlerden yürür; çıktı klasöründe sayımın `yol` satırlarından `yol.txt` ister), `cati_ozet` (bit düzeyinde özet). `RoofTour` GPU süresi için `enableFrameTimingStats` ister; projede kapalı.
