"""
Membuat model 3D klinik untuk hero halaman klinik dengan Blender.

Cara menjalankan dari folder proyek (C:\\laragon\\www\\SimFaskes):

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/buat_klinik.py

Hasil:
- frontend-angular/public/3d/klinik.glb  -> ruangan, dinding, perabot, petugas (dipakai website)
- frontend-angular/public/3d/orang.glb   -> satu pasien dengan animasi "jalan" dan "diam" (dipakai website)
- aset-3d/klinik.blend                    -> bisa dibuka dan dirapikan manual di Blender
Keduanya dikompres meshopt lewat npx @gltf-transform/cli (butuh Node.js).

Gaya: dinding putih tinggi bertepi oranye muda, lantai terang, manusia berskala asli (+-1,7 m),
bayangan lembut (ambient occlusion) dipanggang ke warna titik (vertex color) supaya ringan di browser.

Denah HARUS sama dengan frontend-angular/src/app/data/alur.ts (gedung 32 x 7 m: enam ruangan satu baris,
lorong di depannya, fasad kaca menghadap jalan). Satuan meter. Koordinat denah (x, z) dari pojok kiri atas;
di Blender titik (0, 0) = tengah lantai gedung, sumbu Y Blender = minus z denah, sumbu Z Blender = ke atas.
Kamera website melihat ruangan dari selatan (depan), jadi dinding sisi lorong dibuat rendah.

Bagian luar: menara rumah sakit di belakang deretan ruangan, kanopi pintu masuk, trotoar, jalan, pohon, mobil.
Objek bernama "luar_*" (atap lantai dasar) dipudarkan website saat kamera masuk ke ruangan.
"""
import math
import os
import shutil
import subprocess
import tempfile
from contextlib import contextmanager

import bpy

# ---------------------------------------------------------------------------- denah (samakan dengan alur.ts)
LEBAR, DALAM, LORONG_Z = 32.0, 7.0, 5.5
RUANG = [
    # id, x, z, lebar, dalam, warna lantai  (satu baris, urut sesuai alur pelayanan)
    ("tunggu", 0, 0, 6, 4, "#eef4f3"),
    ("triage", 6, 0, 4, 4, "#eef1ec"),
    ("dokter", 10, 0, 6, 4, "#eef0f2"),
    ("lab", 16, 0, 6, 4, "#f0eef2"),
    ("kasir", 22, 0, 6, 4, "#eef3f2"),   # kasir & farmasi diperlebar, ruang Selesai diperkecil
    ("keluar", 28, 0, 4, 4, "#f0f2f1"),
]
PINTU_MASUK = (3.0, 10.5)             # trotoar depan pintu masuk
PINTU_KELUAR = (LEBAR + 1.5, LORONG_Z)  # luar pintu keluar di ujung timur lorong
PINTU = 1.5            # lebar celah pintu di sisi lorong
KURSI_TUNGGU_V = (1.0, 1.9)
# Pasien figuran di kursi tunggu: (u, v, warna baju, rambut, kulit, warna rambut, warna celana).
# Kursi (2.0, 1.9), (4.0, 1.9), (0.8, 1.9), (5.2, 1.0) sengaja kosong: dipakai pasien contoh di website.
FIGURAN_TUNGGU = [
    (1.4, 1.9, "#c2477a", "hijab:#e4c7a8", 1, 0, "#2f3646"),
    (4.6, 1.9, "#3f9a5c", "pendek", 2, 0, "#4a4f5c"),
    (5.2, 1.9, "#e9c46a", "sanggul", 0, 1, "#2f3646"),
    (0.8, 1.0, "#5b7fbf", "botak", 3, 0, "#3a3a3a"),
    (2.0, 1.0, "#d98a1c", "pendek", 0, 3, "#2f3646"),
    (4.6, 1.0, "#8d6cc9", "hijab:#6b7fa8", 1, 0, "#3a3f4c"),
]
# Keluarga yang menunggu di ruang keluarga: (u, v, putaran dari arah menghadap, baju, rambut, kulit, warna rambut).
FIGURAN_KELUARGA = [
    (1.5, 3.55, 0.0, "#6aa9d8", "sanggul", 1, 0),
    (2.7, 3.55, 0.0, "#7c8a96", "pendek", 2, 3),
    (0.45, 1.6, math.pi / 2, "#e0607e", "hijab:#c9a27e", 0, 0),
]  # baris kursi tunggu (jarak dari pintu); kolom u 0.8/1.4/2.0 dan 4.0/4.6/5.2
TINGGI_DINDING = 2.6
TINGGI_GEDUNG = 3.2    # tinggi lantai dasar sampai atap
TINGGI_RENDAH = 0.5    # dinding sisi lorong (dekat kamera) dibuat rendah supaya isi ruangan terlihat
TEBAL = 0.16

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
FOLDER_3D = os.path.join(ROOT, "frontend-angular", "public", "3d")
KELUAR_GLB = os.path.join(FOLDER_3D, "klinik.glb")
ORANG_GLB = os.path.join(FOLDER_3D, "orang.glb")
KELUAR_BLEND = os.path.join(ROOT, "aset-3d", "klinik.blend")


def atas(r):
    return r[2] < LORONG_Z


def titik(r, u, v):
    """Titik dalam ruangan: u = dari dinding kiri, v = dari sisi pintu (lorong) ke dalam."""
    _, x, z, w, d, _ = r
    return (x + u, z + d - v if atas(r) else z + v)


# ---------------------------------------------------------------------------- koordinat dan kelompok
_lokal = False  # True saat membangun di dalam kelompok(): koordinat relatif terhadap titik kelompok


def B(x, z, y=0.0):
    """Koordinat denah -> koordinat Blender."""
    if _lokal:
        return (x, -z, y)
    return (x - LEBAR / 2, -(z - DALAM / 2), y)


# ---------------------------------------------------------------------------- bahan (material)
_BAHAN = {}


def _linear(c):
    c = c / 255
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def _rgb(hexwarna):
    h = hexwarna.lstrip("#")
    return tuple(_linear(int(h[i:i + 2], 16)) for i in (0, 2, 4))


def bahan(nama, hexwarna, kasar=0.85, alpha=1.0):
    if nama in _BAHAN:
        return _BAHAN[nama]
    rgb = _rgb(hexwarna)
    m = bpy.data.materials.new(nama)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = kasar
    if alpha < 1:
        p.inputs["Alpha"].default_value = alpha
        try:
            m.surface_render_method = "BLENDED"
        except Exception:  # noqa: BLE001
            m.blend_method = "BLEND"
    m.diffuse_color = (*rgb, alpha)
    _BAHAN[nama] = m
    return m


PUTIH = lambda: bahan("putih", "#fbfaf8")
PEACH = lambda: bahan("peach", "#a8dbd7", 0.7)       # tepi dinding, permukaan meja (tosca muda)
ORANYE = lambda: bahan("oranye", "#047d78", 0.6)     # jalur dan garis aksen (tosca Kemenkes)
KURSI = lambda: bahan("kursi", "#5cbdb8", 0.7)
GELAP = lambda: bahan("gelap", "#2e2e33", 0.4)
LOGAM = lambda: bahan("logam", "#b9bec5", 0.35)
LAYAR = lambda: bahan("layar", "#1d2430", 0.25)
HIJAU = lambda: bahan("daun", "#6aa964")
HIJAU_TUA = lambda: bahan("daun_tua", "#4f8d4f")
POT = lambda: bahan("pot", "#efe8df")
KACA = lambda: bahan("kaca", "#cfe3ea", 0.05, 0.28)
MINT = lambda: bahan("mint", "#cfe8df")
TEAL = lambda: bahan("teal", "#5fa79a", 0.6)
KULIT = ["#f0c9a4", "#d9a47c", "#b97f57", "#8d5a3b"]
RAMBUT = ["#2a211c", "#4a3326", "#1b1b1f", "#bdbdbd"]

# ---------------------------------------------------------------------------- bentuk dasar
_objek_ruang = []  # objek yang sedang dibuat (digabung di akhir)
_vg = None         # nama vertex group aktif (dipakai saat membuat kerangka orang.glb)


def _pakai(o, m, bevel, seg=2, halus=False):
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        md = o.modifiers.new("Bevel", "BEVEL")
        md.width = bevel
        md.segments = seg
        md.limit_method = "ANGLE"
    o.data.materials.append(m)
    if halus:
        for p in o.data.polygons:
            p.use_smooth = True
    if _vg:
        g = o.vertex_groups.new(name=_vg)
        g.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
    _objek_ruang.append(o)
    return o


def kotak(w, d, h, pos, m, bevel=0.015, putar=0.0, seg=2):
    """Kotak w (sumbu x denah) x d (sumbu z denah) x h (tinggi). pos = (x, z, y_bawah) denah."""
    x, z, y = pos
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(x, z, y + h / 2))
    o = bpy.context.active_object
    o.scale = (w, d, h)
    o.rotation_euler.z = putar
    return _pakai(o, m, bevel, seg, halus=bevel > 0.03)


def tabung(r, h, pos, m, sisi=12, bevel=0.0):
    x, z, y = pos
    bpy.ops.mesh.primitive_cylinder_add(vertices=sisi, radius=r, depth=h, location=B(x, z, y + h / 2))
    return _pakai(bpy.context.active_object, m, bevel, 2, halus=True)


def tabung_miring(r, a, b, m, sisi=10):
    """Tabung dari titik a ke titik b, keduanya (x, z, y) denah."""
    from mathutils import Vector
    pa, pb = Vector(B(*a[:2], a[2])), Vector(B(*b[:2], b[2]))
    arah = pb - pa
    bpy.ops.mesh.primitive_cylinder_add(vertices=sisi, radius=r, depth=arah.length, location=(pa + pb) / 2)
    o = bpy.context.active_object
    o.rotation_euler = arah.to_track_quat("Z", "Y").to_euler()
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return _pakai(o, m, 0, halus=True)


def bola(r, pos, m, skala=(1, 1, 1), sub=2):
    x, z, y = pos
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=B(x, z, y))
    o = bpy.context.active_object
    o.scale = skala  # (x, z denah, tinggi)
    return _pakai(o, m, 0, halus=True)


def tulisan(teks, pos, ukuran, m, tebal=0.004):
    """Teks tegak menghadap +z denah (selatan). pos = (x, z, y_tengah)."""
    x, z, y = pos
    bpy.ops.object.text_add(location=B(x, z, y))
    t = bpy.context.active_object
    t.data.body = teks
    t.data.size = ukuran
    t.data.align_x = "CENTER"
    t.data.align_y = "CENTER"
    t.data.extrude = tebal
    t.rotation_euler = (math.pi / 2, 0, 0)
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    o.data.materials.clear()
    o.data.materials.append(m)
    _objek_ruang.append(o)
    return o


def _gabung_daftar(daftar, nama):
    bpy.ops.object.select_all(action="DESELECT")
    for o in daftar:
        o.select_set(True)
    bpy.context.view_layer.objects.active = daftar[0]
    bpy.ops.object.convert(target="MESH")  # terapkan modifier bevel
    if len(daftar) > 1:
        bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = nama
    o.data.name = nama
    return o


def _terapkan(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


@contextmanager
def kelompok(x, z, sudut=0.0, y=0.0):
    """Bangun beberapa bentuk dengan koordinat lokal (0, 0 = titik kelompok, depan = +z denah),
    lalu satukan, putar (radian, 0 = menghadap selatan denah) dan pindahkan ke (x, z)."""
    global _objek_ruang, _lokal
    simpan, simpan_lokal = _objek_ruang, _lokal
    _objek_ruang, _lokal = [], True
    try:
        yield
    finally:
        bagian = _objek_ruang
        _objek_ruang, _lokal = simpan, simpan_lokal
        if bagian:
            o = _gabung_daftar(bagian, "kelompok")
            _terapkan(o)
            o.location = B(x, z, y)
            o.rotation_euler.z = sudut
            _terapkan(o)
            _objek_ruang.append(o)


def gabung(nama):
    """Gabungkan semua objek yang sedang dibuat menjadi satu mesh supaya ringan di browser."""
    global _objek_ruang
    if not _objek_ruang:
        return None
    o = _gabung_daftar(_objek_ruang, nama)
    o.vertex_groups.clear()
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(35))
    _objek_ruang = []
    return o


def _sudut(hadap):
    """True = menghadap selatan denah, False = utara, angka = radian (0 selatan, pi/2 timur)."""
    if hadap is True:
        return 0.0
    if hadap is False:
        return math.pi
    return float(hadap)


def muka(r):
    """Arah menghadap lorong dari dalam ruangan."""
    return 0.0 if atas(r) else math.pi


# ---------------------------------------------------------------------------- manusia
def orang(x, z, hadap=True, baju=None, jenis="biasa", rambut="pendek", kulit=0, warna_rambut=0,
          duduk=False, celana="#2f3646", kartu=False, pangkuan=False):
    """Manusia setinggi +-1,7 m, menghadap +z lokal. jenis: biasa | jas (jas putih dokter/analis).
    rambut: pendek | sanggul | hijab:<hex> | botak. duduk + pangkuan: tangan di pangkuan (pasien menunggu),
    duduk saja: tangan ke depan di atas meja (petugas)."""
    global _vg
    baju = baju or bahan("baju_biru", "#3d6f9e")
    m_kulit = bahan(f"kulit_{kulit}", KULIT[kulit % len(KULIT)], 0.7)
    m_celana = bahan(f"celana_{celana[1:]}", celana)
    m_sepatu = bahan("sepatu", "#24242a", 0.5)
    jas = bahan("jas", "#f6f7f8") if jenis == "jas" else None
    lengan_m = jas or baju
    pinggul = 0.48 if duduk else 0.88   # tinggi sendi pinggul
    naik = pinggul - 0.88               # geser badan atas saat duduk

    with kelompok(x, z, _sudut(hadap)):
        # Kaki
        for s, nama in ((1, "kaki_l"), (-1, "kaki_r")):
            _vg = nama
            kx = 0.088 * s
            if duduk:
                tabung(0.062, 0.44, (kx, 0.36, 0.05), m_celana, 10)                     # betis
                kotak(0.13, 0.46, 0.13, (kx, 0.15, 0.42), m_celana, 0.05, seg=3)        # paha
                kotak(0.1, 0.22, 0.07, (kx, 0.4, 0), m_sepatu, 0.03)
            else:  # betis + sepatu (tulang kaki_*) dan paha (tulang paha_*), supaya bisa ditekuk saat duduk
                tabung(0.06, 0.44, (kx, 0, 0.05), m_celana, 10)
                kotak(0.1, 0.23, 0.075, (kx, 0.035, 0), m_sepatu, 0.03)
                _vg = nama.replace("kaki", "paha")
                tabung(0.064, 0.42, (kx, 0, 0.47), m_celana, 10)
                bola(0.062, (kx, 0, 0.475), m_celana, sub=1)                              # lutut
        _vg = "badan"
        kotak(0.31, 0.2, 0.18, (0, 0, pinggul - 0.08), m_celana, 0.07, seg=3)          # pinggul
        kotak(0.37, 0.21, 0.56, (0, 0, pinggul + 0.02), jas or baju, 0.085, seg=3)      # badan
        if jas:
            if not duduk:
                kotak(0.39, 0.23, 0.36, (0, 0, pinggul - 0.3), jas, 0.06, seg=2)        # bagian bawah jas
            kotak(0.09, 0.02, 0.22, (0, 0.105, pinggul + 0.34), baju, 0.005)            # kemeja di balik jas
        if kartu:
            kotak(0.06, 0.012, 0.08, (0.09 if jas else -0.09, 0.108, pinggul + 0.3), PUTIH(), 0.004)
        tabung(0.05, 0.1, (0, 0, pinggul + 0.55), m_kulit, 10)                          # leher
        # Lengan (dari bahu ke tangan)
        for s, nama in ((1, "lengan_l"), (-1, "lengan_r")):
            _vg = nama
            lx = 0.228 * s
            if duduk and pangkuan:  # tangan di atas paha
                tabung_miring(0.05, (lx, 0, pinggul + 0.52), (lx, 0.08, pinggul + 0.26), lengan_m)
                tabung_miring(0.045, (lx, 0.08, pinggul + 0.26), (lx * 0.75, 0.3, pinggul + 0.12), lengan_m)
                bola(0.05, (lx * 0.75, 0.32, pinggul + 0.12), m_kulit)
            elif duduk:  # tangan ke depan di atas meja
                tabung_miring(0.05, (lx, 0, pinggul + 0.52), (lx, 0.05, pinggul + 0.24), lengan_m)
                tabung_miring(0.045, (lx, 0.05, pinggul + 0.24), (lx * 0.8, 0.34, pinggul + 0.3), lengan_m)
                bola(0.05, (lx * 0.8, 0.36, pinggul + 0.3), m_kulit)
            else:
                tabung(0.05, 0.58, (lx, 0, pinggul - 0.04), lengan_m, 10)
                bola(0.052, (lx, 0, pinggul - 0.05), m_kulit)
        _vg = "badan"
        # Kepala dan rambut
        ky = pinggul + 0.74
        if rambut.startswith("hijab"):
            warna = rambut.split(":")[1] if ":" in rambut else "#7a8fb0"
            m_hijab = bahan(f"hijab_{warna[1:]}", warna)
            bola(0.135, (0, -0.012, ky), m_hijab, (1, 1, 1.13))
            kotak(0.36, 0.25, 0.16, (0, -0.005, ky - 0.3), m_hijab, 0.07, seg=3)
            bola(0.088, (0, 0.07, ky - 0.01), m_kulit, (1, 0.55, 1.12))                 # wajah
        else:
            bola(0.116, (0, 0, ky), m_kulit, (1, 1, 1.12))
            m_rambut = bahan(f"rambut_{warna_rambut}", RAMBUT[warna_rambut % len(RAMBUT)], 0.6)
            if rambut != "botak":
                bola(0.123, (0, -0.016, ky + 0.035), m_rambut, (1.02, 1.0, 0.86))
            if rambut == "sanggul":
                bola(0.062, (0, -0.11, ky + 0.06), m_rambut)
        _vg = None


# ---------------------------------------------------------------------------- perabot
def kursi(x, z, hadap=True, m=None, kaki=True):
    m = m or KURSI()
    with kelompok(x, z, _sudut(hadap)):
        kotak(0.48, 0.46, 0.07, (0, 0, 0.42), m, 0.03)
        kotak(0.48, 0.07, 0.44, (0, -0.21, 0.47), m, 0.03)
        if kaki:
            for dx in (-0.2, 0.2):
                for dz in (-0.18, 0.18):
                    tabung(0.016, 0.42, (dx, dz, 0), LOGAM(), 6)


def deret_kursi(x, z, hadap, n=4, jarak=0.54, m=None):
    """Kursi tunggu berderet di atas satu batang logam."""
    with kelompok(x, z, _sudut(hadap)):
        lebar = (n - 1) * jarak
        for i in range(n):
            kursi(-lebar / 2 + i * jarak, 0, True, m, kaki=False)
        kotak(lebar + 0.3, 0.06, 0.05, (0, 0, 0.36), LOGAM(), 0.01)
        for dx in (-lebar / 2, lebar / 2):
            kotak(0.05, 0.05, 0.36, (dx, 0, 0), LOGAM(), 0.01)
            kotak(0.06, 0.5, 0.03, (dx, 0, 0), LOGAM(), 0.01)


def meja(x, z, w, d, h=0.75, hadap=True, m_atas=None):
    with kelompok(x, z, _sudut(hadap)):
        kotak(w, d, 0.04, (0, 0, h - 0.04), m_atas or PUTIH(), 0.012)
        for dx in (-w / 2 + 0.04, w / 2 - 0.04):
            kotak(0.04, d - 0.08, h - 0.04, (dx, 0, 0), LOGAM(), 0.008)
        kotak(w - 0.1, 0.02, 0.32, (0, -d / 2 + 0.06, h - 0.36), PUTIH(), 0.006)  # panel belakang


def monitor(x, z, y, hadap=True, lebar=0.5):
    with kelompok(x, z, _sudut(hadap), y):
        kotak(lebar, 0.03, lebar * 0.6, (0, 0, 0.12), GELAP(), 0.01)
        kotak(lebar - 0.04, 0.005, lebar * 0.6 - 0.04, (0, 0.016, 0.14), LAYAR(), 0)
        kotak(0.04, 0.04, 0.13, (0, -0.04, 0), GELAP(), 0.005)
        kotak(0.2, 0.14, 0.015, (0, -0.04, 0), GELAP(), 0.005)
        kotak(0.38, 0.13, 0.015, (0, 0.2, 0), bahan("keyboard", "#d9dde2"), 0.004)  # keyboard di depan layar


def tanaman(x, z, besar=1.0):
    with kelompok(x, z):
        tabung(0.2 * besar, 0.42 * besar, (0, 0, 0), POT(), 16, 0.015)
        tabung(0.18 * besar, 0.02, (0, 0, 0.41 * besar), bahan("tanah", "#6b5444"), 16)
        for i, (dx, dz, dy, r) in enumerate(((0, 0, 0.78, 0.3), (0.13, 0.08, 1.0, 0.22), (-0.12, -0.06, 0.98, 0.2),
                                             (0.02, -0.12, 1.18, 0.16), (-0.08, 0.12, 0.62, 0.2))):
            bola(r * besar, (dx * besar, dz * besar, dy * besar), HIJAU() if i % 2 else HIJAU_TUA(), (1, 1, 1.1), 1)


def meja_layanan(x, z, panjang, hadap=True, label=None, dalam=0.66, tinggi=1.0):
    """Meja layanan putih panjang dengan permukaan peach dan garis oranye (seperti loket)."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(panjang, dalam, tinggi - 0.05, (0, 0, 0.06), PUTIH(), 0.02)
        kotak(panjang - 0.06, dalam - 0.06, 0.07, (0, -0.02, 0), GELAP(), 0.005)               # alas gelap
        kotak(panjang + 0.08, dalam + 0.12, 0.05, (0, 0.02, tinggi), PEACH(), 0.015)           # permukaan
        kotak(panjang + 0.002, 0.01, 0.06, (0, dalam / 2 + 0.001, tinggi - 0.22), ORANYE(), 0)  # garis aksen
        kotak(panjang - 0.1, 0.4, 0.04, (0, -dalam / 2 + 0.1, 0.74), PUTIH(), 0.008)          # meja kerja belakang
        if label:
            tulisan(label, (0, dalam / 2 + 0.006, tinggi - 0.45), 0.075, bahan("teks_abu", "#8d8780"), 0.002)


def layar_dinding(x, z, y, w=1.2, hadap=True):
    """Layar antrean di dinding: bingkai gelap, layar, dan pita oranye di atas."""
    with kelompok(x, z, _sudut(hadap), y):
        kotak(w, 0.05, w * 0.56, (0, 0, 0), GELAP(), 0.01)
        kotak(w - 0.06, 0.01, w * 0.56 - 0.18, (0, 0.026, 0.03), bahan("layar_antre", "#f3f4f6", 0.4), 0)
        kotak(w - 0.06, 0.01, 0.1, (0, 0.026, w * 0.56 - 0.13), ORANYE(), 0)
        for i in range(3):
            kotak(w * 0.5, 0.012, 0.05, (-w * 0.15, 0.03, 0.1 + i * 0.12), bahan("baris_antre", "#c9ced6"), 0)
            kotak(0.14, 0.012, 0.07, (w * 0.32, 0.03, 0.09 + i * 0.12), ORANYE(), 0)


def ranjang(x, z, hadap=True):
    with kelompok(x, z, _sudut(hadap)):
        kotak(0.8, 1.9, 0.08, (0, 0, 0.5), LOGAM(), 0.01)
        kotak(0.78, 1.86, 0.12, (0, 0, 0.58), MINT(), 0.04)
        kotak(0.5, 0.32, 0.1, (0, -0.72, 0.7), PUTIH(), 0.04)  # bantal
        for dx in (-0.34, 0.34):
            for dz in (-0.85, 0.85):
                tabung(0.02, 0.5, (dx, dz, 0), LOGAM(), 6)
        kotak(0.62, 0.05, 0.08, (0, -0.95, 0.5), LOGAM(), 0.01)


def tirai(x, z, panjang, hadap=True, tinggi=1.9):
    """Tirai pemisah berlipat di rel atas."""
    with kelompok(x, z, _sudut(hadap)):
        n = max(3, int(panjang / 0.18))
        for i in range(n):
            kotak(panjang / n * 1.05, 0.05, tinggi - 0.35, (-panjang / 2 + (i + 0.5) * panjang / n, 0.03 * (i % 2), 0.3),
                  MINT(), 0.02)
        kotak(panjang + 0.1, 0.03, 0.03, (0, 0, tinggi), LOGAM(), 0)


def rak_obat(x, z, w, hadap=True, tinggi=2.1, baris=5):
    warna = ["#f2a65a", "#6aa9d8", "#e0607e", "#7cc49b", "#f2d06b", "#a98bd6", "#f5f5f5", "#5cc0c7"]
    with kelompok(x, z, _sudut(hadap)):
        # Rangka terbuka: panel belakang, dua sisi, atas, dan alas.
        kotak(w, 0.03, tinggi, (0, -0.195, 0), bahan("rak_dalam", "#eceae6"), 0.005)
        for s in (-1, 1):
            kotak(0.04, 0.42, tinggi, (s * (w / 2 - 0.02), 0, 0), PUTIH(), 0.01)
        kotak(w, 0.42, 0.05, (0, 0, tinggi - 0.05), PUTIH(), 0.01)
        kotak(w, 0.42, 0.12, (0, 0, 0), PUTIH(), 0.01)
        jarak = (tinggi - 0.3) / baris
        k = 0
        for b in range(baris):
            y = 0.14 + b * jarak
            kotak(w - 0.08, 0.36, 0.025, (0, 0.04, y), PUTIH(), 0.004)
            u = -w / 2 + 0.08
            while True:
                lebar = 0.09 + (k * 7 % 5) * 0.025
                if u + lebar > w / 2 - 0.08:
                    break
                tinggi_kotak = jarak * (0.45 + (k * 3 % 4) * 0.1)
                kotak(lebar - 0.012, 0.22, tinggi_kotak, (u + lebar / 2, 0.08, y + 0.025),
                      bahan(f"obat_{k % len(warna)}", warna[k % len(warna)]), 0.006)
                u += lebar
                k += 1


def tiang_infus(x, z):
    with kelompok(x, z):
        tabung(0.015, 1.75, (0, 0, 0.05), LOGAM(), 6)
        for a in range(5):
            s = a * 2 * math.pi / 5
            kotak(0.28, 0.03, 0.02, (math.cos(s) * 0.13, math.sin(s) * 0.13, 0.04), LOGAM(), 0, putar=s)


def alat_tensi(x, z, hadap=True):
    """Monitor tanda vital di tiang beroda."""
    with kelompok(x, z, _sudut(hadap)):
        tabung(0.018, 1.05, (0, 0, 0.06), LOGAM(), 6)
        for a in range(5):
            s = a * 2 * math.pi / 5
            kotak(0.26, 0.03, 0.02, (math.cos(s) * 0.12, math.sin(s) * 0.12, 0.04), GELAP(), 0, putar=s)
        kotak(0.3, 0.12, 0.24, (0, 0, 1.08), PUTIH(), 0.03)
        kotak(0.22, 0.01, 0.14, (0, 0.062, 1.14), LAYAR(), 0)
        kotak(0.06, 0.012, 0.03, (-0.06, 0.066, 1.17), bahan("garis_hijau", "#6ad19b"), 0)


def pengukur_tinggi(x, z, hadap=True):
    """Timbangan digital dengan tiang pengukur tinggi badan."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(0.44, 0.44, 0.07, (0, 0, 0), PUTIH(), 0.025)
        kotak(0.3, 0.3, 0.01, (0, 0.03, 0.07), bahan("alas_timbang", "#d6dbe0"), 0)
        kotak(0.06, 0.06, 2.0, (0, -0.2, 0), PUTIH(), 0.01)
        kotak(0.02, 0.005, 1.8, (0, -0.168, 0.15), ORANYE(), 0)
        kotak(0.26, 0.2, 0.025, (0, -0.1, 1.72), PUTIH(), 0.006)
        kotak(0.18, 0.06, 0.13, (0, -0.15, 1.15), PUTIH(), 0.02)                  # layar berat
        kotak(0.13, 0.005, 0.07, (0, -0.118, 1.18), LAYAR(), 0)


def kursi_ambil_darah(x, z, hadap=True):
    with kelompok(x, z, _sudut(hadap)):
        kotak(0.62, 0.6, 0.42, (0, 0, 0), TEAL(), 0.06, seg=3)
        kotak(0.62, 0.18, 0.62, (0, -0.25, 0.4), TEAL(), 0.07, seg=3)
        for s in (-1, 1):
            kotak(0.14, 0.62, 0.2, (0.36 * s, 0.04, 0.42), TEAL(), 0.05, seg=3)
            kotak(0.16, 0.4, 0.05, (0.36 * s, 0.22, 0.62), bahan("bantal_lengan", "#e9f1ef"), 0.02)


def meja_lab(x, z, panjang, hadap=True):
    """Lemari putih dengan permukaan gelap dan rak atas, seperti di laboratorium."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(panjang, 0.6, 0.86, (0, 0, 0.06), PUTIH(), 0.015)
        kotak(panjang - 0.04, 0.56, 0.07, (0, -0.02, 0), GELAP(), 0.005)
        for i in range(int(panjang / 0.6)):
            kotak(0.005, 0.005, 0.7, (-panjang / 2 + (i + 1) * panjang / int(panjang / 0.6), 0.301, 0.12), bahan("garis_lemari", "#dad6d0"), 0)
        kotak(panjang + 0.04, 0.66, 0.05, (0, 0.02, 0.92), bahan("meja_lab", "#4b4542", 0.5), 0.01)
        kotak(panjang, 0.32, 0.03, (0, -0.15, 1.65), PUTIH(), 0.008)            # rak dinding
        for i in range(int(panjang / 0.5)):
            kotak(0.18, 0.2, 0.22, (-panjang / 2 + 0.3 + i * 0.5, -0.15, 1.68),
                  bahan(f"wadah_{i % 3}", ["#ffffff", "#dfe8ef", "#f3e2d2"][i % 3]), 0.03)


def alat_lab(x, z, y, jenis, hadap=True):
    with kelompok(x, z, _sudut(hadap), y):
        if jenis == "analisis":
            kotak(0.55, 0.45, 0.42, (0, 0, 0), PUTIH(), 0.04, seg=3)
            kotak(0.3, 0.01, 0.16, (-0.06, 0.226, 0.2), LAYAR(), 0)
            kotak(0.08, 0.012, 0.06, (0.17, 0.226, 0.24), ORANYE(), 0)
        elif jenis == "sentrifus":
            tabung(0.19, 0.22, (0, 0, 0), PUTIH(), 20, 0.02)
            tabung(0.15, 0.02, (0, 0, 0.22), bahan("tutup_sentrifus", "#9fb7c9", 0.3), 20)
        elif jenis == "mikroskop":
            kotak(0.2, 0.26, 0.05, (0, 0, 0), GELAP(), 0.01)
            tabung_miring(0.025, (0, -0.08, 0.05), (0, -0.06, 0.32), GELAP())
            tabung_miring(0.035, (0, 0.0, 0.36), (0, -0.08, 0.26), PUTIH())
            kotak(0.14, 0.12, 0.02, (0, 0.03, 0.16), GELAP(), 0.004)
        elif jenis == "sampel":
            kotak(0.3, 0.12, 0.05, (0, 0, 0), PUTIH(), 0.008)
            for i in range(6):
                tabung(0.014, 0.12, (-0.12 + i * 0.048, 0, 0.03), bahan("tabung_sampel", "#e8eef2", 0.2), 8)
                tabung(0.016, 0.025, (-0.12 + i * 0.048, 0, 0.15),
                       bahan(f"tutup_{i % 3}", ["#e0607e", "#6aa9d8", "#7cc49b"][i % 3]), 8)


def mesin_antrean(x, z, hadap=True):
    """Mesin ambil nomor antrean."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(0.42, 0.34, 1.2, (0, 0, 0), PUTIH(), 0.04, seg=3)
        kotak(0.3, 0.01, 0.24, (0, 0.17, 0.82), LAYAR(), 0)
        kotak(0.42, 0.344, 0.06, (0, 0, 1.12), ORANYE(), 0.02)
        kotak(0.14, 0.02, 0.04, (0, 0.17, 0.62), GELAP(), 0.005)


@contextmanager
def terpisah(nama):
    """Bentuk yang dibuat di dalam blok ini menjadi satu objek tersendiri bernama `nama` (tidak ikut digabung
    dengan objek lain), misalnya daun pintu yang digerakkan website."""
    global _objek_ruang
    simpan = _objek_ruang
    _objek_ruang = []
    try:
        yield
    finally:
        gabung(nama)
        _objek_ruang = simpan


def pintu_kaca(x, z, lebar, hadap=True, label="KELUAR", warna_papan="#2f9e6b", nama="pintu"):
    """Pintu geser otomatis: kusen putih dan papan nama (ikut objek yang sedang dibuat), plus dua daun pintu kaca
    berbingkai sebagai objek terpisah "<nama>_kiri" dan "<nama>_kanan". Website menggeser kedua daun ke samping
    saat ada orang mendekat, lalu menutupnya lagi."""
    tinggi = 2.25
    with kelompok(x, z, _sudut(hadap)):
        for dx in (-lebar / 2, lebar / 2):
            kotak(0.08, TEBAL + 0.04, tinggi, (dx, 0, 0), PUTIH(), 0.01)
        kotak(lebar + 0.08, TEBAL + 0.04, 0.1, (0, 0, tinggi), PUTIH(), 0.01)
        kotak(lebar + 0.04, TEBAL + 0.06, 0.02, (0, 0, 0), LOGAM(), 0)                        # rel bawah
        kotak(0.7, 0.04, 0.2, (0, 0.12, tinggi + 0.15), bahan(f"papan_{warna_papan[1:]}", warna_papan, 0.5), 0.01)
        tulisan(label, (0, 0.142, tinggi + 0.25), 0.1, PUTIH(), 0.002)
    lebar_daun = lebar / 2 - 0.02
    h = tinggi - 0.04
    for s, sisi in ((-1, "kiri"), (1, "kanan")):
        with terpisah(f"{nama}_{sisi}"):
            with kelompok(x, z, _sudut(hadap)):
                cx, dz = s * lebar / 4, 0.025 * s                     # daun kiri sedikit di depan daun kanan
                kotak(lebar_daun - 0.08, 0.02, h - 0.08, (cx, dz, 0.06), KACA(), 0)
                for ex in (-1, 1):                                   # bingkai tegak
                    kotak(0.04, 0.04, h, (cx + ex * (lebar_daun / 2 - 0.02), dz, 0.02), LOGAM(), 0.004)
                for ey in (0.02, h - 0.02):                          # bingkai atas dan bawah
                    kotak(lebar_daun, 0.04, 0.04, (cx, dz, ey), LOGAM(), 0.004)
                kotak(0.03, 0.06, 0.5, (cx - s * (lebar_daun / 2 - 0.1), dz, 0.85), LOGAM(), 0.008)  # pegangan


# ---------------------------------------------------------------------------- isi tiap ruangan
NAVY = lambda: bahan("seragam", "#294a6e")
PERAWAT = lambda: bahan("baju_perawat", "#58b0a2")


def isi_ruangan(r):
    rid = r[0]
    t = lambda u, v: titik(r, u, v)
    hadap = muka(r)            # petugas menghadap lorong
    balik = hadap + math.pi    # menghadap ke dalam (dinding belakang)

    if rid == "tunggu":
        meja_layanan(*t(2.3, 3.0), 3.6, hadap, "PENDAFTARAN")
        for i, u in enumerate((1.4, 3.2)):
            monitor(*t(u, 2.92), 1.05, balik, 0.42)
            orang(*t(u, 3.55), hadap, NAVY(), rambut=["sanggul", "pendek"][i], kulit=i, warna_rambut=i, kartu=True)
            kotak(0.32, 0.04, 0.14, (*t(u + 0.45, 2.66), 1.05), PUTIH(), 0.01)             # papan nomor loket
            tulisan(f"LOKET {i + 1}", (*t(u + 0.45, 2.635), 1.12), 0.05, ORANYE(), 0.002)
        layar_dinding(*t(4.9, 3.88), 1.35, 1.3, hadap)
        # Kursi tunggu menghadap loket: dua baris, kiri dan kanan, lorong di tengah (segaris pintu).
        # Titik duduknya sama dengan KURSI_TUNGGU di alur.ts; kursi sedikit di belakang pinggul.
        for v in KURSI_TUNGGU_V:
            for cu in (1.4, 4.6):
                deret_kursi(*t(cu, v - 0.1), balik, 3, 0.6)
        mesin_antrean(*t(5.6, 0.45), -math.pi / 2)
        # Pasien figuran yang sudah duduk menunggu (bagian dari model, bukan data). Kursi yang kosong
        # disisakan untuk pasien contoh dan pemilik tiket (KURSI_TUNGGU di alur.ts).
        for u, v, baju, rambut, kulit, wr, celana in FIGURAN_TUNGGU:
            orang(*t(u, v), balik, bahan(f"baju_fig_{baju[1:]}", baju), duduk=True, pangkuan=True, rambut=rambut,
                  kulit=kulit, warna_rambut=wr, celana=celana)
        tanaman(*t(0.45, 3.45), 1.1)
        tanaman(*t(5.5, 3.45), 0.9)
    elif rid == "triage":
        meja(*t(1.0, 3.25), 1.3, 0.62, hadap=hadap)
        monitor(*t(1.15, 3.35), 0.75, hadap + math.pi, 0.4)
        kursi(*t(1.0, 3.75), hadap, bahan("kursi_kerja", "#3a4150"))
        orang(*t(1.0, 3.62), hadap, PERAWAT(), duduk=True, rambut="hijab:#5d7aa6", kulit=1, kartu=True)
        kursi(*t(1.0, 2.55), balik)                            # kursi pasien
        alat_tensi(*t(1.95, 3.55), hadap)
        # Triage tanpa ranjang (ranjang periksa ada di ruang dokter): cukup meja perawat, tensi, timbangan.
        pengukur_tinggi(*t(3.45, 1.4), -math.pi / 2 + (0 if atas(r) else math.pi))
        tanaman(*t(0.3, 2.3), 0.7)
    elif rid == "dokter":
        # Satu dokter: meja konsultasi di kiri, ranjang periksa bertirai di kanan.
        meja(*t(1.9, 3.2), 1.4, 0.66, hadap=hadap)
        monitor(*t(2.2, 3.32), 0.75, hadap + math.pi, 0.42)
        kursi(*t(1.9, 3.72), hadap, bahan("kursi_kerja", "#3a4150"))
        orang(*t(1.9, 3.6), hadap, bahan("kemeja_dokter", "#9cc3e6"), jenis="jas", duduk=True, rambut="pendek",
              kulit=0, warna_rambut=0, kartu=True)
        kursi(*t(1.7, 2.55), balik, bahan("kursi_pasien", "#9cc0dc"))
        ranjang(*t(4.7, 3.0), hadap)
        tirai(*t(4.15, 3.0), 1.9, math.pi / 2)
        tiang_infus(*t(5.6, 3.7))
        tanaman(*t(0.35, 3.6), 0.7)
    elif rid == "lab":
        meja_lab(*t(2.2, 3.62), 4.0, balik + math.pi)
        y = 0.97
        alat_lab(*t(0.6, 3.6), y, "analisis", hadap)
        alat_lab(*t(1.5, 3.6), y, "sentrifus", hadap)
        alat_lab(*t(2.3, 3.55), y, "sampel", hadap)
        alat_lab(*t(3.1, 3.6), y, "mikroskop", hadap)
        alat_lab(*t(3.85, 3.6), y, "analisis", hadap)
        kotak(0.75, 0.68, 1.85, (*t(5.3, 3.55), 0), bahan("kulkas", "#eef1f4"), 0.04, seg=3)   # kulkas sampel
        kotak(0.5, 0.02, 0.4, (*t(5.3, 3.2), 1.0), KACA(), 0.01)
        orang(*t(1.9, 3.0), balik, bahan("kemeja_analis", "#a7c7e0"), jenis="jas", rambut="pendek",
              kulit=2, warna_rambut=2)
        kursi_ambil_darah(*t(5.15, 2.05), -math.pi / 2 if atas(r) else math.pi / 2)
        orang(*t(4.55, 2.5), math.pi / 2 if atas(r) else -math.pi / 2, bahan("kemeja_analis2", "#f0c0a8"),
              jenis="jas", rambut="sanggul", kulit=0, warna_rambut=1)
        alat_lab(*t(5.7, 2.75), 0, "sampel", hadap)
    elif rid == "kasir":
        # Farmasi (kiri, lebih lebar): dua rak obat, meja panjang, dua apoteker.
        rak_obat(*t(0.95, 3.75), 1.75, hadap)
        rak_obat(*t(2.75, 3.75), 1.75, hadap)
        meja_layanan(*t(1.85, 2.7), 3.0, hadap, "FARMASI")
        orang(*t(1.15, 3.22), hadap, bahan("baju_apoteker", "#8fb3cf"), jenis="jas", rambut="hijab:#9aa7c7",
              kulit=0, kartu=True)
        orang(*t(2.6, 3.22), hadap, bahan("baju_apoteker2", "#b9d7b0"), jenis="jas", rambut="pendek",
              kulit=2, warna_rambut=0, kartu=True)
        # Sekat rendah antara farmasi dan kasir
        x, z = t(3.85, 3.1)
        kotak(0.08, 1.8, 1.2, (x, z, 0), PUTIH(), 0.02)
        kotak(0.1, 1.82, 0.04, (x, z, 1.2), PEACH(), 0.01)
        # Kasir (kanan)
        meja_layanan(*t(4.95, 2.7), 1.8, hadap, "KASIR")
        orang(*t(4.95, 3.25), hadap, NAVY(), rambut="sanggul", kulit=1, warna_rambut=0, kartu=True)
        monitor(*t(5.3, 2.55), 1.05, balik, 0.36)
        with kelompok(*t(4.5, 2.48), hadap, 1.05):                              # papan QR dan mesin EDC
            kotak(0.14, 0.04, 0.2, (0, 0, 0), PUTIH(), 0.01)
            kotak(0.1, 0.005, 0.1, (0, 0.022, 0.07), GELAP(), 0)
            kotak(0.09, 0.16, 0.05, (0.22, 0.05, 0), GELAP(), 0.01)
        tanaman(*t(5.65, 3.7), 0.7)
    elif rid == "keluar":
        # Ruang duduk keluarga / pengantar yang menunggu.
        with kelompok(*t(2.0, 3.9), hadap, 1.6):                                  # papan ucapan di dinding
            kotak(2.4, 0.04, 0.5, (0, 0, 0), PUTIH(), 0.02)
            kotak(2.4, 0.045, 0.08, (0, 0, 0), ORANYE(), 0.01)
            tulisan("RUANG KELUARGA", (0, 0.025, 0.28), 0.14, bahan("teks_gelap", "#3a3633"), 0.003)
        m_sofa = bahan("sofa", "#c9b8a6", 0.9)
        sofa(*t(2.1, 3.45), 2.4, hadap, m_sofa)
        sofa(*t(0.5, 1.9), 1.7, hadap + math.pi / 2, m_sofa)                     # menempel dinding kiri, menghadap kanan
        with kelompok(*t(2.1, 2.35), hadap):                                       # meja kopi
            kotak(1.1, 0.6, 0.05, (0, 0, 0.4), bahan("kayu", "#d8b48f", 0.6), 0.015)
            for dx in (-0.48, 0.48):
                for dz in (-0.24, 0.24):
                    kotak(0.04, 0.04, 0.4, (dx, dz, 0), LOGAM(), 0.005)
            tabung(0.05, 0.1, (0.2, 0, 0.45), PUTIH(), 10)
            kotak(0.3, 0.22, 0.02, (-0.2, 0.05, 0.45), bahan("majalah", "#e0607e"), 0.004)
        with kelompok(*t(3.6, 3.65), hadap):                                       # dispenser air
            kotak(0.32, 0.32, 1.0, (0, 0, 0), PUTIH(), 0.03)
            tabung(0.13, 0.36, (0, 0, 1.0), bahan("galon", "#9fd0ea", 0.1), 14)
        for u, v, sudut_tambah, baju, rambut, kulit, wr in FIGURAN_KELUARGA:
            orang(*t(u, v), hadap + sudut_tambah, bahan(f"baju_fig_{baju[1:]}", baju), duduk=True, pangkuan=True,
                  rambut=rambut, kulit=kulit, warna_rambut=wr)
        tanaman(*t(0.4, 3.6), 0.9)
        tanaman(*t(3.6, 0.5), 0.8)


def sofa(x, z, lebar, hadap, m):
    """Sofa: dudukan setinggi +-0,48 m, sandaran di belakang, lengan di kedua sisi. Menghadap +z lokal."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(lebar, 0.8, 0.3, (0, 0, 0.08), m, 0.05, seg=3)
        n = max(1, round((lebar - 0.36) / 0.62))
        for i in range(n):                                                        # bantalan duduk
            w = (lebar - 0.36) / n
            kotak(w - 0.02, 0.6, 0.1, (-lebar / 2 + 0.18 + (i + 0.5) * w, 0.08, 0.38), m, 0.04, seg=3)
        kotak(lebar, 0.2, 0.5, (0, -0.3, 0.38), m, 0.06, seg=3)                    # sandaran
        for s in (-1, 1):
            kotak(0.18, 0.8, 0.6, (s * (lebar / 2 - 0.09), 0, 0.08), m, 0.06, seg=3)
        for dx in (-lebar / 2 + 0.1, lebar / 2 - 0.1):
            for dz in (-0.3, 0.3):
                tabung(0.03, 0.08, (dx, dz, 0), GELAP(), 8)


# ---------------------------------------------------------------------------- dinding, lantai, jalur
def tembok(x1, z1, x2, z2, h, tepi=True, m=None):
    panjang = math.hypot(x2 - x1, z2 - z1)
    if panjang < 0.05:
        return
    sudut = math.atan2(-(z2 - z1), x2 - x1)  # sudut di bidang Blender (sumbu Y dibalik)
    cx, cz = (x1 + x2) / 2, (z1 + z2) / 2
    kotak(panjang + TEBAL, TEBAL, h, (cx, cz, 0), m or PUTIH(), 0.01, sudut)
    if tepi:
        kotak(panjang + TEBAL + 0.004, TEBAL + 0.004, 0.035, (cx, cz, h), PEACH(), 0.005, sudut)


KACA_FASAD = lambda: bahan("kaca_fasad", "#d5e8ee", 0.05, 0.16)


def fasad(bagian):
    """Dinding depan gedung (selatan). bagian="alas": alas padat rendah (selalu tampil).
    bagian="atas": kaca setinggi lantai dengan tiang putih dan lis atas (dipudarkan saat kamera masuk)."""
    z, T = DALAM, TINGGI_GEDUNG
    px = PINTU_MASUK[0]
    lis = 0.45
    for x1, x2 in ((0, px - 1.1), (px + 1.1, LEBAR)):
        p = x2 - x1
        if bagian == "alas":
            kotak(p, TEBAL, 0.35, ((x1 + x2) / 2, z, 0), PUTIH(), 0.01)
            continue
        kotak(p, 0.04, T - 0.35 - lis, ((x1 + x2) / 2, z, 0.35), KACA_FASAD(), 0)
        n = max(1, round(p / 1.6))
        for i in range(n + 1):
            kotak(0.07, TEBAL, T - 0.35 - lis, (x1 + i * p / n, z, 0.35), PUTIH(), 0.006)
    if bagian == "alas":
        return
    kotak(2.2, TEBAL, T - lis - 2.35, (px, z, 2.35), PUTIH(), 0.01)                   # dinding di atas pintu
    kotak(LEBAR + TEBAL, TEBAL + 0.12, lis, (LEBAR / 2, z + 0.02, T - lis), PUTIH(), 0.02)  # lis atas
    kotak(LEBAR + TEBAL + 0.01, 0.012, 0.07, (LEBAR / 2, z + 0.15, T - lis + 0.12), ORANYE(), 0)


def bangun_dinding():
    T, G = TINGGI_DINDING, TINGGI_GEDUNG
    # Dinding luar (utara, barat, timur) setinggi gedung, dinding antarruangan 2,6 m.
    tembok(0, 0, LEBAR, 0, G)
    tembok(0, 0, 0, DALAM, G)
    tembok(LEBAR, 0, LEBAR, LORONG_Z - 0.8, G)
    tembok(LEBAR, LORONG_Z + 0.8, LEBAR, DALAM, G)
    kotak(TEBAL, 1.6, G - 2.35, (LEBAR, LORONG_Z, 2.35), PUTIH(), 0.01)            # di atas pintu keluar
    for r in RUANG[1:]:
        tembok(r[1], 0, r[1], r[4], T)
    fasad("alas")
    gabung("dinding")
    pintu_kaca(LEBAR, LORONG_Z, 1.6, math.pi / 2, "KELUAR", nama="pintu_keluar")
    gabung("dinding_pintu")
    # Bagian atas fasad menutupi lorong dari kamera ruangan, jadi ikut dipudarkan (nama "luar_").
    fasad("atas")
    pintu_kaca(PINTU_MASUK[0], DALAM, 2.0, True, "MASUK", "#047d78", nama="luar_pintu_masuk")
    gabung("luar_fasad")
    # Sisi lorong: rendah, dengan celah pintu di tengah setiap ruangan.
    for r in RUANG:
        _, x, z, w, d, _ = r
        zz = z + d
        tembok(x, zz, x + w / 2 - PINTU / 2, zz, TINGGI_RENDAH)
        tembok(x + w / 2 + PINTU / 2, zz, x + w, zz, TINGGI_RENDAH)
        for s in (-1, 1):  # tiang kusen pintu
            kotak(TEBAL + 0.04, TEBAL + 0.04, TINGGI_RENDAH + 0.25, (x + w / 2 + s * PINTU / 2, zz, 0), PEACH(), 0.02)
    gabung("dinding_lorong")


def grid(w, d, pos, m, rapat=0.25):
    """Bidang datar berpetak rapat (supaya bayangan lembut yang dipanggang ke titik terlihat halus)."""
    x, z, y = pos
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=max(2, round(w / rapat)), y_subdivisions=max(2, round(d / rapat)),
                                    size=1, location=B(x, z, y))
    o = bpy.context.active_object
    o.scale = (w, d, 1)
    return _pakai(o, m, 0)


# Batas halaman (denah): gedung di tengah, menara di belakang, jalan di depan.
HALAMAN = (-7.0, LEBAR + 7.0, -10.0, 19.5)


def bangun_lantai():
    x1, x2, z1, z2 = HALAMAN
    w, d = x2 - x1, z2 - z1
    kotak(w, d, 0.3, ((x1 + x2) / 2, (z1 + z2) / 2, -0.302), bahan("pelat", "#ffffff", 0.95), 0.04)
    grid(w - 0.06, d - 0.06, ((x1 + x2) / 2, (z1 + z2) / 2, 0), bahan("lantai", "#eef2f2", 0.95), 0.35)
    gabung("pelat_lorong")
    # Lantai ruangan: satu objek per ruangan, nama wajib "ruang_<id>" (dipakai website untuk klik dan sorot)
    for r in RUANG:
        rid, x, z, w, d, warna = r
        grid(w - TEBAL, d - TEBAL, (x + w / 2, z + d / 2, 0.012), bahan(f"lantai_{rid}", warna, 0.95), 0.2)
        gabung(f"ruang_{rid}")


def _pita(titik_titik, lebar, y, m, jari=0.7):
    """Pita datar di lantai mengikuti garis titik_titik (denah), sudutnya dibulatkan dengan jari-jari `jari`."""
    import bmesh
    from mathutils import Vector
    p = [Vector(q) for q in titik_titik]
    halus = [p[0]]
    for i in range(1, len(p) - 1):
        a, b, c = p[i - 1], p[i], p[i + 1]
        r = min(jari, (b - a).length / 2, (c - b).length / 2)
        mulai, akhir = b + (a - b).normalized() * r, b + (c - b).normalized() * r
        halus.append(mulai)
        for k in range(1, 12):  # kurva Bezier kuadrat sebagai lengkungan
            s = k / 12
            halus.append((1 - s) ** 2 * mulai + 2 * (1 - s) * s * b + s ** 2 * akhir)
        halus.append(akhir)
    halus.append(p[-1])
    bm = bmesh.new()
    kiri, kanan = [], []
    for i, q in enumerate(halus):
        arah = (halus[min(i + 1, len(halus) - 1)] - halus[max(i - 1, 0)]).normalized()
        n = Vector((-arah.y, arah.x)) * (lebar / 2)
        for daftar, s in ((kiri, 1), (kanan, -1)):
            daftar.append(bm.verts.new(B((q + n * s).x, (q + n * s).y, y)))
    for i in range(len(halus) - 1):
        bm.faces.new((kiri[i], kanan[i], kanan[i + 1], kiri[i + 1]))
    me = bpy.data.meshes.new("pita")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("pita", me)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    for f in me.polygons:
        if f.normal.z < 0:
            f.flip()
    me.materials.append(m)
    _objek_ruang.append(o)


def bangun_jalur():
    """Garis oranye: dari trotoar masuk lewat pintu depan, menyusuri lorong, berbelok ke setiap pintu ruangan,
    lalu keluar lewat pintu timur."""
    m = ORANYE()
    y = 0.03
    px = PINTU_MASUK[0]
    # Garis masuk tanpa putus: dari trotoar (titik muncul pasien) ke depan pintu, lurus menembus lorong
    # sampai ke dalam ruang pendaftaran. Garis lorong dimulai dari titik yang sama menuju pintu keluar.
    tunggu = next(r for r in RUANG if r[0] == "tunggu")
    _pita([(px, DALAM), (px, titik(tunggu, px - tunggu[1], 1.1)[1])], 0.1, y + 0.003, m)  # mulai di pintu (tidak di luar)
    _pita([(px, LORONG_Z), PINTU_KELUAR], 0.1, y, m)
    for r in RUANG:
        _, x, z, w, d, _ = r
        cx = x + w / 2
        dalam = titik(r, w / 2, 1.1)[1]
        if abs(cx - px) < 0.01:
            continue  # sudah tercakup garis masuk
        else:
            # Cabang berbelok tegas di depan pintu, sama dengan arah belok pasien (rute di peta-3d.ts).
            _pita([(cx - 0.6, LORONG_Z), (cx, LORONG_Z), (cx, dalam)], 0.1, y + 0.003, m, jari=0.3)
    gabung("jalur")


# ---------------------------------------------------------------------------- bagian luar gedung
def pohon(x, z, besar=1.0, bulat=True):
    with kelompok(x, z):
        tabung(0.09 * besar, 1.6 * besar, (0, 0, 0), bahan("batang", "#8a6a50"), 8)
        if bulat:
            for i, (dx, dz, dy, r) in enumerate(((0, 0, 2.1, 0.9), (0.45, 0.2, 2.5, 0.6), (-0.4, -0.15, 2.45, 0.62),
                                                 (0.1, -0.35, 2.85, 0.5), (-0.2, 0.4, 1.8, 0.55))):
                bola(r * besar, (dx * besar, dz * besar, dy * besar), HIJAU() if i % 2 else HIJAU_TUA(), (1, 1, 0.95), 1)
        else:  # pohon cemara
            for i in range(3):
                bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=(0.9 - i * 0.22) * besar, depth=1.1 * besar,
                                                location=B(0, 0, (1.4 + i * 0.6) * besar))
                _pakai(bpy.context.active_object, HIJAU_TUA(), 0)


def semak(x, z, panjang, hadap=True):
    """Pot tanaman panjang di depan fasad."""
    with kelompok(x, z, _sudut(hadap)):
        kotak(panjang, 0.6, 0.45, (0, 0, 0), bahan("pot_beton", "#dde3e2"), 0.03)
        n = max(2, int(panjang / 0.5))
        for i in range(n):
            bola(0.3, (-panjang / 2 + 0.3 + i * (panjang - 0.6) / (n - 1), 0, 0.6), HIJAU() if i % 2 else HIJAU_TUA(),
                 (1, 1, 0.85), 1)


def mobil(x, z, warna, sudut=0.0):
    """Mobil sederhana menghadap +x lokal (timur)."""
    badan = bahan(f"mobil_{warna[1:]}", warna, 0.35)
    kaca_gelap = bahan("kaca_mobil", "#2b3440", 0.1)
    with kelompok(x, z, sudut):
        kotak(4.2, 1.8, 0.62, (0, 0, 0.28), badan, 0.14, seg=3)
        kotak(2.3, 1.62, 0.55, (-0.25, 0, 0.86), kaca_gelap, 0.14, seg=3)
        kotak(2.1, 1.66, 0.08, (-0.25, 0, 1.38), badan, 0.04)
        for dx in (-1.35, 1.35):
            for dz in (-0.85, 0.85):
                tabung_miring(0.33, (dx, dz - 0.1, 0.33), (dx, dz + 0.1, 0.33), GELAP(), 14)
        for dz in (-0.6, 0.6):
            kotak(0.03, 0.3, 0.12, (2.1, dz, 0.62), bahan("lampu", "#fff7d6", 0.2), 0)


def bangun_halaman():
    """Trotoar, jalan, taman samping, pohon, mobil, kanopi pintu masuk."""
    x1, x2 = HALAMAN[0], HALAMAN[1]
    w, cx = x2 - x1, (HALAMAN[0] + HALAMAN[1]) / 2
    zt, zj = DALAM + 3.8, DALAM + 4.1        # batas trotoar dan awal jalan
    lebar_jalan = 7.0
    kotak(w, zt - DALAM, 0.03, (cx, (DALAM + zt) / 2, 0), bahan("trotoar", "#e3e7e6", 0.95), 0)
    kotak(w, zj - zt, 0.14, (cx, (zt + zj) / 2, 0), bahan("kerb", "#d3d9d8"), 0.02)
    zm = zj + lebar_jalan / 2
    kotak(w, lebar_jalan, 0.02, (cx, zm, 0), bahan("aspal", "#62666d", 0.9), 0)
    garis = bahan("marka", "#f4f4f2", 0.6)
    x = x1 + 1
    while x < x2 - 1:
        if not (PINTU_MASUK[0] - 2 < x < PINTU_MASUK[0] + 2):
            kotak(1.6, 0.14, 0.005, (x + 0.8, zm, 0.02), garis, 0)
        x += 3.2
    for i in range(7):  # zebra cross di depan pintu masuk
        kotak(0.45, lebar_jalan - 0.6, 0.005, (PINTU_MASUK[0] - 1.6 + i * 0.55, zm, 0.021), garis, 0)
    kotak(w, HALAMAN[3] - zj - lebar_jalan, 0.03, (cx, (zj + lebar_jalan + HALAMAN[3]) / 2, 0), bahan("trotoar", "#e3e7e6"), 0)
    rumput = bahan("rumput", "#b7d79c", 0.95)
    for gx1, gx2 in ((x1, -0.4), (LEBAR + 0.4, x2)):
        kotak(gx2 - gx1, DALAM + 9.6, 0.04, ((gx1 + gx2) / 2, (DALAM - 9.6) / 2 + 0.2, 0), rumput, 0.01)
    gabung("halaman_jalan")

    # Kanopi pintu masuk dengan papan nama
    px = PINTU_MASUK[0]
    with kelompok(px, DALAM):
        kotak(5.2, 3.3, 0.22, (0, 1.6, 2.95), PUTIH(), 0.04)
        kotak(5.22, 0.02, 0.1, (0, 3.26, 3.0), ORANYE(), 0)
        for dx in (-2.2, 2.2):
            tabung(0.09, 2.95, (dx, 3.0, 0), PUTIH(), 12)
        kotak(4.4, 0.1, 0.78, (0.0, 3.28, 3.12), PUTIH(), 0.03)                        # plang nama (lebih besar)
        kotak(4.42, 0.02, 0.06, (0.0, 3.34, 3.12), ORANYE(), 0)                         # garis tosca bawah plang
        tulisan("SIMKlinik", (0.4, 3.34, 3.52), 0.5, bahan("teks_gelap", "#1d3533"), 0.01)
        kotak(0.5, 0.06, 0.15, (-1.6, 3.34, 3.45), ORANYE(), 0.015)                     # tanda tambah
        kotak(0.15, 0.06, 0.5, (-1.6, 3.34, 3.275), ORANYE(), 0.015)
    gabung("luar_kanopi")  # menutupi lorong dari kamera ruangan Pendaftaran, jadi ikut dipudarkan
    kotak(2.2, 2.6, 0.05, (px, DALAM + 1.6, 0), bahan("keset_masuk", "#d9cfc4"), 0.01)
    for sx in (7.5, 13.0, 18.5, 24.0, 29.0):
        semak(sx, DALAM + 0.55, 2.2)
    for sx in (-5.5, 9.0, 15.0, 21.0, 27.0, LEBAR + 2.5):  # tidak ada pohon di jalur pasien (x -3..3)
        pohon(sx, zt - 0.6, 0.85)
    for px_, pz_, b, bulat in ((-3.5, -1.0, 1.1, True), (-4.5, 3.5, 0.9, False), (-2.5, -7.0, 1.0, False),
                               (LEBAR + 3.5, -2.0, 1.0, True), (LEBAR + 4.5, -7.0, 0.9, False), (-4.0, 8.5, 0.8, True)):
        pohon(px_, pz_, b, bulat)
    mobil(10.0, zj + 1.8, "#f4f4f4")
    mobil(26.0, zj + lebar_jalan - 1.8, "#38b2ad", math.pi)
    mobil(-3.0, zj + lebar_jalan - 1.8, "#8fa3b8", math.pi)
    gabung("taman")


def bangun_menara():
    """Gedung klinik 3 lantai di belakang deretan ruangan (tidak menutupi pandangan kamera ke dalam ruangan)."""
    x1, x2, z1, z2 = 4.0, 27.0, -8.0, -0.25
    w, d, cx, cz = x2 - x1, z2 - z1, (x1 + x2) / 2, (z1 + z2) / 2
    lantai, tinggi_lantai = 3, 3.3   # lantai dasar + 2 lantai atas
    H = TINGGI_GEDUNG + (lantai - 1) * tinggi_lantai
    kaca = bahan("kaca_gedung", "#3e5266", 0.15)
    kotak(w, d, H, (cx, cz, 0), PUTIH(), 0.06)
    for i in range(1, lantai):
        y = TINGGI_GEDUNG + (i - 1) * tinggi_lantai + 0.85
        kotak(w + 0.04, d + 0.04, 1.75, (cx, cz, y), kaca, 0.02)
        n = int(w / 1.3)
        for k in range(n + 1):  # sirip vertikal di muka selatan dan barat
            kotak(0.1, 0.2, 1.75, (x1 + k * w / n, z2 + 0.02, y), PUTIH(), 0.01)
        for k in range(int(d / 1.3) + 1):
            kotak(0.2, 0.1, 1.75, (x1 - 0.02, z1 + k * d / int(d / 1.3), y), PUTIH(), 0.01)
        kotak(w + 0.3, d + 0.3, 0.12, (cx, cz, y - 0.35), PUTIH(), 0.02)                  # lis lantai
    kotak(w + 0.3, d + 0.3, 0.6, (cx, cz, H), PUTIH(), 0.03)                              # parapet
    kotak(w + 0.32, d + 0.32, 0.05, (cx, cz, H + 0.6), PEACH(), 0.01)
    kotak(4.0, 3.0, 1.6, (cx + 5, cz, H + 0.6), bahan("atap_mesin", "#e4e1dc"), 0.04)
    # Bidang oranye tegak di sisi timur menara
    kotak(1.4, d + 0.6, H + 1.6, (x2 + 0.7, cz, 0), bahan("aksen_menara", "#047d78", 0.55), 0.04)
    # Papan nama di parapet
    tulisan("SIMKlinik", (cx - 2.5, z2 + 0.17, H + 0.3), 0.5, bahan("teks_gelap", "#1d3533"), 0.02)
    kotak(0.5, 0.08, 0.16, (cx - 6.0, z2 + 0.15, H + 0.22), ORANYE(), 0.01)
    kotak(0.16, 0.08, 0.5, (cx - 6.0, z2 + 0.15, H + 0.05), ORANYE(), 0.01)
    gabung("gedung_menara")


def bangun_atap():
    """Atap lantai dasar. Dipudarkan website saat kamera masuk ke ruangan (nama diawali "luar_")."""
    T = TINGGI_GEDUNG
    kotak(LEBAR + 0.5, DALAM + 0.4, 0.22, (LEBAR / 2, DALAM / 2 + 0.05, T), PUTIH(), 0.03)
    kotak(LEBAR + 0.52, DALAM + 0.42, 0.04, (LEBAR / 2, DALAM / 2 + 0.05, T + 0.22), bahan("atap", "#e3e8e7", 0.9), 0)
    for i, x in enumerate((29.0, 30.6)):
        kotak(1.2, 0.9, 0.7, (x, 1.5, T + 0.26), bahan("atap_mesin", "#e4e1dc"), 0.03)
    for x in (2.0, 6.0, 30.5):
        semak(x, DALAM - 0.6, 2.6)
        _objek_ruang[-1].location.z += T + 0.26
    gabung("luar_atap")


# ---------------------------------------------------------------------------- bayangan lembut (AO) ke warna titik
def panggang_ao(objek, jarak=1.1, sampel=48):
    """Panggang ambient occlusion ke atribut warna "AO" lalu kalikan ke warna dasar setiap bahan.
    Exporter glTF menyimpannya sebagai COLOR_0, jadi browser tidak perlu menghitung bayangan lembut."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = sampel
    if not sc.world:
        sc.world = bpy.data.worlds.new("dunia")
    sc.world.light_settings.distance = jarak
    sc.render.bake.target = "VERTEX_COLORS"
    bpy.ops.object.select_all(action="DESELECT")
    # Dinding dan jalur tidak dipanggang: titiknya sedikit dan berjauhan, jadi bayangan menyebar
    # ke seluruh permukaan. Atribut AO-nya diisi putih (tanpa bayangan).
    panggang = [o for o in objek if not o.name.startswith(("dinding", "jalur", "gedung", "luar", "halaman", "pintu"))]
    for o in objek:
        a = o.data.color_attributes.new("AO", "BYTE_COLOR", "POINT")
        o.data.color_attributes.active_color = a
        if o in panggang:
            o.select_set(True)
        else:
            a.data.foreach_set("color", [1.0] * 4 * len(a.data))
    bpy.context.view_layer.objects.active = panggang[0]
    bpy.ops.object.bake(type="AO")

    for m in {s.material for o in objek for s in o.material_slots if s.material}:
        nt = m.node_tree
        p = next(n for n in nt.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled")
        warna = tuple(p.inputs["Base Color"].default_value)
        ca = nt.nodes.new("ShaderNodeVertexColor")
        ca.layer_name = "AO"
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[6].default_value = warna
        nt.links.new(ca.outputs["Color"], mix.inputs[7])
        nt.links.new(mix.outputs[2], p.inputs["Base Color"])


# ---------------------------------------------------------------------------- ekspor
def _kompres(mentah, tujuan):
    # Kompres supaya ringan di HP. Bila npx tidak tersedia, file mentah tetap dipakai (lebih besar).
    try:
        subprocess.run(f'npx -y @gltf-transform/cli@4 meshopt "{mentah}" "{tujuan}"', shell=True, check=True, cwd=ROOT)
    except Exception as e:  # noqa: BLE001
        print("Kompresi gagal, memakai file mentah:", e)
        shutil.copyfile(mentah, tujuan)


def _adegan_baru():
    global _objek_ruang
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _BAHAN.clear()
    _objek_ruang = []
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0


def buat_klinik(ao=True):
    _adegan_baru()
    bangun_lantai()
    bangun_jalur()
    bangun_dinding()
    bangun_halaman()
    bangun_menara()
    bangun_atap()
    for r in RUANG:
        isi_ruangan(r)
        gabung(f"perabot_{r[0]}")
    if ao:
        panggang_ao([o for o in bpy.data.objects if o.type == "MESH"])

    os.makedirs(FOLDER_3D, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=KELUAR_BLEND)
    mentah = os.path.join(tempfile.gettempdir(), "klinik-mentah.glb")
    bpy.ops.export_scene.gltf(
        filepath=mentah, export_format="GLB", export_apply=True, export_yup=True, export_texcoords=False,
        export_animations=False, export_cameras=False, export_lights=False, export_materials="EXPORT",
    )
    _kompres(mentah, KELUAR_GLB)
    jumlah = sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    print(f"SELESAI klinik: {len(bpy.data.objects)} objek, {jumlah} poligon, "
          f"{os.path.getsize(KELUAR_GLB) / 1024:.0f} KB -> {KELUAR_GLB}")


# ---------------------------------------------------------------------------- orang.glb (pasien beranimasi)
def buat_orang():
    """Satu pasien dengan kerangka sederhana (badan, 2 kaki, 2 lengan) dan animasi "jalan" serta "diam".
    Bahan baju bernama "baju" supaya website bisa mengganti warnanya per pasien."""
    _adegan_baru()
    orang(LEBAR / 2, DALAM / 2, True, bahan("baju", "#3d6f9e"), rambut="pendek", kulit=1, warna_rambut=1)
    badan = _gabung_daftar(_objek_ruang, "orang")
    _objek_ruang.clear()
    for p in badan.data.polygons:
        p.use_smooth = True
    badan.data.set_sharp_from_angle(angle=math.radians(35))

    arm = bpy.data.armatures.new("kerangka")
    ko = bpy.data.objects.new("kerangka", arm)
    bpy.context.scene.collection.objects.link(ko)
    bpy.ops.object.select_all(action="DESELECT")
    ko.select_set(True)
    bpy.context.view_layer.objects.active = ko
    bpy.ops.object.mode_set(mode="EDIT")
    tulang = {}
    for nama, kepala, ekor, induk in (
        ("badan", (0, 0, 0.88), (0, 0, 1.45), None),
        ("paha_l", (0.088, 0, 0.88), (0.088, 0, 0.475), "badan"),
        ("paha_r", (-0.088, 0, 0.88), (-0.088, 0, 0.475), "badan"),
        ("kaki_l", (0.088, 0, 0.475), (0.088, 0, 0.08), "paha_l"),
        ("kaki_r", (-0.088, 0, 0.475), (-0.088, 0, 0.08), "paha_r"),
        ("lengan_l", (0.228, 0, 1.42), (0.228, 0, 0.86), "badan"),
        ("lengan_r", (-0.228, 0, 1.42), (-0.228, 0, 0.86), "badan"),
    ):
        b = arm.edit_bones.new(nama)
        b.head, b.tail = kepala, ekor
        if induk:
            b.parent = tulang[induk]
        tulang[nama] = b
    bpy.ops.object.mode_set(mode="OBJECT")
    badan.parent = ko
    md = badan.modifiers.new("kerangka", "ARMATURE")
    md.object = ko

    for pb in ko.pose.bones:
        pb.rotation_mode = "XYZ"
    ko.animation_data_create()

    # Arah putaran "ke depan" (menghadap -Y Blender) untuk tulang yang mengarah ke bawah: dicek, bukan ditebak.
    pb = ko.pose.bones["paha_l"]
    pb.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.view_layer.update()
    ujung = ko.matrix_world @ pb.tail
    maju = 1 if ujung.y < 0 else -1
    pb.rotation_euler = (0, 0, 0)

    def animasi(nama, kunci):
        act = bpy.data.actions.new(nama)
        ko.animation_data.action = act
        for frame, pose in kunci:
            for tulang_nama, (rot, naik) in pose.items():
                pb = ko.pose.bones[tulang_nama]
                pb.rotation_euler = (math.radians(rot * maju), 0, 0)
                pb.keyframe_insert("rotation_euler", frame=frame)
                if tulang_nama == "badan":
                    pb.location = (0, naik, 0)
                    pb.keyframe_insert("location", frame=frame)
        trek = ko.animation_data.nla_tracks.new()
        trek.name = nama
        trek.strips.new(nama, 1, act)
        ko.animation_data.action = None

    def pose(naik=0.0, paha=(0, 0), lutut=(0, 0), lengan=(0, 0)):
        """Sudut positif = ke depan. Lutut positif = betis menekuk ke belakang."""
        return {"badan": (0, naik), "paha_l": (paha[0], 0), "paha_r": (paha[1], 0),
                "kaki_l": (-lutut[0], 0), "kaki_r": (-lutut[1], 0),
                "lengan_l": (lengan[0], 0), "lengan_r": (lengan[1], 0)}

    a = 28
    animasi("jalan", [(1, pose(0, (a, -a), (0, 20), (-a * 0.8, a * 0.8))),
                      (5, pose(0.03, (0, 0), (25, 0), (0, 0))),
                      (9, pose(0, (-a, a), (20, 0), (a * 0.8, -a * 0.8))),
                      (13, pose(0.03, (0, 0), (0, 25), (0, 0))),
                      (17, pose(0, (a, -a), (0, 20), (-a * 0.8, a * 0.8)))])
    animasi("diam", [(1, pose()), (25, pose(0.006, lengan=(3, -3))), (49, pose())])
    # Duduk di kursi (dudukan setinggi 0,46 m): pinggul turun, paha ke depan, betis tegak, tangan di pangkuan.
    duduk = dict(naik=-0.4, paha=(88, 88), lutut=(88, 88))
    animasi("duduk", [(1, pose(**duduk, lengan=(32, 32))), (40, pose(**duduk, lengan=(36, 30))),
                      (80, pose(**duduk, lengan=(32, 32)))])

    mentah = os.path.join(tempfile.gettempdir(), "orang-mentah.glb")
    bpy.ops.export_scene.gltf(
        filepath=mentah, export_format="GLB", export_apply=False, export_yup=True, export_texcoords=False,
        export_animations=True, export_animation_mode="ACTIONS", export_cameras=False, export_lights=False,
        export_materials="EXPORT", export_skins=True,
    )
    _kompres(mentah, ORANG_GLB)
    print(f"SELESAI orang: {os.path.getsize(ORANG_GLB) / 1024:.0f} KB -> {ORANG_GLB}")


def main():
    buat_orang()
    buat_klinik()


# Hanya dijalankan langsung; bisa juga di-import oleh render_video.py tanpa membuat ulang file.
if __name__ == "__main__":
    main()
