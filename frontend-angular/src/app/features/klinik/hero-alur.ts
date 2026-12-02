import { Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild, NgZone } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ArrowRight, ChevronDown, LucideAngularModule, Pause, Play } from 'lucide-angular';
import { Api } from '../../core/api';
import { pakaiDataCabang, pakaiPapan } from '../../core/klinik';
import { DALAM, LEBAR, PasienPeta, PetaAntrean, RUANG, WARNA_POLI, posisiSlot, ruangDariStatus } from '../../data/alur';
import { Cabang } from '../../data/cabang';
import { PEMERIKSAAN_LAB } from '../../data/klinik-data';
import { DURASI_LANGKAH_VIDEO, TUR, durasiLangkah } from '../../data/tur';
import type { KabarPemandu, Kualitas, Peta3D, Penempatan } from './peta-3d';
import { Tingkat, tentukanTingkat } from '../../shared/tingkat-3d';

// Hero halaman klinik layar penuh: tur kamera 3D melewati setiap ruangan klinik.
// Satu pasien contoh (pemandu) berjalan dari ruangan ke ruangan mengikuti bar langkah di bawah.
//
// - Data asli: setiap pasien yang sedang berada di klinik hari ini menjadi satu karakter tanpa nama,
//   dan berjalan ke ruangan berikutnya saat statusnya berubah (diperbarui tiap 5 detik).
// - Mode contoh: saat klinik sepi atau tutup, pasien contoh berjalan mengikuti tur, diberi label jelas.
// - Tiket sendiri: pengunjung mengetik nomor tiketnya, karakternya disorot, dan kamera menuju ruangannya.
// - Kartu di kiri menampilkan data asli ruangan yang sedang dilihat.
//
// Tampilan menyesuaikan perangkat dengan isi yang sama:
// 3D penuh (laptop kuat), 3D ringan (kebanyakan HP), denah 2D (HP sangat lemah, hemat data, tanpa WebGL,
// atau pengaturan "kurangi gerakan"). Denah 2D tampil lebih dulu, 3D menyusul, jadi tidak perlu layar loading.

const JEDA_DATA = 5000;
const LAMA_PENUTUP = 4500; // lama tampak depan klinik setelah pemandu keluar, sebelum pemandu baru datang
const HARI_INI = new Date().getDay();

@Component({
  selector: 'app-hero-alur',
  imports: [FormsModule, RouterLink, LucideAngularModule],
  host: { class: 'block' },
  templateUrl: './hero-alur.html',
})
export class HeroAlur {
  /** Animasi 3D berjalan di luar zone Angular supaya setiap frame tidak memicu deteksi perubahan. */
  private readonly zona = inject(NgZone);
  /** Cabang klinik yang ditampilkan. Isi kartu langkah pertama diisi halaman klinik lewat <ng-content>. */
  readonly cabang = input.required<Cabang>();

  private readonly api = inject(Api);
  private readonly host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
  private readonly kanvas = viewChild<ElementRef<HTMLCanvasElement>>('kanvas');
  private readonly barLangkah = viewChild<ElementRef<HTMLOListElement>>('barLangkah');

  protected readonly ikon = { ArrowRight, ChevronDown, Pause, Play };
  protected readonly ruang = RUANG;
  protected readonly tur = TUR;
  /**
   * PERBANDINGAN SEMENTARA: ?tampilan=video memutar video rekaman dari Blender (public/3d/tur-klinik.mp4)
   * sebagai pengganti scene 3D. Bar langkah mengikuti waktu video. Hapus salah satu setelah dipilih.
   */
  protected readonly modeVideo = inject(ActivatedRoute).snapshot.queryParamMap.get('tampilan') === 'video';
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  protected durasi(i: number) {
    return this.modeVideo ? DURASI_LANGKAH_VIDEO : durasiLangkah(i);
  }
  protected readonly lab = PEMERIKSAAN_LAB;
  protected readonly viewBox = `-1.4 -0.6 ${LEBAR + 2.8} ${DALAM + 1.2}`;
  protected readonly lebar = LEBAR;
  protected readonly tingkat: Tingkat = tentukanTingkat();
  protected readonly kurangiGerak = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---- Pilihan pengunjung ----
  protected readonly kode = computed(() => this.cabang().kodeFasilitas ?? 'KLINIK01');
  protected readonly langkah = signal(0);
  protected readonly jeda = signal(this.kurangiGerak);
  protected readonly isiTiket = signal('');
  private readonly tiket = signal('');

  // ---- Data ----
  private readonly data = signal<PetaAntrean | null>(null);
  private readonly papan = pakaiPapan(() => this.kode());
  private readonly cabangData = pakaiDataCabang(() => this.kode());
  protected readonly poli = computed(() => this.data()?.poli ?? []);
  protected readonly mode = computed<'asli' | 'contoh'>(() => (this.data()?.pasien.length ? 'asli' : 'contoh'));
  protected readonly siap3d = signal(false);

  // ---- Pasien yang berjalan di peta ----
  // Hanya SATU pasien contoh (pemandu) yang berjalan mengikuti bar langkah. Pasien lain di ruang tunggu adalah
  // figuran yang sudah duduk di model 3D, bukan data. Pasien sungguhan hanya tampil bila pengunjung mencari tiketnya.
  private readonly putaranPemandu = signal(0);
  /** Penutup: pemandu baru saja keluar gedung; kamera memperlihatkan klinik tampak depan sebelum pemandu baru datang. */
  private readonly pemanduPulang = signal(false);
  private timerPenutup: ReturnType<typeof setTimeout> | undefined;
  private readonly pasien = computed<PasienPeta[]>(() => {
    const poli = this.poli();
    // Langkah "Datang" dan "Pendaftaran": pemandu berjalan dari trotoar langsung masuk lalu duduk di ruang tunggu.
    const ruangTur = TUR[this.langkah()].ruangId ?? 'tunggu';
    const statusPemandu = RUANG.find((r) => r.id === ruangTur)?.status;
    const pemandu: PasienPeta[] = statusPemandu && !this.pemanduPulang()
      ? [{ kunci: `pemandu-${this.putaranPemandu()}`, status: statusPemandu, poliId: poli[0]?.id ?? 0, milik: false, pemandu: true }]
      : [];
    const milik = (this.data()?.pasien ?? []).filter((p) => p.milik);
    return [...pemandu, ...milik];
  });

  protected readonly penempatan = computed<Penempatan[]>(() => {
    const urutanPoli = new Map(this.poli().map((p, i) => [p.id, i]));
    const isi = new Map<string, number>();
    const hasil: Penempatan[] = [];
    for (const p of this.pasien()) {
      const ruang = p.status === 'SELESAI' ? RUANG.find((r) => r.id === 'keluar') : ruangDariStatus(p.status);
      if (!ruang) continue;
      const i = isi.get(ruang.id) ?? 0;
      isi.set(ruang.id, i + 1);
      hasil.push({ kunci: p.kunci, ruang, slot: posisiSlot(ruang, i), urutanPoli: urutanPoli.get(p.poliId) ?? 0, milik: p.milik, pemandu: !!p.pemandu });
    }
    return hasil;
  });

  protected readonly langkahAktif = computed(() => TUR[this.langkah()]);

  // ---- Isi kartu (data asli) ----
  protected readonly antreanPoli = computed(() => this.papan.papan());
  protected readonly dokterHariIni = computed(() =>
    this.cabangData.dokter().filter((d) => d.hari.includes(HARI_INI)).slice(0, 4).map((d) => ({
      ...d, poli: this.cabangData.namaPoli(d.poliId), jamText: d.jam.length ? `${d.jam[0]}–${d.jam[d.jam.length - 1]}` : '',
    })));

  protected readonly pesanTiket = computed(() => {
    if (!this.tiket()) return '';
    const milik = this.penempatan().find((p) => p.milik);
    if (milik) return `Tiket ${this.tiket()} sedang di ${milik.ruang.nama.toLowerCase()} (oranye di peta).`;
    return `Tiket ${this.tiket()} tidak sedang berada di ${this.cabang().nama}. Mungkin belum datang, sudah selesai, atau terdaftar di klinik lain.`;
  });

  protected readonly ringkasanAria = 'Denah klinik: ' + RUANG.map((r) => r.nama).join(', ') + '.';

  private peta3d: Peta3D | null = null;
  private terlihat = true;
  private layarLebar = matchMedia('(min-width: 1024px)');
  private timerLangkah: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    const destroy = inject(DestroyRef);

    effect(() => {
      const kode = this.kode();
      const tiket = this.tiket();
      untracked(() => this.ambil(kode, tiket));
    });
    const tData = setInterval(() => { if (!document.hidden && this.terlihat) this.ambil(this.kode(), this.tiket()); }, JEDA_DATA);

    // Tur maju sendiri tiap DURASI_LANGKAH selama tidak dijeda.
    effect(() => {
      const i = this.langkah();
      const dijeda = this.jeda();
      clearTimeout(this.timerLangkah);
      if (dijeda || this.modeVideo) return; // mode video: langkah mengikuti waktu video
      const tunggu = () => {
        this.timerLangkah = setTimeout(() => {
          if (document.hidden || !this.terlihat) { tunggu(); return; } // tidak terlihat: tunda, jangan maju
          this.majuLangkah(i);
        }, durasiLangkah(i));
      };
      tunggu();
    });

    // Tiket ditemukan atau pindah ruangan: kamera menuju ruangannya dan tur berhenti di sana.
    // Hanya saat ruangannya berubah, supaya pengunjung tetap bisa melihat langkah lain.
    let ruangMilik: string | null = null;
    effect(() => {
      const milik = this.penempatan().find((p) => p.milik)?.ruang.id ?? null;
      if (milik === ruangMilik || this.modeVideo) return;
      ruangMilik = milik;
      const i = TUR.findIndex((t) => t.ruangId === milik);
      untracked(() => { if (i >= 0) { this.langkah.set(i); this.jeda.set(true); } });
    });

    // Sinkronkan ke scene 3D.
    effect(() => {
      const daftar = this.penempatan();
      if (this.siap3d()) this.peta3d?.perbarui(daftar);
    });
    effect(() => {
      const ruangId = this.langkahAktif().ruangId;
      if (this.siap3d()) this.peta3d?.fokus(ruangId, this.layarLebar.matches);
    });
    // Di layar sempit bar langkah bisa digeser: pastikan langkah aktif selalu terlihat.
    effect(() => {
      const i = this.langkah();
      const bar = this.barLangkah()?.nativeElement;
      const item = bar?.children[i] as HTMLElement | undefined;
      if (bar && item && bar.scrollWidth > bar.clientWidth) {
        bar.scrollTo({ left: item.offsetLeft - bar.offsetLeft - 16, behavior: this.kurangiGerak ? 'auto' : 'smooth' });
      }
    });
    const saatUkur = () => this.peta3d?.fokus(this.langkahAktif().ruangId, this.layarLebar.matches);
    this.layarLebar.addEventListener('change', saatUkur);

    // Animasi berhenti saat hero tidak terlihat atau tab disembunyikan.
    const amati = new IntersectionObserver(([e]) => { this.terlihat = e.isIntersecting; this.aturAktif(); });
    const saatTab = () => this.aturAktif();
    document.addEventListener('visibilitychange', saatTab);

    afterNextRender(() => {
      amati.observe(this.host);
      if (this.tingkat !== '2d' && !this.modeVideo) {
        const muat = () => this.muat3d();
        if ('requestIdleCallback' in window) requestIdleCallback(muat, { timeout: 1500 });
        else setTimeout(muat, 300);
      }
    });

    destroy.onDestroy(() => {
      clearInterval(tData);
      clearTimeout(this.timerLangkah);
      clearTimeout(this.timerPenutup);
      amati.disconnect();
      document.removeEventListener('visibilitychange', saatTab);
      this.layarLebar.removeEventListener('change', saatUkur);
      this.peta3d?.hancurkan();
    });
  }

  protected warna(i: number) {
    return WARNA_POLI[i % WARNA_POLI.length];
  }

  /** Langkah berikutnya. Sesudah langkah terakhir, pemandu pulang dan pemandu baru datang dari trotoar. */
  private majuLangkah(i: number) {
    if (i === TUR.length - 1) this.putaranPemandu.update((n) => n + 1);
    this.langkah.set((i + 1) % TUR.length);
  }

  /**
   * Tur mengikuti pemandu: begitu ia masuk pintu gedung, kamera pindah ke Pendaftaran (ia mendaftar lalu duduk);
   * begitu ia keluar lewat pintu keluar sesudah farmasi, kamera kembali ke tampak gedung dan putaran baru dimulai.
   */
  private saatKabar(kabar: KabarPemandu) {
    if (this.jeda() || this.modeVideo) return;
    const i = this.langkah();
    if (kabar === 'masuk' && i === 0) this.majuLangkah(0);
    if (kabar === 'keluar' && i === TUR.length - 1) {
      // Penutup ±4,5 detik: tur kembali ke Datang dengan kamera tampak depan, pemandu lama berjalan pulang,
      // lalu pemandu baru muncul di trotoar dan tur berulang.
      this.pemanduPulang.set(true);
      this.langkah.set(0);
      clearTimeout(this.timerPenutup);
      this.timerPenutup = setTimeout(() => {
        this.putaranPemandu.update((n) => n + 1);
        this.pemanduPulang.set(false);
      }, LAMA_PENUTUP);
    }
  }

  protected keLangkah(i: number) {
    this.langkah.set(i);
    const v = this.video()?.nativeElement;
    if (v) { v.currentTime = (i * DURASI_LANGKAH_VIDEO) / 1000 + 0.05; void v.play(); this.jeda.set(false); return; }
    this.jeda.set(true);
  }

  /** Mode video: langkah aktif mengikuti waktu putar video. */
  protected saatVideo() {
    const v = this.video()?.nativeElement;
    if (!v) return;
    const i = Math.floor((v.currentTime * 1000) / DURASI_LANGKAH_VIDEO) % TUR.length;
    if (i !== this.langkah()) this.langkah.set(i);
  }

  protected pilihRuang(id: string) {
    const i = TUR.findIndex((t) => t.ruangId === id);
    if (i >= 0) this.keLangkah(i);
  }

  protected putarJeda() {
    this.jeda.update((j) => !j);
    const v = this.video()?.nativeElement;
    if (v) { if (this.jeda()) v.pause(); else void v.play(); }
  }

  protected sorot() {
    this.tiket.set(this.isiTiket().trim().toUpperCase());
  }

  /** Lewati tur: gulir ke bagian sesudah hero. */
  protected lewati() {
    this.host.nextElementSibling?.scrollIntoView({ behavior: this.kurangiGerak ? 'auto' : 'smooth' });
  }

  private async ambil(kode: string, tiket: string) {
    const q = new URLSearchParams({ fasilitas: kode });
    if (tiket) q.set('tiket', tiket);
    try {
      this.data.set(await this.api.get<PetaAntrean>(`/antrean/peta?${q}`));
    } catch {
      if (!this.data()) this.data.set({ pasien: [], poli: [] }); // server tidak terjangkau: mode contoh
    }
  }

  private async muat3d() {
    const kanvas = this.kanvas()?.nativeElement;
    if (!kanvas || this.peta3d) return;
    try {
      const { Peta3D } = await import('./peta-3d');
      this.peta3d = this.zona.runOutsideAngular(() => new Peta3D(kanvas, this.tingkat as Kualitas, (id) => this.pilihRuang(id), () => this.siap3d.set(false),
        (kabar) => this.saatKabar(kabar)));
      this.peta3d.fokus(this.langkahAktif().ruangId, this.layarLebar.matches);
      this.aturAktif();
      // Poster tetap tampil sampai model gedung dan orang selesai dimuat, baru scene 3D memudar masuk.
      // Pasien contoh baru mulai berjalan sesudahnya, supaya tidak "sudah sampai pintu" saat scene muncul.
      await this.peta3d.siap;
      this.peta3d.perbarui(this.penempatan());
      this.siap3d.set(true);
    } catch {
      this.siap3d.set(false);
    }
  }

  private aturAktif() {
    this.peta3d?.setAktif(this.terlihat && !document.hidden);
  }
}
