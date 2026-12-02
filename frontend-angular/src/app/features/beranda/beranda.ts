import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal, viewChild, NgZone } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  ArrowRight, BedDouble, CalendarCheck, Clock, Hospital, LucideAngularModule, MapPin, Phone, Pill, ShieldCheck,
  Smartphone, Stethoscope, Ticket,
} from 'lucide-angular';
import { Klinik, pakaiPapan } from '../../core/klinik';
import { CABANG, Cabang } from '../../data/cabang';
import { Logo } from '../../shared/logo';
import { Angka, KeAtas, Muncul } from '../../shared/interaksi';
import { MenuHp, TautanMenu } from '../../shared/menu-hp';
import { tentukanTingkat } from '../../shared/tingkat-3d';
import type { PetaKantor } from './peta-kantor';

// Beranda jaringan: pengunjung memilih klinik atau apotek, lalu masuk ke halaman cabang.
// Halaman ini publik, jadi hanya menampilkan informasi umum (tanpa data keuangan atau pasien).

/** Statistik kepuasan per cabang dari server cabang (dihitung backend: rating 4–5 ÷ total penilaian × 100). */
interface Kepuasan { total: number; puas: number; persen: number | null }

type Filter = 'semua' | Cabang['jenis'];
interface PromoPublik { kode: string; nama: string; deskripsi: string | null; berlakuUntuk: string; jenisDiskon: string; nilaiDiskon: number;
  hargaPaket: number; minimalBelanja: number; selesai: string | null }
type PromoTampil = PromoPublik & { cabang: string[] };
type Papan = ReturnType<typeof pakaiPapan>;
/** Spesialis dokter di jaringan (dari HR pusat): hanya Umum, Gigi, KIA. */
type Spesialis = 'Umum' | 'Gigi' | 'KIA';
interface DokterPublik { id: number; nama: string; poliId: number; spesialisasi: string | null; hari: number[]; jam: string[] }
interface DokterJaringan { nama: string; spesialis: Spesialis; praktik: { cabang: string; kode: string; hari: number[]; jam: string }[] }
const NAMA_HARI = ['Min', 'Sen', 'Sel', 'Rab', 'Kam', 'Jum', 'Sab'];

@Component({
  selector: 'app-beranda',
  imports: [RouterLink, LucideAngularModule, Logo, MenuHp, Angka, KeAtas, Muncul],
  templateUrl: './beranda.html',
})
export class Beranda {
  /** Animasi 3D berjalan di luar zone Angular supaya setiap frame tidak memicu deteksi perubahan. */
  private readonly zona = inject(NgZone);
  private readonly klinik = inject(Klinik);

  protected readonly menu: TautanMenu[] = [
    { label: 'Pilih cabang', link: '/', fragment: 'cabang' },
    { label: 'Dokter', link: '/', fragment: 'dokter' },
    { label: 'Layanan', link: '/', fragment: 'keunggulan' },
    { label: 'Antrean hari ini', link: '/', fragment: 'antrean' },
    { label: 'Cek tiket antrean', link: '/antrean' },
  ];
  protected readonly ikon = { ArrowRight, BedDouble, Clock, Hospital, MapPin, Phone, Pill, Stethoscope, Ticket };
  protected readonly tahun = new Date().getFullYear();

  protected readonly daftarFilter: { id: Filter; label: string }[] = [
    { id: 'semua', label: 'Semua' },
    { id: 'klinik', label: 'Klinik' },
    { id: 'apotek', label: 'Apotek' },
  ];
  protected readonly filter = signal<Filter>('semua');
  protected readonly semuaCabang = CABANG;
  protected readonly cabangTampil = computed(() =>
    CABANG.filter((c) => this.filter() === 'semua' || c.jenis === this.filter()),
  );

  protected readonly statistik = computed(() => {
    // Jumlah dokter aktif seluruh klinik (dokter yang praktik di dua cabang dihitung sekali).
    const jumlah = this.dokterJaringan().length;
    return [
      { nilai: jumlah || '-', label: 'Dokter umum, gigi & KIA' },
      { nilai: this.kepuasanTotal().persen !== null ? `${this.kepuasanTotal().persen}%` : '-',
        label: this.kepuasanTotal().total ? `Pasien puas · ${this.kepuasanTotal().total} penilaian` : 'Pasien puas' },
      { nilai: '24 jam', label: 'IGD & rawat inap' },
    ];
  });

  /** Dokter semua cabang klinik (jadwal praktik dari server tiap cabang), dikelompokkan per spesialis Umum / Gigi / KIA. */
  protected readonly spesialisDokter: { id: 'semua' | Spesialis; label: string }[] = [
    { id: 'semua', label: 'Semua' }, { id: 'Umum', label: 'Dokter Umum' }, { id: 'Gigi', label: 'Dokter Gigi' }, { id: 'KIA', label: 'KIA (ibu & anak)' },
  ];
  protected readonly filterDokter = signal<'semua' | Spesialis>('semua');
  protected readonly dokterJaringan = signal<DokterJaringan[]>([]);
  protected readonly dokterGagal = signal(false);
  protected readonly dokterTampil = computed(() =>
    this.dokterJaringan().filter((d) => this.filterDokter() === 'semua' || d.spesialis === this.filterDokter()));
  protected jumlahSpesialis(s: 'semua' | Spesialis) { return s === 'semua' ? this.dokterJaringan().length : this.dokterJaringan().filter((d) => d.spesialis === s).length; }
  protected hariPraktik(h: number[]) { return h.length === 7 ? 'Setiap hari' : [1, 2, 3, 4, 5, 6, 0].filter((x) => h.includes(x)).map((x) => NAMA_HARI[x]).join(', '); }

  private async muatDokter() {
    const peta = new Map<string, DokterJaringan>();
    let berhasil = 0;
    await Promise.all(CABANG.filter((c) => c.jenis === 'klinik' && c.kodeFasilitas).map(async (c) => {
      try {
        const r = await fetch(`/api/dokter/publik?fasilitas=${c.kodeFasilitas}`);
        if (!r.ok) return;
        berhasil++;
        for (const d of (await r.json()) as DokterPublik[]) {
          const sp: Spesialis = d.spesialisasi === 'Gigi' || d.spesialisasi === 'KIA' ? d.spesialisasi : 'Umum';
          const kunci = d.nama.toLowerCase();
          const x = peta.get(kunci) ?? { nama: d.nama, spesialis: sp, praktik: [] };
          const ada = x.praktik.find((p) => p.kode === c.kode);
          const jam = d.jam.length ? `${d.jam[0]}–${d.jam[d.jam.length - 1]}` : '-';
          if (ada) ada.hari = [...new Set([...ada.hari, ...d.hari])];
          else x.praktik.push({ cabang: c.nama, kode: c.kode, hari: d.hari, jam });
          peta.set(kunci, x);
        }
      } catch { /* cabang offline: dokternya tidak ditampilkan */ }
    }));
    const urut: Spesialis[] = ['Umum', 'Gigi', 'KIA'];
    this.dokterJaringan.set([...peta.values()].sort((a, b) => urut.indexOf(a.spesialis) - urut.indexOf(b.spesialis) || a.nama.localeCompare(b.nama)));
    this.dokterGagal.set(berhasil === 0);
  }

  /** Kepuasan pasien per cabang klinik (angka agregat dari backend; tanpa data pasien/komentar) dan total semua cabang. */
  protected readonly kepuasan = signal<Record<string, Kepuasan>>({});
  protected readonly kepuasanTotal = computed(() => {
    const semua = Object.values(this.kepuasan());
    const total = semua.reduce((a, k) => a + k.total, 0), puas = semua.reduce((a, k) => a + k.puas, 0);
    return { total, puas, persen: total ? Math.round((puas * 1000) / total) / 10 : null };
  });
  private async muatKepuasan() {
    const hasil: Record<string, Kepuasan> = {};
    await Promise.all(CABANG.filter((c) => c.jenis === 'klinik' && c.kodeFasilitas).map(async (c) => {
      try { const r = await fetch(`/api/penilaian/statistik?fasilitas=${c.kodeFasilitas}`); if (r.ok) hasil[c.kode] = await r.json(); }
      catch { /* cabang offline: tidak dihitung */ }
    }));
    this.kepuasan.set(hasil);
  }

  /** Promo pusat yang berlaku, dari server tiap cabang (promo yang sama di beberapa cabang digabung). */
  protected readonly promo = signal<PromoTampil[]>([]);
  private async muatPromo() {
    const hasil = new Map<string, PromoTampil>();
    await Promise.all(CABANG.filter((c) => c.kodeFasilitas).map(async (c) => {
      try {
        const r = await fetch(`/api/promo/publik?fasilitas=${c.kodeFasilitas}`);
        if (!r.ok) return;
        for (const p of (await r.json()) as PromoPublik[]) {
          const ada = hasil.get(p.kode);
          if (ada) ada.cabang.push(c.nama); else hasil.set(p.kode, { ...p, cabang: [c.nama] });
        }
      } catch { /* cabang offline: promonya tidak ditampilkan */ }
    }));
    this.promo.set([...hasil.values()]);
  }
  protected labelPromo(p: PromoPublik) {
    if (p.berlakuUntuk === 'Layanan' && p.hargaPaket > 0) return `Paket Rp${p.hargaPaket.toLocaleString('id-ID')}`;
    return p.jenisDiskon === 'Nominal' ? `Hemat Rp${p.nilaiDiskon.toLocaleString('id-ID')}` : `Diskon ${p.nilaiDiskon}%`;
  }
  protected tanggalPromo(t: string) { return new Date(t).toLocaleDateString('id-ID', { day: 'numeric', month: 'long', year: 'numeric' }); }

  /** Cabang klinik untuk bagian "Antrean hari ini" (apotek tidak memakai antrean). */
  protected readonly cabangKlinik = CABANG.filter((c) => c.jenis === 'klinik');

  /** Papan antrean tiap cabang yang sudah punya data antrean, diperbarui otomatis. */
  protected readonly antreanCabang: Record<string, Papan> = Object.fromEntries(
    this.cabangKlinik.filter((c) => c.kodeFasilitas).map((c) => [c.kode, pakaiPapan(c.kodeFasilitas)]),
  );

  /** Cabang yang dipilih pengunjung di bagian antrean: 'semua' atau kode cabang. */
  protected readonly pilihAntrean = signal('semua');
  protected readonly antreanTampil = computed(() =>
    this.cabangKlinik.filter((c) => this.pilihAntrean() === 'semua' || c.kode === this.pilihAntrean()),
  );

  protected menunggu(kode: string): number {
    return this.antreanCabang[kode]?.papan().reduce((total, p) => total + p.menunggu, 0) ?? 0;
  }

  /** Angka urut dari nomor antrean, misalnya "A-007" menjadi 7. */
  protected urutan(nomor: string | null): number {
    return nomor ? Number(nomor.split('-')[1]) || 0 : 0;
  }

  protected readonly keunggulan = [
    { ikon: MapPin, judul: 'Dekat dari rumah', teks: 'Klinik dan apotek kami berada di beberapa lokasi. Pilih cabang yang paling mudah Anda jangkau.' },
    { ikon: CalendarCheck, judul: 'Janji temu online', teks: 'Pilih poli, dokter, dan jam praktik dari ponsel, tanpa perlu antre lama di meja pendaftaran.' },
    { ikon: Smartphone, judul: 'Antrean dari ponsel', teks: 'Pantau nomor yang sedang dilayani, lalu datang saat giliran Anda sudah dekat.' },
    { ikon: ShieldCheck, judul: 'BPJS dan asuransi', teks: 'Klinik kami melayani peserta BPJS Kesehatan dan pasien dengan asuransi swasta.' },
  ];

  protected readonly tanya = [
    ['Apa perbedaan Klinik Utama dan Klinik Pratama?', 'Klinik Utama melayani rawat jalan dan rawat inap, termasuk dokter spesialis kandungan dan anak. Klinik Pratama melayani rawat jalan dengan dokter umum, dokter gigi, dan layanan ibu dan anak, tanpa rawat inap.'],
    ['Apakah saya bisa datang tanpa janji temu?', 'Bisa. Pasien yang datang langsung tetap dilayani sesuai urutan antrean. Janji temu online membantu Anda mendapatkan jam yang lebih pasti.'],
    ['Dokumen apa yang perlu dibawa?', 'Bawa KTP atau kartu identitas lain. Peserta BPJS Kesehatan dan asuransi swasta juga membawa kartu kepesertaan.'],
    ['Apakah obat dari dokter klinik harus ditebus di apotek?', 'Tidak. Setiap klinik memiliki farmasi sendiri, sehingga obat dari dokter bisa langsung diambil di klinik tempat Anda berobat.'],
    ['Bagaimana cara memantau antrean?', 'Buka halaman Cek Antrean lalu masukkan nomor tiket Anda. Status akan berubah mengikuti proses pelayanan di klinik.'],
  ];

  // ---- Hero 3D: Kantor Pusat SIMKlinik yang hidup (lihat peta-kantor.ts) ----
  // Poster tampil seketika; scene 3D dimuat saat browser senggang lalu memudar masuk setelah model siap.
  // Perangkat lemah / hemat data / "kurangi gerakan" cukup melihat poster.
  protected readonly tingkat = tentukanTingkat();
  protected readonly siap3d = signal(false);
  private readonly kanvas = viewChild<ElementRef<HTMLCanvasElement>>('kanvas');
  private peta: PetaKantor | null = null;

  constructor() {
    // Server lokal outlet tidak membuka beranda: diarahkan ke /staff/login oleh guard di app.routes.ts.
    this.klinik.muat();
    void this.muatPromo();
    void this.muatKepuasan();
    void this.muatDokter();
    if (this.tingkat === '2d') return;
    const layarLebar = matchMedia('(min-width: 1024px)');
    let terlihat = true;
    const aturAktif = () => this.peta?.setAktif(terlihat && !document.hidden);
    const amati = new IntersectionObserver(([e]) => { terlihat = e.isIntersecting; aturAktif(); });
    const saatLebar = () => this.peta?.setGeserTeks(layarLebar.matches);
    document.addEventListener('visibilitychange', aturAktif);
    layarLebar.addEventListener('change', saatLebar);

    afterNextRender(() => {
      const kanvas = this.kanvas()?.nativeElement;
      if (!kanvas) return;
      amati.observe(kanvas);
      const muat = async () => {
        try {
          const { PetaKantor } = await import('./peta-kantor');
          this.peta = this.zona.runOutsideAngular(() => new PetaKantor(kanvas, this.tingkat as 'penuh' | 'ringan', () => this.siap3d.set(false)));
          saatLebar();
          aturAktif();
          await this.peta.siap;
          this.siap3d.set(true);
        } catch {
          this.siap3d.set(false);
        }
      };
      if ('requestIdleCallback' in window) requestIdleCallback(() => void muat(), { timeout: 1500 });
      else setTimeout(() => void muat(), 300);
    });

    inject(DestroyRef).onDestroy(() => {
      amati.disconnect();
      document.removeEventListener('visibilitychange', aturAktif);
      layarLebar.removeEventListener('change', saatLebar);
      this.peta?.hancurkan();
    });
  }
}
