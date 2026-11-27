// Bentuk data yang dikirim API (lihat controller di backend/SimFaskes.Api/Controllers).

export interface Poli {
  id: number;
  kode: string;
  nama: string;
  prefix: string;
  tarif: number;
  deskripsi: string | null;
  aktif: boolean;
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
  tiket: string;
  tanggal: string;
  jamJanji: string;
  metode: string;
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
}

export interface Pengguna {
  id: string;
  userName: string;
  namaLengkap: string;
  facilityId: number;
  roles: string[];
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
}

// ---- Detail pelayanan (disimpan di server, tabel kunjungan_detail) ----

export interface TandaVital {
  tensi: string;
  nadi: string;
  suhu: string;
  berat: string;
  alergi: string;
}

export interface Soap {
  subjektif: string;
  objektif: string;
  asesmen: string;
  rencana: string;
}

export interface ItemResep {
  obatId: number;
  nama: string;
  jumlah: number;
  aturan: string;
  harga: number;
}

export interface OrderLab {
  id: number;
  nama: string;
  harga: number;
  rujukan: string;
  hasil: string;
  valid: boolean;
}

export interface DetailPelayanan {
  vital: TandaVital | null;
  soap: Soap | null;
  diagnosis: string | null;
  resep: ItemResep[];
  labOrders: OrderLab[];
  dibayar: boolean;
  obatDiserahkan: boolean;
  keluhan?: string;
  metode?: string;
  total?: number;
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
