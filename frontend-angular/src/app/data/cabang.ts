// Daftar cabang dalam satu manajemen (sesuai diagram arsitektur dari pembimbing).
// Sementara ditulis di sini sebagai data contoh. Nanti diambil dari API server pusat.
// Alamat dan nomor telepon di bawah adalah CONTOH: ganti dengan data asli dari klien.
//
// terhubung: true  -> halaman klinik lengkap: poli, dokter, antrean, dan booking dari API.
// terhubung: false -> baru halaman informasi cabang.
// kodeFasilitas    -> kode cabang di database, dipakai untuk menampilkan antrean hari ini.

export interface Cabang {
  kode: string;
  jenis: 'klinik' | 'apotek';
  nama: string;
  layanan: string;
  rawatInap: boolean;
  terhubung: boolean;
  /** Kode fasilitas di database untuk data antrean. Kosong berarti antrean online belum tersedia. */
  kodeFasilitas?: string;
  ringkas: string;
  alamat: string;
  telepon: string;
  jamBuka: string;
  fasilitas: string[];
}

export const CABANG: Cabang[] = [
  {
    kode: 'klinik-utama',
    jenis: 'klinik',
    nama: 'Klinik Utama',
    layanan: 'Rawat jalan dan rawat inap',
    rawatInap: true,
    terhubung: true,
    kodeFasilitas: 'KLINIK01',
    ringkas: 'Klinik terlengkap di jaringan kami, dengan dokter umum, dokter gigi, dokter spesialis kandungan dan anak, laboratorium, serta ruang rawat inap.',
    alamat: 'Jl. Raya Bogor KM 26 No. 18, Ciracas, Jakarta Timur',
    telepon: '(021) 8770 1180',
    jamBuka: 'Poli: Senin–Sabtu, 08.00–21.00 · Rawat inap: 24 jam',
    fasilitas: [
      'Poli Umum, Poli Gigi, dan Poli KIA',
      'Dokter spesialis kandungan dan anak',
      'Ruang rawat inap',
      'Laboratorium klinik',
      'Farmasi klinik',
      'Menerima BPJS Kesehatan dan asuransi swasta',
    ],
  },
  {
    kode: 'klinik-pratama',
    jenis: 'klinik',
    nama: 'Klinik Pratama',
    layanan: 'Rawat jalan',
    rawatInap: false,
    terhubung: true,
    kodeFasilitas: 'KLINIK02',
    ringkas: 'Klinik rawat jalan dengan dokter umum, dokter gigi, dan layanan ibu dan anak, dekat dengan permukiman. Pasien yang perlu rawat inap dirujuk ke Klinik Utama.',
    alamat: 'Jl. Raya Bogor KM 31 No. 7, Cimanggis, Depok',
    telepon: '(021) 8771 2290',
    jamBuka: 'Senin–Sabtu, 08.00–20.00 · Minggu, 08.00–12.00',
    fasilitas: [
      'Poli Umum, Poli Gigi, dan Poli KIA',
      'Pemeriksaan gula darah, kolesterol, dan asam urat',
      'Surat keterangan sehat',
      'Farmasi klinik',
      'Menerima BPJS Kesehatan dan asuransi swasta',
    ],
  },
  {
    kode: 'apotek-1',
    jenis: 'apotek',
    nama: 'Apotek 1',
    layanan: 'Penjualan obat dan alat kesehatan',
    rawatInap: false,
    terhubung: true,
    kodeFasilitas: 'APOTEK01',
    ringkas: 'Apotek untuk kebutuhan obat keluarga, dari obat bebas sampai obat dengan resep dokter, didampingi apoteker yang siap menjawab pertanyaan Anda.',
    alamat: 'Jl. Raya Bogor KM 27 No. 3, Ciracas, Jakarta Timur',
    telepon: '(021) 8770 5520',
    jamBuka: 'Setiap hari, 07.00–22.00',
    fasilitas: [
      'Obat bebas dan obat dengan resep dokter',
      'Vitamin dan suplemen',
      'Alat kesehatan dan kebutuhan bayi',
      'Konsultasi dengan apoteker',
      'Pesan online: ambil sendiri atau diantar ojol',
    ],
  },
];

export const cariCabang = (kode: string | null): Cabang | undefined => CABANG.find((c) => c.kode === kode);
