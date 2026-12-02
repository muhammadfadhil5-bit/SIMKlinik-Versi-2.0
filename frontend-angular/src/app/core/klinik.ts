import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Api, ApiError } from './api';
import { Auth } from './auth';
import { isoLokal } from './format';
import {
  DataJanji, DetailPelayanan, Dokter, Kunjungan, KunjunganApi, Obat, PapanPoli, Pasien, PemeriksaanLab, Poli, TiketJanji, TindakanMedis,
} from './model';

// Semua data petugas berasal dari API: pasien, kunjungan, status, detail pelayanan (tanda vital, SOAP,
// resep, lab), pembayaran kasir, serta master obat dan lab klinik. Tidak ada lagi data yang hanya di browser.

const DETAIL_KOSONG: DetailPelayanan = {
  vital: null, soap: null, diagnosis: null, resep: [], labOrders: [], dibayar: false, obatDiserahkan: false,
};

/** Peran yang boleh membaca detail pelayanan dan master obat/lab (sama dengan PelayananController). */
const PERAN_PELAYANAN = ['Perawat', 'Dokter', 'Laboratorium', 'Kasir', 'Farmasi', 'KepalaKlinik'];

export interface Pesan {
  teks: string;
  jenis: 'success' | 'info' | 'error' | 'warning';
}

@Injectable({ providedIn: 'root' })
export class Klinik {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);

  // ---- Data publik ----
  readonly poli = signal<Poli[]>([]);
  /** Satu baris per dokter per poli (dari jadwal praktik cabang); dokter yang praktik di dua poli muncul dua kali. */
  readonly dokter = signal<Dokter[]>([]);
  /** Satu baris per dokter (untuk pilihan dokter tanpa poli, mis. IGD dan rawat inap). */
  readonly dokterUnik = computed(() => [...new Map(this.dokter().map((d) => [d.id, d])).values()]);
  readonly status = signal<'memuat' | 'siap' | 'gagal'>('memuat');
  private dimuat = false;

  // ---- Data petugas ----
  readonly tanggalAntrean = signal(isoLokal());
  private readonly dataKunjungan = signal<KunjunganApi[]>([]);
  private readonly detail = signal<Record<number, Partial<DetailPelayanan>>>({});
  readonly obat = signal<Obat[]>([]);
  readonly lab = signal<PemeriksaanLab[]>([]);
  readonly tindakan = signal<TindakanMedis[]>([]);
  private readonly bolehPelayanan = computed(() => (this.auth.user()?.roles ?? []).some((r) => PERAN_PELAYANAN.includes(r)));
  readonly pesan = signal<Pesan | null>(null);
  private timerPesan?: ReturnType<typeof setTimeout>;

  /** Kunjungan dari API digabung dengan detail pelayanannya. */
  readonly kunjungan = computed<Kunjungan[]>(() => {
    if (!this.auth.user()) return [];
    const detail = this.detail();
    return this.dataKunjungan().map((k) => ({ ...DETAIL_KOSONG, ...k, ...detail[k.id] }) as Kunjungan);
  });

  constructor() {
    // Petugas melihat perubahan dari petugas lain lewat pembaruan berkala setiap 4 detik.
    effect((onCleanup) => {
      if (!this.auth.user()) return;
      const tanggal = this.tanggalAntrean();
      const pelayanan = this.bolehPelayanan();
      let aktif = true;
      const ambil = () => {
        this.api.get<KunjunganApi[]>(`/kunjungan?tanggal=${tanggal}`).then((d) => aktif && this.dataKunjungan.set(d)).catch(() => {});
        if (pelayanan) {
          this.api.get<Record<number, Partial<DetailPelayanan>>>(`/pelayanan/detail?tanggal=${tanggal}`)
            .then((d) => aktif && this.detail.set(d)).catch(() => {});
          this.api.get<Obat[]>('/pelayanan/obat').then((d) => aktif && this.obat.set(d)).catch(() => {});
        }
      };
      if (pelayanan) {
        this.api.get<PemeriksaanLab[]>('/pelayanan/lab').then((d) => this.lab.set(d)).catch(() => {});
        this.api.get<TindakanMedis[]>('/pelayanan/tindakan').then((d) => this.tindakan.set(d)).catch(() => {});
      }
      ambil();
      const t = setInterval(ambil, 4000);
      onCleanup(() => { aktif = false; clearInterval(t); });
    });
  }

  // ---- Poli dan dokter ----

  /** Muat poli dan dokter. Aman dipanggil berkali-kali; hanya mengambil sekali kecuali `paksa`. */
  async muat(paksa = false): Promise<void> {
    if (this.dimuat && !paksa) return;
    this.dimuat = true;
    this.status.set('memuat');
    try {
      const [poli, dokter] = await Promise.all([
        this.api.get<Poli[]>('/poli/publik'),
        this.api.get<Dokter[]>('/dokter/publik'),
      ]);
      this.poli.set(poli);
      this.dokter.set(dokter);
      this.status.set('siap');
    } catch {
      this.dimuat = false;
      this.status.set('gagal');
    }
  }

  namaPoli(id: number | null): string {
    return this.poli().find((p) => p.id === id)?.nama ?? '-';
  }

  async simpanPoli(p: Pick<Poli, 'kode' | 'nama' | 'prefix' | 'tarif' | 'aktif'> & { id?: number | null; deskripsi?: string | null; kodeTarifErp?: string | null }) {
    const body = { kode: p.kode, nama: p.nama, prefix: p.prefix, tarif: p.tarif, deskripsi: p.deskripsi || null, aktif: p.aktif, kodeTarifErp: p.kodeTarifErp || null };
    if (p.id) await this.api.put(`/poli/${p.id}`, body);
    else await this.api.post('/poli', body);
    await this.muat(true);
  }

  // ---- Portal pasien ----

  slotTerisi(dokterId: number, tanggal: string): Promise<string[]> {
    return this.api.get<string[]>(`/dokter/${dokterId}/slot-terisi?tanggal=${tanggal}`);
  }

  buatJanji(isi: DataJanji): Promise<TiketJanji> {
    return this.api.post<TiketJanji>('/kunjungan/booking', isi);
  }

  // ---- Pasien dan kunjungan ----

  cariPasien(kata: string): Promise<Pasien[]> {
    return this.api.get<Pasien[]>(`/pasien?cari=${encodeURIComponent(kata)}`);
  }

  tambahPasien(isi: {
    nama: string; nik: string; tanggalLahir: string; noHp: string;
    jenisKelamin?: string | null; alamat?: string | null; noBpjs?: string | null;
    kontakKeluargaNama?: string | null; kontakKeluargaHp?: string | null; ihsNumber?: string | null;
  }): Promise<Pasien> {
    return this.api.post<Pasien>('/pasien', isi);
  }

  /** Ubah data pasien (nomor RM tetap). Alergi tidak dikirim, jadi isian dari triase tidak tertimpa. */
  ubahPasien(id: number, isi: Parameters<Klinik['tambahPasien']>[0]): Promise<Pasien> {
    return this.api.put<Pasien>(`/pasien/${id}`, isi);
  }

  async muatKunjungan() {
    const tanggal = this.tanggalAntrean();
    const [kunjungan, detail] = await Promise.all([
      this.api.get<KunjunganApi[]>(`/kunjungan?tanggal=${tanggal}`),
      this.bolehPelayanan() ? this.api.get<Record<number, Partial<DetailPelayanan>>>(`/pelayanan/detail?tanggal=${tanggal}`) : null,
    ]);
    this.dataKunjungan.set(kunjungan);
    if (detail) this.detail.set(detail);
  }

  async tambahKunjungan(isi: {
    pasienId: number; poliId: number; dokterId: number; penjamin: string; keluhan: string;
    asalRujukan?: string | null; noRujukan?: string | null; noSep?: string | null;
  }) {
    const baru = await this.api.post<KunjunganApi>('/kunjungan', isi);
    await this.muatKunjungan();
    return baru;
  }

  /** Simpan sebagian detail pelayanan ke server (tanda vital, SOAP, resep, lab). */
  async ubahKunjungan(id: number, perubahan: Partial<DetailPelayanan>) {
    this.detail.update((d) => ({ ...d, [id]: { ...d[id], ...perubahan } })); // tampil langsung, lalu simpan
    await this.api.put(`/pelayanan/${id}/detail`, perubahan);
  }

  /**
   * Simpan detail (bila ada) lalu pindahkan status lewat API.
   * Mengembalikan true jika server menerima keduanya.
   */
  async pindahStatus(id: number, status: string, perubahan: Partial<DetailPelayanan> = {}, pesanSukses: string | null = null) {
    try {
      if (Object.keys(perubahan).length) await this.ubahKunjungan(id, perubahan);
      await this.api.post(`/kunjungan/${id}/status`, { status });
      await this.muatKunjungan();
      if (pesanSukses) this.beriTahu(pesanSukses);
      return true;
    } catch (err) {
      this.beriTahu(err instanceof ApiError ? err.message : 'Perubahan status gagal.', 'error');
      await this.muatKunjungan().catch(() => {});
      return false;
    }
  }

  // ---- Kasir dan farmasi (dihitung dan dicatat di server) ----

  /** Catat pembayaran. Server menghitung tagihan dari tarif poli dan master obat/lab. */
  async bayar(id: number, tiket: string, metode: string, pembayaran: { metode: string; jumlah: number; noReferensi: string | null }[] | null = null) {
    try {
      // Split payment: baris pembayaran (metode, nominal, no. referensi) divalidasi server; tanpa baris = alur lama satu metode.
      const hasil = await this.api.post<{ dibayarPasien: number; penjamin: string; kembalian: number }>(`/pelayanan/${id}/bayar`, { metode, pembayaran });
      await this.muatKunjungan();
      this.beriTahu(`Pembayaran ${tiket} tercatat (Rp${hasil.dibayarPasien.toLocaleString('id-ID')})${hasil.kembalian ? ` · kembalian Rp${hasil.kembalian.toLocaleString('id-ID')}` : ''}.`);
      return true;
    } catch (err) {
      this.beriTahu(err instanceof ApiError ? err.message : 'Pembayaran gagal dicatat.', 'error');
      await this.muatKunjungan().catch(() => {});
      return false;
    }
  }

  /** Serahkan obat: stok dikurangi di server lalu kunjungan selesai. */
  async serahkanObat(id: number, tiket: string) {
    try {
      await this.api.post(`/pelayanan/${id}/serahkan-obat`, {});
      await this.muatKunjungan();
      this.obat.set(await this.api.get<Obat[]>('/pelayanan/obat'));
      this.beriTahu(`Obat ${tiket} diserahkan, kunjungan selesai.`);
      return true;
    } catch (err) {
      this.beriTahu(err instanceof ApiError ? err.message : 'Obat gagal diserahkan.', 'error');
      return false;
    }
  }

  // ---- Notifikasi kecil di pojok layar ----

  beriTahu(teks: string, jenis: Pesan['jenis'] = 'success') {
    this.pesan.set({ teks, jenis });
    clearTimeout(this.timerPesan);
    this.timerPesan = setTimeout(() => this.pesan.set(null), 3200);
  }
}

/** Kode cabang: teks tetap, atau fungsi yang dibaca ulang setiap kali nilainya berubah (misalnya dari input). */
type KodeCabang = string | undefined | (() => string | undefined);

const bacaKode = (kode: KodeCabang) => (typeof kode === 'function' ? kode : () => kode);
const queryCabang = (kode: string | undefined) => (kode ? `?fasilitas=${kode}` : '');

/**
 * Papan antrean publik satu cabang (tanpa kode: klinik utama), diperbarui setiap 5 detik
 * selama komponen pemanggil masih tampil. Panggil di constructor atau field komponen.
 */
export function pakaiPapan(kodeFasilitas?: KodeCabang) {
  const api = inject(Api);
  const papan = signal<PapanPoli[]>([]);
  const gagal = signal(false);
  const kode = bacaKode(kodeFasilitas);

  effect((onCleanup) => {
    const query = queryCabang(kode());
    let aktif = true;
    const ambil = () =>
      api.get<PapanPoli[]>(`/antrean/papan${query}`)
        .then((data) => { if (aktif) { papan.set(data); gagal.set(false); } })
        .catch(() => aktif && gagal.set(true));
    ambil();
    const t = setInterval(ambil, 5000);
    onCleanup(() => { aktif = false; clearInterval(t); });
  });

  return { papan, gagal };
}

/**
 * Poli, dokter, dan booking untuk portal pasien di satu cabang (tanpa kode: klinik utama).
 * Dimuat ulang otomatis saat kode cabang berubah. Panggil di constructor atau field komponen.
 */
export function pakaiDataCabang(kodeFasilitas?: KodeCabang) {
  const api = inject(Api);
  const kode = bacaKode(kodeFasilitas);
  const poli = signal<Poli[]>([]);
  const dokter = signal<Dokter[]>([]);
  const status = signal<'memuat' | 'siap' | 'gagal'>('memuat');

  const muat = async (_paksa = true) => {
    const query = queryCabang(kode());
    status.set('memuat');
    try {
      const [p, d] = await Promise.all([api.get<Poli[]>(`/poli/publik${query}`), api.get<Dokter[]>(`/dokter/publik${query}`)]);
      poli.set(p);
      dokter.set(d);
      status.set('siap');
    } catch {
      status.set('gagal');
    }
  };

  effect(() => {
    kode();
    untracked(() => muat());
  });

  return {
    poli, dokter, status, muat,
    namaPoli: (id: number | null) => poli().find((p) => p.id === id)?.nama ?? '-',
    slotTerisi: (dokterId: number, tanggal: string) =>
      api.get<string[]>(`/dokter/${dokterId}/slot-terisi?tanggal=${tanggal}${kode() ? `&fasilitas=${kode()}` : ''}`),
    buatJanji: (isi: DataJanji) => api.post<TiketJanji>(`/kunjungan/booking${queryCabang(kode())}`, isi),
  };
}

export type DataCabang = ReturnType<typeof pakaiDataCabang>;
