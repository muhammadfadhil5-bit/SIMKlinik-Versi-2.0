"""
Merender video tur kamera klinik (opsi "video" untuk hero halaman klinik) dari klinik.blend.

Jalankan dari folder proyek (C:\\laragon\\www\\SimFaskes), setelah buat_klinik.py:

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/render_video.py
    ... --python aset-3d/render_video.py -- uji 200      (render satu gambar di frame 200 untuk pratinjau)

Hasil: frontend-angular/public/3d/tur-klinik.mp4 dan tur-klinik.jpg (gambar pembuka).

Urutan langkah dan sudut kamera sama dengan tur 3D di website (hero-alur.ts dan peta-3d.ts):
ikhtisar, pendaftaran, triage, dokter, laboratorium, kasir & farmasi. Satu langkah = DETIK_LANGKAH detik.
Isi video tetap (rekaman), jadi pasien di video adalah pasien contoh, bukan data antrean asli.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import buat_klinik as bk  # noqa: E402

FPS = 24
DETIK_LANGKAH = 5
F = FPS * DETIK_LANGKAH           # frame per langkah
PINDAH_KAMERA = int(FPS * 1.5)     # lama kamera berpindah
LAMA_JALAN = int(FPS * 3.0)        # lama pasien contoh berjalan ke ruangan berikutnya
LANGKAH = [None, "tunggu", "triage", "dokter", "lab", "kasir"]
LEBAR_VIDEO, TINGGI_VIDEO = 1280, 720
VIDEO = os.path.join(bk.ROOT, "frontend-angular", "public", "3d", "tur-klinik.mp4")
POSTER = os.path.join(bk.ROOT, "frontend-angular", "public", "3d", "tur-klinik.jpg")
RUANG = {r[0]: r for r in bk.RUANG}


# ---------------------------------------------------------------------------- koordinat
def three_ke_blender(v):
    """Koordinat three.js (y ke atas, z ke selatan) -> Blender (z ke atas, y ke utara)."""
    return Vector((v.x, -v.z, v.y))


def ke3d(x, z, y=0.0):
    return Vector((x - bk.LEBAR / 2, y, z - bk.DALAM / 2))


def sudut_kamera(rid):
    """Sama persis dengan Peta3D.fokus() di website (layar lebar, isi digeser ke kanan)."""
    if rid is None:
        target, pos = Vector((0, 0, 0.6)), Vector((0, 21, 21))
        geser = -4.6
    else:
        _, x, z, w, d, _ = RUANG[rid]
        target = ke3d(x + w / 2, z + d / 2)
        pos = target + Vector((0, 9.5, 10.5 if z < bk.LORONG_Z else -10.5))
        geser = -2.8
    maju = (target - pos).normalized()
    kanan = maju.cross(Vector((0, 1, 0))).normalized()
    pos += kanan * geser
    target += kanan * geser
    return three_ke_blender(pos), three_ke_blender(target)


def slot(rid, i):
    """Sama dengan posisiSlot() di alur.ts."""
    _, x, z, w, d, _ = RUANG[rid]
    kolom = max(1, int((w - 1.2) // 0.9))
    baris = max(1, int((d - 1.6) // 0.9))
    n = min(i, kolom * baris - 1)
    atas = z < bk.LORONG_Z
    z_awal = z + d - 0.8 if atas else z + 0.8
    return (x + 0.9 + (n % kolom) * 0.9, z_awal + (-1 if atas else 1) * (n // kolom) * 0.9)


def depan_pintu(rid):
    _, x, z, w, d, _ = RUANG[rid]
    return (x + w / 2, bk.LORONG_Z)


def B(p):
    x, y, _ = bk.B(p[0], p[1])
    return Vector((x, y, 0))


# ---------------------------------------------------------------------------- isi scene
def warna(hexw):
    h = hexw.lstrip("#")
    return tuple(bk._linear(int(h[i:i + 2], 16)) for i in (0, 2, 4))


def siapkan_scene():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = LEBAR_VIDEO, TINGGI_VIDEO
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    sc.frame_start, sc.frame_end = 1, F * len(LANGKAH)
    try:
        sc.view_settings.view_transform = "Standard"  # warna sama dengan website, tanpa efek film
    except Exception:  # noqa: BLE001
        pass

    dunia = bpy.data.worlds.new("dunia")
    sc.world = dunia
    dunia.use_nodes = True
    bg = next(n for n in dunia.node_tree.nodes if n.bl_idname == "ShaderNodeBackground")
    bg.inputs["Color"].default_value = (*warna("#f6efe6"), 1)
    bg.inputs["Strength"].default_value = 0.55

    try:
        sc.eevee.taa_render_samples = 24  # cukup halus untuk video, jauh lebih cepat dari bawaan 64
    except Exception:  # noqa: BLE001
        pass

    matahari = bpy.data.lights.new("matahari", "SUN")
    matahari.energy = 1.7
    matahari.angle = math.radians(8)
    o = bpy.data.objects.new("matahari", matahari)
    sc.collection.objects.link(o)
    arah = -three_ke_blender(Vector((-9, 16, 11))).normalized()
    o.rotation_euler = arah.to_track_quat("-Z", "Y").to_euler()

    # Halaman luar
    bpy.ops.mesh.primitive_plane_add(size=140, location=(0, 0, -0.31))
    halaman = bpy.context.active_object
    halaman.data.materials.append(bk.bahan("halaman", "#f6efe6", 1.0))


def papan_ruangan():
    """Nama ruangan berwarna oranye yang selalu menghadap kamera."""
    for rid, x, z, w, d, _ in bk.RUANG:
        nomor = [r[0] for r in bk.RUANG].index(rid)
        nama = {"tunggu": "1  DAFTAR & TUNGGU", "triage": "2  TRIAGE", "dokter": "3  DOKTER", "lab": "4  LAB",
                "kasir": "5  KASIR & OBAT", "keluar": "6  SELESAI"}[rid]
        atas = z < bk.LORONG_Z
        px, pz = x + w / 2, (z + 0.6) if atas else (z + d - 0.6)
        bpy.ops.object.text_add(location=bk.B(px, pz, 3.0))  # di atas dinding 2,6 m
        t = bpy.context.active_object
        t.data.body = nama
        t.data.size = 0.32
        t.data.align_x = "CENTER"
        t.data.extrude = 0.01
        t.data.materials.append(bk.bahan("teks_oranye", "#f26a1b", 0.5))
        t.name = f"papan_{nomor}"
        # Selalu sejajar layar kamera (seperti papan nama di website)
        c = t.constraints.new("COPY_ROTATION")
        c.target = bpy.data.objects["kamera"]


def pasien_diam():
    """Beberapa pasien yang berdiri di ruangan (isi video tetap, bukan data asli)."""
    isi = [("tunggu", "#2f7fbf"), ("tunggu", "#c2477a"), ("triage", "#d98a1c"), ("dokter", "#2f7fbf"),
           ("kasir", "#3f9a5c"), ("kasir", "#c2477a")]
    hitung = {}
    for rid, w in isi:
        i = hitung.get(rid, 0)
        hitung[rid] = i + 1
        x, z = slot(rid, i)
        atas = RUANG[rid][2] < bk.LORONG_Z
        bk.orang(x, z, not atas, bk.bahan(f"baju_pasien_{w[1:]}", w))
    bk.gabung("pasien_diam")


def buat_pemandu():
    """Pasien contoh berbaju oranye, dibuat di titik tengah denah lalu dianimasikan."""
    bk.orang(bk.LEBAR / 2, bk.DALAM / 2, True, bk.bahan("baju_pemandu", "#f26a1b"))
    o = bk.gabung("pemandu")
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return o


# ---------------------------------------------------------------------------- animasi
def animasi_kamera():
    cam_data = bpy.data.cameras.new("kamera")
    cam_data.sensor_fit = "VERTICAL"
    cam_data.angle = math.radians(30)
    cam = bpy.data.objects.new("kamera", cam_data)
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    sasaran = bpy.data.objects.new("sasaran_kamera", None)
    bpy.context.scene.collection.objects.link(sasaran)
    c = cam.constraints.new("TRACK_TO")
    c.target = sasaran
    c.track_axis, c.up_axis = "TRACK_NEGATIVE_Z", "UP_Y"

    bpy.context.preferences.edit.keyframe_new_interpolation_type = "BEZIER"  # kamera melambat di awal dan akhir
    for i, rid in enumerate(LANGKAH):
        pos, target = sudut_kamera(rid)
        awal = 1 + i * F
        for frame in ((awal + PINDAH_KAMERA) if i else 1, awal + F - 1):
            cam.location, sasaran.location = pos, target
            cam.keyframe_insert("location", frame=frame)
            sasaran.keyframe_insert("location", frame=frame)


def animasi_pemandu(o):
    """Pemandu masuk saat langkah 1, lalu pindah ruangan di awal setiap langkah berikutnya."""
    titik_titik = []  # (frame, posisi denah)
    masuk = (-0.8, bk.LORONG_Z)
    pref = bpy.context.preferences.edit
    pref.keyframe_new_interpolation_type = "LINEAR"  # berjalan dengan kecepatan tetap
    o.location = B(masuk)
    o.keyframe_insert("location", frame=1)
    sebelum = None
    for i, rid in enumerate(LANGKAH):
        if rid is None:
            continue
        awal = 1 + i * F
        tujuan = slot(rid, 2 if rid == "tunggu" else 1)
        if sebelum is None:
            jalur = [masuk, depan_pintu(rid), tujuan]
        else:
            jalur = [sebelum, (sebelum[0], bk.LORONG_Z), depan_pintu(rid), tujuan]
        panjang = [math.dist(jalur[k], jalur[k + 1]) for k in range(len(jalur) - 1)]
        total = sum(panjang) or 1
        t = awal
        titik_titik.append((t, jalur[0]))
        for k, p in enumerate(panjang):
            t += LAMA_JALAN * p / total
            titik_titik.append((t, jalur[k + 1]))
        sebelum = tujuan

    for k, (frame, p) in enumerate(titik_titik):
        o.location = B(p)
        pref.keyframe_new_interpolation_type = "LINEAR"
        o.keyframe_insert("location", frame=frame)
        # Langsung menghadap ke arah titik berikutnya (model menghadap selatan denah = -Y Blender)
        if k + 1 < len(titik_titik):
            q = titik_titik[k + 1][1]
            dx, dz = q[0] - p[0], q[1] - p[1]
            if abs(dx) + abs(dz) > 0.01:
                o.rotation_euler.z = math.atan2(dx, dz)
                pref.keyframe_new_interpolation_type = "CONSTANT"
                o.keyframe_insert("rotation_euler", index=2, frame=frame)


# ---------------------------------------------------------------------------- jalankan
def main():
    argumen = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.open_mainfile(filepath=bk.KELUAR_BLEND)
    siapkan_scene()
    animasi_kamera()
    papan_ruangan()
    pasien_diam()
    animasi_pemandu(buat_pemandu())
    sc = bpy.context.scene

    if argumen[:1] == ["uji"]:
        sc.frame_set(int(argumen[1]) if len(argumen) > 1 else 200)
        sc.render.image_settings.media_type = "IMAGE"
        sc.render.image_settings.file_format = "JPEG"
        sc.render.filepath = os.path.join(os.environ.get("TEMP", "."), "uji-render.jpg")
        bpy.ops.render.render(write_still=True)
        print("UJI", sc.render.filepath)
        return

    # Gambar pembuka (dipakai sebagai poster sebelum video siap diputar)
    sc.frame_set(1)
    sc.render.image_settings.media_type = "IMAGE"
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 82
    sc.render.filepath = POSTER
    bpy.ops.render.render(write_still=True)

    sc.render.image_settings.media_type = "VIDEO"
    sc.render.image_settings.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "MEDIUM"
    sc.render.ffmpeg.audio_codec = "NONE"
    sc.render.filepath = VIDEO
    bpy.ops.render.render(animation=True)
    print("SELESAI", VIDEO, f"{os.path.getsize(VIDEO) / 1024:.0f} KB")


main()
