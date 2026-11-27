// Denah klinik untuk peta alur pelayanan (dipakai denah 2D dan scene 3D, jadi isinya selalu sama).
//
// Satuan: 1 = kira-kira 1 meter. Lantai gedung selebar LEBAR x DALAM.
// Semua ruangan berjajar satu baris (kiri ke kanan sesuai urutan pelayanan), lorong di depannya,
// lalu fasad kaca dengan pintu masuk menghadap trotoar dan jalan.
//
//   z=0  +--------+------+--------+--------+------+--------+
//        |1 Daftar|2     |3 Dokter|4 Lab   |5 Kasir &|6     |
//        | & tunggu|Triage|       |        | farmasi |Selesai|
//   z=4  +--------+------+--------+--------+--------+------+
//        |                  lorong (z = 5.5)                > pintu keluar (timur)
//   z=7  +--^------------------------------------------------+  fasad kaca
//           pintu masuk (x = 3), trotoar, lalu jalan
//       x=0      x=6    x=10     x=16     x=22     x=28   x=32
//
// Alur: daftar -> triage -> dokter -> (lab -> dokter) -> farmasi -> kasir -> pintu keluar.

export const LEBAR = 32;
export const DALAM = 7;
export const LORONG_Z = 5.5;
/** Pasien muncul di trotoar sebelah kiri gedung, lalu berjalan menyusuri trotoar ke depan pintu masuk. */
export const JALAN_DATANG = [{ x: -3, z: 10.5 }, { x: 3, z: 10.5 }];
/** Tepat di depan pintu masuk (di bawah kanopi). Pasien terus berjalan masuk, tidak berhenti di sini. */
export const PINTU_MASUK = { x: 3, z: 8.3 };
/** Titik pasien hilang: luar pintu keluar di ujung timur lorong. */
export const PINTU_KELUAR = { x: LEBAR + 1.5, z: LORONG_Z };

export interface Ruang {
  id: string;
  /** Status kunjungan di backend yang berarti pasien berada di ruangan ini. */
  status: string | null;
  nomor: number | null;
  nama: string;
  /** Nama pendek untuk label di peta. */
  singkat: string;
  ket: string;
  x: number;
  z: number;
  w: number;
  d: number;
  /** Warna lantai ruangan (hex). */
  warna: string;
}

export const RUANG: Ruang[] = [
  { id: 'tunggu', status: 'WAITING', nomor: 1, nama: 'Pendaftaran & ruang tunggu', singkat: 'Daftar & tunggu', x: 0, z: 0, w: 6, d: 4, warna: '#dcefed',
    ket: 'Daftar di loket atau lewat Buat Janji, lalu tunggu nomor Anda dipanggil.' },
  { id: 'triage', status: 'TRIAGE', nomor: 2, nama: 'Triage', singkat: 'Triage', x: 6, z: 0, w: 4, d: 4, warna: '#dcebe0',
    ket: 'Perawat mengukur tensi, suhu, dan berat badan, lalu mencatat keluhan Anda.' },
  { id: 'dokter', status: 'IN_CONSULTATION', nomor: 3, nama: 'Pemeriksaan dokter', singkat: 'Dokter', x: 10, z: 0, w: 6, d: 4, warna: '#d9e6f2',
    ket: 'Dokter memeriksa, menentukan diagnosis, dan menulis resep bila perlu.' },
  { id: 'lab', status: 'SUPPORTING_SERVICE', nomor: 4, nama: 'Laboratorium', singkat: 'Lab', x: 16, z: 0, w: 6, d: 4, warna: '#e7def0',
    ket: 'Bila dokter meminta, sampel diperiksa di laboratorium lalu hasilnya kembali ke dokter.' },
  { id: 'kasir', status: 'BILLING', nomor: 5, nama: 'Kasir & farmasi', singkat: 'Kasir/obat', x: 22, z: 0, w: 6, d: 4, warna: '#d6ecea',
    ket: 'Ambil obat di farmasi, lalu bayar tagihan di kasir (peserta BPJS tidak membayar).' },
  // Bukan langkah pelayanan: ruang duduk untuk keluarga yang menunggu (tanpa nomor langkah).
  { id: 'keluar', status: null, nomor: null, nama: 'Ruang keluarga', singkat: 'Ruang keluarga', x: 28, z: 0, w: 4, d: 4, warna: '#e6ecec',
    ket: 'Ruang duduk untuk keluarga atau pengantar yang menunggu.' },
];

export const ruangDariStatus = (status: string) => RUANG.find((r) => r.status === status);

/** Titik di lorong tepat di depan pintu ruangan. */
export const depanPintu = (r: Ruang) => ({ x: r.x + r.w / 2, z: LORONG_Z });

/**
 * Kursi tunggu yang KOSONG di ruang pendaftaran (u = dari dinding kiri, v = dari pintu ke dalam).
 * Kursi lain sudah diduduki pasien figuran di model (aset-3d/buat_klinik.py, FIGURAN_TUNGGU).
 * Kursi pertama untuk pasien contoh, kursi kedua untuk pasien pemilik tiket.
 */
const KURSI_TUNGGU = [{ u: 2.0, v: 1.9 }, { u: 4.0, v: 1.9 }, { u: 0.8, v: 1.9 }, { u: 5.2, v: 1.0 }];

/** Posisi pasien ke-i di dalam ruangan (berbaris rapi, maksimal 12 per ruangan, sisanya menumpuk di akhir). */
export function posisiSlot(r: Ruang, i: number): { x: number; z: number } {
  if (r.id === 'tunggu') {
    const k = KURSI_TUNGGU[Math.min(i, KURSI_TUNGGU.length - 1)];
    return { x: r.x + k.u, z: r.z + r.d - k.v };
  }
  const kolom = Math.max(1, Math.floor((r.w - 1.2) / 0.9));
  const baris = Math.max(1, Math.floor((r.d - 1.6) / 0.9));
  const n = Math.min(i, kolom * baris - 1);
  const atas = r.z < LORONG_Z;
  // Baris pertama dekat pintu (sisi lorong), baris berikutnya makin ke dalam.
  const zAwal = atas ? r.z + r.d - 0.8 : r.z + 0.8;
  return {
    x: r.x + 0.9 + (n % kolom) * 0.9,
    z: zAwal + (atas ? -1 : 1) * Math.floor(n / kolom) * 0.9,
  };
}

/** Warna karakter per urutan poli (Umum, Gigi, KIA, ...). */
export const WARNA_POLI = ['#2f7fbf', '#d98a1c', '#c2477a', '#3f9a5c', '#7a59c2'];

export interface PasienPeta {
  kunci: string;
  status: string;
  poliId: number;
  milik: boolean;
  /** Pasien contoh yang berjalan mengikuti bar langkah tur (bukan pasien sungguhan). */
  pemandu?: boolean;
}

export interface PetaAntrean {
  pasien: PasienPeta[];
  poli: { id: number; nama: string }[];
}
