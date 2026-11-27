"""
Membuat model 3D Kantor Pusat SIMKlinik untuk hero beranda (kantor.glb) dengan Blender.

Jalankan dari folder proyek (C:\\laragon\\www\\SimFaskes):

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/buat_kantor.py

Hasil:
- frontend-angular/public/3d/kantor.glb          -> kampus kantor (dipakai beranda)
- frontend-angular/public/3d/kantor-poster.jpg   -> gambar pembuka sebelum 3D dimuat
- aset-3d/kantor.blend                            -> bisa dibuka di Blender

Isi kampus (koordinat denah meter: x ke kanan/timur, z ke bawah/selatan, (0,0) pojok kiri atas):
- Jalan di sisi selatan dan barat, trotoar, zebra cross, lampu jalan.
- Parkir bergaris di kiri depan (mobil yang bergerak dibuat website dari "proto_mobil_*").
- Gedung kantor 2 lantai berbentuk L. Lantai dasar berdinding kaca dan berisi: lobi + resepsionis,
  ruang kerja terbuka, ruang rapat manajemen, ruang server pusat, pantry.
  Atap, lantai 2, dan plafon lantai dasar bernama "luar_*": website memudarkannya saat kamera mengintip ke dalam.
- Plaza dengan bangku, kolam, dan monumen tanda tambah tosca; deretan pohon di tepi.
Titik-titik yang dipakai karyawan (meja kosong, kursi rapat, pantry) sama dengan peta-kantor.ts.
"""
import math
import os
import sys
import tempfile

import bpy

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import buat_klinik as bk  # noqa: E402

LEBAR, DALAM = 64.0, 52.0
bk.LEBAR, bk.DALAM = LEBAR, DALAM  # B(x, z) memusatkan kampus di (0, 0)
KANTOR_GLB = os.path.join(bk.FOLDER_3D, "kantor.glb")
KANTOR_BLEND = os.path.join(bk.ROOT, "aset-3d", "kantor.blend")
POSTER = os.path.join(bk.FOLDER_3D, "kantor-poster.jpg")
LATAR = "#f1f7f6"

kotak, tabung, bola, tulisan, bahan, gabung = bk.kotak, bk.tabung, bk.bola, bk.tulisan, bk.bahan, bk.gabung
kelompok, orang, kursi, monitor, tanaman = bk.kelompok, bk.orang, bk.kursi, bk.monitor, bk.tanaman

H1, H2 = 3.6, 7.2          # tinggi lantai 1 dan 2
TEBAL = 0.25

# Gedung (bentuk L): sayap utama dan sayap samping
UTAMA = (24.0, 6.0, 46.0, 17.0)     # x1, z1, x2, z2
SAMPING = (46.0, 6.0, 56.0, 30.0)
PINTU_X = 27.5                       # pintu masuk lobi di sisi selatan sayap utama (z = 17)

# Meja kerja terbuka: kursi pegawai (x, z), menghadap utara. Yang tidak diduduki figuran = kursi kosong (website).
MEJA_X = (33.5, 36.5, 39.5, 42.5)
MEJA_BARIS = (10.2, 13.8)            # z kursi; meja ada 1,2 m di utaranya
FIGURAN_MEJA = {(33.5, 10.2), (39.5, 10.2), (42.5, 13.8), (36.5, 13.8)}
# Ruang rapat (sayap samping, utara): meja panjang di tengah
RAPAT_MEJA = (51.0, 10.0)


def P(m):
    return bahan(*m) if isinstance(m, tuple) else m


ASPAL = lambda: bahan("k_aspal", "#55565c", 0.9)
TROTOAR = lambda: bahan("k_trotoar", "#e4e8e7", 0.95)
PLAZA = lambda: bahan("k_plaza", "#ece4dc", 0.95)
RUMPUT = lambda: bahan("k_rumput", "#9fc66a", 0.95)
PAGAR = lambda: bahan("k_pagar", "#7fae55", 0.9)
MARKA = lambda: bahan("k_marka", "#f4f4f2", 0.6)
DINDING = lambda: bahan("k_dinding", "#f4f2ef", 0.85)
JENDELA = lambda: bahan("k_jendela", "#454b54", 0.3)
KACA = lambda: bahan("k_kaca", "#cfe6ea", 0.05, 0.22)
KUSEN = lambda: bahan("k_kusen", "#dfe3e3", 0.6)
LANTAI = lambda: bahan("k_lantai_dalam", "#eef1f1", 0.9)
TOSCA = lambda: bahan("k_tosca", "#047d78", 0.5)
TOSCA_MUDA = lambda: bahan("k_tosca_muda", "#38b2ad", 0.5)
AIR = lambda: bahan("k_air", "#43c3c0", 0.1)
KAYU = lambda: bahan("k_kayu", "#c9955f", 0.6)
LOGAM = lambda: bahan("k_logam", "#a8adb3", 0.35)
GELAP = lambda: bahan("k_gelap", "#2b2e33", 0.4)
TEKS = lambda: bahan("k_teks", "#1d3533", 0.6)


def lampu_emisi(nama, hexwarna, kuat=4.0):
    """Bahan bercahaya (layar, lampu rak server). Website mengedipkan yang bernama led_*."""
    m = bahan(nama, hexwarna, 0.4)
    p = next(n for n in m.node_tree.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled")
    p.inputs["Emission Color"].default_value = (*bk._rgb(hexwarna), 1)
    p.inputs["Emission Strength"].default_value = kuat
    return m


# ---------------------------------------------------------------------------- halaman, jalan, parkir, plaza
def bangun_halaman():
    kotak(LEBAR + 2, DALAM + 2, 0.8, (LEBAR / 2, DALAM / 2, -0.82), bahan("k_pelat", "#ffffff", 0.95), 0.05)  # di bawah rumput
    bk.grid(LEBAR + 2, DALAM + 2, (LEBAR / 2, DALAM / 2, 0), RUMPUT(), 0.6)
    gabung("lantai_rumput")
    # Jalan: selatan (z 44..51) dan barat (x 0..7)
    kotak(LEBAR + 2, 7.4, 0.04, (LEBAR / 2, 47.7, 0), ASPAL(), 0)
    kotak(7.4, 44.0, 0.04, (3.3, 22.0, 0), ASPAL(), 0)
    for x in range(-1, 66, 4):
        kotak(2.0, 0.16, 0.01, (x + 1, 47.7, 0.04), MARKA(), 0)
    for z in range(1, 44, 4):
        kotak(0.16, 2.0, 0.01, (3.3, z + 1, 0.04), MARKA(), 0)
    for i in range(7):  # zebra cross
        kotak(0.5, 6.2, 0.01, (9.5 + i * 0.8, 47.7, 0.045), MARKA(), 0)
        kotak(6.2, 0.5, 0.01, (3.3, 41.5 + i * 0.8 - 6, 0.045), MARKA(), 0)
    # Trotoar sepanjang jalan
    kotak(LEBAR - 7.0 + 1, 2.4, 0.16, ((7.0 + LEBAR + 1) / 2, 42.8, 0), TROTOAR(), 0.03)
    kotak(2.4, 42.0, 0.16, (8.2, 21.0, 0), TROTOAR(), 0.03)
    # Parkir: aspal, garis petak, jalan masuk dari selatan
    kotak(21.0, 16.5, 0.06, (20.5, 32.3, 0), ASPAL(), 0)
    kotak(5.0, 2.6, 0.07, (16.5, 42.8, 0), ASPAL(), 0)            # celah trotoar untuk jalan masuk parkir
    for i in range(8):
        x = 10.4 + i * 2.6
        kotak(0.12, 5.0, 0.01, (x, 27.0, 0.065), MARKA(), 0)       # baris utara (z 24.5..29.5)
        kotak(0.12, 5.0, 0.01, (x, 37.5, 0.065), MARKA(), 0)       # baris selatan (z 35..40)
    # Jalur pejalan kaki: dari parkir (sisi timur) ke pintu lobi
    kotak(2.0, 23.0, 0.1, (31.4, 30.0, 0), PLAZA(), 0.03)
    kotak(10.0, 3.2, 0.1, (27.5, 19.6, 0), PLAZA(), 0.03)
    # Plaza (selatan-timur)
    kotak(28.0, 12.6, 0.1, (46.5, 35.6, 0), PLAZA(), 0.03)
    kotak(9.0, 2.4, 0.1, (51.0, 30.2 + 1.1, 0), PLAZA(), 0.03)
    gabung("halaman_jalan")


def lampu_jalan(x, z, sudut):
    with kelompok(x, z, sudut):
        tabung(0.07, 4.2, (0, 0, 0), LOGAM(), 8)
        kotak(0.1, 1.0, 0.1, (0, 0.45, 4.1), LOGAM(), 0.01)
        kotak(0.3, 0.45, 0.12, (0, 0.95, 4.0), bahan("k_kap_lampu", "#f6f4ec", 0.4), 0.02)


def bangku(x, z, sudut):
    with kelompok(x, z, sudut):
        kotak(1.8, 0.5, 0.08, (0, 0, 0.42), KAYU(), 0.02)
        kotak(1.8, 0.08, 0.4, (0, -0.24, 0.5), KAYU(), 0.02)
        for dx in (-0.75, 0.75):
            kotak(0.08, 0.45, 0.42, (dx, 0, 0), LOGAM(), 0.01)


def bangun_taman():
    # Deretan pohon di tepi utara dan timur, pagar tanaman sepanjang trotoar
    for x in range(10, 64, 4):
        bk.pohon(x, 1.6, 0.75)
    for z in range(6, 42, 4):
        bk.pohon(62.2, z, 0.75)
    for x in (12, 18, 24, 30):
        kotak(4.4, 0.7, 0.6, (x, 41.2, 0.1), PAGAR(), 0.15, seg=2)
    for z in (14, 22, 30, 37):
        kotak(0.7, 4.4, 0.6, (10.0, z, 0.1), PAGAR(), 0.15, seg=2)
    for (x, z) in ((10.5, 23.0), (30.5, 23.0), (10.5, 41.0), (24.0, 41.0)):
        bk.pohon(x, z, 0.65)
    # Pepohonan di halaman rumput barat gedung dan halaman dalam (siku huruf L)
    for (x, z, b) in ((13.5, 7.0, 0.8), (18.5, 9.5, 0.7), (13.0, 13.5, 0.75), (19.0, 16.0, 0.8), (15.5, 19.5, 0.65),
                      (36.0, 21.5, 0.7), (41.5, 21.0, 0.75), (38.5, 26.0, 0.65)):
        bk.pohon(x, z, b, bulat=(x + z) % 3 != 0)
    # Lampu jalan
    for x in (14, 26, 38, 50, 60):
        lampu_jalan(x, 43.6, math.pi)
    for z in (8, 20, 32):
        lampu_jalan(8.8, z, math.pi / 2)
    # Plaza: kolam dengan monumen tanda tambah tosca, bangku, pohon kecil
    kotak(15.0, 7.0, 0.5, (49.0, 36.6, 0.1), bahan("k_tepi_kolam", "#f7f7f5"), 0.05)
    kotak(14.0, 6.0, 0.04, (49.0, 36.6, 0.58), AIR(), 0)   # permukaan air di atas tepi
    with kelompok(49.0, 36.6, 0.0, 0.5):
        kotak(1.3, 0.6, 4.4, (0, 0, 0.1), TOSCA(), 0.08)           # tanda tambah tegak menghadap selatan
        kotak(4.4, 0.6, 1.3, (0, 0, 1.65), TOSCA(), 0.08)
        kotak(2.4, 2.4, 0.3, (0, 0, -0.05), GELAP(), 0.04)
    for x in (38.0, 41.0, 57.5, 60.5):
        bangku(x, 33.0, 0.0)
    for x in (37.0, 40.0, 58.5):
        bangku(x, 40.0, math.pi)
    for (x, z) in ((35.0, 36.5), (61.0, 36.5), (44.0, 31.5), (54.0, 31.5)):
        tanaman(x, z, 1.0)
    # Papan nama kampus di dekat jalan
    with kelompok(38.0, 42.0, 0.0):
        kotak(7.0, 0.5, 1.4, (0, 0, 0.1), bahan("k_papan", "#ffffff", 0.6), 0.06)
        kotak(7.02, 0.52, 0.12, (0, 0, 0.1), TOSCA(), 0.02)
        tulisan("SIMKlinik  Kantor Pusat", (0.3, 0.27, 0.95), 0.42, TEKS(), 0.01)
        kotak(0.42, 0.06, 0.12, (-2.9, 0.27, 0.88), TOSCA(), 0.01)
        kotak(0.12, 0.06, 0.42, (-2.9, 0.27, 0.73), TOSCA(), 0.01)
    gabung("taman")


# ---------------------------------------------------------------------------- gedung
def dinding_kaca(x1, z1, x2, z2, y1, y2, jarak=2.0):
    """Dinding kaca dengan tiang putih (lantai dasar, supaya isi kantor terlihat dari mana pun)."""
    panjang = math.hypot(x2 - x1, z2 - z1)
    sudut = math.atan2(-(z2 - z1), x2 - x1)
    cx, cz = (x1 + x2) / 2, (z1 + z2) / 2
    kotak(panjang, 0.06, y2 - y1, (cx, cz, y1), KACA(), 0, sudut)
    n = max(1, round(panjang / jarak))
    for i in range(n + 1):
        t = i / n
        kotak(0.22, 0.22, y2 - y1, (x1 + (x2 - x1) * t, z1 + (z2 - z1) * t, y1), KUSEN(), 0.02)
    kotak(panjang + 0.2, 0.26, 0.25, (cx, cz, y1), KUSEN(), 0.02, sudut)


def bangun_gedung():
    # Lantai dasar: lantai, dinding kaca keliling (dengan celah pintu lobi)
    for x1, z1, x2, z2 in (UTAMA, SAMPING):
        kotak(x2 - x1, z2 - z1, 0.12, ((x1 + x2) / 2, (z1 + z2) / 2, 0), bahan("k_lantai_dasar", "#dfe5e4"), 0.02)
    gabung("dinding_dasar_lantai")
    for x1, z1, x2, z2 in (UTAMA, SAMPING):
        bk.grid(x2 - x1 - 0.4, z2 - z1 - 0.4, ((x1 + x2) / 2, (z1 + z2) / 2, 0.125), LANTAI(), 0.35)
    gabung("lantai_kantor")
    x1, z1, x2, z2 = UTAMA
    sx1, sz1, sx2, sz2 = SAMPING
    dinding_kaca(x1, z1, sx2, z1, 0.12, H1)                         # utara
    dinding_kaca(x1, z1, x1, z2, 0.12, H1)                          # barat
    dinding_kaca(x1, z2, PINTU_X - 1.2, z2, 0.12, H1)               # selatan sayap utama (kiri pintu)
    dinding_kaca(PINTU_X + 1.2, z2, sx1, z2, 0.12, H1)              # selatan sayap utama (kanan pintu)
    dinding_kaca(sx1, z2, sx1, sz2, 0.12, H1)                       # barat sayap samping
    dinding_kaca(sx1, sz2, sx2, sz2, 0.12, H1)                      # selatan sayap samping
    dinding_kaca(sx2, sz1, sx2, sz2, 0.12, H1)                      # timur
    # Tiang pilotis + kanopi pintu masuk + papan nama
    for dx in (-2.4, 2.4):
        tabung(0.22, H1, (PINTU_X + dx, z2 + 2.6, 0.12), DINDING(), 14)
    kotak(6.0, 3.0, 0.3, (PINTU_X, z2 + 1.4, H1 - 0.3), DINDING(), 0.04)
    gabung("dinding_kaca")

    # Dinding dalam (rendah 2,4 m) memisahkan ruangan
    def sekat(xa, za, xb, zb, kaca=False):
        p = math.hypot(xb - xa, zb - za)
        s = math.atan2(-(zb - za), xb - xa)
        kotak(p, 0.12, 2.4, ((xa + xb) / 2, (za + zb) / 2, 0.12), KACA() if kaca else DINDING(), 0.01, s)
        if kaca:
            kotak(p, 0.14, 0.08, ((xa + xb) / 2, (za + zb) / 2, 2.52), KUSEN(), 0, s)
    sekat(31.5, 6.0, 31.5, 14.6)                     # lobi | ruang kerja (lorong di z 14.6..17)
    sekat(47.6, 6.0, 47.6, 11.0, kaca=True)          # lorong samping | ruang rapat (pintu z 11..12.6)
    sekat(47.6, 12.6, 47.6, 14.0, kaca=True)
    sekat(47.6, 14.0, 56.0, 14.0, kaca=True)         # ruang rapat | ruang server
    sekat(47.6, 14.0, 47.6, 18.6)                    # dinding ruang server (pintu z 18.6..20.2)
    sekat(47.6, 20.2, 47.6, 21.0)
    sekat(47.6, 21.0, 56.0, 21.0)                    # ruang server | pantry
    gabung("dinding_dalam")

    # Lantai 2 + atap (luar_*): dipudarkan website saat kamera mengintip ke dalam.
    for xa, za, xb, zb in (UTAMA, SAMPING):
        w, d = xb - xa, zb - za
        cx, cz = (xa + xb) / 2, (za + zb) / 2
        kotak(w + 0.4, d + 0.4, 0.4, (cx, cz, H1), DINDING(), 0.03)             # plafon / lantai 2
        kotak(w, d, H2 - H1 - 0.4, (cx, cz, H1 + 0.4), DINDING(), 0.03)         # badan lantai 2
        kotak(w + 0.5, d + 0.5, 0.5, (cx, cz, H2), DINDING(), 0.03)             # parapet
        kotak(w - 0.2, d - 0.2, 0.06, (cx, cz, H2 + 0.5), bahan("k_atap", "#e6e7e5", 0.9), 0)
    # Pita jendela gelap lantai 2 (vertikal, seperti referensi)
    def pita(xa, za, xb, zb, normal):
        p = math.hypot(xb - xa, zb - za)
        n = int(p / 1.6)
        for i in range(n):
            t = (i + 0.5) / n
            x, z = xa + (xb - xa) * t, za + (zb - za) * t
            if normal in ("s", "n"):
                kotak(0.9, 0.08, 2.4, (x, z + (0.04 if normal == "s" else -0.04), H1 + 0.7), JENDELA(), 0.01)
            else:
                kotak(0.08, 0.9, 2.4, (x + (0.04 if normal == "e" else -0.04), z, H1 + 0.7), JENDELA(), 0.01)
    pita(x1, z2, sx1, z2, "s")
    pita(sx1, sz2, sx2, sz2, "s")
    pita(x1, z1, x1, z2, "w")
    pita(sx2, sz1, sx2, sz2, "e")
    pita(x1, z1, sx2, z1, "n")
    pita(sx1, z2, sx1, sz2, "w")
    # Mesin AC atap + papan nama di parapet
    for (x, z) in ((30, 10), (38, 12), (51, 20), (51, 26)):
        kotak(1.6, 1.2, 0.8, (x, z, H2 + 0.55), bahan("k_mesin", "#d9d6d1", 0.6), 0.04)
    tulisan("SIMKlinik", (34.0, z2 + 0.27, H2 + 0.25), 0.5, TEKS(), 0.02)
    kotak(0.5, 0.08, 0.15, (31.4, z2 + 0.27, H2 + 0.18), TOSCA(), 0.01)
    kotak(0.15, 0.08, 0.5, (31.4, z2 + 0.27, H2 + 0.0), TOSCA(), 0.01)
    gabung("luar_lantai2")


# ---------------------------------------------------------------------------- isi kantor (lantai dasar)
NAVY = lambda: bahan("k_seragam", "#294a6e")


def isi_kantor():
    # Lobi: meja resepsionis, dinding logo, sofa, tanaman
    with kelompok(26.6, 9.6, 0.0):
        kotak(3.4, 0.8, 1.05, (0, 0, 0.12), DINDING(), 0.03)
        kotak(3.5, 0.9, 0.06, (0, 0, 1.17), TOSCA(), 0.02)
    orang(26.6, 8.9, True, NAVY(), rambut="hijab:#6b7fa8", kulit=1, kartu=True)
    monitor(27.4, 9.4, 1.23, False, 0.4)
    with kelompok(26.6, 6.35, 0.0, 0.12):                          # dinding logo
        kotak(4.6, 0.12, 2.4, (0, 0, 0), bahan("k_dinding_logo", "#0b6d69", 0.6), 0.02)
        tulisan("SIMKlinik", (0.3, 0.07, 1.25), 0.5, bahan("k_teks_putih", "#ffffff", 0.5), 0.01)
        kotak(0.5, 0.05, 0.15, (-1.5, 0.07, 1.2), bahan("k_teks_putih", "#ffffff", 0.5), 0.01)
        kotak(0.15, 0.05, 0.5, (-1.5, 0.07, 1.025), bahan("k_teks_putih", "#ffffff", 0.5), 0.01)
    bk.sofa(29.6, 12.0, 2.2, -math.pi / 2, bahan("k_sofa", "#9fd0cc", 0.9))
    tanaman(24.8, 7.0, 1.0)
    tanaman(30.8, 7.0, 0.9)

    # Ruang kerja terbuka: meja berbaris, monitor, kursi. Sebagian diduduki figuran, sisanya kosong.
    warna_baju = ["#5b7fbf", "#c2477a", "#3f9a5c", "#d98a1c", "#8d6cc9", "#6aa9d8"]
    i = 0
    for zk in MEJA_BARIS:
        for xk in MEJA_X:
            bk.meja(xk, zk - 1.2, 1.4, 0.7, hadap=False)
            monitor(xk, zk - 1.35, 0.75, True, 0.45)
            kursi(xk, zk + 0.05, False, bahan("k_kursi_kerja", "#3a4150"))
            if (xk, zk) in FIGURAN_MEJA:
                w = warna_baju[i % len(warna_baju)]
                orang(xk, zk - 0.05, False, bahan(f"k_baju_{w[1:]}", w), duduk=True,
                      rambut=["pendek", "sanggul", "hijab:#c9a27e", "pendek"][i % 4], kulit=i % 4, warna_rambut=i % 3)
                i += 1
    for (x, z) in ((45.2, 7.0), (32.3, 7.0)):
        tanaman(x, z, 0.8)
    # Papan tulis / layar dinding ruang kerja
    with kelompok(38.0, 6.25, 0.0, 1.2):
        kotak(3.0, 0.08, 1.5, (0, 0, 0), PUTIH_SOLID(), 0.02)
        kotak(2.8, 0.02, 0.25, (0, 0.05, 1.15), TOSCA(), 0)

    # Ruang rapat manajemen: meja panjang, kursi, layar dasbor; manajer duduk di sisi timur
    with kelompok(RAPAT_MEJA[0], RAPAT_MEJA[1], 0.0):
        kotak(2.0, 4.4, 0.06, (0, 0, 0.75), KAYU(), 0.02)
        kotak(0.3, 3.0, 0.7, (0, 0, 0.05), GELAP(), 0.02)
    for z in (8.5, 10.0, 11.5):
        kursi(RAPAT_MEJA[0] - 1.4, z, math.pi / 2, bahan("k_kursi_rapat", "#3a4150"))
        kursi(RAPAT_MEJA[0] + 1.4, z, -math.pi / 2, bahan("k_kursi_rapat", "#3a4150"))
    for j, z in enumerate((8.5, 10.0, 11.5)):
        orang(RAPAT_MEJA[0] + 1.35, z, -math.pi / 2, bahan("k_jas_manajer", ["#2b3440", "#3d4a5c", "#4a3b3b"][j]),
              duduk=True, rambut=["pendek", "hijab:#8a6f8a", "botak"][j], kulit=[0, 1, 2][j], warna_rambut=[0, 0, 3][j],
              kartu=True)
    with kelompok(55.8, 10.0, -math.pi / 2, 1.0):                   # layar dasbor di dinding timur
        kotak(2.8, 0.08, 1.6, (0, 0, 0), GELAP(), 0.02)
        kotak(2.6, 0.02, 1.4, (0, 0.05, 0.1), lampu_emisi("k_layar_dasbor", "#d8f0ee", 1.2), 0)
        for b, h in enumerate((0.5, 0.8, 0.35, 0.95, 0.65)):
            kotak(0.3, 0.025, h, (-0.9 + b * 0.45, 0.07, 0.2), TOSCA(), 0)

    # Ruang server pusat (sinkronisasi semua cabang): rak berderet dengan lampu berkedip
    for j, x in enumerate((49.6, 51.6, 53.6)):
        with kelompok(x, 17.3, 0.0, 0.12):
            kotak(1.2, 2.4, 2.2, (0, 0, 0), GELAP(), 0.03)
            for b in range(7):
                for c in range(3):
                    kotak(0.08, 0.04, 0.05, (-0.62, -0.8 + c * 0.6 + (b % 2) * 0.2, 0.25 + b * 0.27),
                          lampu_emisi(f"led_{(b + c + j) % 3}", ["#38f29a", "#38b2ad", "#f2c94c"][(b + c) % 3], 5), 0)
    orang(48.6, 19.2, math.pi / 2, NAVY(), rambut="pendek", kulit=2, warna_rambut=1, kartu=True)   # teknisi

    # Pantry / ruang santai
    with kelompok(51.8, 28.8, 0.0):
        kotak(7.0, 0.7, 0.95, (0, 0, 0.12), DINDING(), 0.02)
        kotak(7.1, 0.8, 0.05, (0, 0, 1.07), KAYU(), 0.01)
        kotak(0.6, 0.5, 0.4, (-2.4, 0, 1.12), GELAP(), 0.03)                  # mesin kopi
    for (x, z) in ((50.0, 24.5), (53.5, 24.5)):
        with kelompok(x, z, 0.0):
            tabung(0.6, 0.05, (0, 0, 0.72), PUTIH_SOLID(), 20)
            tabung(0.06, 0.7, (0, 0, 0.05), LOGAM(), 8)
        kursi(x - 0.9, z, math.pi / 2, TOSCA_MUDA())
        kursi(x + 0.9, z, -math.pi / 2, TOSCA_MUDA())
    orang(50.9, 24.5, -math.pi / 2, bahan("k_baju_pantry", "#e9c46a"), duduk=True, pangkuan=True, rambut="sanggul", kulit=0)
    tanaman(55.2, 22.0, 0.9)
    gabung("isi_kantor")


PUTIH_SOLID = lambda: bahan("k_putih", "#ffffff", 0.6)


# ---------------------------------------------------------------------------- prototipe mobil (digerakkan website)
def prototipe_mobil():
    warna = ["#f4f4f4", "#38b2ad", "#8fa3b8", "#d7583f", "#f2c94c", "#2b3440"]
    for i, w in enumerate(warna):
        bk.mobil(-40 - i * 6, -40, w)
        gabung(f"proto_mobil_{i}")
        o = bpy.data.objects[f"proto_mobil_{i}"]
        bpy.context.scene.cursor.location = bk.B(-40 - i * 6, -40)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
        o.location = (0, 0, -50)  # titik asal di tengah mobil, menghadap +x denah (timur); disimpan di bawah tanah
    # Mobil yang sudah terparkir sejak awal (statis)
    for (x, z, w) in ((11.7, 27.0, "#f4f4f4"), (16.9, 27.0, "#8fa3b8"), (24.7, 27.0, "#d7583f"),
                      (14.3, 37.5, "#38b2ad"), (22.1, 37.5, "#2b3440"), (27.3, 37.5, "#f2c94c")):
        bk.mobil(x, z, w, math.pi / 2 if z < 30 else -math.pi / 2)
    gabung("taman_parkir")


# ---------------------------------------------------------------------------- poster
def render_poster():
    """Gambar pembuka hero beranda, sudutnya sama dengan kamera awal peta-kantor.ts (KAMERA_LUAR, GESER_TEKS)."""
    from mathutils import Vector
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.view_settings.view_transform = "Standard"
    dunia = bpy.data.worlds.new("dunia_poster")
    sc.world = dunia
    dunia.use_nodes = True
    bg = next(n for n in dunia.node_tree.nodes if n.bl_idname == "ShaderNodeBackground")
    bg.inputs["Color"].default_value = (*bk._rgb(LATAR), 1)
    bg.inputs["Strength"].default_value = 0.55
    sun = bpy.data.lights.new("matahari", "SUN")
    sun.energy = 1.8
    sun.angle = math.radians(6)
    o = bpy.data.objects.new("matahari", sun)
    sc.collection.objects.link(o)
    o.rotation_euler = (-Vector((-30, -36, 50))).normalized().to_track_quat("-Z", "Y").to_euler()
    # Latar sewarna halaman web (memancarkan warnanya sendiri) supaya tepi poster menyatu dengan hero.
    bpy.ops.mesh.primitive_plane_add(size=600, location=(0, 0, -0.85))
    m = bpy.data.materials.new("latar_poster")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*bk._rgb(LATAR), 1)
    nt.links.new(em.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs["Surface"])
    bpy.context.active_object.data.materials.append(m)
    # Kamera: rumus sama dengan PetaKantor.aturKamera() (koordinat three.js -> Blender: x, -z, y).
    t3 = Vector((38 - LEBAR / 2, 2, 28 - DALAM / 2))
    a, e, d = math.radians(-40), math.radians(44), 108
    pos3 = t3 + Vector((math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e))) * d
    kanan = (t3 - pos3).cross(Vector((0, 1, 0))).normalized() * (-0.16 * d)
    pos3 += kanan
    t3 += kanan
    ke_b = lambda v: Vector((v.x, -v.z, v.y))
    cam = bpy.data.objects.new("kamera_poster", bpy.data.cameras.new("kamera_poster"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(30)
    cam.data.clip_end = 500
    cam.location = ke_b(pos3)
    cam.rotation_euler = (ke_b(t3) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 80
    sc.render.filepath = POSTER
    bpy.ops.render.render(write_still=True)
    print(f"SELESAI poster kantor: {os.path.getsize(POSTER) / 1024:.0f} KB -> {POSTER}")


# ---------------------------------------------------------------------------- jalankan
def main():
    bk._adegan_baru()
    bangun_halaman()
    bangun_taman()
    bangun_gedung()
    isi_kantor()
    prototipe_mobil()
    bk.panggang_ao([o for o in bpy.data.objects if o.type == "MESH"])
    bpy.ops.wm.save_as_mainfile(filepath=KANTOR_BLEND)
    mentah = os.path.join(tempfile.gettempdir(), "kantor-mentah.glb")
    bpy.ops.export_scene.gltf(
        filepath=mentah, export_format="GLB", export_apply=True, export_yup=True, export_texcoords=False,
        export_animations=False, export_cameras=False, export_lights=False, export_materials="EXPORT",
    )
    bk._kompres(mentah, KANTOR_GLB)
    print(f"SELESAI kantor: {os.path.getsize(KANTOR_GLB) / 1024:.0f} KB -> {KANTOR_GLB}")
    render_poster()


if __name__ == "__main__":
    main()
