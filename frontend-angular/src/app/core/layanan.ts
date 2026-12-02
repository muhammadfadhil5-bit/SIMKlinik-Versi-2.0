// Tipe data layanan lanjutan server lokal: stok farmasi, rekam medis, informed consent, IGD, rawat inap.
// Bentuknya mengikuti DTO backend (Controllers/FarmasiStokController, RekamMedisController, IgdController, RawatInapController).
import { Pasien } from './model';

export const PENJAMIN_LAYANAN = ['Umum', 'BPJS Kesehatan', 'Asuransi Swasta'];
export const METODE_BAYAR = ['Tunai', 'QRIS', 'Debit', 'Transfer'];

// ---- Stok farmasi ----
export interface Mutasi { id: number; obat: string; jenis: 'MASUK' | 'KELUAR_RESEP' | 'OPNAME'; jumlah: number; stokSesudah: number; keterangan: string | null; waktu: string; oleh: string | null }
export const LABEL_MUTASI: Record<string, string> = {
  MASUK: 'Penerimaan', KELUAR_RESEP: 'Keluar (resep)', OPNAME: 'Stok opname', KOREKSI: 'Penyesuaian', TRANSFER_PUSAT: 'Transfer pusat', RETUR_PUSAT: 'Retur ke pusat',
};

// ---- Rekam medis ----
export interface RiwayatRawatJalan { id: number; tanggal: string; tiket: string; poli: string; dokter: string | null; penjamin: string; status: string; keluhan: string | null; diagnosis: string | null; asesmen: string | null; resep: string[]; hasilLab: string[]; resume: string | null }
export interface RiwayatIgd { id: number; tanggal: string; nomor: string; triase: string | null; keluhanUtama: string; diagnosisKerja: string | null; disposisi: string | null; dokter: string | null }
export interface RiwayatInap { id: number; nomor: string; masuk: string; keluar: string | null; kamar: string; diagnosisMasuk: string; diagnosisAkhir: string | null; caraPulang: string | null; dokter: string | null }
export interface Consent { id: number; konteks: 'RJ' | 'IGD' | 'RI'; refId: number; tindakan: string; penjelasanRisiko: string; keputusan: 'SETUJU' | 'MENOLAK'; namaPenandatangan: string; hubungan: string; saksi: string | null; dokterNama: string; waktu: string }
export interface RekamMedisPasien { pasien: Pasien; rawatJalan: RiwayatRawatJalan[]; igd: RiwayatIgd[]; rawatInap: RiwayatInap[]; consent: Consent[] }

// ---- IGD ----
export type Triase = 'MERAH' | 'KUNING' | 'HIJAU' | 'HITAM';
export const TRIASE: { kode: Triase; label: string; kelas: string; arti: string }[] = [
  { kode: 'MERAH', label: 'Merah', kelas: 'bg-red-600 text-white', arti: 'Gawat darurat, segera' },
  { kode: 'KUNING', label: 'Kuning', kelas: 'bg-yellow-400 text-black', arti: 'Darurat, tidak gawat' },
  { kode: 'HIJAU', label: 'Hijau', kelas: 'bg-green-600 text-white', arti: 'Tidak darurat' },
  { kode: 'HITAM', label: 'Hitam', kelas: 'bg-neutral-800 text-white', arti: 'Meninggal' },
];
export const DISPOSISI = [
  { kode: 'PULANG', label: 'Pulang' },
  { kode: 'RAWAT_INAP', label: 'Rawat inap' },
  { kode: 'RUJUK', label: 'Rujuk ke RS lain' },
  { kode: 'MENINGGAL', label: 'Meninggal' },
];
/** Catatan berwaktu di IGD: observasi tanda vital dan tindakan keperawatan. */
export interface CatatanIgd {
  id: number; waktu: string; profesi: string; olehNama: string; tensi: string | null; nadi: string | null; napas: string | null;
  suhu: string | null; spO2: string | null; gcs: string | null; tindakan: string | null; keterangan: string | null;
}

export interface Igd {
  id: number; nomor: string; tanggal: string; datang: string; pasienId: number; nama: string; rm: string; alergi: string | null; penjamin: string;
  caraDatang: string | null; keluhanUtama: string; triase: Triase | null; tensi: string | null; nadi: string | null; napas: string | null;
  suhu: string | null; spO2: string | null; gcs: string | null; dokterId: number | null; dokter: string | null; anamnesis: string | null;
  tindakan: string | null; terapi: string | null; diagnosisKerja: string | null; disposisi: string | null; catatanDisposisi: string | null;
  rawatInapId: number | null; status: 'TRIASE' | 'PENANGANAN' | 'MENUNGGU_BAYAR' | 'SELESAI'; biaya: number; dibayarPasien: number; metodeBayar: string | null;
  /** Pasien didaftarkan darurat (NIK/HP belum ada); dilengkapi di menu Pendaftaran. */
  pasienBelumLengkap: boolean; jenisKelamin: string | null;
  /** Nama penjamin episode IGD (mis. Prudential) dan bagian yang ditanggung penjamin. */
  namaPenjamin?: string | null; ditanggungPenjamin?: number;
  /** Obat dari farmasi yang ditagih (terisi setelah dibayar). Biaya = jasa IGD. */
  biayaObat: number;
}
export const STATUS_IGD: Record<string, string> = { TRIASE: 'Menunggu triase', PENANGANAN: 'Penanganan', MENUNGGU_BAYAR: 'Menunggu bayar', SELESAI: 'Selesai' };

// ---- Rawat inap ----
export interface Kamar { id: number; kode: string; nama: string; kelas: string; tarifPerHari: number; jumlahBed: number; terisi: number; bedTerisi: number[] }
export interface CatatanInap { id: number; jenis: 'CPPT' | 'VISITE'; profesi: string; subjektif: string | null; objektif: string | null; asesmen: string | null; rencana: string | null; instruksi: string | null; keterangan: string | null; waktu: string; olehNama: string }
export interface RawatInap {
  id: number; nomor: string; pasienId: number; nama: string; rm: string; alergi: string | null; kamarId: number; kamar: string; kelas: string;
  nomorBed: number; dokterId: number | null; dokter: string | null; penjamin: string; asalMasuk: string; diagnosisMasuk: string; masuk: string;
  keluar: string | null; hariRawat: number; status: 'DIRAWAT' | 'MENUNGGU_BAYAR' | 'PULANG'; caraPulang: string | null; diagnosisAkhir: string | null;
  ringkasanPulang: string | null; instruksiPulang: string | null; tarifKamar: number; jumlahVisite: number; biayaKamar: number; biayaVisite: number;
  total: number; dibayarPasien: number; metodeBayar: string | null; catatan: CatatanInap[] | null;
  /** Obat dari farmasi yang ditagih (terisi saat pasien pulang). */
  biayaObat: number;
  /** Multi-penjamin: penjamin saat ini, bagian yang ditanggung, dan riwayat penjamin per rentang waktu. */
  namaPenjamin?: string | null; ditanggungPenjamin?: number;
  periodePenjamin?: { id: number; kategori: string; nama: string; nomorKartu: string | null; mulai: string; selesai: string | null; alasan: string | null; olehNama: string }[] | null;
}
export const STATUS_INAP: Record<string, string> = { DIRAWAT: 'Dirawat', MENUNGGU_BAYAR: 'Menunggu pelunasan', PULANG: 'Pulang' };
export const CARA_PULANG = ['Sembuh', 'Membaik', 'Rujuk', 'Atas permintaan sendiri', 'Meninggal'];

export const jamTanggal = (iso: string | null) =>
  iso ? new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) : '-';
