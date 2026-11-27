// Langkah tur kamera di hero beranda. Kamera berpindah ke ruangan setiap langkah,
// teks di kiri berganti, dan kartu menampilkan data asli ruangan itu.
export interface LangkahTur {
  id: string;
  /** Ruangan di data/alur.ts yang dituju kamera. Kosong = seluruh denah (ikhtisar). */
  ruangId: string | null;
  label: string;
  kicker: string;
  judul: string;
  aksen: string;
  teks: string;
}

export const TUR: LangkahTur[] = [
  {
    // Kicker langkah pertama diganti nama cabang di hero-alur.html.
    id: 'ikhtisar', ruangId: null, label: 'Datang',
    kicker: '',
    judul: 'Berobat Tenang.', aksen: 'Antrean Terpantau.',
    teks: 'Ikuti perjalanan pasien dari datang sampai pulang, ruang demi ruang.',
  },
  {
    id: 'tunggu', ruangId: 'tunggu', label: 'Pendaftaran',
    kicker: 'Langkah 1 · Pendaftaran',
    judul: 'Ambil Nomor,', aksen: 'Tunggu dari Rumah.',
    teks: 'Daftar di loket atau lewat Buat Janji. Nomor yang sedang dipanggil terlihat di sini, jadi Anda bisa datang saat giliran sudah dekat.',
  },
  {
    id: 'triage', ruangId: 'triage', label: 'Triage',
    kicker: 'Langkah 2 · Triage',
    judul: 'Diperiksa Perawat', aksen: 'Sebelum ke Dokter.',
    teks: 'Perawat mengukur tensi, nadi, suhu, dan berat badan, lalu mencatat keluhan Anda supaya dokter menerima data yang lengkap.',
  },
  {
    id: 'dokter', ruangId: 'dokter', label: 'Dokter',
    kicker: 'Langkah 3 · Pemeriksaan dokter',
    judul: 'Konsultasi', aksen: 'Sesuai Keluhan Anda.',
    teks: 'Dokter umum, dokter gigi, dan dokter spesialis memeriksa, menentukan diagnosis, lalu menulis resep bila diperlukan.',
  },
  {
    id: 'lab', ruangId: 'lab', label: 'Laboratorium',
    kicker: 'Langkah 4 · Laboratorium',
    judul: 'Cek Lab', aksen: 'di Gedung yang Sama.',
    teks: 'Bila dokter meminta pemeriksaan penunjang, sampel diperiksa di laboratorium klinik dan hasilnya langsung dikirim kembali ke dokter.',
  },
  {
    id: 'kasir', ruangId: 'kasir', label: 'Farmasi & kasir',
    kicker: 'Langkah 5 · Farmasi & kasir',
    judul: 'Obat Siap Diambil,', aksen: 'Bayar Sekali Saja.',
    teks: 'Ambil obat di farmasi, lalu bayar di kasir. Konsultasi, lab, dan obat digabung dalam satu tagihan. Peserta BPJS tidak membayar.',
  },
];

/**
 * Lama satu langkah sebelum tur maju sendiri: waktu jalan pasien contoh ke ruangan berikutnya (paling lama ±7,5 detik)
 * ditambah ±4 detik diam di ruangan itu.
 */
export const DURASI_LANGKAH = 11500;

/**
 * Langkah dengan lama khusus. "ikhtisar" (Datang) dan "kasir" biasanya selesai lebih cepat karena tur mengikuti
 * pasien contoh (masuk pintu gedung / keluar pintu keluar); angka di sini hanya batas bila itu tidak terjadi.
 * "tunggu": mulai saat pasien masuk pintu, mendaftar di loket ±2,5 detik, lalu duduk.
 */
const DURASI_KHUSUS: Record<string, number> = { ikhtisar: 14000, tunggu: 9000, kasir: 26000 };

export const durasiLangkah = (i: number) => DURASI_KHUSUS[TUR[i]?.id] ?? DURASI_LANGKAH;

/** Lama satu langkah di video rekaman (aset-3d/render_video.py, DETIK_LANGKAH). */
export const DURASI_LANGKAH_VIDEO = 5000;
