// Tipe data dan label untuk fitur pesan obat online di apotek.

export interface ObatApotek {
  id: number;
  nama: string;
  kategori: string;
  perluResep: boolean;
  satuan: string;
  harga: number;
  stok: number;
  deskripsi: string | null;
  aktif?: boolean;
  terkendali?: boolean;
}

export interface ZonaAntar {
  kecamatan: string;
  jarakKm: number;
  ongkir: number;
}

export interface InfoOngkir {
  tarifDasar: number;
  jarakDasarKm: number;
  perKm: number;
  zona: ZonaAntar[];
}

export interface Pesanan {
  id: number;
  kode: string;
  status: string;
  namaPembeli: string;
  noHp: string;
  metode: 'AMBIL' | 'ANTAR';
  alamat: string | null;
  kecamatan: string | null;
  jarakKm: number | null;
  subtotal: number;
  ongkir: number;
  total: number;
  metodeBayar: string;
  adaResep: boolean;
  catatan: string | null;
  catatanApoteker: string | null;
  dibuatPada: string;
  item: { obatId: number; namaObat: string; harga: number; jumlah: number }[];
  riwayat: { status: string; waktu: string }[];
}

export interface PesananDibuat {
  kode: string;
  status: string;
  subtotal: number;
  ongkir: number;
  total: number;
}

/**
 * Gambar produk di katalog: public/obat/<slug>.webp, dirender oleh aset-3d/render_obat.py.
 * Slug = nama obat huruf kecil, selain huruf/angka diganti "-". Obat tanpa gambar memakai ikon pengganti.
 */
export function gambarObat(nama: string): string {
  return `/obat/${nama.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '')}.webp`;
}

/** Golongan obat sesuai logo pada kemasan. Obat keras wajib dengan resep dokter. */
export const KATEGORI: Record<string, { label: string; titik: string; badge: string }> = {
  BEBAS: { label: 'Obat bebas', titik: 'bg-green-600', badge: 'badge-success' },
  BEBAS_TERBATAS: { label: 'Obat bebas terbatas', titik: 'bg-blue-600', badge: 'badge-info' },
  KERAS: { label: 'Obat keras (resep)', titik: 'bg-red-600', badge: 'badge-error' },
  VITAMIN: { label: 'Vitamin & suplemen', titik: 'bg-amber-500', badge: 'badge-warning' },
  ALKES: { label: 'Alat kesehatan', titik: 'bg-stone-500', badge: 'badge-ghost' },
  // Hanya di kasir apotek (tidak dijual online), wajib resep dan tercatat di buku register.
  NARKOTIKA: { label: 'Narkotika (resep)', titik: 'bg-red-900', badge: 'badge-error' },
  PSIKOTROPIKA: { label: 'Psikotropika (resep)', titik: 'bg-purple-700', badge: 'badge-secondary' },
};

/** Golongan yang tidak dijual online dan wajib tercatat di buku register. */
export const KATEGORI_TERKENDALI = ['NARKOTIKA', 'PSIKOTROPIKA'];

export const STATUS_PESANAN: Record<string, { label: string; badge: string; info: string }> = {
  MENUNGGU_RESEP: { label: 'Resep diperiksa', badge: 'badge-warning', info: 'Apoteker sedang memeriksa resep Anda.' },
  BARU: { label: 'Pesanan masuk', badge: 'badge-info', info: 'Pesanan sudah kami terima dan akan segera disiapkan.' },
  DIPROSES: { label: 'Disiapkan', badge: 'badge-info', info: 'Obat sedang disiapkan oleh apoteker.' },
  SIAP_DIAMBIL: { label: 'Siap diambil', badge: 'badge-success', info: 'Obat sudah siap. Silakan ambil di apotek dan tunjukkan kode pesanan.' },
  DIKIRIM: { label: 'Diantar kurir', badge: 'badge-success', info: 'Obat sedang diantar oleh kurir ojol ke alamat Anda.' }, // pesanan lama
  SELESAI: { label: 'Selesai', badge: 'badge-neutral', info: 'Pesanan selesai. Semoga lekas sembuh.' },
  DITOLAK: { label: 'Ditolak', badge: 'badge-error', info: 'Pesanan tidak dapat diproses.' },
  DIBATALKAN: { label: 'Dibatalkan', badge: 'badge-ghost', info: 'Pesanan dibatalkan.' },
};

/** Urutan langkah yang ditampilkan di halaman lacak, sesuai cara terima. */
export const LANGKAH = {
  AMBIL: ['BARU', 'DIPROSES', 'SIAP_DIAMBIL', 'SELESAI'],
  ANTAR: ['BARU', 'DIPROSES', 'SIAP_DIAMBIL', 'SELESAI'],
} as const;

/**
 * Label status sesuai cara terima. Pesanan "ANTAR" dijemput ojol yang dipesan pembeli sendiri,
 * jadi "Siap diambil" dan "Selesai" punya arti yang berbeda.
 */
export function infoStatus(status: string, metode?: string) {
  const dasar = STATUS_PESANAN[status] ?? { label: status, badge: 'badge-ghost', info: '' };
  if (metode !== 'ANTAR') return dasar;
  if (status === 'SIAP_DIAMBIL') return { ...dasar, label: 'Siap dijemput ojol', info: 'Obat sudah siap. Pesan GoSend atau GrabExpress dengan titik jemput di apotek, lalu minta kurir menyebutkan kode pesanan.' };
  if (status === 'SELESAI') return { ...dasar, label: 'Diserahkan ke kurir', info: 'Obat sudah diserahkan ke kurir ojol pesanan Anda. Pantau pengantarannya di aplikasi ojol.' };
  return dasar;
}

export const CARA_BAYAR: Record<string, string | undefined> = { TUNAI: 'Tunai', QRIS: 'QRIS' };

export const jamTanggal = (iso: string): string =>
  new Date(iso).toLocaleString('id-ID', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', hour12: false });
