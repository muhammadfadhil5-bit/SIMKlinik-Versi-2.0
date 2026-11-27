"""
Merender gambar poster hero halaman klinik (tampak luar gedung) dari klinik.blend.

Poster tampil SEKETIKA saat halaman dibuka, selama scene 3D dan model .glb masih dimuat, lalu memudar digantikan
scene 3D. Sudut kameranya sama dengan kamera pembuka tur di website (LUAR_JAUH di peta-3d.ts), jadi pergantiannya halus.

Jalankan dari folder proyek (C:\\laragon\\www\\SimFaskes), setelah buat_klinik.py:

    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --factory-startup --python aset-3d/render_poster.py

Hasil: frontend-angular/public/3d/klinik-poster.jpg (1920 x 1080).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import buat_klinik as bk  # noqa: E402

POSTER = os.path.join(bk.FOLDER_3D, "klinik-poster.jpg")
# Sama dengan LUAR_JAUH di frontend-angular/src/app/pages/klinik/peta-3d.ts (koordinat denah: x, z, tinggi y).
PANDANG = (-2, 4, 3)
KAMERA = (-25.6, 54.5, 53.2)
WARNA_LATAR = "#f1f7f6"  # sama dengan latar hero (tosca sangat muda)


def main():
    bpy.ops.wm.open_mainfile(filepath=bk.KELUAR_BLEND)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    try:
        sc.view_settings.view_transform = "Standard"  # warna sama dengan website, tanpa efek film
        sc.eevee.taa_render_samples = 64
    except Exception:  # noqa: BLE001
        pass

    # Cahaya meniru website: langit krem lembut (HemisphereLight) + matahari dari kiri-depan-atas.
    dunia = bpy.data.worlds.new("dunia")
    sc.world = dunia
    dunia.use_nodes = True
    bg = next(n for n in dunia.node_tree.nodes if n.bl_idname == "ShaderNodeBackground")
    bg.inputs["Color"].default_value = (*bk._rgb(WARNA_LATAR), 1)
    bg.inputs["Strength"].default_value = 0.55
    matahari = bpy.data.lights.new("matahari", "SUN")
    matahari.energy = 1.7
    matahari.angle = math.radians(6)
    o = bpy.data.objects.new("matahari", matahari)
    sc.collection.objects.link(o)
    # Arah matahari website: dari (-18, 32, 22) three.js ke titik pusat -> Blender (x, -z, y).
    o.rotation_euler = (-Vector((-18, -22, 32))).normalized().to_track_quat("-Z", "Y").to_euler()

    # Halaman luar: warnanya persis latar halaman web (memancarkan warna sendiri, tidak terpengaruh cahaya),
    # supaya tepi poster menyatu dengan latar krem hero.
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, -0.31))
    m = bpy.data.materials.new("halaman_poster")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*bk._rgb(WARNA_LATAR), 1)
    em.inputs["Strength"].default_value = 1.0
    keluar = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], keluar.inputs["Surface"])
    bpy.context.active_object.data.materials.append(m)

    cam = bpy.data.objects.new("kamera", bpy.data.cameras.new("kamera"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(30)  # fov vertikal kamera website
    cam.data.clip_end = 400
    pos, target = Vector(bk.B(*KAMERA)), Vector(bk.B(*PANDANG))
    cam.location = pos
    cam.rotation_euler = (target - pos).to_track_quat("-Z", "Y").to_euler()

    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 80
    sc.render.filepath = POSTER
    bpy.ops.render.render(write_still=True)
    print(f"SELESAI poster: {os.path.getsize(POSTER) / 1024:.0f} KB -> {POSTER}")


main()
