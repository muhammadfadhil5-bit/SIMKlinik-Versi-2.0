"""
Membuat model 3D Apotek SIMKlinik untuk hero halaman apotek (apotek.glb) dengan Blender.

Jalankan dari folder proyek (C:\\laragon\\www\\SimFaskes):

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/buat_apotek.py

Hasil:
- frontend-angular/public/3d/apotek.glb          -> toko apotek (dipakai hero halaman apotek)
- frontend-angular/public/3d/apotek-poster.jpg   -> gambar pembuka sebelum 3D dimuat
- aset-3d/apotek.blend                            -> bisa dibuka di Blender

Gaya rumah boneka: tanpa atap, dinding belakang dan kanan tinggi berisi rak obat, depan dan kiri kaca.
Denah (meter): x ke kanan/timur 0..18, z ke bawah/selatan 0..16, (0,0) pojok kiri atas.
- Toko x 1,5..16,5, z 1..10. Rak obat di dinding belakang dan kanan, meja layanan apoteker di z 4,6,
  rak pajang (gondola) di kiri, kursi tunggu di depan, pintu kaca geser di x 6.
- Trotoar z 10..12,4 lalu jalan z 12,4..16 (ojol lewat dan berhenti di depan apotek).
- Papan tanda tambah hijau tosca (bahan "led_salib") berkedip pelan oleh website.
- "proto_motor_isi" (motor + pengemudi ojol) dan "proto_motor_kosong" disimpan 50 m di bawah tanah;
  website menggandakannya. Titik antre, kursi, dan rak harus sama dengan peta-apotek.ts.
"""
import math
import os
import sys
import tempfile

import bpy

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import buat_klinik as bk  # noqa: E402

LEBAR, DALAM = 18.0, 16.0
bk.LEBAR, bk.DALAM = LEBAR, DALAM  # B(x, z) memusatkan diorama di (0, 0)
APOTEK_GLB = os.path.join(bk.FOLDER_3D, "apotek.glb")
APOTEK_BLEND = os.path.join(bk.ROOT, "aset-3d", "apotek.blend")
POSTER = os.path.join(bk.FOLDER_3D, "apotek-poster.jpg")

kotak, tabung, tabung_miring, bola, tulisan, bahan, gabung = (
    bk.kotak, bk.tabung, bk.tabung_miring, bk.bola, bk.tulisan, bk.bahan, bk.gabung)
kelompok, orang, kursi, monitor, tanaman = bk.kelompok, bk.orang, bk.kursi, bk.monitor, bk.tanaman

X1, X2, Z1, Z2 = 1.5, 16.5, 1.0, 10.0   # batas toko
# Seluruh blok jalan (lebih lebar dari toko): ruko tetangga, gedung di belakang, jalan dua lajur, trotoar seberang.
DX1, DX2, DZ1, DZ2 = -16.0, 34.0, -8.0, 22.0
JALAN_Z1, JALAN_Z2 = 12.4, 17.6          # jalan: parkir tepi 12,4..13,9, lajur timur ~14,8, lajur barat ~16,7
PINTU_X = 6.0
TINGGI = 3.2
MEJA_Z = 5.0                            # garis tengah meja kasir / layanan

TOSCA = lambda: bahan("a_tosca", "#047d78", 0.5)
TOSCA_MUDA = lambda: bahan("a_tosca_muda", "#38b2ad", 0.5)
DINDING = lambda: bahan("a_dinding", "#f6f4f0", 0.85)
LANTAI = lambda: bahan("a_lantai", "#eef2f1", 0.9)
KACA = lambda: bahan("a_kaca", "#cfe6ea", 0.05, 0.2)
KUSEN = lambda: bahan("a_kusen", "#e3e7e7", 0.5)
TROTOAR = lambda: bahan("a_trotoar", "#e2e6e5", 0.95)
ASPAL = lambda: bahan("a_aspal", "#55565c", 0.9)
MARKA = lambda: bahan("a_marka", "#f4f4f2", 0.6)
PELAT = lambda: bahan("a_pelat", "#dfe9e7", 0.95)
TEKS = lambda: bahan("a_teks", "#1d3533", 0.6)
PUTIH = lambda: bahan("a_putih", "#ffffff", 0.6)
GELAP = lambda: bahan("a_gelap", "#2b2e33", 0.4)
KAYU = lambda: bahan("a_kayu", "#d9b48a", 0.6)
HIJAU_OJOL = "#2fa84f"


def lampu_emisi(nama, hexwarna, kuat=3.0):
    m = bahan(nama, hexwarna, 0.4)
    p = next(n for n in m.node_tree.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled")
    p.inputs["Emission Color"].default_value = (*bk._rgb(hexwarna), 1)
    p.inputs["Emission Strength"].default_value = kuat
    return m


def dinding_kaca(x1, z1, x2, z2, y2=TINGGI, jarak=1.5):
    panjang = math.hypot(x2 - x1, z2 - z1)
    sudut = math.atan2(-(z2 - z1), x2 - x1)
    cx, cz = (x1 + x2) / 2, (z1 + z2) / 2
    kotak(panjang, 0.05, y2 - 0.1, (cx, cz, 0.1), KACA(), 0, sudut)
    n = max(1, round(panjang / jarak))
    for i in range(n + 1):
        t = i / n
        kotak(0.1, 0.1, y2 - 0.1, (x1 + (x2 - x1) * t, z1 + (z2 - z1) * t, 0.1), KUSEN(), 0.01)
    kotak(panjang + 0.1, 0.14, 0.12, (cx, cz, 0.1), KUSEN(), 0.01, sudut)


# ---------------------------------------------------------------------------- luar: pelat, trotoar, jalan
def bangun_luar():
    cx, cz, w, d = (DX1 + DX2) / 2, (DZ1 + DZ2) / 2, DX2 - DX1, DZ2 - DZ1
    kotak(w, d, 0.5, (cx, cz, -0.52), PELAT(), 0.15, seg=3)
    kotak(w, 2.4, 0.14, (cx, 11.2, 0), TROTOAR(), 0.03)                       # trotoar depan toko
    kotak(w, 2.0, 0.14, (cx, JALAN_Z2 + 1.0, 0), TROTOAR(), 0.03)             # trotoar seberang
    kotak(w, DZ2 - JALAN_Z2 - 2.0, 0.08, (cx, (JALAN_Z2 + 2.0 + DZ2) / 2, 0), bahan("a_rumput", "#a9cf7b", 0.95), 0.02)
    bk.grid(w, JALAN_Z2 - JALAN_Z1, (cx, (JALAN_Z1 + JALAN_Z2) / 2, 0), ASPAL(), 0.6)
    for x in range(int(DX1), int(DX2), 3):                                     # garis tengah putus-putus
        kotak(1.5, 0.12, 0.01, (x + 0.75, 15.75, 0.005), MARKA(), 0)
    kotak(w, 0.1, 0.01, (cx, 13.9, 0.005), MARKA(), 0)                         # garis tepi lajur parkir
    for i in range(8):                                                         # zebra cross di kiri apotek
        kotak(0.5, JALAN_Z2 - JALAN_Z1 - 0.4, 0.01, (-4.6 + i * 0.85, (JALAN_Z1 + JALAN_Z2) / 2, 0.006), MARKA(), 0)
    # Petak parkir motor ojol di tepi jalan depan apotek
    for dx in (0, 2.4):
        kotak(0.08, 1.4, 0.01, (9.6 + dx, 13.1, 0.006), MARKA(), 0)
    kotak(2.48, 0.08, 0.01, (10.8, 12.45, 0.006), MARKA(), 0)
    # Parkir motor di kiri apotek (jalan kecil ke belakang)
    kotak(4.6, 9.4, 0.06, (-0.9, 5.7, 0), ASPAL(), 0)
    gabung("halaman_jalan")
    # Halaman toko: lantai berpetak (supaya bayangan lembut terlihat halus)
    kotak(X2 - X1 + 0.3, Z2 - Z1 + 0.3, 0.1, ((X1 + X2) / 2, (Z1 + Z2) / 2, 0), DINDING(), 0.02)
    bk.grid(X2 - X1, Z2 - Z1, ((X1 + X2) / 2, (Z1 + Z2) / 2, 0.105), LANTAI(), 0.3)
    kotak(7.0, 0.04, 0.003, (10.6, 6.5, 0.11), TOSCA_MUDA(), 0)   # garis antre di depan meja kasir
    gabung("lantai_toko")


def bangun_dinding():
    kotak(X2 - X1 + 0.2, 0.2, TINGGI, ((X1 + X2) / 2, Z1, 0.1), DINDING(), 0.02)    # belakang
    kotak(0.2, Z2 - Z1, TINGGI, (X2, (Z1 + Z2) / 2, 0.1), DINDING(), 0.02)          # kanan
    kotak(X2 - X1 + 0.2, 0.06, 0.1, ((X1 + X2) / 2, Z1 + 0.13, 2.55), TOSCA(), 0)  # pita tosca di dinding belakang
    dinding_kaca(X1, Z1, X1, Z2)                                                     # kiri (kaca)
    dinding_kaca(X1, Z2, PINTU_X - 0.95, Z2)                                         # depan kiri pintu
    dinding_kaca(PINTU_X + 0.95, Z2, X2, Z2)                                         # depan kanan pintu
    # Papan nama di atas kaca depan
    with kelompok((PINTU_X + X2) / 2 + 0.5, Z2 + 0.05, 0.0, TINGGI - 0.05):
        kotak(7.6, 0.16, 0.62, (0, 0, 0), PUTIH(), 0.04)
        kotak(7.62, 0.18, 0.1, (0, 0, 0), TOSCA(), 0.01)
        tulisan("APOTEK SIMKlinik", (0.45, 0.09, 0.36), 0.36, TEKS(), 0.01)
        kotak(0.34, 0.05, 0.1, (-2.95, 0.09, 0.36), TOSCA(), 0.01)
        kotak(0.1, 0.05, 0.34, (-2.95, 0.09, 0.19), TOSCA(), 0.01)
    gabung("dinding")
    bk.pintu_kaca(PINTU_X, Z2, 1.8, True, "MASUK", "#047d78", nama="pintu_apotek")


# ---------------------------------------------------------------------------- isi toko
def gondola(x, z, w, tinggi=1.35):
    """Rak pajang dua sisi (obat bebas, vitamin) di area pembeli."""
    bk.rak_obat(x, z + 0.21, w, True, tinggi, 3)     # sisi selatan menghadap selatan (ke kamera)
    bk.rak_obat(x, z - 0.21, w, False, tinggi, 3)    # sisi utara menghadap utara


def isi_toko():
    # Rak obat di dinding belakang (khusus apoteker) dan satu rak obat bebas di dinding kanan, jauh dari meja kasir.
    for x in (4.9, 7.5, 10.1, 12.7, 15.2):
        bk.rak_obat(x, Z1 + 0.32, 2.5, True, 2.3, 5)
    bk.rak_obat(X2 - 0.32, 8.4, 2.6, -math.pi / 2, 1.9, 4)
    # Meja kasir & pelayanan resep: lebih pendek dan dimajukan, jadi ada ruang lega antara meja dan rak.
    # Pembeli wajib membayar di sini sebelum pulang (lihat peta-apotek.ts).
    bk.meja_layanan(10.6, MEJA_Z, 6.4, True, "KASIR  ·  RESEP  ·  PESANAN ONLINE", dalam=0.7, tinggi=1.0)
    for x in (8.6, 11.4):
        monitor(x, MEJA_Z - 0.15, 1.05, False, 0.42)
        with kelompok(x + 0.45, MEJA_Z + 0.05, 0.0, 1.05):          # mesin kasir + pembaca kartu
            kotak(0.32, 0.26, 0.12, (0, 0, 0), GELAP(), 0.02)
            kotak(0.12, 0.1, 0.1, (0.05, 0.08, 0.12), bahan("a_edc", "#3a4150", 0.4), 0.01)
        with kelompok(x, MEJA_Z + 0.36, 0.0, 1.05):                  # papan "KASIR" berdiri di meja
            kotak(0.05, 0.05, 0.28, (0, 0, 0), bahan("a_tiang", "#a8adb3", 0.35), 0)
            kotak(0.75, 0.05, 0.26, (0, 0, 0.28), TOSCA(), 0.02)
            tulisan("KASIR", (0, 0.03, 0.41), 0.13, bahan("a_teks_putih", "#ffffff", 0.5), 0.003)
    with kelompok(13.2, MEJA_Z - 0.05, 0.0, 1.05):        # rak kecil kantong obat siap ambil (pesanan online)
        kotak(0.9, 0.35, 0.03, (0, 0, 0), PUTIH(), 0.005)
        for i, w in enumerate(("#ffffff", "#e8f5f3", "#ffffff")):
            kotak(0.22, 0.14, 0.26, (-0.28 + i * 0.28, 0, 0.03), bahan(f"a_kantong_{i}", w, 0.8), 0.02)
            kotak(0.08, 0.145, 0.03, (-0.28 + i * 0.28, 0, 0.18), TOSCA(), 0)
    # Layar nomor antrean apotek dan papan petunjuk di dinding belakang
    bk.layar_dinding(3.0, Z1 + 0.13, 1.6, 1.3, True)
    with kelompok(13.2, Z1 + 0.13, 0.0, 2.6):
        kotak(1.6, 0.04, 0.32, (0, 0, 0), TOSCA(), 0.02)
        tulisan("Pesanan Online", (0, 0.03, 0.17), 0.12, bahan("a_teks_putih", "#ffffff", 0.5), 0.003)
    # Apoteker kasir (diam) di belakang meja: jas putih, hijab / rambut pendek
    orang(8.6, MEJA_Z - 0.65, True, bahan("a_baju_apoteker", "#38b2ad"), jenis="jas", rambut="hijab:#047d78", kulit=1, kartu=True)
    orang(11.4, MEJA_Z - 0.65, True, bahan("a_baju_apoteker2", "#5b7fbf"), jenis="jas", rambut="pendek", kulit=2, kartu=True)
    # Area pembeli: gondola, kursi tunggu, tanaman, timbangan
    gondola(3.9, 6.4, 2.6)
    bk.deret_kursi(3.6, 9.15, False, n=4)                 # menghadap utara (ke meja)
    tanaman(X1 + 0.45, Z1 + 0.5, 1.0)
    tanaman(X2 - 0.45, Z2 - 0.5, 0.9)
    with kelompok(8.4, 9.3, 0.0):                         # timbangan badan digital
        kotak(0.45, 0.4, 0.06, (0, 0, 0.1), bahan("a_timbangan", "#e6eaed", 0.4), 0.02)
        kotak(0.2, 0.08, 0.06, (0, -0.1, 0.16), lampu_emisi("a_layar_timbang", "#9fe2c8", 1.0), 0)
    # Pelanggan yang sudah duduk menunggu (statis)
    orang(2.79, 9.05, False, bahan("a_baju_tamu1", "#e9c46a"), duduk=True, pangkuan=True, rambut="hijab:#c2477a", kulit=0)
    gabung("isi_toko")


def bangun_teras():
    # Papan tanda tambah (salib apotek) menyala di pojok kanan depan
    with kelompok(16.2, 11.0, 0.0):
        tabung(0.07, 3.0, (0, 0, 0.14), bahan("a_tiang", "#a8adb3", 0.35), 10)
        kotak(1.1, 0.24, 1.1, (0, 0, 3.0), PUTIH(), 0.06)
        kotak(0.8, 0.26, 0.26, (0, 0, 3.42), lampu_emisi("led_salib", "#22c58b", 3.0), 0.02)
        kotak(0.26, 0.26, 0.8, (0, 0, 3.15), lampu_emisi("led_salib", "#22c58b", 3.0), 0.02)
    # Bangku dan tanaman di teras
    with kelompok(13.6, 10.75, 0.0, 0.14):
        kotak(1.6, 0.45, 0.07, (0, 0, 0.42), KAYU(), 0.02)
        for dx in (-0.7, 0.7):
            kotak(0.07, 0.4, 0.42, (dx, 0, 0), bahan("a_kaki_bangku", "#7d838a", 0.4), 0.01)
    tanaman(PINTU_X - 1.35, 10.6, 0.8)
    tanaman(PINTU_X + 1.35, 10.6, 0.8)
    gabung("teras")


# ---------------------------------------------------------------------------- lingkungan: ruko, gedung, taman
KACA_TOKO = lambda: bahan("a_kaca_toko", "#9cc3c8", 0.12)
KACA_GELAP = lambda: bahan("a_kaca_gelap", "#4b5d66", 0.2)


def ruko(x1, x2, lantai, warna, nama_toko, warna_tenda, z_bel=2.0):
    """Ruko tetangga: lantai dasar berkaca dengan tenda dan papan nama, lantai atas berjendela, atap datar."""
    w, cx = x2 - x1, (x1 + x2) / 2
    h = 3.4 * lantai
    dinding = bahan(f"a_ruko_{warna[1:]}", warna, 0.85)
    kotak(w, Z2 - z_bel, h, (cx, (Z2 + z_bel) / 2, 0.1), dinding, 0.03)
    kotak(w + 0.3, Z2 - z_bel + 0.3, 0.35, (cx, (Z2 + z_bel) / 2, h + 0.1), bahan("a_parapet", "#eceae6", 0.8), 0.03)
    kotak(w - 0.8, 0.06, 2.4, (cx, Z2 + 0.03, 0.2), KACA_TOKO(), 0.01)          # etalase
    kotak(1.1, 0.08, 2.3, (cx + w / 4, Z2 + 0.05, 0.15), KACA_GELAP(), 0.01)     # pintu
    tenda = bahan(f"a_tenda_{warna_tenda[1:]}", warna_tenda, 0.7)
    kotak(w - 0.4, 1.1, 0.08, (cx, Z2 + 0.55, 2.85), tenda, 0.02)
    kotak(w - 0.4, 0.06, 0.28, (cx, Z2 + 1.08, 2.6), tenda, 0.01)
    with kelompok(cx, Z2 + 0.06, 0.0, 3.15):                                     # papan nama
        kotak(min(w - 1.0, 5.2), 0.1, 0.55, (0, 0, 0), PUTIH(), 0.03)
        tulisan(nama_toko, (0, 0.06, 0.28), 0.3, TEKS(), 0.008)
    for i in range(1, lantai):
        n = max(1, int((w - 0.8) / 2.3))
        for k in range(n):
            x = x1 + 0.4 + (k + 0.5) * (w - 0.8) / n
            kotak(1.3, 0.06, 1.5, (x, Z2 + 0.03, 3.4 * i + 0.9), KACA_GELAP(), 0.01)
            kotak(1.4, 0.18, 0.06, (x, Z2 + 0.08, 3.4 * i + 0.85), PUTIH(), 0.005)
    # Atap: unit AC dan tandon air
    kotak(1.0, 0.7, 0.6, (x1 + 1.2, (Z2 + z_bel) / 2, h + 0.45), bahan("a_mesin", "#d9d6d1", 0.6), 0.03)
    tabung(0.55, 1.1, (x2 - 1.4, z_bel + 1.4, h + 0.45), bahan("a_tandon", "#4c86b5", 0.5), 16)


def gedung_belakang(x1, x2, z1, z2, h, warna):
    dinding = bahan(f"a_gedung_{warna[1:]}", warna, 0.85)
    kotak(x2 - x1, z2 - z1, h, ((x1 + x2) / 2, (z1 + z2) / 2, 0), dinding, 0.04)
    kotak(x2 - x1 + 0.3, z2 - z1 + 0.3, 0.35, ((x1 + x2) / 2, (z1 + z2) / 2, h), bahan("a_parapet", "#eceae6", 0.8), 0.03)
    for i in range(int(h // 3.2)):                                               # jendela di sisi selatan dan barat
        n = max(1, int((x2 - x1) / 2.2))
        for k in range(n):
            kotak(1.2, 0.06, 1.3, (x1 + (k + 0.5) * (x2 - x1) / n, z2 + 0.03, i * 3.2 + 1.0), KACA_GELAP(), 0.01)
        m = max(1, int((z2 - z1) / 2.4))
        for k in range(m):
            kotak(0.06, 1.2, 1.3, (x1 - 0.03, z1 + (k + 0.5) * (z2 - z1) / m, i * 3.2 + 1.0), KACA_GELAP(), 0.01)


def lampu_jalan(x, z, sudut):
    with kelompok(x, z, sudut):
        tabung(0.06, 4.0, (0, 0, 0.14), bahan("a_tiang", "#a8adb3", 0.35), 8)
        kotak(0.08, 0.9, 0.08, (0, 0.4, 4.05), bahan("a_tiang", "#a8adb3", 0.35), 0.01)
        kotak(0.28, 0.42, 0.1, (0, 0.85, 3.98), bahan("a_kap", "#f6f4ec", 0.4), 0.02)


def bangun_lingkungan():
    # Ruko kiri (di seberang parkir motor) dan kanan apotek
    ruko(-15.6, -9.4, 2, "#f3e3cf", "Kedai Kopi", "#8a5a44")
    ruko(-9.2, -3.2, 2, "#e4eef5", "Minimarket", "#d7583f")
    ruko(16.8, 23.6, 2, "#eaf2e6", "Laundry Kiloan", "#4c86b5")
    ruko(23.8, 33.6, 3, "#f6ede4", "Toko Roti", "#e9a13b")
    # Gedung di belakang blok (latar)
    for (x1, x2, h, w) in ((-15.6, -6.0, 10.5, "#dfe5ea"), (-5.6, 1.0, 7.2, "#efe9e1"), (1.6, 9.0, 9.6, "#e3ebe8"),
                           (9.4, 16.6, 12.8, "#e9e4ee"), (17.0, 25.0, 9.6, "#dfe8f1"), (25.4, 33.6, 13.6, "#ece6dc")):
        gedung_belakang(x1, x2, -7.4, 0.2 if x1 >= 1.6 and x2 <= 16.6 else 1.6, h, w)
    gabung("gedung_lingkungan")
    # Pohon, lampu jalan, halte, bangku di trotoar
    for x in (-13.0, -6.2, 19.6, 27.0, 32.4):
        kotak(1.1, 1.1, 0.18, (x, 11.7, 0.1), bahan("a_tepi_pohon", "#cfd6d4", 0.9), 0.03)
        bk.pohon(x, 11.7, 0.85)
    for x in (-14.0, -8.0, -2.0, 4.0, 10.0, 16.0, 22.0, 28.0, 33.0):
        bk.pohon(x, 20.6, 0.9 if int(x) % 2 else 0.75, bulat=int(x) % 3 != 0)
    for x in (-10.0, 30.0):
        lampu_jalan(x, 12.0, math.pi)
    for x in (-3.0, 13.0):
        lampu_jalan(x, JALAN_Z2 + 0.4, 0.0)
    with kelompok(22.0, JALAN_Z2 + 1.4, math.pi):                               # halte bus di seberang
        for dx in (-1.4, 1.4):
            kotak(0.08, 0.08, 2.4, (dx, -0.45, 0.14), bahan("a_tiang", "#a8adb3", 0.35), 0.01)
        kotak(3.2, 1.3, 0.1, (0, 0, 2.5), TOSCA(), 0.03)
        kotak(3.0, 0.04, 1.6, (0, -0.55, 0.7), KACA(), 0)
        kotak(2.6, 0.4, 0.06, (0, -0.3, 0.55), KAYU(), 0.02)
    # Motor-motor terparkir di kiri apotek
    for i, z in enumerate((3.6, 4.8, 6.0, 7.2, 8.4)):
        with kelompok(-0.9, z, math.pi / 2 if i % 2 else -math.pi / 2):
            for dx in (-0.6, 0.6):
                tabung_miring(0.25, (dx, -0.05, 0.25), (dx, 0.05, 0.25), GELAP(), 12)
            kotak(1.25, 0.32, 0.3, (0, 0, 0.3), bahan(f"a_motor_parkir_{i}", ["#c0392b", "#2b3440", "#e5e5e5", "#2f6db5", "#5b5f66"][i], 0.35), 0.07)
            kotak(0.5, 0.3, 0.1, (-0.25, 0, 0.62), bahan("a_jok", "#1b1d21", 0.6), 0.04)
    bk.pohon(-2.6, 1.8, 0.7)
    gabung("taman_lingkungan")
    # Mobil terparkir di tepi jalan (statis)
    for (x, w) in ((-12.0, "#f4f4f4"), (20.5, "#8fa3b8"), (26.6, "#d7583f")):
        bk.mobil(x, 13.15, w)
    gabung("mobil_parkir")


def prototipe_mobil():
    """Mobil yang lewat (digandakan website), menghadap +x, disimpan 50 m di bawah tanah."""
    for i, w in enumerate(("#f4f4f4", "#38b2ad", "#2b3440", "#f2c94c")):
        bk.mobil(-40 - i * 6, -40, w)
        gabung(f"proto_mobil_{i}")
        o = bpy.data.objects[f"proto_mobil_{i}"]
        bpy.context.scene.cursor.location = bk.B(-40 - i * 6, -40)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
        o.location = (0, 0, -50)


# ---------------------------------------------------------------------------- prototipe motor ojol
def motor(x, z, isi):
    """Motor matik menghadap +x lokal (timur). isi=True: dengan pengemudi ojol berjaket hijau."""
    badan = bahan("a_motor", "#2b3440", 0.35)
    with kelompok(x, z, 0.0):
        for dx in (-0.62, 0.62):
            tabung_miring(0.26, (dx, -0.06, 0.26), (dx, 0.06, 0.26), GELAP(), 16)
        kotak(1.3, 0.34, 0.32, (-0.05, 0, 0.32), badan, 0.08, seg=2)          # bodi bawah
        kotak(0.52, 0.32, 0.12, (-0.28, 0, 0.66), bahan("a_jok", "#1b1d21", 0.6), 0.05)
        kotak(0.22, 0.4, 0.55, (0.58, 0, 0.45), badan, 0.06)                  # bodi depan
        tabung_miring(0.025, (0.62, -0.32, 1.05), (0.62, 0.32, 1.05), GELAP(), 8)  # setang
        kotak(0.46, 0.46, 0.42, (-0.68, 0, 0.72), bahan("a_kotak_ojol", HIJAU_OJOL, 0.5), 0.05)  # kotak pengantaran
    if isi:
        # Pengemudi duduk: badan sedikit condong, tangan ke setang, helm hijau
        with kelompok(x - 0.1, z, math.pi / 2):
            orang(0, 0, True, bahan("a_jaket_ojol", HIJAU_OJOL), duduk=True, rambut="botak", kulit=1)
            bola(0.14, (0, -0.01, 1.28), bahan("a_helm", HIJAU_OJOL, 0.3), (1, 1.08, 0.95))


def prototipe_motor():
    for nama, isi in (("proto_motor_isi", True), ("proto_motor_kosong", False)):
        motor(-30, -30, isi)
        gabung(nama)
        o = bpy.data.objects[nama]
        bpy.context.scene.cursor.location = bk.B(-30, -30)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
        o.location = (0, 0, -50)


# ---------------------------------------------------------------------------- poster
def render_poster():
    """Gambar pembuka hero apotek, sudutnya sama dengan kamera awal peta-apotek.ts (KAMERA)."""
    from mathutils import Vector
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    dunia = bpy.data.worlds.new("dunia_poster")
    sc.world = dunia
    dunia.use_nodes = True
    bg = next(n for n in dunia.node_tree.nodes if n.bl_idname == "ShaderNodeBackground")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = 0.6
    sun = bpy.data.lights.new("matahari", "SUN")
    sun.energy = 1.8
    sun.angle = math.radians(6)
    o = bpy.data.objects.new("matahari", sun)
    sc.collection.objects.link(o)
    o.rotation_euler = (-Vector((-12, -16, 22))).normalized().to_track_quat("-Z", "Y").to_euler()
    # Kamera: rumus sama dengan PetaApotek.aturKamera() (koordinat three.js -> Blender: x, -z, y).
    t3 = Vector((KAMERA["pandang"][0] - LEBAR / 2, KAMERA["pandang"][2], KAMERA["pandang"][1] - DALAM / 2))
    a, e, d = math.radians(KAMERA["azimut"]), math.radians(KAMERA["tinggi"]), KAMERA["jarak"]
    pos3 = t3 + Vector((math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e))) * d
    kanan = (t3 - pos3).cross(Vector((0, 1, 0))).normalized() * (-KAMERA["geser"] * d)   # sama dengan GESER_TEKS
    pos3 += kanan
    t3 += kanan
    ke_b = lambda v: Vector((v.x, -v.z, v.y))
    cam = bpy.data.objects.new("kamera_poster", bpy.data.cameras.new("kamera_poster"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(30)
    cam.data.clip_end = 300
    cam.location = ke_b(pos3)
    cam.rotation_euler = (ke_b(t3) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    png = os.path.join(tempfile.gettempdir(), "apotek-poster.png")
    sc.render.filepath = png
    bpy.ops.render.render(write_still=True)
    # Simpan sebagai JPEG berlatar warna halaman, supaya tepi poster menyatu dengan hero.
    import numpy as np
    img = bpy.data.images.load(png)
    px = np.empty(len(img.pixels), dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    latar = np.array([0xf1, 0xf7, 0xf6], dtype=np.float32) / 255   # warna latar halaman (piksel PNG 8-bit = nilai sRGB)
    px[:, :3] = px[:, :3] * px[:, 3:4] + latar * (1 - px[:, 3:4])
    px[:, 3] = 1.0
    img.pixels.foreach_set(px.ravel())
    img.file_format = "JPEG"
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 82
    img.save_render(POSTER, scene=sc)
    print(f"SELESAI poster apotek: {os.path.getsize(POSTER) / 1024:.0f} KB -> {POSTER}")


# Kamera awal (sama dengan KAMERA di peta-apotek.ts): titik pandang (x, z, y), sudut dari selatan, sudut tinggi, jarak.
KAMERA = {"pandang": (10.0, 7.0, 0.6), "azimut": -30, "tinggi": 38, "jarak": 70, "geser": 0.3}


def main():
    bk._adegan_baru()
    bangun_luar()
    bangun_dinding()
    isi_toko()
    bangun_teras()
    bangun_lingkungan()
    prototipe_motor()
    prototipe_mobil()
    bk.panggang_ao([o for o in bpy.data.objects if o.type == "MESH"])
    bpy.ops.wm.save_as_mainfile(filepath=APOTEK_BLEND)
    mentah = os.path.join(tempfile.gettempdir(), "apotek-mentah.glb")
    bpy.ops.export_scene.gltf(
        filepath=mentah, export_format="GLB", export_apply=True, export_yup=True, export_texcoords=False,
        export_animations=False, export_cameras=False, export_lights=False, export_materials="EXPORT",
    )
    bk._kompres(mentah, APOTEK_GLB)
    jumlah = sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    print(f"SELESAI apotek: {len(bpy.data.objects)} objek, {jumlah} poligon, "
          f"{os.path.getsize(APOTEK_GLB) / 1024:.0f} KB -> {APOTEK_GLB}")
    render_poster()


if __name__ == "__main__":
    main()
