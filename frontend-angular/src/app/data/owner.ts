// Bentuk data laporan owner (lihat backend Controllers/OwnerController.cs).

export interface JumlahNama { nama: string; jumlah: number }

export interface KlinikRingkas {
  kunjungan: number;
  selesai: number;
  batal: number;
  menungguSekarang: number;
  dilayaniSekarang: number;
  /** Uang yang dibayar pasien di kasir. */
  pendapatan: number;
  /** Nilai layanan pasien BPJS (ditagihkan lewat BPJS, bukan dibayar di kasir). */
  nilaiBpjs: number;
  rincian: { konsultasi: number; lab: number; obat: number };
  metodeBayar: { nama: string; jumlah: number; nilai: number }[];
  penjamin: JumlahNama[];
  poli: { nama: string; kunjungan: number; pendapatan: number }[];
  waktu: { rataTungguMenit: number | null; rataLayananMenit: number | null; sampel: number };
  /** Kedatangan pasien per hari (indeks 0 = Minggu) x jam (07.00 sampai 20.00). */
  jamSibuk: number[][];
}

export interface ApotekRingkas {
  pesanan: number;
  selesai: number;
  ditolakBatal: number;
  pendapatan: number;
  perluDiproses: number;
  stokMenipis: number;
  obatTerlaris: JumlahNama[];
}

export interface CabangRingkas {
  id: number;
  kode: string;
  nama: string;
  jenis: 'klinik' | 'apotek';
  online: boolean;
  sinkron: string;
  aktivitasTerakhir: string | null;
  klinik: KlinikRingkas | null;
  apotek: ApotekRingkas | null;
  sebelumnya: { pendapatan: number; kunjungan: number; pesananSelesai: number };
}

export interface Peringatan {
  tingkat: 'kritis' | 'peringatan';
  kode: string;
  pesan: string;
}

export interface RingkasanOwner {
  dari: string;
  sampai: string;
  dibuatPada: string;
  cabang: CabangRingkas[];
  harian: { tanggal: string; cabang: { kode: string; kunjungan: number; pesanan: number; pendapatan: number }[] }[];
  peringatan: Peringatan[];
}

export const JAM_BUKA = 7;

/**
 * Warna tetap per cabang di semua grafik (palet kategori yang sudah divalidasi untuk buta warna).
 * Warna mengikuti cabangnya, bukan urutannya, jadi tidak berubah saat filter berganti.
 */
export const WARNA_CABANG: Record<string, string> = {
  KLINIK01: '#2a78d6', // biru
  KLINIK02: '#eb6834', // oranye
  APOTEK01: '#1baf7a', // hijau tosca
};
const CADANGAN = ['#e87ba4', '#6250d6', '#eda100'];
export const warnaCabang = (kode: string, i: number) => WARNA_CABANG[kode] ?? CADANGAN[i % CADANGAN.length];

/** Nama tampilan cabang (nama di database Klinik Utama masih "Klinik SimFaskes"). */
export const NAMA_CABANG: Record<string, string> = {
  KLINIK01: 'Klinik Utama',
  KLINIK02: 'Klinik Pratama',
  APOTEK01: 'Apotek',
};

/** Rupiah ringkas untuk sumbu grafik: Rp850 rb, Rp1,2 jt. */
export const rupiahRingkas = (n: number): string => {
  if (n >= 1_000_000) return `Rp${(n / 1_000_000).toLocaleString('id-ID', { maximumFractionDigits: 1 })} jt`;
  if (n >= 1_000) return `Rp${Math.round(n / 1_000).toLocaleString('id-ID')} rb`;
  return `Rp${n.toLocaleString('id-ID')}`;
};
