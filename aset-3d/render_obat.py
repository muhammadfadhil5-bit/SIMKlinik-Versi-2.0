"""
Merender gambar produk katalog apotek (gaya foto produk toko online) dengan Blender.

Kemasan GENERIK buatan sendiri (bukan foto/merek produsen): nama generik, dosis, dan logo golongan obat
(lingkaran hijau = obat bebas, biru = bebas terbatas, merah berhuruf K = obat keras).

Jalankan dari folder proyek (C:\\laragon\\www\\SimFaskes):

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/render_obat.py

Hasil: frontend-angular/public/obat/<slug>.webp (512 x 512, latar transparan dengan bayangan lembut).
Slug = nama obat huruf kecil, selain huruf/angka diganti "-" (sama dengan gambarObat() di data/apotek.ts).
Obat baru yang belum punya gambar tetap tampil di website dengan ikon pengganti.
"""
import math
import os
import re
import sys

import bpy

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import buat_klinik as bk  # noqa: E402

bk.LEBAR = bk.DALAM = 0.0  # B(x, z) = (x, -z): depan kemasan menghadap -Y Blender (ke kamera)
FOLDER = os.path.join(bk.ROOT, "frontend-angular", "public", "obat")
kotak, tabung, tabung_miring, bola, tulisan, bahan = bk.kotak, bk.tabung, bk.tabung_miring, bk.bola, bk.tulisan, bk.bahan

SUDUT_LABEL = -28  # derajat; label botol diputar menghadap kamera
LOGO = {"BEBAS": "#2e9e4f", "BEBAS_TERBATAS": "#2463b8", "KERAS": "#d23b34"}

# nama (sama persis dengan data apotek), judul di kemasan, keterangan, golongan, bentuk, warna utama
PRODUK = [
    ("Paracetamol 500 mg", "Paracetamol", "500 mg · 10 tablet", "BEBAS", "dus", "#e8453c"),
    ("Antasida Doen tablet kunyah", "Antasida Doen", "tablet kunyah", "BEBAS", "dus", "#2fa3c9"),
    ("Oralit 200 ml", "Oralit", "untuk 200 ml air", "BEBAS", "sachet", "#f28c28"),
    ("Minyak kayu putih 60 ml", "Minyak Kayu Putih", "60 ml", "BEBAS", "botol_minyak", "#3e9b4f"),
    ("Ibuprofen 200 mg", "Ibuprofen", "200 mg · 10 tablet", "BEBAS_TERBATAS", "dus", "#7a59c2"),
    ("Klorfeniramin maleat (CTM) 4 mg", "CTM", "Klorfeniramin 4 mg", "BEBAS_TERBATAS", "dus", "#f2c94c"),
    ("Sirup obat batuk Dekstrometorfan 60 ml", "Dekstrometorfan", "sirup batuk 60 ml", "BEBAS_TERBATAS", "botol_sirup", "#c2477a"),
    ("Amoksisilin 500 mg", "Amoksisilin", "500 mg · 10 kapsul", "KERAS", "dus_kapsul", "#d23b34"),
    ("Asam mefenamat 500 mg", "Asam Mefenamat", "500 mg · 10 tablet", "KERAS", "dus", "#e07b39"),
    ("Amlodipin 5 mg", "Amlodipin", "5 mg · 10 tablet", "KERAS", "dus", "#2b6cb0"),
    ("Metformin 500 mg", "Metformin", "500 mg · 10 tablet", "KERAS", "dus", "#2f9e8f"),
    ("Omeprazol 20 mg", "Omeprazol", "20 mg · 10 kapsul", "KERAS", "dus_kapsul", "#8d6cc9"),
    ("Vitamin C 500 mg", "Vitamin C", "500 mg · 10 tablet", "VITAMIN", "dus", "#f5a623"),
    ("Vitamin B kompleks", "Vitamin B", "kompleks · 50 tablet", "VITAMIN", "botol_tablet", "#e9506b"),
    ("Minyak ikan omega-3", "Omega-3", "minyak ikan · 30 kapsul", "VITAMIN", "botol_omega", "#1f7fbf"),
    ("Masker medis 3 lapis", "Masker Medis", "3 lapis · 50 lembar", "ALKES", "dus_masker", "#38b2ad"),
    ("Termometer digital", "Termometer", "digital", "ALKES", "termometer", "#047d78"),
    ("Kasa steril 16 x 16 cm", "Kasa Steril", "16 x 16 cm · 10 lembar", "ALKES", "dus_kasa", "#2b8fd6"),
    ("Plester luka", "Plester Luka", "10 lembar", "ALKES", "dus_plester", "#e8763c"),
]


def slug(nama):
    return re.sub(r"[^a-z0-9]+", "-", nama.lower()).strip("-")


PUTIH = lambda: bahan("p_putih", "#fbfbfa", 0.45)
TEKS = lambda: bahan("p_teks", "#1d2b2a", 0.5)
TEKS_PUTIH = lambda: bahan("p_teks_putih", "#ffffff", 0.5)
PERAK = lambda: bahan("p_perak", "#aab3bc", 0.3)


def warna(nama, hexw, kasar=0.45):
    return bahan(f"p_{nama}_{hexw[1:]}", hexw, kasar)


def logo(x, z, y, gol):
    """Logo golongan obat di kemasan (lingkaran menghadap depan)."""
    if gol not in LOGO:
        return
    tabung_miring(0.075, (x, z, y), (x, z + 0.012, y), bahan("p_logo_tepi", "#111111"), 28)
    tabung_miring(0.064, (x, z + 0.004, y), (x, z + 0.016, y), warna("logo", LOGO[gol]), 28)
    if gol == "KERAS":
        tulisan("K", (x, z + 0.017, y), 0.085, bahan("p_logo_k", "#111111"), 0.003)


def muka_dus(w, d, h, judul, ket, gol, warna_utama, tinggi_pita=0.32):
    """Dus obat: badan putih, pita warna di atas, nama dan keterangan di depan, logo golongan."""
    kotak(w, d, h * (1 - tinggi_pita), (0, 0, 0), PUTIH(), 0.015)
    kotak(w, d, h * tinggi_pita, (0, 0, h * (1 - tinggi_pita)), warna("pita", warna_utama), 0.015)
    kotak(w + 0.006, d + 0.006, 0.03, (0, 0, h * 0.18), warna("garis", warna_utama), 0)
    ukuran = min(0.16, 1.05 * w / max(6, len(judul)))
    tulisan(judul, (0, d / 2 + 0.004, h * 0.52), ukuran, TEKS(), 0.004)
    tulisan(ket, (0, d / 2 + 0.004, h * 0.36), ukuran * 0.5, warna("ket", warna_utama, 0.6), 0.003)
    tulisan("SIMKlinik Farma", (-w * 0.18, d / 2 + 0.004, h * (1 - tinggi_pita / 2)), 0.055, TEKS_PUTIH(), 0.003)
    logo(w / 2 - 0.13, d / 2 + 0.002, h - 0.13, gol)


def blister(x, z, sudut, kapsul=False, warna_kapsul="#d23b34"):
    """Strip blister: lembar perak dengan 2 x 5 butir tablet / kapsul."""
    with bk.kelompok(x, z, sudut, 0.0):
        kotak(0.95, 0.42, 0.015, (0, 0, 0), PERAK(), 0.01)
        for i in range(5):
            for j in range(2):
                px, pz = -0.36 + i * 0.18, -0.1 + j * 0.2
                if kapsul:
                    bola(0.05, (px - 0.03, pz, 0.04), warna("kapsul_a", warna_kapsul, 0.3), (1.4, 0.9, 0.8))
                    bola(0.05, (px + 0.03, pz, 0.04), bahan("p_kapsul_b", "#f4f1ea", 0.3), (1.4, 0.9, 0.8))
                else:
                    bola(0.062, (px, pz, 0.02), bahan("p_tablet", "#fdfdfb", 0.5), (1, 1, 0.6))


def botol(r, h, warna_kaca, warna_tutup, judul, ket, gol, warna_label, alpha=1.0):
    """Botol dengan label menghadap kamera (diputar ke arah kamera)."""
    with bk.kelompok(0, 0, math.radians(SUDUT_LABEL), 0.0):
        tabung(r, h, (0, 0, 0), bahan(f"p_kaca_{warna_kaca[1:]}", warna_kaca, 0.15, alpha), 32, 0.03)
        tabung(r * 0.55, 0.12, (0, 0, h), bahan(f"p_leher_{warna_kaca[1:]}", warna_kaca, 0.15, alpha), 24)
        tabung(r * 0.62, 0.2, (0, 0, h + 0.1), warna("tutup", warna_tutup, 0.4), 28, 0.02)
        tabung(r + 0.006, h * 0.46, (0, 0, h * 0.12), PUTIH(), 32)
        tabung(r + 0.008, h * 0.12, (0, 0, h * 0.58), warna("label", warna_label), 32)
        ukuran = min(0.13, 2.4 * r / max(5, len(judul)))
        tulisan(judul, (0, r + 0.012, h * 0.48), ukuran, TEKS(), 0.004)
        tulisan(ket, (0, r + 0.012, h * 0.36), max(0.045, ukuran * 0.62), warna("ket", warna_label, 0.6), 0.003)
        logo(0, r + 0.004, h * 0.21, gol)


def bangun(judul, ket, gol, bentuk, w):
    if bentuk in ("dus", "dus_kapsul"):
        muka_dus(1.15, 0.38, 0.78, judul, ket, gol, w)
        blister(0.45, 0.62, math.radians(-18), kapsul=bentuk == "dus_kapsul", warna_kapsul=w)
    elif bentuk == "sachet":
        for i, dx in enumerate((-0.32, 0.32)):
            with bk.kelompok(dx, -0.1 + i * 0.18, math.radians(8 - i * 16), 0.0):
                kotak(0.62, 0.06, 0.95, (0, 0, 0), warna("sachet", w), 0.03, seg=3)
                kotak(0.64, 0.065, 0.08, (0, 0, 0.87), bahan("p_gerigi", "#f6f1ea"), 0.01)
                kotak(0.5, 0.066, 0.3, (0, 0, 0.3), PUTIH(), 0.02)
                tulisan(judul, (0, 0.036, 0.55), 0.12, TEKS_PUTIH(), 0.004)
                tulisan(ket, (0, 0.036, 0.45), 0.045, TEKS_PUTIH(), 0.002)
                logo(0.18, 0.034, 0.75, gol)
    elif bentuk == "botol_minyak":
        botol(0.24, 0.95, "#9fd3a8", "#2f6d3a", judul, ket, gol, w, 0.7)
    elif bentuk == "botol_sirup":
        botol(0.3, 0.85, "#7a3f1d", "#f4f4f2", judul, ket, gol, w, 0.85)
        with bk.kelompok(0.5, 0.45, 0.4, 0.0):  # sendok takar
            kotak(0.42, 0.08, 0.02, (0, 0, 0), bahan("p_sendok", "#f4f4f2", 0.3), 0.01)
            bola(0.08, (-0.25, 0, 0.03), bahan("p_sendok", "#f4f4f2", 0.3), (1, 1, 0.5))
    elif bentuk == "botol_tablet":
        botol(0.32, 0.8, "#fbfbfa", w, judul, ket, gol, w)
        for i in range(4):
            bola(0.06, (0.45 + i * 0.09, 0.4 + (i % 2) * 0.1, 0.03), bahan("p_tablet_vit", "#f5d76e", 0.4), (1, 1, 0.5))
    elif bentuk == "botol_omega":
        botol(0.3, 0.78, "#c47a1c", "#f4f4f2", judul, ket, gol, w, 0.85)
        for i in range(5):
            bola(0.07, (0.42 + (i % 3) * 0.13, 0.42 + (i // 3) * 0.14, 0.05), bahan("p_omega", "#f2b33d", 0.1), (1.5, 1, 0.75))
    elif bentuk == "dus_masker":
        muka_dus(1.3, 0.62, 0.62, judul, ket, gol, w, 0.3)
        with bk.kelompok(0.25, 0.7, math.radians(-12), 0.0):
            kotak(0.6, 0.36, 0.04, (0, 0, 0), bahan("p_masker", "#a9dbe6", 0.7), 0.06, seg=3)
            for s in (-1, 1):
                tabung_miring(0.012, (0.3 * s, -0.12, 0.03), (0.42 * s, 0.0, 0.03), PUTIH(), 8)
    elif bentuk == "dus_kasa":
        muka_dus(1.2, 0.5, 0.45, judul, ket, gol, w, 0.35)
        with bk.kelompok(0.35, 0.62, math.radians(-10), 0.0):
            kotak(0.42, 0.42, 0.03, (0, 0, 0), bahan("p_kasa", "#f7f6f2", 0.9), 0.01)
    elif bentuk == "dus_plester":
        muka_dus(1.1, 0.45, 0.6, judul, ket, gol, w, 0.32)
        with bk.kelompok(0.4, 0.62, math.radians(-25), 0.0):
            kotak(0.62, 0.17, 0.015, (0, 0, 0), bahan("p_plester", "#e8b48a", 0.6), 0.05, seg=3)
            kotak(0.2, 0.12, 0.018, (0, 0, 0.002), bahan("p_plester_tengah", "#f6ece2", 0.7), 0.02)
    elif bentuk == "termometer":
        muka_dus(1.0, 0.4, 0.55, judul, ket, gol, w, 0.32)
        with bk.kelompok(0.25, 0.6, math.radians(-20), 0.0):
            kotak(0.95, 0.16, 0.06, (0, 0, 0), PUTIH(), 0.05, seg=3)
            kotak(0.3, 0.1, 0.01, (0.12, 0, 0.06), bahan("p_lcd", "#cfe8d9", 0.2), 0.01)
            tabung_miring(0.025, (-0.47, 0, 0.03), (-0.62, 0, 0.03), PERAK(), 10)
            kotak(0.08, 0.06, 0.02, (0.36, 0, 0.055), warna("tombol", w), 0.01)


def siapkan_adegan():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 48
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    dunia = bpy.data.worlds.new("dunia")
    sc.world = dunia
    dunia.use_nodes = True
    bg = next(n for n in dunia.node_tree.nodes if n.bl_idname == "ShaderNodeBackground")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = 0.75
    for nama, energi, pos, ukuran in (("kunci", 260, (-2.2, -2.6, 3.2), 2.5), ("isi", 90, (2.6, -1.8, 1.6), 3.0)):
        cahaya = bpy.data.lights.new(nama, "AREA")
        cahaya.energy = energi
        cahaya.size = ukuran
        o = bpy.data.objects.new(nama, cahaya)
        sc.collection.objects.link(o)
        o.location = pos
        o.rotation_euler = (o.location.normalized() * -1).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, 0))
    lantai = bpy.context.active_object
    lantai.is_shadow_catcher = True
    cam = bpy.data.objects.new("kamera", bpy.data.cameras.new("kamera"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.05
    from mathutils import Vector
    pusat = Vector((0.12, 0.1, 0.42))
    cam.location = pusat + Vector((-math.sin(math.radians(28)), -math.cos(math.radians(28)), 0.42)).normalized() * 8
    cam.rotation_euler = (pusat - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.image_settings.file_format = "WEBP"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.image_settings.quality = 82


def main():
    os.makedirs(FOLDER, exist_ok=True)
    hanya = os.environ.get("HANYA")
    for nama, judul, ket, gol, bentuk, w in PRODUK:
        if hanya and slug(nama) not in hanya.split(","):
            continue
        bk._adegan_baru()
        siapkan_adegan()
        bangun(judul, ket, gol, bentuk, w)
        for o in list(bpy.context.scene.objects):
            if o.type == "MESH" and not o.is_shadow_catcher:
                for p in o.data.polygons:
                    p.use_smooth = o.name.startswith("Cylinder") or o.name.startswith("Ico")
        tujuan = os.path.join(FOLDER, f"{slug(nama)}.webp")
        bpy.context.scene.render.filepath = tujuan
        bpy.ops.render.render(write_still=True)
        print(f"SELESAI {slug(nama)}: {os.path.getsize(tujuan) / 1024:.0f} KB")


if __name__ == "__main__":
    main()
