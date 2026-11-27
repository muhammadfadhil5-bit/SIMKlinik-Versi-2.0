# Spesifikasi Model 3D Hero Halaman Klinik

Hero halaman tiap klinik (`/cabang/klinik-utama`, `/cabang/klinik-pratama`) menampilkan denah klinik 3D dengan kamera tur
(lihat `frontend-angular/src/app/pages/klinik/hero-alur.ts` dan `peta-3d.ts`). Tutorial langkah demi langkah: [`TUTORIAL_MODEL_3D.md`](TUTORIAL_MODEL_3D.md).
Taruh file model di folder **`frontend-angular/public/3d/`**. Model dipakai otomatis tanpa mengubah kode. Tanpa file, dipakai bentuk sederhana dari kode.

**Status:** `klinik.glb` (±680 KB) dan `orang.glb` (±24 KB) dibuat dari script Blender `aset-3d/buat_klinik.py`.
Gaya: dinding putih 2,6 m bertepi tosca muda, sisi lorong rendah dan dinding luar selatan kaca (supaya kamera bisa melihat ke dalam),
lantai terang, manusia berskala asli ±1,7 m, bayangan lembut (AO) dipanggang ke warna titik (`COLOR_0`).
`orang.glb` punya kerangka 5 tulang dan animasi `jalan`/`diam`; bahan `baju` diwarnai ulang oleh website per poli.

## Membuat ulang atau mengubah klinik.glb

Ruangan dibuat oleh script, jadi perubahan paling aman dilakukan di script lalu dijalankan ulang:

```
"C:\Program Files\Blender Foundation\Blender 5.3lender.exe" --background --factory-startup --python aset-3d/buat_klinik.py
```

Hasilnya `frontend-angular/public/3d/klinik.glb` (sudah dikompres) dan `aset-3d/klinik.blend`.
`klinik.blend` boleh dibuka dan dirapikan manual di Blender, tetapi **akan tertimpa** bila script dijalankan ulang.
Kalau merapikan manual, simpan dengan nama lain lalu ekspor sendiri sesuai Bagian 5 tutorial.

| File | Isi | Wajib? |
|---|---|---|
| `public/3d/klinik.glb` | Ruangan, dinding, perabot, petugas (statis) | Tidak. Tanpa file ini dipakai perabot kotak bawaan |
| `public/3d/orang.glb` | Satu karakter pasien dengan animasi | Tidak. Tanpa file ini dipakai boneka sederhana |

## Aturan umum

- Format **glTF binary (`.glb`)**.
- Satuan **1 unit = 1 meter**. Sumbu Y ke atas (bawaan ekspor glTF dari Blender sudah benar).
- Gaya **low-poly** dengan warna polos (tanpa tekstur besar). Warna utama mengikuti tema (palet tosca Kemenkes): latar `#f1f7f6`, putih, tosca `#047d78`, tosca muda `#38b2ad`/`#a8dbd7`.
- Ukuran **total di bawah ±3 MB**. Kompres dengan meshopt, misalnya:
  `npx @gltf-transform/cli optimize masuk.glb public/3d/klinik.glb --compress meshopt`
  (kompresi Draco tidak didukung).

## Video tur (opsi pembanding)

`aset-3d/render_video.py` merender video tur kamera 30 detik dari `klinik.blend` (sudut kamera dan urutan langkah sama dengan website):

```
"C:\Program Files\Blender Foundation\Blender 5.3lender.exe" --background --factory-startup --python aset-3d/render_video.py
```

Hasilnya `public/3d/tur-klinik.mp4` dan gambar pembuka `tur-klinik.jpg`. Untuk membandingkan, buka
`/cabang/klinik-utama?tampilan=video`. Isi video tetap, jadi tidak bisa menampilkan antrean asli atau tiket pengunjung.

## klinik.glb

Ikuti denah di `frontend-angular/src/app/data/alur.ts`. Titik (0, 0, 0) model berada di **tengah lantai gedung**.
Enam ruangan berjajar **satu baris** sesuai urutan pelayanan, lorong di depannya, lalu fasad kaca menghadap jalan.

```
         x = -16                                                     x = +16
 z=-3.5  +-------+------+-------+-------+------+-------+   menara RS di belakang (utara)
         |1 Daftar|2     |3 Dokter|4 Lab  |5 Kasir|6      |
         |& tunggu|Triage|        |       |& obat|Selesai|   tiap ruangan 4 m dalam
 z=+0.5  +-------+------+-------+-------+------+-------+
         |               lorong 3 m (z = +2)                  -> pintu keluar (ujung timur)
 z=+3.5  +--^----------------------------------------------+   fasad kaca
            pintu masuk (x = -13), trotoar, lalu jalan
```

- Pintu tiap ruangan berada di **tengah sisi yang menghadap lorong**, lebar ±1,5 m. Jangan beri perabot di jalur pintu.
- Pasien berdiri berbaris di **2 m pertama dari pintu**. Taruh meja, rak, dan petugas di **bagian dalam** (dekat dinding jauh).
- Dinding sisi lorong dibuat **rendah (±0,5 m)** supaya isi ruangan terlihat dari kamera (kamera selalu dari depan/selatan).
- Objek bernama **`luar_*`** (atap lantai dasar, kaca fasad, kanopi pintu masuk) tampil saat tur di langkah "Datang"
  (tampak luar gedung) dan **dipudarkan** website saat kamera masuk ke ruangan.
- Beri nama mesh **lantai** tiap ruangan persis seperti ini, supaya bisa diklik:
  `ruang_tunggu`, `ruang_triage`, `ruang_dokter`, `ruang_lab`, `ruang_kasir`, `ruang_keluar`.
- Papan nama ruangan dan jumlah pasien dibuat dari kode, jadi **tidak perlu** tulisan di model.

## orang.glb

- Satu karakter setinggi ±1,7 m, berdiri di (0, 0, 0), **menghadap sumbu +Z**.
- Memakai rig (armature) dengan dua animasi bernama **`jalan`** (berulang) dan **`diam`** (berulang).
  Nama `walk` dan `idle` juga dikenali.
- Material baju diberi nama yang mengandung **`baju`** (atau `shirt`). Warna material ini diganti dari kode sesuai poli,
  dan menjadi tosca gelap untuk pasien yang mencari tiketnya sendiri.
- Cara cepat: buat atau ambil karakter low-poly, unggah ke Mixamo untuk rig otomatis, unduh animasi berjalan dan diam,
  gabungkan di Blender, ganti nama animasinya, lalu ekspor `.glb`.

## Lisensi

Bila memakai aset buatan orang lain, pastikan lisensinya boleh dipakai untuk klien komersial (misalnya CC0),
dan catat sumbernya di bawah ini.

| File | Sumber | Lisensi |
|---|---|---|
| | | |

## kantor.glb (hero beranda: Kantor Pusat SIMKlinik)

Dibuat oleh `aset-3d/buat_kantor.py` (memakai perabot dan orang dari `buat_klinik.py`). Sekali jalan menghasilkan
`public/3d/kantor.glb` (±860 KB), poster `public/3d/kantor-poster.jpg`, dan `aset-3d/kantor.blend`:

```
"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python aset-3d/buat_kantor.py
```

- Kampus 64 x 52 m: jalan di selatan dan barat, parkir, gedung kantor 2 lantai berbentuk L, plaza dengan kolam dan
  monumen tanda tambah, deretan pohon.
- Lantai dasar berisi lobi, ruang kerja terbuka, ruang rapat, ruang server (bahan `led_*` dikedipkan website), pantry.
  Lantai 2 dan atap bernama `luar_lantai2`: dipudarkan saat kamera mengintip ke dalam.
- `proto_mobil_0..5` disimpan di bawah tanah; website menggandakannya untuk mobil yang lewat dan parkir.
- Gerak mobil, karyawan, dan kamera ada di `frontend-angular/src/app/pages/beranda/peta-kantor.ts`. Titik meja kosong,
  kursi rapat, pantry, dan petak parkir di sana harus sama dengan `buat_kantor.py`.
- Bila sudut kamera awal (`KAMERA_LUAR`, `GESER_TEKS`) diubah, samakan juga di `render_poster()` lalu jalankan ulang script.

## Gambar produk apotek (public/obat/*.webp)

Gambar katalog apotek dirender oleh `aset-3d/render_obat.py` (kemasan generik buatan sendiri, bukan foto merek mana pun):

```
"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python aset-3d/render_obat.py
```

- Satu gambar 512 x 512 WebP berlatar transparan per obat, nama file = slug nama obat (sama dengan `gambarObat()` di `data/apotek.ts`).
- Obat baru: tambahkan barisnya di daftar `PRODUK` script. Render ulang satu obat saja dengan `HANYA=<slug>` sebelum perintah di atas.
- Obat yang belum punya gambar tetap tampil, memakai ikon pil.

## apotek.glb (hero halaman apotek)

Dibuat oleh `aset-3d/buat_apotek.py` (memakai perabot dan orang dari `buat_klinik.py`). Sekali jalan menghasilkan
`public/3d/apotek.glb` (±1,3 MB), poster `public/3d/apotek-poster.jpg`, dan `aset-3d/apotek.blend`:

```
"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python aset-3d/buat_apotek.py
```

- Satu blok jalan 50 x 30 m: ruko tetangga (kedai kopi, minimarket, laundry, toko roti), gedung di belakang,
  parkir motor, jalan dua lajur dengan zebra cross, mobil parkir, trotoar seberang dengan pohon, lampu, dan halte.
- `proto_mobil_0..3` (mobil yang lewat) juga disimpan 50 m di bawah tanah.
- Toko apotek gaya rumah boneka (tanpa atap) 15 x 9 m: rak obat di dinding belakang dan kanan, meja layanan apoteker,
  gondola, kursi tunggu, pintu kaca geser (`pintu_apotek_kiri/_kanan`), trotoar, jalan, petak parkir ojol.
- Tanda tambah hijau memakai bahan `led_salib` (berdenyut oleh website).
- `proto_motor_isi` (motor + pengemudi ojol) dan `proto_motor_kosong` disimpan 50 m di bawah tanah; website menggandakannya.
- Meja kasir (z 5, x 7,4..13,8) diberi papan "KASIR" dan mesin kasir. Setiap pembeli wajib membayar di kasir dan
  pulang membawa kantong obat. Kamera mengikuti satu pembeli: zoom masuk saat ia masuk toko, zoom keluar saat ia pulang.
- Gerak pembeli, apoteker, dan ojol ada di `frontend-angular/src/app/pages/apotek/peta-apotek.ts`. Titik loket, kursi,
  rak, dan pintu di sana harus sama dengan script. Bila `KAMERA` diubah, samakan di kedua file lalu jalankan ulang script.
