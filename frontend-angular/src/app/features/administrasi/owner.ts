import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ArrowDown, ArrowUp, CircleAlert, CircleCheck, Clock, Download, Hospital, LucideAngularModule, Pill, RefreshCw, Server, TriangleAlert } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { CabangRingkas, JAM_BUKA, NAMA_CABANG, RingkasanOwner, rupiahRingkas, warnaCabang } from '../../data/owner';
import { GrafikBatang, GrafikGaris, Seri } from '../../shared/grafik';
import { PageHeader } from '../../shared/ui';

// Halaman owner: memantau semua cabang (klinik dan apotek) dari satu tempat, sesuai konsep server pusat.
// - Status tiap cabang dan aktivitas terakhirnya.
// - Laporan gabungan: pendapatan, kunjungan, pesanan apotek, dan tren harian.
// - Rincian per cabang: penjamin, poli, obat terlaris, stok menipis.
// Data hanya ringkasan angka; identitas pasien tidak pernah dikirim ke halaman ini.

const PILIHAN_HARI = [
  { hari: 1, label: 'Hari ini' },
  { hari: 7, label: '7 hari' },
  { hari: 30, label: '30 hari' },
];
const JEDA_MUAT = 30_000;
/** Skala satu warna (biru) untuk peta jam sibuk: makin gelap makin ramai. Sel kosong abu-abu netral. */
const SKALA_SIBUK = ['#dbe7f7', '#b5cdf0', '#86ade5', '#5a8dd8', '#2f6cc4', '#1f4f99'];
/** Urutan baris peta jam sibuk: Senin sampai Minggu (indeks data 0 = Minggu). */
const URUTAN_HARI = [1, 2, 3, 4, 5, 6, 0];
const NAMA_HARI = ['Minggu', 'Senin', 'Selasa', 'Rabu', 'Kamis', 'Jumat', 'Sabtu'];

/** Warna penjamin (palet kategori kedua, berbeda dari warna cabang supaya tidak tertukar). */
const WARNA_PENJAMIN: Record<string, string> = { 'BPJS Kesehatan': '#6250d6', Umum: '#e87ba4', 'Asuransi Swasta': '#eda100' };

@Component({
  selector: 'app-owner',
  imports: [PageHeader, GrafikBatang, GrafikGaris, LucideAngularModule],
  templateUrl: './owner.html',
})
export class Owner {
  private readonly api = inject(Api);

  protected readonly ikon = { ArrowDown, ArrowUp, CircleAlert, CircleCheck, Clock, Download, Hospital, Pill, RefreshCw, Server, TriangleAlert };
  protected readonly urutanHari = URUTAN_HARI;
  protected readonly NAMA_CABANG = NAMA_CABANG;
  protected readonly namaHari = NAMA_HARI;
  protected readonly skalaSibuk = SKALA_SIBUK;
  protected readonly rupiah = rupiah;
  protected readonly rupiahRingkas = rupiahRingkas;
  protected readonly angka = (n: number) => n.toLocaleString('id-ID');
  protected readonly pilihanHari = PILIHAN_HARI;

  protected readonly hari = signal(7);
  protected readonly data = signal<RingkasanOwner | null>(null);
  protected readonly status = signal<'memuat' | 'siap' | 'gagal'>('memuat');
  protected readonly pesanGagal = signal('');
  protected readonly tabelPendapatan = signal(false);
  protected readonly tabelKunjungan = signal(false);
  protected readonly semuaPeringatan = signal(false);
  protected readonly mengekspor = signal(false);
  /** Klinik yang ditampilkan di peta jam sibuk. */
  protected readonly klinikJam = signal<string | null>(null);

  protected readonly cabang = computed(() => this.data()?.cabang ?? []);
  protected readonly klinik = computed(() => this.cabang().filter((c) => c.klinik));
  protected readonly apotek = computed(() => this.cabang().filter((c) => c.apotek));

  protected readonly ringkas = computed(() => {
    const c = this.cabang();
    return {
      pendapatan: c.reduce((t, x) => t + (x.klinik?.pendapatan ?? 0) + (x.apotek?.pendapatan ?? 0), 0),
      kunjungan: c.reduce((t, x) => t + (x.klinik?.kunjungan ?? 0), 0),
      selesai: c.reduce((t, x) => t + (x.klinik?.selesai ?? 0), 0),
      pesanan: c.reduce((t, x) => t + (x.apotek?.selesai ?? 0), 0),
      online: c.filter((x) => x.online).length,
      total: c.length,
      lalu: {
        pendapatan: c.reduce((t, x) => t + x.sebelumnya.pendapatan, 0),
        kunjungan: c.reduce((t, x) => t + x.sebelumnya.kunjungan, 0),
        pesanan: c.reduce((t, x) => t + x.sebelumnya.pesananSelesai, 0),
      },
    };
  });

  protected readonly peringatan = computed(() => this.data()?.peringatan ?? []);
  protected readonly peringatanTampil = computed(() => (this.semuaPeringatan() ? this.peringatan() : this.peringatan().slice(0, 4)));

  // ---- Peta jam sibuk ----
  protected readonly jamSibukKlinik = computed(() => this.klinik().find((c) => c.kode === this.klinikJam()) ?? this.klinik()[0]);
  protected readonly jam = computed(() => (this.jamSibukKlinik()?.klinik?.jamSibuk[0] ?? []).map((_, i) => JAM_BUKA + i));
  protected readonly maksSibuk = computed(() => Math.max(1, ...(this.jamSibukKlinik()?.klinik?.jamSibuk.flat() ?? [0])));
  protected readonly palingSibuk = computed(() => {
    const m = this.jamSibukKlinik()?.klinik?.jamSibuk;
    if (!m) return null;
    let terbaik = { hari: 0, jam: 0, n: 0 };
    m.forEach((baris, h) => baris.forEach((n, j) => { if (n > terbaik.n) terbaik = { hari: h, jam: JAM_BUKA + j, n }; }));
    return terbaik.n ? terbaik : null;
  });

  protected warnaSibuk(n: number) {
    if (!n) return '#f3f2ee';
    return SKALA_SIBUK[Math.min(SKALA_SIBUK.length - 1, Math.floor((n / this.maksSibuk()) * (SKALA_SIBUK.length - 1)))];
  }

  /** Perubahan dibanding periode sebelumnya; null bila periode sebelumnya kosong (tidak bisa dibandingkan). */
  protected perubahan(kini: number, lalu: number) {
    if (!lalu) return null;
    const persen = Math.round(((kini - lalu) / lalu) * 100);
    return { persen: Math.abs(persen), naik: persen >= 0 };
  }

  protected labelPembanding() {
    return this.hari() === 1 ? 'kemarin' : `${this.hari()} hari sebelumnya`;
  }

  /** Unduh laporan Excel untuk rentang yang sedang dipilih. */
  protected async ekspor() {
    this.mengekspor.set(true);
    try {
      const berkas = await this.api.blob(`/owner/ekspor?hari=${this.hari()}`);
      const d = this.data();
      const url = URL.createObjectURL(berkas);
      const a = document.createElement('a');
      a.href = url;
      a.download = `Laporan-SimFaskes-${d?.dari ?? ''}-${d?.sampai ?? ''}.xlsx`;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (e) {
      this.pesanGagal.set(e instanceof ApiError ? e.message : 'Laporan Excel gagal dibuat.');
    } finally {
      this.mengekspor.set(false);
    }
  }

  // ---- Grafik ----
  protected readonly labelHari = computed(() =>
    (this.data()?.harian ?? []).map((h) => new Date(`${h.tanggal}T00:00:00`).toLocaleDateString('id-ID', { day: 'numeric', month: 'short' })));

  protected readonly seriPendapatan = computed<Seri[]>(() =>
    this.cabang().map((c, i) => ({
      nama: this.nama(c), warna: warnaCabang(c.kode, i),
      nilai: (this.data()?.harian ?? []).map((h) => h.cabang.find((x) => x.kode === c.kode)?.pendapatan ?? 0),
    })));

  protected readonly seriKunjungan = computed<Seri[]>(() =>
    this.cabang().map((c, i) => ({ c, i })).filter(({ c }) => c.klinik).map(({ c, i }) => ({
      nama: this.nama(c), warna: warnaCabang(c.kode, i),
      nilai: (this.data()?.harian ?? []).map((h) => h.cabang.find((x) => x.kode === c.kode)?.kunjungan ?? 0),
    })));

  constructor() {
    this.muat();
    const t = setInterval(() => { if (!document.hidden) this.muat(true); }, JEDA_MUAT);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  protected pilihHari(h: number) {
    this.hari.set(h);
    this.muat();
  }

  protected async muat(diam = false) {
    if (!diam) this.status.set('memuat');
    try {
      const d = await this.api.get<RingkasanOwner>(`/owner/ringkasan?hari=${this.hari()}`);
      // Server versi lama belum mengirim data perbandingan dan peringatan: tampilkan pesan, jangan halaman kosong.
      if (!Array.isArray(d.peringatan) || d.cabang.some((c) => !c.sebelumnya)) {
        this.data.set(null);
        this.pesanGagal.set('Server belum versi terbaru. Restart backend lalu muat ulang halaman ini.');
        this.status.set('gagal');
        return;
      }
      this.data.set(d);
      this.status.set('siap');
    } catch (e) {
      if (diam && this.data()) return; // tetap tampilkan data terakhir
      this.pesanGagal.set(e instanceof ApiError ? e.message : 'Laporan belum bisa dimuat.');
      this.status.set('gagal');
    }
  }

  protected nama(c: CabangRingkas) {
    return NAMA_CABANG[c.kode] ?? c.nama;
  }

  protected warna(c: CabangRingkas) {
    return warnaCabang(c.kode, this.cabang().indexOf(c));
  }

  protected warnaPenjamin(nama: string) {
    return WARNA_PENJAMIN[nama] ?? '#8a8984';
  }

  protected persen(bagian: number, total: number) {
    return total ? Math.round((bagian / total) * 100) : 0;
  }

  protected waktu(iso: string | null) {
    if (!iso) return 'belum ada aktivitas';
    const d = new Date(iso);
    const hariIni = new Date().toDateString() === d.toDateString();
    return hariIni
      ? `hari ini ${d.toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' })}`
      : d.toLocaleString('id-ID', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
  }

  protected rentang() {
    const d = this.data();
    if (!d) return '';
    const f = (s: string) => new Date(`${s}T00:00:00`).toLocaleDateString('id-ID', { day: 'numeric', month: 'long' });
    return d.dari === d.sampai ? f(d.sampai) : `${f(d.dari)} – ${f(d.sampai)}`;
  }
}
