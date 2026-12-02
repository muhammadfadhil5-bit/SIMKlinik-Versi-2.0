// Bentuk data yang dikirim API (lihat controller di backend/SimFaskes.Api/Controllers).

export interface Poli {
  id: number;
  kode: string;
  nama: string;
  prefix: string;
  tarif: number;
  deskripsi: string | null;
  aktif: boolean;
  /** Kode tarif di cloud ERP; diisi = tarif mengikuti pusat. */
  kodeTarifErp?: string | null;
}

/** Tarif dari Master Tarif cloud ERP. */
export interface TarifCloud {
  kode: string;
  nama: string;
  kategori: string;
  harga: number;
  tarifBpjs: number;
  berlakuDi: string;
}

export interface Dokter {
  id: number;
  nama: string;
  poliId: number;
  spesialisasi: string | null;
  /** Hari praktik, 0 = Minggu sampai 6 = Sabtu. */
  hari: number[];
  /** Jam praktik, misalnya "08.00". */
  jam: string[];
}

export interface PapanPoli {
  poliId: number;
  nama: string;
  sedangDilayani: string | null;
  menunggu: number;
  berikutnya: string[];
  /** Banyaknya nomor antrean yang diambil hari ini. */
  jumlah: number;
  /** Nomor yang sedang dilayani, atau nomor terakhir yang sudah dipanggil. */
  sudahSampai: string | null;
  selesai: number;
}

export interface DataJanji {
  nama: string;
  nik: string;
  tanggalLahir: string;
  noHp: string;
  poliId: number;
  dokterId: number;
  penjamin: string;
  keluhan: string | null;
  tanggalJanji: string;
  jamJanji: string;
  metode: string;
}

export interface TiketJanji {
  /** Kode booking (BK-xxxxx). Nomor antrean baru diberikan saat pasien konfirmasi datang ke petugas. */
  tiket: string;
  tanggal: string;
  jamJanji: string;
  metode: string;
  reservasi?: boolean;
}

export interface Riwayat {
  status: string;
  jam: string;
}

/** Status satu tiket untuk halaman Cek Antrean (publik). */
export interface StatusTiket {
  tiket: string;
  tanggal: string;
  poliId: number;
  namaPoli: string;
  status: string;
  didepan: number;
  jamJanji: string | null;
  riwayat: Riwayat[];
  kodeBooking?: string | null;
  /** true = booking online yang belum konfirmasi datang (belum punya nomor antrean). */
  belumKonfirmasi?: boolean;
}

export interface Pengguna {
  id: string;
  userName: string;
  namaLengkap: string;
  facilityId: number;
  roles: string[];
  /** Akun dari HR pusat yang masih memakai password awal: harus ganti password dulu. */
  wajibGantiPassword?: boolean;
}

export interface HasilLogin {
  token: string;
  expiresAt: string;
  user: Pengguna;
}

export interface Pasien {
  id: number;
  rm: string;
  nama: string;
  nik: string;
  tglLahir: string;
  hp: string;
  alergi: string;
  // Data tambahan (opsional)
  jenisKelamin?: string | null;
  alamat?: string | null;
  noBpjs?: string | null;
  kontakKeluargaNama?: string | null;
  kontakKeluargaHp?: string | null;
  ihsNumber?: string | null;
  /** true = pasien darurat IGD yang NIK/HP-nya belum diisi (tanggal lahir masih perkiraan). */
  belumLengkap?: boolean;
}

/** Kunjungan dari API. Identitas kosong untuk peran yang tidak boleh melihatnya (Owner). */
export interface KunjunganApi {
  id: number;
  tiket: string;
  tanggal: string;
  pasienId: number;
  nama: string;
  rm: string;
  alergi: string;
  poliId: number;
  dokterId: number;
  penjamin: string;
  status: string;
  jam: string;
  keluhan: string;
  jamJanji: string | null;
  metode: string | null;
  riwayat: Riwayat[];
  asalRujukan?: string | null;
  noRujukan?: string | null;
  noSep?: string | null;
  /** Tanggal lahir pasien (kosong untuk peran yang tidak boleh melihat identitas). */
  tglLahir?: string | null;
  /** Kode booking bila kunjungan berasal dari booking online. */
  kodeBooking?: string | null;
  /** true = reservasi online yang pasiennya belum konfirmasi datang (tiket masih berisi kode booking). */
  belumKonfirmasi?: boolean;
}

// ---- Detail pelayanan (disimpan di server, tabel kunjungan_detail) ----

/** true bila pasien punya alergi yang perlu diwaspadai (bukan kosong, "-", atau "Tidak ada"). */
export function punyaAlergi(a: string | null | undefined): boolean {
  return !!a && a.trim() !== '-' && a.trim().toLowerCase() !== 'tidak ada';
}

export interface TandaVital {
  tensi: string;
  nadi: string;
  suhu: string;
  berat: string;
  /** "Tidak ada", isi alergi, atau "-" (data lama sebelum alergi wajib ditanyakan). Ikut disalin ke data pasien di server. */
  alergi: string;
  // Tambahan triage (opsional; kunjungan lama tidak punya)
  tinggi?: string;
  napas?: string;
  spo2?: string;
  /** Indeks massa tubuh, dihitung dari berat dan tinggi. */
  imt?: string;
  /** Skala nyeri 0 (tidak nyeri) sampai 10 (paling nyeri). */
  nyeri?: string;
}

export interface Soap {
  subjektif: string;
  objektif: string;
  asesmen: string;
  rencana: string;
}

export interface ItemResep {
  /** Id obat; untuk racikan berisi angka negatif (-1, -2, ...) karena obatnya ada di dalam `racikan.komponen`. */
  obatId: number;
  nama: string;
  /** Jumlah obat; untuk racikan = jumlah bungkus/kapsul. */
  jumlah: number;
  aturan: string;
  /** Harga satuan; untuk racikan = harga per bungkus (total komponen / jumlah bungkus). */
  harga: number;
  racikan?: Racikan;
  /** Diisi bila dokter tetap meresepkan walau pasien tercatat alergi (tampil di farmasi). */
  peringatanAlergi?: string;
}

export interface Racikan {
  bentuk: 'puyer' | 'kapsul' | 'salep' | 'sirup';
  /** Jumlah total tiap obat untuk seluruh racikan (mis. 5 tablet dibagi ke 10 puyer). */
  komponen: { obatId: number; nama: string; jumlah: number }[];
}

/** Tindakan medis yang dilakukan dokter (masuk tagihan). */
export interface ItemTindakan { id: number; kode: string | null; nama: string; harga: number; jumlah: number }
export interface TindakanMedis { id: number; kode: string | null; nama: string; harga: number }

/** Isian surat dari dokter (dicetak dari halaman pemeriksaan). */
export interface SuratDokter {
  sakit?: { mulai: string; hari: number; catatan: string } | null;
  sehat?: { keperluan: string; hasil: 'SEHAT' | 'TIDAK_SEHAT'; catatan: string } | null;
  rujukan?: { tujuan: string; spesialis: string; alasan: string; kondisi: string } | null;
}

export interface OrderLab {
  id: number;
  nama: string;
  harga: number;
  rujukan: string;
  hasil: string;
  valid: boolean;
  /** Berapa kali hasil ini diperiksa ulang (retest); diisi server. */
  periksaUlang?: number;
}

/** Penjamin yang menanggung lab (tidak perlu bayar dulu). */
export const PENJAMIN_MENANGGUNG = ['BPJS Kesehatan', 'Asuransi Swasta'];

/** Order lab rawat jalan yang masih harus dibayar dulu di kasir (pasien umum). */
export function labBelumDibayar(k: { penjamin: string; labOrders: OrderLab[]; labLunas?: number[] }): OrderLab[] {
  if (PENJAMIN_MENANGGUNG.includes(k.penjamin)) return [];
  return k.labOrders.filter((l) => !(k.labLunas ?? []).includes(l.id));
}

export interface DetailPelayanan {
  vital: TandaVital | null;
  soap: Soap | null;
  diagnosis: string | null;
  resep: ItemResep[];
  labOrders: OrderLab[];
  /** Id pemeriksaan lab yang sudah dibayar dulu di kasir (diisi server). */
  labLunas?: number[];
  dibayar: boolean;
  obatDiserahkan: boolean;
  /** Catatan kasir saat resep dikembalikan ke dokter (obat tidak tersedia & tidak ada pengganti setara). */
  catatanKasir?: string | null;
  keluhan?: string;
  metode?: string;
  total?: number;
  /** Resume medis rawat jalan (diisi dokter, dicetak dari riwayat berobat). */
  resume?: ResumeMedis | null;
  /** Diagnosis tambahan (kode ICD-10), selain diagnosis utama di `diagnosis`. */
  diagnosisTambahan?: string[];
  tindakan?: ItemTindakan[];
  surat?: SuratDokter | null;
}

export interface ResumeMedis {
  ringkasan: string;
  instruksi: string;
  kontrol: string;
}

/** Kunjungan dari API digabung dengan detail pelayanan dari browser. */
export type Kunjungan = Omit<KunjunganApi, 'keluhan' | 'metode'> & DetailPelayanan & { keluhan: string; metode: string | null | undefined };

export interface PemeriksaanLab {
  id: number;
  nama: string;
  harga: number;
  rujukan: string | null;
}

export interface Obat {
  id: number;
  nama: string;
  satuan: string;
  harga: number;
  stok: number;
  batch: string | null;
  kedaluwarsa: string | null;
}
