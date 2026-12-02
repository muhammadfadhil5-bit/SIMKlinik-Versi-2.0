# SimFaskes

Sistem Informasi Manajemen Fasilitas Kesehatan (SIM Faskes): back-office klinik, portal pasien, dan (nanti) peta antrean 3D.

- Rancangan: [`docs/`](docs/)
- Keputusan & asumsi: [`DECISIONS.md`](DECISIONS.md)

## Struktur

```
SimFaskes/
├── backend/SimFaskes.Api/   ASP.NET Core Web API (.NET 10, EF Core 9, MariaDB)
│   ├── Auth/                login, token JWT, daftar role
│   ├── Controllers/         endpoint API
│   ├── Data/                tabel (entity), AppDbContext, seeder
│   ├── Migrations/          riwayat perubahan struktur database
│   └── Services/            aturan bisnis (kunjungan, apotek)
├── frontend-angular/        website Angular 21 (portal pasien + halaman petugas)
├── docs/                    dokumen rancangan dan laporan
└── DECISIONS.md
```

## Yang perlu di-install

1. [.NET SDK 10](https://dotnet.microsoft.com/download)
2. MariaDB (contoh: lewat [Laragon](https://laragon.org/)), jalan di `127.0.0.1:3306`, user `root` tanpa password
3. Tool migration EF Core:
   ```bash
   dotnet tool install --global dotnet-ef --version 9.*
   ```

Kalau setting database beda, ubah `ConnectionStrings:Default` di `backend/SimFaskes.Api/appsettings.json`.

Saat dijalankan lewat `jalankan-erp.ps1` (demo multi-cabang), tiap cabang punya **server MariaDB sendiri** (folder data `.erp-db/`, tidak ikut git):

| Server | Port DB | Database |
|---|---|---|
| Cloud ERP / VPS pusat | 3310 | `erpklinik_cloud` |
| Klinik Utama | 3311 | `erp_klinikutama` |
| Klinik Pratama | 3312 | `erp_klinikpratama` |
| Apotek | 3313 | `erp_apotek` |

Skrip membuat dan menyalakan server-server itu sendiri (jendela "DB ..."), memakai program MariaDB dari Laragon. Saat pertama kali, data lama dari MariaDB Laragon `3306` dipindahkan otomatis (jumlah baris tiap tabel dicek; database lama tidak dihapus), jadi Laragon cukup dinyalakan sekali itu saja.

## Menjalankan dari nol

```bash
cd backend/SimFaskes.Api
dotnet ef database update          # bikin database "simfaskes" + semua tabel
dotnet run --launch-profile http   # nyalain API di http://localhost:5052
```

Saat start pertama (mode Development), aplikasi otomatis membuat 10 role, 1 akun test per role, data contoh Klinik Pratama, dan cabang Apotek beserta daftar obatnya.
Matikan server dengan `Ctrl + C`.

## Akun test (Development)

| Username | Role |
|---|---|
| superadmin | SuperAdmin |
| owner | Owner |
| kepalaklinik | KepalaKlinik |
| pendaftaran | Pendaftaran |
| perawat | Perawat |
| dokter | Dokter |
| farmasi | Farmasi |
| lab | Laboratorium |
| kasir | Kasir |
| apotek | Apotek (bertugas di cabang APOTEK01) |

Password semua akun: lihat `Seed:DefaultPassword` di `backend/SimFaskes.Api/appsettings.Development.json`.

## Mencoba API

Buka `backend/SimFaskes.Api/SimFaskes.Api.http` di VS Code (butuh extension **REST Client**), lalu klik **Send Request**:
login dulu, request berikutnya otomatis memakai token dari login.

| Method | URL | Akses |
|---|---|---|
| POST | `/api/auth/login` | publik |
| GET | `/api/auth/me` | login |
| GET | `/api/poli/publik` | publik (portal pasien) |
| GET | `/api/poli`, `/api/poli/{id}` | login (semua role) |
| POST / PUT / DELETE | `/api/poli`, `/api/poli/{id}` | SuperAdmin |
| GET | `/api/dokter/publik`, `/api/dokter/{id}/slot-terisi` | publik (portal pasien) |
| GET, POST | `/api/pasien` | Pendaftaran (Kepala Klinik hanya melihat) |
| GET | `/api/kunjungan?tanggal=` | login |
| POST | `/api/kunjungan` | Pendaftaran |
| POST | `/api/kunjungan/booking` | publik (portal pasien) |
| POST | `/api/kunjungan/{id}/status` | sesuai aturan status dan role |
| GET | `/api/antrean/papan`, `/api/antrean/tiket/{nomor}` | publik, hanya nomor antrean |
| GET | `/api/apotek/katalog?fasilitas=` | publik |
| GET | `/api/apotek/ongkir` | publik, belum dipakai halaman (lihat D-015) |
| POST | `/api/apotek/pesan?fasilitas=` (multipart, resep untuk obat keras) | publik |
| GET | `/api/apotek/lacak/{kode}?hp=` | publik, wajib nomor HP pemesan |
| GET, POST, PATCH | `/api/apotek/petugas/...` (pesanan, resep, status, stok) | Apotek |

Endpoint publik klinik memakai `?fasilitas=KLINIK01` atau `KLINIK02` (kosong = Klinik Utama).

Tanpa token → `401`. Role tidak berhak → `403`.

## Menjalankan tampilan web (frontend)

Frontend memakai **Angular 21** + Tailwind 4 + DaisyUI 5, di folder `frontend-angular`.
Butuh [Node.js](https://nodejs.org/) versi 24 ke atas. Jalankan backend lebih dulu di terminal terpisah (lihat bagian di atas), lalu:

```bash
cd frontend-angular
npm install
npm start
```

Buka `http://localhost:4200`. Matikan dengan `Ctrl + C`. Request ke `/api` diteruskan otomatis ke backend di `http://localhost:5052` (lihat `frontend-angular/proxy.conf.json`).

| Alamat | Halaman |
|---|---|
| `/` | Beranda dan pilih cabang |
| `/cabang/klinik-utama`, `/cabang/klinik-pratama` | Halaman klinik: tur 3D alur pelayanan dengan antrean asli, dan Buat Janji. Model 3D: `docs/MODEL_3D.md` dan `docs/TUTORIAL_MODEL_3D.md` |
| `/cabang/apotek-1` | Toko apotek: pesan obat, ambil sendiri atau pesan ojol sendiri |
| `/apotek/lacak` | Lacak pesanan obat |
| `/antrean` | Cek status antrean |
| `/layar` | Layar ruang tunggu |
| `/staff/login` | Login petugas memakai akun test di atas |

Login disimpan per tab browser, jadi tiap tab bisa dipakai untuk peran berbeda saat demo.

| Bagian | Sumber data |
|---|---|
| Login, hak akses, poli, dokter, pasien, kunjungan, nomor antrean, status, pesanan dan stok apotek | API dan MariaDB |
| Tanda vital, SOAP, resep, hasil lab, pembayaran, stok obat farmasi klinik | Data contoh di browser, API belum dibuat |
