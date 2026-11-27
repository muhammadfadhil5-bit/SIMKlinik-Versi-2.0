# Tutorial Membuat Model 3D untuk Halaman Klinik

Untuk pemula yang belum pernah memakai Blender atau Mixamo. Spesifikasi teknisnya ada di [`MODEL_3D.md`](MODEL_3D.md).

## 0. Pembagian kerja

| Bagian | Siapa | Status |
|---|---|---|
| Mesin 3D: scene, kamera tur, pasien berjalan sesuai status, data asli, mode contoh, tiket, tiga tingkat HP | Kode (sudah dibuat) | Selesai, memakai bentuk kotak sementara |
| **Model ruangan dan perabot** → `klinik.glb` | Kamu | Belum |
| **Model orang + animasi jalan dan diam** → `orang.glb` | Kamu | Belum |

Kode hanya **memutar** animasi dan **memindahkan** karakter. Bentuk ruangan, perabot, dan orang yang terlihat bagus seperti di video berasal dari file model yang kamu buat.
Setelah kedua file ditaruh di `frontend-angular/public/3d/`, bentuk kotak otomatis terganti.

Ada dua jalan. Keduanya memakai **Blender** untuk menyusun ruangan, jadi mulai dari Bagian 1.

| | Jalan A: aset gratis CC0 | Jalan B: buat sendiri + Mixamo |
|---|---|---|
| Ruangan dan perabot | Susun dari potongan perabot siap pakai | Model sendiri di Blender |
| Orang | Karakter siap pakai yang sudah punya animasi | Model sendiri, di-rig dan diberi animasi di Mixamo |
| Lama (pemula) | Beberapa hari | 1 sampai 3 minggu |
| Hasil | Rapi, gaya umum | Paling mirip video, khas SimFaskes |

Saran: **mulai dari Jalan A** supaya cepat terlihat hasilnya. Jalan B bisa menyusul untuk mengganti sebagian model.

---

## 1. Persiapan Blender (dua jalan)

1. Unduh Blender gratis dari situs resminya, **blender.org** (versi 4.x). Pasang seperti aplikasi biasa.
2. Buka Blender, pilih **General**. Hapus kubus bawaan: klik kubus, tekan `X`, pilih **Delete**.
3. Atur satuan: panel kanan, tab **Scene** (ikon kerucut dan bola) → **Units** → Unit System **Metric**, Unit Scale **1.000**. Sekarang 1 kotak grid = 1 meter.

### Kontrol dasar yang wajib dihafal

| Tombol | Fungsi |
|---|---|
| Tahan klik tengah mouse + geser | Memutar pandangan |
| `Shift` + klik tengah + geser | Menggeser pandangan |
| Scroll | Zoom |
| `Numpad 7` / `Numpad 1` | Tampak atas / tampak depan |
| `Shift + A` | Menambah objek (Mesh → Plane, Cube, dll.) |
| `G`, `R`, `S` | Pindah, putar, ubah ukuran. Lanjutkan dengan `X`, `Y`, atau `Z` untuk mengunci sumbu |
| `N` | Panel **Item**: isi lokasi dan ukuran (Dimensions) dengan angka pasti |
| `Tab` | Masuk atau keluar Edit Mode |
| `Ctrl + A` → **All Transforms** | "Membekukan" ukuran dan putaran. Lakukan sebelum ekspor |
| `Ctrl + S` | Simpan file `.blend` (simpan sering!) |

Kalau belum pernah memakai Blender sama sekali, tonton dulu satu seri tutorial pemula, misalnya seri "donut" dari Blender Guru di YouTube. Cukup bagian 1 sampai 3 untuk paham kontrol dasarnya.

### Arah sumbu Blender dan web

Blender memakai sumbu **Z ke atas**, sedangkan web memakai **Y ke atas**. Exporter glTF Blender mengubahnya otomatis.
Yang perlu kamu ingat hanya ini: **posisi Y di Blender = minus Z di denah kode**.

---

## 2. Menyusun ruangan (dua jalan)

### 2.1 Lantai ruangan

Buat 6 lantai dengan `Shift + A` → Mesh → **Plane**. Lalu di panel `N` isi **Location** dan **Dimensions** persis seperti tabel ini:

| Nama objek (wajib persis) | Location X | Location Y | Dimensions X × Y |
|---|---|---|---|
| `ruang_tunggu` | -5 | 4 | 6 × 4 |
| `ruang_triage` | 0 | 4 | 4 × 4 |
| `ruang_dokter` | 5 | 4 | 6 × 4 |
| `ruang_lab` | 5 | -4 | 6 × 4 |
| `ruang_kasir` | 0 | -4 | 4 × 4 |
| `ruang_keluar` | -5 | -4 | 6 × 4 |

- Ganti nama dengan klik dua kali nama objek di panel **Outliner** (kanan atas). Nama ini dipakai kode untuk tahu ruangan mana yang diklik pengunjung.
- Lorong selebar 4 m ada di tengah (Y dari -2 sampai 2). Pintu masuk di ujung kiri lorong (X = -8,8).
- Beri warna: pilih lantai → tab **Material** (ikon bola merah) → **New** → ubah **Base Color**.

### 2.2 Dinding

- Dinding = `Cube` tipis: tebal 0,12 m, tinggi 1,15 m.
- **Sisi yang menghadap lorong**: tinggi hanya **0,35 m** dan beri celah pintu **1,5 m di tengah**. Kamera melihat dari arah lorong, jadi dinding tinggi di sisi ini akan menutupi isi ruangan.
- Supaya mirip video, beri garis oranye (`#F26A1B`) tipis di atas dinding.

### 2.3 Aturan menaruh perabot

- Pasien berbaris di **1,5 m pertama dari pintu**. Kosongkan area ini.
- Meja, rak, ranjang, dan petugas ditaruh di **bagian dalam ruangan** (dekat dinding jauh dari lorong).
- Ukuran nyata: tinggi meja ±0,75 m, kursi ±0,45 m, orang ±1,7 m.
- Papan nama ruangan dan jumlah pasien **dibuat oleh kode**, jadi jangan tulis teks di model.

Isi tiap ruangan (bebas dikreasikan):

| Ruangan | Isi |
|---|---|
| Daftar & tunggu | Meja loket panjang, 2 komputer, kursi tunggu |
| Triage | Ranjang periksa, timbangan, meja perawat |
| Dokter | 2 sampai 3 meja dokter dengan sekat |
| Lab | Meja lab panjang, mikroskop, kulkas sampel |
| Kasir & farmasi | Rak obat, meja farmasi, meja kasir |
| Keluar | Pintu keluar, tanaman |

---

## 3. Jalan A: memakai aset gratis CC0

### 3.1 Mencari aset

CC0 berarti bebas dipakai, termasuk untuk klien komersial, tanpa wajib mencantumkan nama pembuat.

| Situs | Isi | Catatan |
|---|---|---|
| **kenney.nl** | Banyak paket low-poly, termasuk perabot dan karakter | Hampir semua CC0. Cek tulisan lisensi di halaman paket |
| **quaternius.com** | Karakter low-poly yang **sudah punya animasi** jalan dan diam | Cek lisensi di halaman paket |
| **poly.pizza** | Kumpulan model dari banyak pembuat | Lisensi berbeda per model. Ambil yang **CC0**. Kalau CC-BY, wajib mencantumkan nama pembuat |

Unduh format **glTF/GLB** bila tersedia (paling mudah), atau FBX/OBJ.
**Catat setiap aset yang dipakai** di tabel Lisensi pada `MODEL_3D.md`.

### 3.2 Memasukkan perabot ke ruangan

1. Buka file ruangan dari Bagian 2.
2. **File → Import → glTF 2.0** (atau FBX/OBJ sesuai format unduhan).
3. Perabot muncul di titik tengah. Pindahkan dengan `G`, putar dengan `R` lalu `Z`.
4. Cek ukurannya di panel `N` → **Dimensions**. Kalau kebesaran atau kekecilan, ubah dengan `S`.
5. Ulangi untuk semua perabot. Petugas boleh memakai karakter yang sama dengan pose diam.
6. Pilih semua objek (`A`), lalu `Ctrl + A` → **All Transforms**.

### 3.3 Menyiapkan karakter (`orang.glb`)

1. Buka file Blender **baru**. Impor satu karakter dari paket yang sudah beranimasi.
2. Cek animasinya: ubah salah satu panel bawah menjadi **Dope Sheet** → mode **Action Editor**. Daftar animasi (action) ada di menu dropdown.
3. Pastikan ada animasi **berjalan** dan **diam**. Ganti namanya menjadi `jalan` dan `diam` (nama `Walk` dan `Idle` juga dikenali kode).
4. Klik ikon **perisai** (Fake User) di samping nama tiap action supaya tidak hilang. Hapus action lain yang tidak dipakai supaya file kecil.
5. Klik bagian baju karakter → tab **Material** → ganti nama material bajunya menjadi `baju`. Warna baju ini nanti diganti otomatis oleh kode sesuai poli.
6. Pastikan karakter **menghadap ke depan** saat dilihat dari tampak depan (`Numpad 1`) dan tingginya ±1,7 m.
7. Pilih armature dan mesh, lalu `Ctrl + A` → **All Transforms**.

Lanjut ke **Bagian 5 (Ekspor)**.

---

## 4. Jalan B: membuat sendiri + Mixamo

### 4.1 Perabot buatan sendiri

Teknik low-poly yang cukup untuk semua perabot. Semuanya dikerjakan di Edit Mode (`Tab`):

| Tombol | Fungsi | Contoh |
|---|---|---|
| `E` | Extrude: menarik sisi menjadi bentuk baru | Kaki meja dari bidang bawah |
| `Ctrl + R` | Loop cut: menambah garis potong | Membagi rak menjadi beberapa susun |
| `I` | Inset: membuat bidang di dalam bidang | Layar monitor, laci |
| `Ctrl + B` | Bevel: menumpulkan sudut | Sudut meja yang lembut seperti di video |

Mulai dari `Cube`, bentuk dengan `S` dan `E`, lalu tumpulkan sudutnya dengan `Ctrl + B`. Gaya di video sederhana: bentuk kotak tumpul dengan warna polos.

### 4.2 Membuat karakter

1. Buat orang low-poly dalam **pose T** (tangan lurus ke samping). Tinggi ±1,7 m, **menghadap ke depan** di tampak depan (`Numpad 1`).
2. Gabungkan semua bagian menjadi satu objek: pilih semua bagian lalu `Ctrl + J`.
3. Beri material `baju` pada bagian baju.
4. Pilih karakter, lalu **File → Export → FBX**. Centang **Limit to: Selected Objects**, lalu simpan.

> Tidak mau membuat orang sendiri? Mixamo juga menyediakan karakter siap pakai di tab **Characters**. Baca ketentuan penggunaannya di halaman bantuan Mixamo sebelum dipakai untuk klien.

### 4.3 Memberi tulang (rig) di Mixamo

1. Buka **mixamo.com**, masuk dengan akun Adobe (gratis).
2. Klik **Upload Character**, pilih file FBX tadi.
3. Muncul **Auto-Rigger**. Seret penanda bulat ke posisi **dagu, pergelangan tangan, siku, lutut, dan selangkangan**. Biarkan Symmetry aktif. Klik **Next** sampai selesai.
4. Karakter kini punya tulang dan bisa bergerak.

### 4.4 Mengambil animasi

1. Di tab **Animations**, cari **Walking**. Pilih yang gerakannya santai.
2. **Centang "In Place"**. Wajib: karakter harus berjalan di tempat, karena perpindahan posisinya diatur oleh kode.
3. Klik **Download**: Format **FBX Binary**, Skin **With Skin**, 30 fps.
4. Cari **Idle** (misalnya Breathing Idle). Klik **Download**: Skin **Without Skin**.

### 4.5 Menggabungkan di Blender

1. Buka file Blender **baru**, hapus kubus. **File → Import → FBX**: impor file Walking (yang With Skin).
2. Impor juga file Idle. Muncul armature kedua.
3. Ubah satu panel menjadi **Dope Sheet** → **Action Editor**. Pilih armature **pertama**.
   - Ganti nama action jalan menjadi `jalan`.
   - Dari dropdown, cari action milik file Idle dan ganti namanya menjadi `diam`.
   - Klik ikon **perisai** (Fake User) pada kedua action.
4. Hapus armature **kedua** (dari file Idle), karena action-nya sudah tersimpan.
5. Ukuran dari Mixamo kadang terbaca 100 kali lipat. Cek tinggi karakter di panel `N`. Bila salah, perbaiki dengan `S`, lalu pilih armature dan mesh dan tekan `Ctrl + A` → **All Transforms**.
6. Tekan spasi untuk memutar animasi. Ganti action di Action Editor untuk mengecek keduanya.

Lanjut ke **Bagian 5 (Ekspor)**.

---

## 5. Ekspor ke `.glb` (dua jalan)

### 5.1 Ruangan → `klinik.glb`

1. Buka file ruangan. **File → Export → glTF 2.0 (.glb/.gltf)**.
2. Di panel kanan jendela ekspor:
   - **Format**: glTF Binary (.glb)
   - **Include**: biarkan semua objek ikut (jangan centang "Selected Objects" kecuali memang memilih)
   - **Transform**: **+Y Up** dicentang (bawaan)
   - **Data → Mesh**: **Apply Modifiers** dicentang
   - **Animation**: matikan (ruangan tidak beranimasi)
3. Simpan dengan nama `klinik.glb`.

### 5.2 Orang → `orang.glb`

1. Buka file karakter. Pilih armature dan mesh.
2. **File → Export → glTF 2.0**:
   - **Format**: glTF Binary (.glb)
   - **Include**: **Selected Objects**
   - **Animation**: aktif, mode **Actions** (supaya `jalan` dan `diam` ikut sebagai dua animasi terpisah)
3. Simpan dengan nama `orang.glb`.

### 5.3 Mengecilkan ukuran file

Jalankan di terminal dari folder proyek (`C:\laragon\www\SimFaskes`). Node.js sudah terpasang, jadi perintah ini langsung jalan:

```
npx @gltf-transform/cli optimize klinik.glb frontend-angular/public/3d/klinik.glb --compress meshopt
npx @gltf-transform/cli optimize orang.glb frontend-angular/public/3d/orang.glb --compress meshopt
```

Target total di bawah ±3 MB supaya HP tetap ringan.

### 5.4 Cek sebelum dipasang

Buka penampil glTF online, misalnya **gltf-viewer.donmccurdy.com**, lalu seret file `.glb`. Pastikan:
- Ukuran dan arah terlihat benar.
- Untuk `orang.glb`, daftar animasinya berisi `jalan` dan `diam`, dan karakter berjalan **di tempat**.

---

## 6. Memasang dan mengecek di website

1. Pastikan kedua file ada di `frontend-angular/public/3d/`.
2. **Matikan dan nyalakan ulang** frontend (`Ctrl + C`, lalu `npm start`), karena file baru di folder `public` baru terbaca setelah restart.
3. Buka `http://localhost:4200/cabang/klinik-utama`.
4. Yang harus terlihat:
   - Ruangan dan perabot kamu menggantikan bentuk kotak.
   - Pasien berjalan dengan animasi `jalan`, lalu berganti `diam` saat sampai.
   - Pasien contoh berbaju oranye berjalan ke ruangan sesuai bar langkah di kiri bawah.
   - Klik lantai ruangan membuat kamera pindah ke ruangan itu.

| Masalah | Penyebab yang paling sering | Perbaikan |
|---|---|---|
| Model tidak muncul | Nama atau lokasi file salah, atau frontend belum di-restart | Cek nama `klinik.glb` / `orang.glb`, lalu restart |
| Ruangan terlalu besar atau kecil | Satuan bukan meter, atau belum `Apply All Transforms` | Ulangi Bagian 1 dan 3.2 langkah 6 |
| Orang tidur atau terbalik | Rotasi belum dibekukan | `Ctrl + A` → All Transforms, ekspor ulang |
| Orang meluncur tanpa gerak kaki | Nama animasi bukan `jalan`/`walk` | Ganti nama action, ekspor ulang |
| Orang berjalan maju lalu "melompat" balik | Saat unduh dari Mixamo, **In Place** tidak dicentang | Unduh ulang dengan In Place |
| Warna baju tidak berubah per poli | Material baju belum bernama `baju` | Ganti nama material |
| Klik ruangan tidak berfungsi | Nama lantai tidak persis `ruang_...` | Cek nama objek di Outliner |

Kalau macet, kirim screenshot Blender (Outliner dan panel `N`) atau pesan error di console browser, nanti dibantu cek.
