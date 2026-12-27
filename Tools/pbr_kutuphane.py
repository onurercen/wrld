"""PBR malzeme kütüphanesi: CC0 taramaları indirir, oyunun biçimine paketler → Assets/Resources/Pbr (python Tools/pbr_kutuphane.py [önbellek]).
<ad>_c.jpg renk (sRGB) · <ad>_n.jpg normal (OpenGL, Y yukarı) · <ad>_m.jpg|png R pürüz, G AO, B yükseklik, A 1−metallik (yalnız metallerde).
kutuphane.json: gerçek boy, ortalama renk/pürüz, normal ve renk gücü, kaynak. dizi=1: oyunda Texture2DArray'e girer (Pbr.cs), 0: Assets/PbrYedek'te bekler, build'e girmez.
Gereken: pip install pillow numpy. Doku ayarları: Assets/Editor/PbrImport.cs."""
import concurrent.futures as cf, io, json, os, sys, urllib.request, zipfile
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Pbr'); SPARE = os.path.join(ROOT, 'Assets', 'PbrYedek')
TMP = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'Temp', 'pbr'); N = 1024
# ad, kaynak, varlık, boy (m; tuğlada 7,5 cm'lik sıraya oturtulur), dizi, normal gücü, renk gücü, düzleme (geniş lekeyi bastırır: döşeme tekrarı görünmesin)
LIB = [('tugla_kirmizi', 'acg', 'Bricks101', 1.8, 1, 1, .8, .95), ('tugla_eski', 'ph', 'red_brick', 1.5, 1, 1, .8, .95), ('tugla_londra', 'ph', 'factory_brick', 1.2, 1, 1, .9, .95),
       ('tugla_koyu', 'ph', 'red_brick_03', 1.05, 1, 1, .8, .95), ('beton_duz', 'ph', 'concrete_wall_008', 2.71, 1, 1, .9, .5), ('beton_eski', 'ph', 'dirty_concrete', 3, 1, 1, .7, .6),
       ('siva_boyali', 'ph', 'painted_plaster_wall', 2, 1, 1, .8, .7), ('siva_eski', 'ph', 'plastered_wall_03', 4, 1, 1, .7, .6), ('tas_yuzey', 'ph', 'rock_08', 1.5, 1, .45, .32, .8),
       ('asfalt_temiz', 'ph', 'clean_asphalt', 2.1, 1, 1, 1, .8), ('asfalt_eski', 'ph', 'asphalt_02', 3, 1, 1, .8, .6), ('kaldirim_plaka', 'ph', 'granular_concrete', 2.4, 1, .9, .6, .7),
       ('granit', 'acg', 'Granite002A', .6, 1, .6, .6, .7),
       ('tas_kesme', 'ph', 'marble_01', 1.5, 0, 1, 1, 0), ('tas_dogal', 'acg', 'Bricks084', 2, 0, 1, 1, 0), ('kaldirim_parke', 'ph', 'concrete_pavement', 1.8, 0, 1, 1, 0),
       ('kiremit', 'ph', 'clay_roof_tiles_03', 2.6, 0, 1, 1, 0), ('arduvaz', 'ph', 'roof_slates_02', 3, 0, 1, 1, 0), ('ahsap', 'ph', 'weathered_planks', 2, 0, 1, 1, 0),
       ('metal_boyali', 'acg', 'PaintedMetal012', 1, 0, 1, 1, 0), ('metal_fircali', 'acg', 'Metal009', .5, 0, 1, 1, 0), ('metal_ciplak', 'acg', 'Metal032', 1, 0, 1, 1, 0)]

def get(u): return urllib.request.urlopen(urllib.request.Request(u, headers={'User-Agent': 'Mozilla/5.0'}), timeout=120).read()
def cached(name, url):
    p = os.path.join(TMP, name)
    if not os.path.exists(p):
        b = get(url); open(p + '.part', 'wb').write(b); os.replace(p + '.part', p)
    return open(p, 'rb').read()
def img(b): i = Image.open(io.BytesIO(b)); return i.convert('RGB') if i.mode == 'P' else i
def gray(i):
    a = np.asarray(i).astype(np.float32); a = a[..., 0] if a.ndim == 3 else a; return a / (65535. if a.max() > 255 else 255.)
def maps(src, a):
    if src == 'ph':
        f = json.loads(cached(a + '.json', 'https://api.polyhaven.com/files/' + a)); g = lambda k: img(cached(f'{a}_{k}.png', f[k]['1k']['png']['url'])) if k in f else None
        return g('Diffuse'), g('nor_gl'), g('Rough'), g('AO'), g('Displacement'), None
    z = zipfile.ZipFile(io.BytesIO(cached(a + '.zip', f'https://ambientcg.com/get?file={a}_1K-PNG.zip')))
    g = lambda k: next((img(z.read(n)) for n in z.namelist() if n.endswith(f'_{k}.png')), None)
    return g('Color'), g('NormalGL'), g('Roughness'), g('AmbientOcclusion'), g('Displacement'), g('Metalness')
def blur(c, s):   # döşenebilir bulanıklık: 3×3 yayıp ortayı al
    t = Image.fromarray((np.tile(c, (3, 3, 1)) * 255).astype(np.uint8)).resize((768, 768), Image.BOX).filter(ImageFilter.GaussianBlur(s)).resize((N * 3, N * 3), Image.BICUBIC)
    return np.asarray(t)[N:2 * N, N:2 * N].astype(np.float32) / 255

def derz(h, boy):   # tuğlada yatay derzin (en alçak satırlar) dokudaki kayması, piksel: alt kenar tam derze gelsin (CityPbr PbrBrick sıra sıra kaydırır)
    n = round(boy / .075); r = h.mean(1); r = r - r.mean(); b = np.interp((np.arange(n * 64) + .5) / (n * 64) * len(r), np.arange(len(r)) + .5, r).reshape(n, 64).mean(0)
    b = np.convolve(np.tile(b, 3), np.ones(9) / 9, 'same')[64:128]; return int(round((np.argmin(b) + .5) / 64 * N / n)), float(b.max() - b.min())
def one(e):
    ad, src, a, boy, dizi, kn, kc, flat = e; OUT = globals()['OUT'] if dizi else SPARE; C, Nm, R, A, H, M = maps(src, a); fit = lambda i: i if i.size == (N, N) else i.resize((N, N), Image.LANCZOS)
    c = np.asarray(fit(C.convert('RGB'))).astype(np.float32) / 255
    if flat: b = blur(c, 14 if ad.startswith('tugla') else 26); c = np.clip(c * (c.mean((0, 1)) / np.maximum(b, .02)) ** flat, 0, 1)
    kay = 0
    if ad.startswith('tugla'): kay, d = derz(gray(H), boy); print(ad, 'derz kayması', kay, 'derinlik', round(d, 3))
    rl = lambda a: np.roll(a, -kay, 0); c = rl(c)
    J = dict(quality=94, subsampling=0); Image.fromarray((c * 255 + .5).astype(np.uint8)).save(f'{OUT}/{ad}_c.jpg', **J)
    n = np.asarray(Nm); n = (n / 257).astype(np.uint8) if n.dtype != np.uint8 else n; Image.fromarray(rl(np.asarray(fit(Image.fromarray(n[..., :3]))))).save(f'{OUT}/{ad}_n.jpg', **J)
    r = gray(R); ao = gray(A) if A else np.ones_like(r); h = gray(H); h = (h - h.min()) / max(1e-4, h.max() - h.min()); ch = [r, ao, h] + ([1 - gray(M)] if M else [])
    m = fit(Image.fromarray((np.stack(ch, -1) * 255 + .5).astype(np.uint8), 'RGBA' if M else 'RGB'))
    m = Image.fromarray(rl(np.asarray(m)))
    if ad.startswith('tugla'):   # AO'nun geniş lekesi de bastırılır
        q = np.asarray(m).astype(np.float32) / 255; g = blur(q, 14)[..., 1]; q[..., 1] = np.clip(q[..., 1] * q[..., 1].mean() / np.maximum(g, .02), 0, 1); m = Image.fromarray((q * 255 + .5).astype(np.uint8))
    m.save(f'{OUT}/{ad}_m.png', optimize=True) if M else m.save(f'{OUT}/{ad}_m.jpg', **J)
    url = f'https://polyhaven.com/a/{a}' if src == 'ph' else f'https://ambientcg.com/view?id={a}'
    return dict(ad=ad, boy=boy, dizi=dizi, normal=kn, renk=kc, puruz=round(float(r.mean()), 4), ao=round(float(ao.mean()), 4), ort=[round(float(v), 4) for v in c.mean((0, 1))], aoVar=int(A is not None), kaynak=url, lisans='CC0 1.0')

if __name__ == '__main__':
    os.makedirs(TMP, exist_ok=True); os.makedirs(OUT, exist_ok=True); os.makedirs(SPARE, exist_ok=True)
    with cf.ThreadPoolExecutor(6) as ex: L = list(ex.map(one, LIB))
    with open(f'{OUT}/kutuphane.json', 'w', encoding='utf-8', newline='\n') as f: f.write('{"malzemeler":[\n' + ',\n'.join(json.dumps(k, ensure_ascii=False) for k in L) + '\n]}\n')
    with open(f'{OUT}/LISANS.txt', 'w', encoding='utf-8', newline='\n') as f:
        f.write('Bu klasördeki dokular Poly Haven ve ambientCG taramalarından Tools/pbr_kutuphane.py ile üretildi.\nLisans: CC0 1.0 (kamu malı), https://creativecommons.org/publicdomain/zero/1.0/\nLisans sayfaları: https://polyhaven.com/license · https://docs.ambientcg.com/license/\n\n' + '\n'.join(f"{k['ad']}: {k['kaynak']}" for k in L) + '\n')
    for k in L: print(k['ad'], k['boy'], 'ort', k['ort'], 'pürüz', k['puruz'], 'ao', k['ao'], k['aoVar'])
